using System.Collections.Immutable;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;
using LinqContraband.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

internal static partial class CatalogAudit
{
    // Load only the old analyzer in a separate context. Both versions use the
    // same Roslyn runtime, compilation inputs, options and diagnostic checks.
    public static async Task Compare(string path, int repetitions)
    {
        if (repetitions is < 3 or > 100) throw new ArgumentOutOfRangeException(nameof(repetitions));
        var prior = new AssemblyLoadContext("prior").LoadFromAssemblyPath(Path.GetFullPath(path));
        using var workspace = new AdhocWorkspace();
        var samples = CreateSamples(workspace);
        var compilation = (await samples.GetCompilationAsync())!;
        CheckCompilation(compilation);
        var current = typeof(RuleCatalog).Assembly;
        var options = new CompilationWithAnalyzersOptions(new AnalyzerOptions([], new LocalOptions()),
            null, concurrentAnalysis: false, logAnalyzerExecutionTime: true, reportSuppressedDiagnostics: false);
        var ef = typeof(Microsoft.EntityFrameworkCore.DbContext).Assembly.GetName().Version!.Major;
        Console.WriteLine("EF,Rule,Version,Pair,Findings,ElapsedMs,AnalyzerMs,Bytes,DescriptorBytesPer1000");
        foreach (var id in RuleCatalog.All.Select(r => r.Id).Prepend("All"))
        {
            var rules = RuleCatalog.All.Where(r => id == "All" || id == r.Id).ToArray();
            ImmutableArray<DiagnosticAnalyzer> Load(Assembly assembly) => rules
                .Select(r => (DiagnosticAnalyzer)Activator.CreateInstance(assembly.GetTypes().Single(t => t.Name == r.AnalyzerTypeName))!)
                .ToImmutableArray();
            var before = Load(prior);
            var after = Load(current);
            string[]? expected = null;

            async Task Measure(ImmutableArray<DiagnosticAnalyzer> analyzers, string version, int pair)
            {
                var bytes = GC.GetTotalAllocatedBytes(true);
                var start = Stopwatch.GetTimestamp();
                var result = await compilation.WithAnalyzers(analyzers, options).GetAnalysisResultAsync(default);
                var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                bytes = GC.GetTotalAllocatedBytes(true) - bytes;
                var callbacks = result.AnalyzerTelemetryInfo.Values.Sum(v => v.ExecutionTime.TotalMilliseconds);
                var found = result.GetAllDiagnostics();
                if (found.Any(d => !d.Id.StartsWith("LC", StringComparison.Ordinal)) ||
                    (id != "All" && found.IsEmpty != (id == "LC051" && ef >= 11)))
                    throw new InvalidOperationException($"Unexpected diagnostics for {id}: {string.Join("; ", found)}");
                var signatures = found.Select(d => $"{d.Id}|{d.Severity}|{d.Location.SourceTree?.FilePath}|{d.Location.SourceSpan}|{d.GetMessage()}|"
                    + string.Join(",", d.AdditionalLocations.Select(l => $"{l.SourceTree?.FilePath}:{l.SourceSpan}")) + "|"
                    + string.Join(",", d.Properties.OrderBy(p => p.Key))).Order(StringComparer.Ordinal).ToArray();
                expected ??= signatures;
                if (!signatures.SequenceEqual(expected))
                    throw new InvalidOperationException($"Diagnostic change for {id}: {string.Join("; ", signatures.Except(expected).Concat(expected.Except(signatures)))}");

                var initial = GC.GetAllocatedBytesForCurrentThread();
                int descriptors = 0;
                for (int i = 0; i < 1000; i++)
                    foreach (var analyzer in analyzers) descriptors += analyzer.SupportedDiagnostics.Length;
                var metadata = GC.GetAllocatedBytesForCurrentThread() - initial;
                if (descriptors == 0) throw new InvalidOperationException(id);
                if (pair >= 0)
                    Console.WriteLine(FormattableString.Invariant($"{ef},{id},{version},{pair},{found.Length},{elapsed:F4},{callbacks:F4},{bytes},{metadata}"));
            }

            for (int pair = -1; pair < repetitions; pair++)
            {
                if (pair % 2 == 0) await Measure(before, "before", pair);
                await Measure(after, "after", pair);
                if (pair % 2 != 0) await Measure(before, "before", pair);
            }
        }
    }
}
