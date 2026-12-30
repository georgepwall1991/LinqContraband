using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.Data.Sqlite;
using Rule = LinqContraband.Analyzers.LC031_UnboundedQueryMaterialization.UnboundedQueryMaterializationAnalyzer;

if (args is ["--samples" or "--mixed" or "--workloads", var size, var randomSeed])
{
    if (!int.TryParse(size, out int n) || n < 0 || n > (args[0] == "--workloads" ? 1000 : 100) ||
        !int.TryParse(randomSeed, out int seed))
        throw new ArgumentException("Expected a bounded count and a signed 32-bit seed");
    if (args[0] != "--workloads") await SampleChecks.Run(n, seed, mixedOnly: args[0] == "--mixed");
    else await WorkloadChecks.Run(n, seed);
    return;
}

if (args is ["--compare", var baselinePath, var repetitions])
{
    await CatalogAudit.Compare(baselinePath, int.Parse(repetitions));
    return;
}

if (args is ["--controls"])
{
    await SafeControls.Run();
    return;
}

if (args is ["--evidence"])
{
    await ProviderEvidence.Run();
    return;
}

if (args is ["--audit" or "--audit-blood", .. var selected])
{
    await CatalogAudit.Run(selected, args[0] == "--audit-blood");
    return;
}

if (args is ["--nplus", var sarif])
{
    NPlusOneChecks.Run(sarif);
    return;
}

if (args is ["--workloads"])
{
    await WorkloadChecks.Run();
    return;
}

if (args is ["--terminals"])
{
    await TerminalChecks.Run();
    return;
}

if (args is ["--waits"])
{
    await WaitChecks.Run();
    return;
}

if (args is ["--samples"])
{
    await SampleChecks.Run();
    return;
}

if (args is ["--queries"])
{
    await QueryProbes.Run();
    return;
}

if (args.Length > 0 && args is not ["--baseline", _])
    throw new ArgumentException("Usage: BloodRowLimit [--baseline path/to/LinqContraband.dll | --queries | --samples | --waits | --terminals | --workloads | --nplus results.sarif | --evidence | --controls | --audit [rule ...]]");

// Bind once outside the timed loop. The old build is optional and isolated
// from the installed analyzer despite sharing the same assembly identity.
const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
static Func<string, bool> Bind(Type rule) =>
    rule.GetMethod("HasOuterRowLimit", flags)!.CreateDelegate<Func<string, bool>>();

var current = Bind(typeof(Rule));
var baseline = args.Length == 0 ? null : new AssemblyLoadContext("baseline")
    .LoadFromAssemblyPath(Path.GetFullPath(args[1]));
var original = baseline == null ? null : Bind(baseline.GetType(typeof(Rule).FullName!, true)!);
var extract = typeof(Rule).GetMethod("TryGetConstantSqlText", flags)!.CreateDelegate<ExtractSql>();
var fixtures = ReadFixtures();
var probes = CheckSqlite(current);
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
int oldMistakes = 0;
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
    bool bounded = constant && current(sql);
    bool candidate = constant && Blood(sql);
    if (bounded == reported)
        throw new InvalidOperationException($"Helper and analyzer disagree on {inputs[i]}");

    if (i < fixtures.Count)
    {
        if (bounded != fixtures[i].Bounded)
            throw new InvalidOperationException($"C# fixture mismatch on {inputs[i]}");
        if (fixtures[i].Original)
        {
            if (candidate != bounded || (constant && original != null && original(sql) != bounded))
                throw new InvalidOperationException($"Original fixture mismatch on {inputs[i]}");
            if (constant) corpus.Add(sql);
        }
        else if (candidate != bounded)
            throw new InvalidOperationException($"Blood differs on added fixture: {sql}");
    }
    else
    {
        var probe = probes[i - fixtures.Count];
        bool expected = probe.Bounded;
        if (candidate != expected) throw new InvalidOperationException($"Unexpected Blood decision on {sql}");
        if (bounded != expected) throw new InvalidOperationException($"C# disagrees with SQLite on {sql}");
        if (original != null && original(sql) != expected) oldMistakes++;
        Console.WriteLine($"{sql,-50} LC031 reported={reported,-5} Blood bounded={candidate}");
    }
}
Console.WriteLine($"Fixtures passed: {fixtures.Count} ({corpus.Count} original constant queries timed)");
Console.WriteLine($"SQLite disagreements: C# 0/{probes.Count}, Blood 0/{probes.Count}");
if (original != null) Console.WriteLine($"Original SQLite disagreements: {oldMistakes}/{probes.Count}");
Benchmark(corpus.ToArray(), current, original, Blood);

