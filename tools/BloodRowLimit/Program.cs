using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.Data.Sqlite;
using Rule = LinqContraband.Analyzers.LC031_UnboundedQueryMaterialization.UnboundedQueryMaterializationAnalyzer;

// Keep both the original implementation and the shipped analyzer package unchanged.
const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
var original = typeof(Rule).GetMethod("HasOuterRowLimit", flags)!.CreateDelegate<Func<string, bool>>();
var extract = typeof(Rule).GetMethod("TryGetConstantSqlText", flags)!.CreateDelegate<ExtractSql>();
var fixtures = ReadFixtures();
var probes = CheckSqlite();
var inputs = fixtures.Select(f => f.Body).Concat(probes.Select(p =>
    $"return db.Users.FromSqlRaw({SymbolDisplay.FormatLiteral(p.Sql, true)}).ToList();")).ToArray();

// Compile the queries against real EF Core. Use the same constant extraction
// as LC031 so interpolations, parameters and non-constant SQL take the same path.
var methods = inputs.Select((body, i) => $"object Case{i}(Db db, int n, string sql) {{ {body} }}");
var tree = CSharpSyntaxTree.ParseText($$"""
    using System.Linq;
    using Microsoft.EntityFrameworkCore;
    class User { public int Id { get; set; } public bool IsActive { get; set; } }
    class Db : DbContext { public DbSet<User> Users { get; set; } }
    class Queries {
        const string TopTen = "SELECT TOP 10 * FROM Users";
        {{string.Join(Environment.NewLine, methods)}}
    }
    """);
var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
    .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path));
