using System.Diagnostics;
using System.Runtime.InteropServices;
using LinqContraband.Analyzers.LC062_BlockingEfAsyncCall;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

internal static class WaitChecks
{
    [DllImport("rowlimit", EntryPoint = "wait_blocks")]
    private static extern int Blocks(int ticks);
    [DllImport("rowlimit", EntryPoint = "blood_last_trap_code")]
    private static extern int LastTrap();

    public static async Task Run()
    {
        int[] ticks = [-10000, -9999, -1, 0, 1, 9999, 10000, 10001, 20000];
        var cases = ticks.SelectMany(t => new[] { (t, $"new TimeSpan({t})"), (t, $"TimeSpan.FromTicks({t})") }).ToArray();
        var trees = cases.Select(c => CSharpSyntaxTree.ParseText($$"""
            using System;
            using Microsoft.EntityFrameworkCore;
            static class Probe{{Array.IndexOf(cases, c)}} {
                public static bool Check(DbContext db) => db.SaveChangesAsync().Wait({{c.Item2}});
            }
            """)).ToArray();
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("Waits", trees, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        foreach (var d in compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
            throw new InvalidOperationException(d.ToString());
        var findings = await compilation.WithAnalyzers([new BlockingEfAsyncCallAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        foreach (var d in findings.Where(d => d.Id != "LC062")) throw new InvalidOperationException(d.ToString());

        // Time a permanently pending task, without a database or scheduling a worker.
        // Timings are observations only. CI should never assert on wall-clock time.
        int differences = 0;
        var pending = new TaskCompletionSource<bool>().Task;
        pending.Wait(TimeSpan.Zero);
        foreach (int t in ticks)
        {
            var expected = Blocks(t);
            if (LastTrap() != 0 || expected < 0) throw new InvalidOperationException("Invalid Blood result");
            var duration = TimeSpan.FromTicks(t);
            var start = Stopwatch.GetTimestamp();
            if (t >= 0)
                for (int i = 0; i < 50; ++i) pending.Wait(duration);
            var elapsed = Stopwatch.GetElapsedTime(start);
            if (t >= 0) Console.WriteLine($"{t} ticks: 50 waits took {elapsed.TotalMilliseconds:F3} ms");
            for (int i = 0; i < cases.Length; ++i)
            {
                if (cases[i].t != t) continue;
                var reported = findings.Any(d => d.Location.SourceTree == trees[i]);
                if (reported != (expected == 1))
                {
                    differences++;
                    Console.WriteLine($"Review {cases[i].Item2}: LC062={reported}, Blood blocking={expected == 1}");
                }
            }
        }
        if (differences != 0) throw new InvalidOperationException($"{differences} wait mismatches");
        Console.WriteLine($"LC062 matched all {cases.Length} waits");
    }
}
