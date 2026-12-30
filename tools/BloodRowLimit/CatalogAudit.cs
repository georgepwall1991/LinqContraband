using System.Collections.Immutable;
using System.Diagnostics;
using LinqContraband.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

internal static partial class CatalogAudit
{
    // Apply each action to the original project independently. Mixing edits would
    // make diagnostic deltas depend on rule order and hide broken alternatives.
    public static async Task Run(string[] selected, bool blood = false)
    {
        foreach (var id in selected) _ = RuleCatalog.GetById(id);
        var types = typeof(RuleCatalog).Assembly.GetTypes();
        using var workspace = new AdhocWorkspace();
        var samples = CreateSamples(workspace);
        var baseCompilation = (await samples.GetCompilationAsync())!;
        CheckCompilation(baseCompilation);
        var failures = 0;
        Console.WriteLine("Rule\tFindings\tMedian_ms\tMedian_bytes\tActions\tVerified");
        foreach (var rule in RuleCatalog.All)
        {
            if (selected.Length > 0 && !selected.Contains(rule.Id)) continue;

            var analyzer = (DiagnosticAnalyzer)Activator.CreateInstance(types.Single(t => t.Name == rule.AnalyzerTypeName))!;
            var fixer = rule.HasCodeFix
                ? (CodeFixProvider)Activator.CreateInstance(types.Single(t => t.Name == rule.FixerTypeName))! : null;
            var project = rule.Id is "LC007" or "LC010" or "LC018" or "LC022" or "LC034" or "LC041" or "LC060" or "LC062"
                ? FixProbes.Create(samples, rule.Id) : samples;
            var compilation = project == samples ? baseCompilation : (await project.GetCompilationAsync())!;
            if (project != samples) CheckCompilation(compilation);
            var baseline = await Analyze(compilation, analyzer);
            bool defers = rule.Id == "LC051" && typeof(Microsoft.EntityFrameworkCore.DbContext).Assembly.GetName().Version!.Major >= 11;
            if (baseline.IsEmpty != defers || baseline.Any(d => d.Id != rule.Id))
                throw new InvalidOperationException($"Unexpected diagnostic coverage for {rule.Id}");
            var durations = new List<double>();
            var allocations = new List<long>();
            for (var i = 0; i < 3; ++i)
            {
                var start = Stopwatch.GetTimestamp();
                var before = GC.GetTotalAllocatedBytes(true);
                var found = await Analyze(compilation, analyzer);
                allocations.Add(GC.GetTotalAllocatedBytes(true) - before);
                durations.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                if (!Locations(found).SequenceEqual(Locations(baseline))) throw new InvalidOperationException("Unstable " + rule.Id);
            }

            int offered = 0, verified = 0;
            if (fixer != null)
            {
                var files = project.DocumentIds.Select((id, i) => (id, i)).ToDictionary(f => f.id, f => (ulong)f.i);
                ulong[] ByDocument(Project owner, ImmutableArray<Diagnostic> findings) =>
                    findings.Select(d => files[owner.GetDocument(d.Location.SourceTree!)!.Id]).Order().ToArray();
                var originalFiles = blood ? ByDocument(project, baseline) : [];
                foreach (var diagnostic in baseline)
                {
                    var document = project.GetDocument(diagnostic.Location.SourceTree!)!;
                    var actions = new List<CodeAction>();
                    await fixer.RegisterCodeFixesAsync(new CodeFixContext(document, diagnostic,
                        (action, _) => actions.Add(action), CancellationToken.None));
                    foreach (var action in actions.SelectMany(Leaves))
                    {
                        ++offered;
                        try
                        {
                            var operations = await action.GetOperationsAsync(CancellationToken.None);
                            var updated = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetProject(project.Id)!;
                            var edited = (await updated.GetCompilationAsync())!;
                            CheckCompilation(edited);
                            var after = await Analyze(edited, analyzer);
                            var originalCount = baseline.Count(d => d.Location.SourceTree == diagnostic.Location.SourceTree);
                            var changedTree = await updated.GetDocument(document.Id)!.GetSyntaxTreeAsync();
                            if (after.Length >= baseline.Length || after.Count(d => d.Location.SourceTree == changedTree) >= originalCount)
                                throw new InvalidOperationException($"Rule count {baseline.Length} -> {after.Length}");
                            if (blood) SampleChecks.VerifyRemoval(originalFiles, ByDocument(updated, after), files[document.Id]);
                            ++verified;
                        }
                        catch (Exception error)
                        {
                            Console.Error.WriteLine($"{rule.Id} {diagnostic.Location.GetLineSpan()} {action.Title}: {error.Message}");
                            failures++;
                        }
                    }
                }
            }
            if (fixer != null && !defers && offered == 0)
            {
                Console.Error.WriteLine($"{rule.Id} did not offer any action");
                failures++;
            }
            Console.WriteLine(FormattableString.Invariant(
                $"{rule.Id}\t{baseline.Length}\t{durations.Order().ElementAt(1):F3}\t{allocations.Order().ElementAt(1)}\t{(fixer == null ? "-" : offered.ToString())}\t{verified}"));
        }
        if (failures != 0) throw new InvalidOperationException($"{failures} actions failed verification");
    }

