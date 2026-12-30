using System.Collections.Immutable;
using LinqContraband.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

// These programs are independent of the catalog samples. A control may have
// unrelated advisories. Only the rule it was written to challenge is scored.
internal static class SafeControls
{
    private const string Model = """
        global using System;
        global using System.Collections.Generic;
        global using System.Collections.Frozen;
        global using System.Linq;
        global using System.Threading;
        global using System.Threading.Tasks;
        global using System.Transactions;
        global using Microsoft.EntityFrameworkCore;
        global using Microsoft.Extensions.DependencyInjection;
        public class Db : DbContext
        {
            public DbSet<Row> Rows => Set<Row>();
            public DbSet<Entry> Entries => Set<Entry>();
            protected override void OnModelCreating(ModelBuilder builder) =>
                builder.Entity<Row>().HasQueryFilter(r => r.Id > 0);
        }
        public class Row
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public DateTime Created { get; set; }
            public List<Entry> Entries { get; set; } = new();
            public List<Tag> Tags { get; set; } = new();
        }
        public class Entry
        {
            public int Id { get; set; }
            public int RowId { get; set; }
            public Row Row { get; set; } = null!;
        }
        public class Tag { public int Id { get; set; } }
        """;

    private static readonly Dictionary<int, string> Cases = new()
    {
        [1] = "bool Local(int x) => x > 0; _ = db.Rows.AsEnumerable().Where(r => Local(r.Id)).ToList();",
        [2] = "_ = db.Rows.Where(r => r.Id > 1).ToList();",
        [3] = "_ = db.Rows.Count() > 3;",
        [4] = "int Read(IQueryable<Row> rows) => rows.Count(); _ = Read(db.Rows);",
        [5] = "_ = db.Rows.OrderBy(r => r.Created).ThenBy(r => r.Name).ToList();",
        [6] = "_ = db.Rows.Include(r => r.Tags).Include(r => r.Entries).AsSplitQuery().ToList();",
        [7] = "@" + """
            void Read(Db db, List<int> ids)
            {
                foreach (var id in ids.Take(1)) _ = db.Rows.Find(id);
                CountMemory(db.Rows, ids);
                IgnoreCallback(ids, id => db.Rows.Find(id));
            }
            void CountMemory(IQueryable<Row> source, List<int> ids)
            {
                source = Array.Empty<Row>().AsQueryable();
                foreach (var id in ids) _ = source.Count(r => r.Id == id);
            }
            void IgnoreCallback(List<int> ids, Action<int> callback)
            {
                callback = Console.WriteLine;
                foreach (var id in ids) callback(id);
            }
            """,
        [8] = "_ = await db.Rows.ToListAsync(ct);",
        [9] = "_ = db.Rows.AsNoTracking().ToList();",
        [10] = "foreach (var id in ids) db.Add(new Row { Id = id }); await db.SaveChangesAsync(ct);",
        [11] = "@class Entity { public int EntityId { get; set; } } class Data : DbContext { public DbSet<Entity> Items => Set<Entity>(); }",
        [12] = "db.Rows.Where(r => r.Id > 1).ExecuteDelete();",
        [13] = "using var local = new Db(); var data = local.Rows.ToArray(); _ = data.AsQueryable();",
        [14] = "var normalized = name.ToUpperInvariant(); _ = db.Rows.Where(r => r.Name == normalized).ToList();",
        [15] = "_ = db.Rows.OrderBy(r => r.Id).Skip(1).Take(2).ToList();",
        [16] = "var cutoff = DateTime.UtcNow; _ = db.Rows.Where(r => r.Created < cutoff).ToList();",
        [17] = "foreach (var row in db.Rows.Select(r => new { r.Name }).ToList()) Console.WriteLine(row.Name);",
        [18] = "_ = db.Rows.FromSql($\"SELECT * FROM Rows WHERE Name = {name}\").ToList();",
        [19] = "IQueryable<Row> rows = db.Rows; if (ids.Any()) rows = rows.Include(r => r.Tags); _ = rows.ToList();",
        [20] = "_ = db.Rows.AsEnumerable().Where(r => r.Name.Contains(name, StringComparison.Ordinal)).ToList();",
        [21] = "_ = db.Rows.Where(r => r.Id > 1).ToList();",
        [22] = "_ = db.Rows.Select(r => r.Tags.ToList()).AsEnumerable().Select(t => t.ToDictionary(x => x.Id)).ToList();",
        [23] = "_ = db.Rows.FirstOrDefault(r => r.Name == name);",
        [24] = "_ = db.Rows.GroupBy(r => r.Name).Select(g => new { g.Key, Total = g.Count() }).ToList();",
        [25] = "var row = db.Rows.First(); row.Name = name; db.SaveChanges();",
        [26] = "_ = await db.Rows.ToListAsync(ct); await db.SaveChangesAsync(ct);",
        [27] = "@class Record { public int Id { get; set; } public int RowId { get; set; } public Row Row { get; set; } } class Data : DbContext { public DbSet<Record> Items => Set<Record>(); }",
        [28] = "_ = db.Entries.Include(e => e.Row).ThenInclude(r => r.Tags).ToList();",
        [29] = "_ = db.Rows.Select(r => r.Id).ToList();",
        [30] = "@class Reader(Db db) { public int Read() => db.Rows.Count(); public static void Add(IServiceCollection services) => services.AddScoped<Reader>(); }",
        [31] = "_ = db.Rows.OrderBy(r => r.Id).Take(8).ToArray();",
        [32] = "var row = db.Rows.Single(r => r.Id == 2); row.Name = name; db.SaveChanges();",
        [33] = "@static readonly FrozenSet<string> Names = new[] { \"A\", \"B\" }.ToFrozenSet(); bool Has(string x) => Names.Contains(x);",
        [34] = "db.Database.ExecuteSql($\"UPDATE Rows SET Name = {name} WHERE Id = 1\");",
        [35] = "db.Rows.Where(r => r.Id == 1).ExecuteDelete();",
        [36] = "_ = await Task.Run(() => { using var local = new Db(); return local.Rows.Count(); });",
        [37] = "_ = db.Rows.FromSqlRaw(\"SELECT * FROM Rows WHERE Name = {0}\", name).ToList();",
        [38] = "_ = db.Entries.Include(e => e.Row).ToList();",
        [39] = "using var other = new Db(); db.SaveChanges(); other.SaveChanges();",
        [40] = "_ = db.Rows.AsNoTracking().ToList(); _ = db.Rows.AsNoTracking().First();",
        [41] = "_ = db.Rows.Select(r => r.Name).First();",
        [42] = "_ = db.Rows.TagWith(\"sample\").Where(r => r.Id > 1).OrderBy(r => r.Id).Take(4).ToList();",
        [43] = "await foreach (var row in db.Rows.AsAsyncEnumerable()) Console.WriteLine(row.Id);",
        [44] = "var row = db.Rows.AsNoTracking().First(); row.Name = name; db.Attach(row); db.Entry(row).Property(r => r.Name).IsModified = true; db.SaveChanges();",
        [45] = "foreach (var entry in db.Entries.Include(e => e.Row).ToList()) Console.WriteLine(entry.Row.Name);",
        [46] = "var first = db.Rows.CountAsync(ct); await first; _ = await db.Rows.AnyAsync(ct);",
        [47] = "db.Remove(db.Rows.First()); db.SaveChanges();",
        [48] = "db.Rows.Where(r => r.Id > 0).ExecuteUpdate(s => s.SetProperty(i => i.Name, name));",
        [49] = "_ = db.Entries.Include(e => e.Row).Select(e => new { Entity = e, e.Id }).ToList();",
        [50] = "_ = db.Rows.Select(r => r.Name).Distinct().OrderBy(x => x).ToList();",
        [51] = "await foreach (var row in db.Rows.AsAsyncEnumerable()) Console.WriteLine(row.Name);",
        [52] = "@class Data : DbContext { protected override void OnModelCreating(ModelBuilder b) => b.Entity<Row>().HasData(new Row { Id = 1, Name = \"Seed\" }); }",
        [53] = "@class Data : DbContext { protected override void OnModelCreating(ModelBuilder b) => b.Entity<Row>().HasQueryFilter(r => r.Id > 1 && r.Name != \"\"); }",
        [54] = "using (var tx = db.Database.BeginTransaction()) tx.Commit(); db.Database.Migrate();",
        [55] = "@class Data : Db { protected override void OnModelCreating(ModelBuilder b) { base.OnModelCreating(b); b.Entity<Row>().ToTable(\"Rows\"); } }",
        [56] = "_ = db.Rows.FromSqlRaw(\"SELECT * FROM Rows\").Where(r => r.Id > 0).ToList();",
        [57] = "_ = db.Rows.Where(r => r.Id < 0).Max(r => (int?)r.Id);",
        [58] = "using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled); await db.SaveChangesAsync(ct); scope.Complete();",
        [59] = "var connection = db.Database.GetDbConnection(); await connection.OpenAsync(ct); await connection.CloseAsync();",
        [60] = "_ = await db.Rows.AsQueryable().ToListAsync(ct);",
        [61] = "@static readonly Func<Db, int> Count = EF.CompileQuery((Db d) => d.Rows.Count()); int Read(Db db) => Count(db);",
        [62] = "_ = await db.Rows.CountAsync(ct);",
        [63] = "await db.Database.CreateExecutionStrategy().ExecuteAsync(async () => { using var tx = db.Database.BeginTransaction(); await db.SaveChangesAsync(ct); tx.Commit(); });"
    };

