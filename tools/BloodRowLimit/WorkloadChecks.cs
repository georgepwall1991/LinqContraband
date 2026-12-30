using System.Data.Common;
using System.Reflection;
using System.Runtime.InteropServices;
using LinqContraband.Analyzers.LC007_NPlusOneLooper;
using LinqContraband.Analyzers.LC010_SaveChangesInLoop;
using LinqContraband.Analyzers.LC045_MissingInclude;
using LinqContraband.Analyzers.LC046_ConcurrentDbContextOperations;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

internal static class WorkloadChecks
{
    private sealed record Probe(int Rule, string Steps, string Body);

    private static IEnumerable<Probe> Cases()
    {
        foreach (var (steps, source) in new[]
        {
            ("", "ids"), ("0", "ids.Take(0)"), ("1", "ids.Take(1)"), ("2", "ids.Take(2)"),
            ("0", "Enumerable.Empty<int>()"), ("1", "Enumerable.Range(1, 1)"),
            ("1", "Enumerable.Repeat(1, 1)"), ("1W", "ids.Take(1).Where(x => x > 0)"),
            ("1W", "ids.Take(1).Select(x => x)"), ("1A", "ids.Take(1).Append(4)"),
            ("A1", "ids.Append(4).Take(1)"), ("1", "ids.AsQueryable().Take(1)"),
            ("1", "Enumerable.Take(count: 1, source: ids)"), ("B", "ids")
        })
        {
            string exit = steps == "B" ? "break;" : "";
            string Loop(string body) => $"foreach (var id in {source}) {{ {body} {exit} }} return 0;";
            yield return new(7, steps + "Q", Loop("_ = await db.Rows.CountAsync(r => r.Id == id);"));
            yield return new(10, steps + "S", Loop("db.Rows.Add(new Row { OwnerId = 1 }); await db.SaveChangesAsync();"));
        }

        // Cross product of known input bounds and suffixes. Unlike the seeded
        // input, the analyzer can prove these bounds from the source alone.
        foreach (var (cap, prefix) in new[] { ("0", "ids.Take(0)"), ("1", "ids.Take(1)"),
                     ("2", "ids.Take(2)"), ("2", "ids.TakeLast(2)") })
        foreach (var (effect, suffix) in new[] {
                     ("1", ".TakeLast(1)"), ("K", ".Skip(1)"), ("K", ".SkipLast(1)"),
                     ("D", ".DefaultIfEmpty(6)"), ("KA", ".Skip(1).Append(4)"),
                     ("DA", ".DefaultIfEmpty(6).Prepend(5)"), ("KK", ".SkipLast(1).Skip(1)"),
                     ("AK", ".Append(4).Skip(1)") })
        {
            var source = prefix + suffix;
            yield return new(7, cap + effect + "Q", $"foreach (var id in {source}) _ = db.Rows.Count(r => r.Id == id); return 0;");
            yield return new(10, cap + effect + "S", $"foreach (var id in {source}) {{ db.Rows.Add(new Row {{ OwnerId = 1 }}); db.SaveChanges(); }} return 0;");
        }

        foreach (var (steps, source) in new[] { ("1", "ids.Take(1)"), ("2", "ids.Take(2)"),
            ("1W", "ids.Take(1).Where(x => x > 0)"), ("1A", "ids.Take(1).Append(4)") })
        {
            yield return new(7, steps + "Q", $"_ = {source}.Select(id => db.Rows.Count(r => r.Id == id)).ToList(); return 0;");
            yield return new(10, steps + "S", $"_ = {source}.Select(id => {{ db.Rows.Add(new Row {{ OwnerId = 1 }}); return db.SaveChanges(); }}).ToList(); return 0;");
        }

        static Probe Navigation(string steps, string query, string setup = "") =>
            new(45, steps + "N", setup + $"var rows = await {query}.ToListAsync(); " +
                "int count = 0; foreach (var row in rows) count += row.Owner?.Id ?? 0; return count == 1 ? 0 : 1;");

        foreach (var (steps, include) in new[] { ("", ""), ("I", ".Include(r => r.Owner)"), ("I", ".Include(\"Owner\")") })
        foreach (string extra in new[] { "", ".AsNoTracking()", ".Where(r => r.Id > 0)", ".AsSplitQuery()" })
            yield return Navigation(steps + "W", $"db.Rows{include}{extra}");

        yield return Navigation("U", "db.AutoRows");
        yield return Navigation("UG", "db.AutoRows.IgnoreAutoIncludes()");
        yield return Navigation("UGI", "db.AutoRows.IgnoreAutoIncludes().Include(r => r.Owner)");
        yield return Navigation("LC", "db.Rows", "await db.Owners.LoadAsync(); db.ChangeTracker.Clear(); ");
        var tracking = new[] { ("", ""), ("-", ".AsNoTracking()"), ("-+", ".AsNoTracking().AsTracking()"),
            ("+-", ".AsTracking().AsNoTracking()"), ("-", ".AsNoTrackingWithIdentityResolution()"),
            ("-", ".AsTracking(QueryTrackingBehavior.NoTracking)"), ("+", ".AsTracking(QueryTrackingBehavior.TrackAll)") };
        foreach (var (loadCode, loadMode) in tracking)
        foreach (var (readCode, readMode) in tracking)
            yield return Navigation(loadCode + "L" + readCode, "db.Rows" + readMode, $"await db.Owners{loadMode}.LoadAsync(); ");

        foreach (string join in new[] { "", "await first;", "await first.ConfigureAwait(false);", "await Task.WhenAll(first);" })
        foreach (string target in new[] { "db", "other" })
            yield return new(46, "T" + (join.Length == 0 ? "" : "J") + (target == "db" ? "X" : "Y"),
                $"var first = db.Rows.CountAsync(); {join} var second = {target}.Rows.AnyAsync(); " +
                "await Task.WhenAll(first, second); return 0;");
    }