    private static Project CreateSamples(AdhocWorkspace workspace)
    {
        var root = Path.GetFullPath("../../samples/LinqContraband.Sample");
        var samples = workspace.AddProject("Catalog", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true))
            .AddMetadataReferences(((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
                .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path)));
        samples = samples.AddDocument("Imports.cs", """
            global using System;
            global using System.Collections.Generic;
            global using System.IO;
            global using System.Linq;
            global using System.Net.Http;
            global using System.Threading;
            global using System.Threading.Tasks;
            """).Project;
        foreach (var path in new[] { "Data", "Samples" }.SelectMany(dir =>
                     Directory.GetFiles(Path.Combine(root, dir), "*.cs", SearchOption.AllDirectories)).Order(StringComparer.Ordinal))
            samples = samples.AddDocument(Path.GetFileName(path), SourceText.From(File.ReadAllText(path)), filePath: path).Project;

        return samples;
    }

    private static IEnumerable<(string, int, int)> Locations(ImmutableArray<Diagnostic> diagnostics)
        => diagnostics.Select(d => (d.Location.SourceTree!.FilePath, d.Location.SourceSpan.Start, d.Location.SourceSpan.Length)).Order();

    private static IEnumerable<CodeAction> Leaves(CodeAction action)
        => action.NestedActions.IsEmpty ? [action] : action.NestedActions.SelectMany(Leaves);

    private static void CheckCompilation(Compilation compilation)
    {
        var error = compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error);
        if (error != null) throw new InvalidOperationException(error.ToString());
    }

    // EF1002/EF1003 are absent from this host. Ask the package to own
    // overlapping calls so the parameterizing actions are exercised here.
    private sealed class LocalOptions : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Values();
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;
        private sealed class Values : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, out string value)
            {
                value = "false";
                return key is "dotnet_code_quality.LC018.defer_to_ef_analyzers"
                    or "dotnet_code_quality.LC034.defer_to_ef_analyzers";
            }
        }
    }

    private static async Task<ImmutableArray<Diagnostic>> Analyze(Compilation compilation, DiagnosticAnalyzer analyzer)
    {
        var diagnostics = await compilation.WithAnalyzers([analyzer], new AnalyzerOptions([], new LocalOptions())).GetAnalyzerDiagnosticsAsync();
        foreach (var diagnostic in diagnostics)
            if (!diagnostic.Id.StartsWith("LC", StringComparison.Ordinal))
                throw new InvalidOperationException(diagnostic.ToString());
        return diagnostics;
    }
}
