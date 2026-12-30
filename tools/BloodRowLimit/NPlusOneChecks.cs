using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static class NPlusOneChecks
{
    // Plans describe data cardinality independently of the measured counts and diagnostics.
    private static readonly Dictionary<string, string> Plans = new()
    {
        ["L15"] = "OLQ", ["Q13"] = "Q", ["Q44"] = "OQ", ["Q53"] = "Q",
        ["Q66"] = "OQ", ["Q75"] = "Q", ["Q76"] = "Q", ["Q77"] = "Q",
        ["Q85"] = "F", ["Q86"] = "Q", ["Q87"] = "Q", ["Q88"] = "Q",
        ["W09"] = "PW", ["W12"] = "W", ["S13"] = "KQ", ["S14"] = "OIF", ["S17"] = "1LQ"
    };

    public static void Run(string sarif)
    {
        var repo = Path.GetFullPath("../..");
        using var report = JsonDocument.Parse(File.ReadAllText(sarif));
        var scanned = new HashSet<string>();
        var roots = new Dictionary<string, Microsoft.CodeAnalysis.SyntaxNode>();
        foreach (var result in report.RootElement.GetProperty("runs")[0].GetProperty("results").EnumerateArray())
        {
            if (result.GetProperty("ruleId").GetString() is not ("LC007" or "LC010" or "LC045"))
                continue;
            var location = result.GetProperty("locations")[0].GetProperty("physicalLocation");
            var uri = location.GetProperty("artifactLocation").GetProperty("uri").GetString()!;
            if (!uri.StartsWith("tools/NPlusOneBenchmark/Corpus/Cases/", StringComparison.Ordinal))
                throw new InvalidOperationException($"Unexpected N+1 in {uri}");
            if (!roots.TryGetValue(uri, out var root))
                roots[uri] = root = CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(repo, uri))).GetRoot();
            var line = location.GetProperty("region").GetProperty("startLine").GetInt32() - 1;
            var cls = root.DescendantNodes().OfType<ClassDeclarationSyntax>()
                .First(c => c.GetLocation().GetLineSpan() is var span &&
                    span.StartLinePosition.Line <= line && line <= span.EndLinePosition.Line);
            scanned.Add(cls.Identifier.ValueText);
        }

        int total = 0, modeled = 0;
        foreach (var line in File.ReadLines(Path.Combine(repo, "tools/NPlusOneBenchmark/results.md")))
        {
            if (!line.Contains(" → ") || !line.StartsWith("| ") || line.StartsWith("| Case ")) continue;
            var cells = line.Split('|', StringSplitOptions.TrimEntries);
            var counts = cells[4].Split(" → ").Select(int.Parse).ToArray();
            var name = cells[1];
            if (Plans.TryGetValue(name.Split('_')[0], out var plan))
            {
                var bytes = Encoding.ASCII.GetBytes(plan);
                for (int i = 0; i < 2; ++i)
                    if (RoundTrips(bytes, (nuint)bytes.Length, 3 + 3 * i) != counts[i] || Trap() != 0)
                        throw new InvalidOperationException($"Blood disagreed with SQLite for {name}");
                modeled++;
            }
            if (scanned.Contains(name) != (counts[1] > counts[0]))
                throw new InvalidOperationException($"Scanner disagreed with SQLite for {name}");
            total++;
        }
        if (modeled != Plans.Count || total != 154) throw new InvalidOperationException("Incomplete corpus");
        Console.WriteLine($"Blood matched {modeled} pairs of SQLite counts. Scan matched {total} cases.");
    }

    [DllImport("rowlimit", EntryPoint = "roundtrips")]
    private static extern int RoundTrips(byte[] plan, nuint length, int size);
    [DllImport("rowlimit", EntryPoint = "blood_last_trap_code")]
    private static extern int Trap();
}