var compilation = CSharpCompilation.Create("Queries", [tree], references,
    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
foreach (var error in compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
    throw new InvalidOperationException(error.ToString());

var model = compilation.GetSemanticModel(tree);
var diagnostics = await compilation.WithAnalyzers([new Rule()]).GetAnalyzerDiagnosticsAsync();
foreach (var unexpected in diagnostics.Where(d => d.Id != "LC031"))
    throw new InvalidOperationException(unexpected.ToString());

var corpus = new List<string>();
int mistakes = 0, candidateMistakes = 0;
var declarations = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().ToArray();
for (int i = 0; i < inputs.Length; i++)
{
    var method = declarations[i];
    var call = method.DescendantNodes().OfType<InvocationExpressionSyntax>()
        .Select(node => model.GetOperation(node)).OfType<IInvocationOperation>()
        .Single(op => op.TargetMethod.Name.StartsWith("FromSql", StringComparison.Ordinal));
    var argument = call.Arguments.Single(a => a.Parameter?.Name == "sql");
    bool constant = extract(argument.Value, argument.Parameter!.Type.Name == "FormattableString", out string sql);
    bool reported = diagnostics.Any(d => method.Span.Contains(d.Location.SourceSpan));
    bool baseline = constant && original(sql);
    bool candidate = constant && Blood(sql);
    if (baseline == reported)
        throw new InvalidOperationException($"Helper and analyzer disagree on {inputs[i]}");

    if (i < fixtures.Count)
    {
        if (candidate != fixtures[i].Bounded || baseline != candidate)
            throw new InvalidOperationException($"Fixture mismatch on {inputs[i]}");
        if (constant) corpus.Add(sql);
    }
    else
    {
        var probe = probes[i - fixtures.Count];
        bool expected = probe.Bounded;
        if (candidate != probe.Recognized) throw new InvalidOperationException($"Unexpected Blood decision on {sql}");
        if (candidate != expected) candidateMistakes++;
        if (baseline != expected) mistakes++;
        Console.WriteLine($"{sql,-50} LC031 reported={reported,-5} Blood bounded={candidate}");
    }
}
Console.WriteLine($"Fixtures passed: {fixtures.Count} ({corpus.Count} reached the SQL helper)");
Console.WriteLine($"SQLite disagreements: C# {mistakes}/{probes.Count}, Blood {candidateMistakes}/{probes.Count}");
Benchmark(corpus.ToArray(), original);

static List<(string Body, bool Bounded)> ReadFixtures()
{
    using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("RawSqlCases")!);
    var root = CSharpSyntaxTree.ParseText(reader.ReadToEnd()).GetRoot();
    var fixtures = new List<(string, bool)>();
    foreach (var attribute in root.DescendantNodes().OfType<AttributeSyntax>().Where(a => a.Name.ToString() == "InlineData"))
    {
        var literal = (LiteralExpressionSyntax)attribute.ArgumentList!.Arguments.Single().Expression;
        string body = literal.Token.ValueText;
        fixtures.Add((body.Replace("{|LC031:", "").Replace("|}", ""), !body.Contains("{|LC031:")));
    }
    if (fixtures.Count == 0) throw new InvalidOperationException("No SQL fixtures found");
    return fixtures;
}

static List<(string Sql, bool Bounded, bool Recognized)> CheckSqlite()
{
    // Expected cardinality is explicit for each expression, including the
    // offset in SQLite's comma form. Verify against both sizes before scoring.
    (string Limit, int? Cap, int Offset)[] cases =
    [
        ("0-1", null, 0), ("5, 0 /* count */ - 1", null, 5), ("(10)", 10, 0),
        ("5, (2)", 2, 5), ("10", 10, 0), ("10 OFFSET 3", 10, 3), ("-1", null, 0),
        // Report the cost of declining to evaluate arithmetic, even when positive.
        ("2+3", 5, 0)
    ];
    using var db = new SqliteConnection("Data Source=:memory:");
    db.Open();
    using var command = db.CreateCommand();
    command.CommandText = "CREATE TABLE Users(Id INTEGER)";
    command.ExecuteNonQuery();
    foreach (int size in new[] { 100, 1000 })
    {
        command.CommandText = """
            DELETE FROM Users;
            WITH RECURSIVE ids(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM ids WHERE i < $n)
            INSERT INTO Users SELECT i FROM ids
            """;
        command.Parameters.AddWithValue("$n", size);
        command.ExecuteNonQuery();
        command.Parameters.Clear();
        foreach (var (limit, cap, offset) in cases)
        {
            command.CommandText = $"SELECT COUNT(*) FROM (SELECT * FROM Users LIMIT {limit})";
            long rows = (long)command.ExecuteScalar()!;
            if (rows != (cap ?? size - offset)) throw new InvalidOperationException($"Unexpected count for {limit}");
            Console.WriteLine($"SQLite {size,4} rows, LIMIT {limit,-22} returned {rows,4}");
        }
    }
    return cases.Select(c => ($"SELECT * FROM Users LIMIT {c.Limit}", c.Cap.HasValue, c.Cap.HasValue && c.Limit != "2+3")).ToList();
}

static void Benchmark(string[] corpus, Func<string, bool> original)
{
    const int rounds = 9, repeats = 2000;
    var variants = new (string Name, Func<string, bool> Check)[] { ("C#", original), ("Blood + UTF-8 + interop", Blood) };
    var samples = new[] { new double[rounds], new double[rounds] };
    var allocated = new long[2];
    int expected = corpus.Count(original) * repeats;
    for (int round = -2; round < rounds; round++)
    {
        for (int step = 0; step < 2; step++)
        {
            int index = (round + step) & 1;
            var check = variants[index].Check;
            int matches = 0;
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            for (int r = 0; r < repeats; r++)
                foreach (string sql in corpus)
                    if (check(sql)) matches++;
            var elapsed = Stopwatch.GetElapsedTime(start);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            if (matches != expected) throw new InvalidOperationException("Benchmark result changed");
            if (round < 0) continue;
            samples[index][round] = elapsed.TotalNanoseconds / (repeats * corpus.Length);
            allocated[index] += bytes;
        }
    }
    for (int i = 0; i < variants.Length; i++)
    {
        Array.Sort(samples[i]);
        Console.WriteLine($"{variants[i].Name}: {samples[i][rounds / 2]:F1} median ns/call, " +
            $"{(double)allocated[i] / (rounds * repeats * corpus.Length):F1} managed bytes/call");
    }
}

static unsafe bool Blood(string sql)
{
    int capacity = Encoding.UTF8.GetMaxByteCount(sql.Length);
    Span<byte> bytes = capacity <= 1024 ? stackalloc byte[capacity] : new byte[capacity];
    int length = Encoding.UTF8.GetBytes(sql, bytes);
    fixed (byte* p = bytes)
    {
        int result = Limited(p, (nuint)length);
        if (LastTrap() != 0) throw new Exception($"Blood trapped on {sql}");
        return result == 1;
    }
}

[DllImport("rowlimit", EntryPoint = "lc031_limited")]
static extern unsafe int Limited(byte* sql, nuint length);

[DllImport("rowlimit", EntryPoint = "blood_last_trap_code")]
static extern int LastTrap();

delegate bool ExtractSql(IOperation value, bool holesAreParameters, out string sql);