static Func<string, bool> BindExec(Assembly assembly) =>
    assembly.GetType("LinqContraband.Analyzers.LC056_StoredProcedureComposed.StoredProcedureQuery", true)!
        .GetMethod("StartsWithExec", BindingFlags.Public | BindingFlags.Static)!.CreateDelegate<Func<string, bool>>();

Console.WriteLine("LC056 SQL prefix check");
Benchmark(["EXEC dbo.Users", "execute dbo.Users", " -- tag\nEXEC dbo.Users", "/* tag */ SELECT 1",
    "SELECT Id FROM Users", "EXECUTION", "EX", "EXEC"], BindExec(typeof(Rule).Assembly),
    baseline == null ? null : BindExec(baseline), null);

static List<(string Body, bool Bounded, bool Original)> ReadFixtures()
{
    using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("RawSqlCases")!);
    var root = CSharpSyntaxTree.ParseText(reader.ReadToEnd()).GetRoot();
    var fixtures = new List<(string Body, bool Bounded, bool Original)>();
    foreach (var attribute in root.DescendantNodes().OfType<AttributeSyntax>().Where(a => a.Name.ToString() == "InlineData"))
    {
        var literal = (LiteralExpressionSyntax)attribute.ArgumentList!.Arguments.Single().Expression;
        string body = literal.Token.ValueText;
        var test = attribute.Ancestors().OfType<MethodDeclarationSyntax>().Single().Identifier.ValueText;
        bool original = test is "RawSqlWithOuterRowLimit_IsQuiet" or "RawSqlWithoutOuterRowLimit_StillReports";
        fixtures.Add((body.Replace("{|LC031:", "").Replace("|}", ""), !body.Contains("{|LC031:"), original));
    }
    if (!fixtures.Any(f => f.Original)) throw new InvalidOperationException("No SQL fixtures found");
    return fixtures;
}

static List<(string Sql, bool Bounded)> CheckSqlite(Func<string, bool> current)
{
    // Expected cardinality is explicit for each expression, including the
    // offset in SQLite's comma form. Verify against both sizes before scoring.
    (string Limit, int? Cap, int Offset)[] cases =
    [
        ("0-1", null, 0), ("5, 0 /* count */ - 1", null, 5), ("(10)", 10, 0),
        ("5, (2)", 2, 5), ("10", 10, 0), ("10 OFFSET 3", 10, 3), ("-1", null, 0),
        ("2+3", 5, 0)
    ];
    using var db = new SqliteConnection("Data Source=:memory:");
    db.Open();
    using var command = db.CreateCommand();
    command.CommandText = "CREATE TABLE Users(Id INTEGER)";
    command.ExecuteNonQuery();
    var expressions = (from a in Enumerable.Range(0, 5)
                       from b in Enumerable.Range(0, 5)
                       from op in "+-"
                       from prefix in new[] { "", "5, " }
                       select $"SELECT * FROM Users LIMIT {prefix}{a} /* count */ {op} {b}").ToArray();
    var firstSize = new Dictionary<string, long>();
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

        // Each positive result here is <= 8. Only a negative SQLite count
        // grows when the table grows, including in the offset-first form.
        foreach (string sql in expressions)
        {
            command.CommandText = $"SELECT COUNT(*) FROM ({sql})";
            long rows = (long)command.ExecuteScalar()!;
            if (firstSize.TryAdd(sql, rows)) continue;
            bool bounded = firstSize[sql] == rows;
            if (current(sql) != bounded || Blood(sql) != bounded)
                throw new InvalidOperationException($"Arithmetic mismatch for {sql}");
        }
    }
    Console.WriteLine($"SQLite arithmetic checks passed: {expressions.Length}");
    return cases.Select(c => ($"SELECT * FROM Users LIMIT {c.Limit}", c.Cap.HasValue)).ToList();
}

static void Benchmark(string[] corpus, Func<string, bool> current, Func<string, bool>? original, Func<string, bool>? native)
{
    const int rounds = 9, repeats = 2000;
    var variants = new List<(string Name, Func<string, bool> Check)> { ("C#", current) };
    if (native != null) variants.Add(("Blood + UTF-8 + interop", native));
    if (original != null) variants.Add(("Original C#", original));
    var samples = variants.Select(_ => new double[rounds]).ToArray();
    var allocated = new long[variants.Count];
    int expected = corpus.Count(current) * repeats;
    for (int round = -2; round < rounds; round++)
    {
        for (int step = 0; step < variants.Count; step++)
        {
            int index = (round + step + variants.Count) % variants.Count;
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
    for (int i = 0; i < variants.Count; i++)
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