    // Hold the first reader inside EF's concurrency detector. SQLite otherwise
    // completes async reads synchronously, hiding a real overlap.
    private sealed class Gate(bool hold) : DbCommandInterceptor
    {
        public int Commands;
        public readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result)
        {
            Commands++;
            return result;
        }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (++Commands == 1 && hold) await Release.Task;
            return result;
        }
    }

    // Positive ids keep these Where, Select and sorting operators cardinality-neutral.
    // Keep the generated C# and the independent Blood instruction stream together.
    private static IEnumerable<Probe> Generate(int count, int seed)
    {
        var random = new Random(seed);
        (char Op, string Code)[] operations =
        [
            ('0', ".Take(0)"), ('1', ".Take(1)"), ('2', ".Take(2)"), ('A', ".Append(4)"),
            ('A', ".Prepend(5)"), ('W', ".Select(n => n)"), ('W', ".Where(n => n > 0)"),
            ('W', ".Reverse()"), ('W', ".OrderBy(n => n)"), ('W', ".ToArray()")
        ];
        var seen = new HashSet<string>();
        for (int i = 0; i < count;)
        {
            string source = "ids", plan = "";
            int length = random.Next(2, 7);
            for (int j = 0; j < length; j++)
            {
                var step = operations[random.Next(operations.Length)];
                source += step.Code;
                plan += step.Op;
            }
            if (!seen.Add(source)) continue;
            i++;
            yield return new(7, plan + "Q", $"foreach (var id in {source}) _ = db.Rows.Count(r => r.Id == id); return 0;");
            yield return new(10, plan + "S", $"foreach (var id in {source}) {{ db.Rows.Add(new Row {{ OwnerId = 1 }}); db.SaveChanges(); }} return 0;");
        }
    }

    public static async Task Run(int count = 0, int seed = 0)
    {
        var probes = Cases().Concat(Generate(count, seed)).ToArray();
        var methods = probes.Select((p, i) =>
            $"public static async Task<int> P{i}(Db db, Db other, int[] ids) {{ {p.Body} }}");
        var tree = CSharpSyntaxTree.ParseText($$"""
            using System.Linq;
            using System.Threading.Tasks;
            using Microsoft.EntityFrameworkCore;
            public class Owner { public int Id { get; set; } }
            public class Row { public int Id { get; set; } public int OwnerId { get; set; } public Owner Owner { get; set; } }
            public class AutoRow { public int Id { get; set; } public int OwnerId { get; set; } public Owner Owner { get; set; } }
            public class Db(DbContextOptions options) : DbContext(options) {
                public DbSet<AutoRow> AutoRows => Set<AutoRow>();
                protected override void OnModelCreating(ModelBuilder builder)
                {
                    builder.Entity<AutoRow>().Navigation(r => r.Owner).AutoInclude();
                }
                public DbSet<Row> Rows => Set<Row>();
                public DbSet<Owner> Owners => Set<Owner>();
            }
            public static class Queries {
                {{string.Join(Environment.NewLine, methods)}}
            }
            """);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("Workloads", [tree], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        var result = compilation.Emit(image);
        if (!result.Success) throw new InvalidOperationException(string.Join(Environment.NewLine, result.Diagnostics));
        var findings = await compilation.WithAnalyzers([new NPlusOneLooperAnalyzer(), new SaveChangesInLoopAnalyzer(),
            new MissingIncludeAnalyzer(), new ConcurrentDbContextOperationsAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        foreach (var d in findings.Where(d => d.Id is not ("LC007" or "LC010" or "LC045" or "LC046")))
            throw new InvalidOperationException(d.ToString());
        // Index diagnostics once. Counting every finding for every probe was quadratic.
        var counts = new Dictionary<(string Method, string Rule), int>();
        var root = tree.GetRoot();
        foreach (var finding in findings)
        {
            var method = root.FindNode(finding.Location.SourceSpan).FirstAncestorOrSelf<MethodDeclarationSyntax>();
            if (method == null) throw new InvalidOperationException(finding.ToString());
            var key = (method.Identifier.ValueText, finding.Id);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
        var assembly = Assembly.Load(image.ToArray());
        var queries = assembly.GetType("Queries", true)!;
        var dbType = assembly.GetType("Db", true)!;

        DbContext Create(Gate gate, SqliteConnection? template = null)
        {
            var options = new DbContextOptionsBuilder().UseSqlite("Data Source=:memory:").AddInterceptors(gate).Options;
            var db = (DbContext)Activator.CreateInstance(dbType, options)!;
            db.Database.OpenConnection();
            if (template != null)
            {
                // Each probe owns a separate connection, database and change tracker.
                template.BackupDatabase((SqliteConnection)db.Database.GetDbConnection());
                return db;
            }
            db.Database.EnsureCreated();
            db.Database.ExecuteSqlRaw("INSERT INTO Owners(Id) VALUES (1); INSERT INTO Rows(Id, OwnerId) VALUES (1, 1); INSERT INTO AutoRows(Id, OwnerId) VALUES (1, 1)");
            gate.Commands = 0;
            return db;
        }

        int differences = 0;
        using var seedDatabase = Create(new Gate(false));
        var template = (SqliteConnection)seedDatabase.Database.GetDbConnection();
        using var other = Create(new Gate(false), template);
        for (int i = 0; i < probes.Length; i++)
        {
            var p = probes[i];
            var ops = System.Text.Encoding.ASCII.GetBytes(p.Steps);
            int expected = Workload(ops, (nuint)ops.Length);
            if (Trap() != 0 || expected < 0) throw new InvalidOperationException("Invalid Blood result");
            var gate = new Gate(p.Rule == 46);
            using var db = Create(gate, template);
            int actual;
            try
            {
                var task = (Task<int>)queries.GetMethod($"P{i}")!.Invoke(null, [db, other, new[] { 1, 2, 3 }])!;
                gate.Release.TrySetResult();
                actual = await task;
                if (p.Rule is 7 or 10) actual = gate.Commands;
            }
            catch (InvalidOperationException e) when (p.Rule == 46 && e.Message.Contains("A second operation"))
            {
                actual = 1;
            }
            if (actual != expected)
            {
                differences++;
                Console.WriteLine($"LC{p.Rule:000} seed={seed} plan={p.Steps} EF={actual} Blood={expected} {p.Body}");
                continue;
            }
            int reported = counts.GetValueOrDefault(($"P{i}", $"LC{p.Rule:000}"));
            bool shouldReport = p.Rule is 7 or 10 ? actual > 1 : actual == 1;
            if (reported == (shouldReport ? 1 : 0)) continue;
            differences++;
            Console.WriteLine($"LC{p.Rule:000} seed={seed} plan={p.Steps} reported={reported} observed={actual} {p.Body}");
        }
        Console.WriteLine($"Workloads: {differences} differences across {probes.Length} cases");
        if (differences != 0) throw new InvalidOperationException("Workload differences");
    }

    [DllImport("rowlimit", EntryPoint = "workload")]
    private static extern int Workload(byte[] steps, nuint length);
    [DllImport("rowlimit", EntryPoint = "blood_last_trap_code")]
    private static extern int Trap();
}
