using System.Reflection;
using System.Runtime.InteropServices;
using LinqContraband.Analyzers.LC057_EmptyQueryAggregate;
using LinqContraband.Analyzers.LC060_AsyncOnInMemoryQuery;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.EntityFrameworkCore;

internal static class TerminalChecks
{
    private sealed record Probe(string Steps, string Body);

    private static IEnumerable<Probe> Cases()
    {
        string[] memory =
        [
            "new List<int>()", "new int[0]", "Enumerable.Empty<int>()", "Enumerable.Range(1, 2)",
            "Enumerable.Repeat(1, 2)", "new[] { 1 }.Where(x => x > 0)", "new[] { 1 }.Append(2)",
            "new[] { 1 }.Prepend(2)", "new int[0].DefaultIfEmpty()", "new[] { 1 }.TakeWhile(x => true)",
            "new[] { 1 }.SkipWhile(x => false)"
        ];
        foreach (string source in memory)
        foreach (var (code, op) in new[] { ("L", "ToList"), ("C", "Count"), ("X", "Max") })
            yield return new("M" + code, $"_ = await {source}.AsQueryable().{op}Async();");

        foreach (string shape in new[] { "F", "FN", "FD", "FDF", "FG", "GF" })
        foreach (var (code, op) in new[] { ("I", "Min"), ("X", "Max"), ("A", "Average"), ("S", "Sum") })
        {
            string body = "var q = Rows.Select(x => x.Id); ";
            string query = "q";
            foreach (char step in shape)
            {
                switch (step)
                {
                    case 'F': query += ".Where(x => x < 0)"; break;
                    case 'N': query += ".Select(x => (int?)x)"; break;
                    case 'D': query += ".DefaultIfEmpty()"; break;
                    case 'G': body += $"if (!await {query}.AnyAsync()) return; "; break;
                }
            }
            yield return new("E" + shape + code, body + $"_ = await {query}.{op}Async();");
        }
    }

    // EF materializes a SQL NULL as a non-nullable scalar on some paths.
    // The runtime changed the Nullable.Value exception wording in .NET 11.
    private static string EmptyNullableMessage()
    {
        int? empty = null;
        try { _ = empty!.Value; }
        catch (InvalidOperationException e) { return e.Message; }
        throw new InvalidOperationException("Expected an empty nullable to throw");
    }

    public static async Task Run()
    {
        var probes = Cases().ToArray();
        var methods = probes.Select((p, i) => $"public async Task P{i}() {{ {p.Body} }}");
        var tree = CSharpSyntaxTree.ParseText($$"""
            using System.Linq;
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using Microsoft.EntityFrameworkCore;
            public class Row { public int Id { get; set; } }
            public class Db(DbContextOptions options) : DbContext(options) {
                public DbSet<Row> Rows => Set<Row>();
                {{string.Join(Environment.NewLine, methods)}}
            }
            """);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("TerminalQueries", [tree], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        var result = compilation.Emit(image);
        if (!result.Success) throw new InvalidOperationException(string.Join(Environment.NewLine, result.Diagnostics));
        var findings = await compilation.WithAnalyzers([new EmptyQueryAggregateAnalyzer(),
            new AsyncOnInMemoryQueryAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        foreach (var d in findings.Where(d => d.Id is not ("LC057" or "LC060")))
            throw new InvalidOperationException(d.ToString());
        var declarations = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().ToArray();
        var dbType = Assembly.Load(image.ToArray()).GetType("Db", true)!;
        var options = new DbContextOptionsBuilder().UseSqlite("Data Source=:memory:").Options;
        using var db = (DbContext)Activator.CreateInstance(dbType, options)!;
        db.Database.OpenConnection();
        db.Database.EnsureCreated();
        db.Database.ExecuteSqlRaw("INSERT INTO Rows(Id) VALUES (1)");
        string nullableMessage = EmptyNullableMessage();
        int differences = 0;
        for (int i = 0; i < probes.Length; i++)
        {
            byte[] steps = System.Text.Encoding.ASCII.GetBytes(probes[i].Steps);
            int prediction = Predict(steps, (nuint)steps.Length);
            if (LastTrap() != 0 || prediction < 0) throw new InvalidOperationException("Invalid Blood result");
            int actual = 0;
            try
            {
                await (Task)dbType.GetMethod($"P{i}")!.Invoke(db, null)!;
            }
            catch (InvalidOperationException e) when (e.Message.Contains("Sequence contains no elements") || e.Message == nullableMessage)
            {
                actual = 57;
            }
            catch (InvalidOperationException e) when (e.Message.Contains("IAsyncEnumerable") || e.Message.Contains("IAsyncQueryProvider"))
            {
                actual = 60;
            }

            var diagnostic = findings.SingleOrDefault(d => declarations[i].Span.Contains(d.Location.SourceSpan));
            if (actual != prediction)
                throw new InvalidOperationException($"Blood={prediction}, EF={actual} for {probes[i].Body}");
            if (diagnostic?.Id == (actual == 0 ? null : $"LC{actual:000}")) continue;
            differences++;
            Console.WriteLine($"C#={diagnostic?.Id ?? "none"}, EF/Blood={actual}: {probes[i].Body}");
        }
        Console.WriteLine($"LC057 and LC060: {differences} differences across {probes.Length} cases");
        if (differences != 0) throw new InvalidOperationException("Terminal mismatches");
    }

    [DllImport("rowlimit", EntryPoint = "terminal_diagnostic")]
    private static extern int Predict(byte[] ops, nuint length);
    [DllImport("rowlimit", EntryPoint = "blood_last_trap_code")]
    private static extern int LastTrap();
}