    internal static CSharpCompilation Create(IEnumerable<MetadataReference> refs)
    {
        var expected = RuleCatalog.All.Select(r => r.Id).ToHashSet();
        var trees = Cases.Select(c =>
        {
            var id = $"LC{c.Key:000}";
            var member = c.Value.StartsWith('@') ? c.Value[1..] :
                "async Task Run(Db db, List<int> ids, string name, CancellationToken ct) { " + c.Value + " }";
            return CSharpSyntaxTree.ParseText($"class Check{id} {{ {member} }}", path: id);
        }).ToArray();
        if (!expected.SetEquals(trees.Select(t => t.FilePath))) throw new InvalidOperationException("Missing controls");
        return CSharpCompilation.Create("Controls", trees.Append(CSharpSyntaxTree.ParseText(Model)), refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    public static async Task Run()
    {
        var refs = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(p => MetadataReference.CreateFromFile(p));
        var compilation = Create(refs);
        foreach (var diagnostic in compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
            throw new InvalidOperationException(diagnostic.ToString());
        var analyzers = typeof(RuleCatalog).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(DiagnosticAnalyzer).IsAssignableFrom(t) && t.IsDefined(typeof(DiagnosticAnalyzerAttribute), false))
            .Select(t => (DiagnosticAnalyzer)Activator.CreateInstance(t)!).ToImmutableArray();
        var findings = await compilation.WithAnalyzers(analyzers).GetAnalyzerDiagnosticsAsync();
        var failures = findings.Where(d => d.Id == d.Location.SourceTree?.FilePath || d.Id == "AD0001").ToList();
        foreach (var failure in failures) Console.WriteLine(failure);
        Console.WriteLine($"{failures.Count} unexpected diagnostics on {Cases.Count} controls");
        if (failures.Count != 0) throw new InvalidOperationException("Unexpected diagnostic on safe code");
    }
}
