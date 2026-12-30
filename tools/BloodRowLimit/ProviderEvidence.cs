using System.Data.Common;
using System.Runtime.InteropServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

// Isolated provider observations, independent of the analyzer's rule matchers.
// Each pair has a stated unit. No connection strings or production data are read.
internal static partial class ProviderEvidence
{
    private sealed class Node
    {
        public int Id { get; set; }
        public Node? Parent { get; set; }
    }

    private sealed class Item
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public int Price { get; set; }
        public DateTime Created { get; set; }
        public List<Line> Lines { get; } = [];
        public List<Note> Notes { get; } = [];
    }

    private sealed class Line
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public Item Item { get; set; } = null!;
    }

    private sealed class Note
    {
        public int Id { get; set; }
        public Item Item { get; set; } = null!;
    }

    private sealed class Counter : DbCommandInterceptor
    {
        public int Reads;
        public List<int> WriteParameters { get; } = [];
        public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
        {
            WriteParameters.Add(command.Parameters.Count);
            return result;
        }
        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            Reads++;
            return result;
        }
    }

    private class Store : DbContext
    {
        public DbSet<Node> Nodes => Set<Node>();
        public DbSet<Item> Items => Set<Item>();
        public DbSet<Line> Lines => Set<Line>();
        public DbSet<Note> Notes => Set<Note>();
        public Counter Commands { get; } = new();
        public int Saves;
        public override int SaveChanges()
        {
            Saves++;
            return base.SaveChanges();
        }
        protected override void OnConfiguring(DbContextOptionsBuilder options)
            => options.UseSqlite("Data Source=:memory:").AddInterceptors(Commands);
        protected override void OnModelCreating(ModelBuilder model)
            => model.Entity<Item>().HasQueryFilter(i => i.Price > 0);
    }

    private static Store Seed()
    {
        var db = new Store();
        db.Database.OpenConnection();
        db.Database.EnsureCreated();
        for (int i = 1; i <= 4; i++)
            db.Add(new Item { Id = i, Name = $"Item {5-i}", Price = i == 4 ? 0 : i,
                Lines = { new(), new(), new() }, Notes = { new(), new(), new() } });
        db.SaveChanges();
        db.ChangeTracker.Clear();
        db.Commands.Reads = db.Saves = 0;
        db.Commands.WriteParameters.Clear();
        return db;
    }

    private static bool Local(int n) => n > 1;
    private static int Number(bool condition) => condition ? 1 : 0;
    private static int Failed<T>(Action action) where T : Exception
    {
        try { action(); return 0; }
        catch (T) { return 1; }
    }

    private static int Sql(IQueryable query, string fragment)
        => Number(query.ToQueryString().Contains(fragment, StringComparison.OrdinalIgnoreCase));
    private static int CountSql(IQueryable query, string fragment)
        => query.ToQueryString().Split(fragment).Length - 1;

    private static int Fields(IQueryable query)
    {
        using var command = query.CreateDbCommand();
        using var reader = command.ExecuteReader();
        return reader.FieldCount;
    }

    private static int PhysicalRows(IQueryable query)
    {
        using var command = query.CreateDbCommand();
        using var reader = command.ExecuteReader();
        int count = 0;
        while (reader.Read()) count++;
        return count;
    }

    [DllImport("rowlimit", EntryPoint = "evidence")]
    private static extern int Evidence(int rule, int observed, int control);
    [DllImport("rowlimit", EntryPoint = "blood_last_trap_code")]
    private static extern int Trap();

    public static async Task Run()
    {
        var seen = new HashSet<int>();
        int errors = 0;
        void Pair(int rule, string unit, int observed, int control)
        {
            if (!seen.Add(rule)) throw new InvalidOperationException($"Duplicate rule {rule}");
            // Prove the model rejects a contradictory result too. Equal-result rules
            // must reject zero, while directional rules must reject a reversed pair.
            var pass = Evidence(rule, observed, control) == 1 && Trap() == 0 &&
                       Evidence(rule, 0, 0) == 0 && Trap() == 0 &&
                       (observed == control
                           ? Evidence(rule, observed, 0) == 0
                           : Evidence(rule, control, observed) == 0) && Trap() == 0;
            Console.WriteLine($"LC{rule:000}\t{unit}\t{observed}\t{control}\t{(pass ? "OK" : "FAIL")}");
            if (!pass) errors++;
        }
        using var db = Seed();
        var q = db.Items.AsNoTracking();
        Pair(1, "translation failure", Failed<InvalidOperationException>(() => q.Where(x => Local(x.Price)).ToList()),
            Failed<InvalidOperationException>(() => q.Where(x => x.Price > 1).ToList()));
        Pair(2, "rows before client filtering", q.ToList().Count, q.Where(x => x.Price > 1).ToList().Count);
        Pair(3, "existence result", Number(q.Count() > 0), Number(q.Any()));
        static int ClientFilter(IEnumerable<Item> items) => items.Where(i => i.Price > 1).Count();
        int ErasedCount()
        {
            db.ChangeTracker.Clear();
            if (ClientFilter(db.Items) != 2) throw new InvalidOperationException("Unexpected filtered count");
            return db.ChangeTracker.Entries().Count();
        }
        int ServerCount()
        {
            db.ChangeTracker.Clear();
            if (db.Items.Count(i => i.Price > 1) != 2) throw new InvalidOperationException("Unexpected server count");
            return db.ChangeTracker.Entries().Count();
        }
        Pair(4, "entities tracked after counting", ErasedCount(), ServerCount());
        Pair(5, "secondary ordering retained", Sql(q.OrderBy(x => x.Price).OrderBy(x => x.Name), "ORDER BY \"i\".\"Price\""),
            Sql(q.OrderBy(x => x.Price).ThenBy(x => x.Name), "ORDER BY \"i\".\"Price\""));
        Pair(6, "physical rows", PhysicalRows(q.Include(x => x.Lines).Include(x => x.Notes)),
            PhysicalRows(q) + PhysicalRows(q.SelectMany(x => x.Lines)) + PhysicalRows(q.SelectMany(x => x.Notes)));
        var ids = q.Select(x => x.Id).ToArray();
        db.Commands.Reads = 0;
        foreach (var id in ids) _ = db.Lines.Count(x => x.ItemId == id);
        var calls = db.Commands.Reads;
        db.Commands.Reads = 0;
        _ = db.Lines.Where(x => ids.Contains(x.ItemId)).ToList();
        Pair(7, "read commands", calls, db.Commands.Reads);
        db.ChangeTracker.Clear();
        db.Commands.Reads = 0;
        var cache = new Dictionary<int, Item>();
        foreach (var row in q.ToList())
        {
            if (!cache.TryGetValue(row.Id, out var item))
            {
                item = db.Items.Find(row.Id)!;
                cache[row.Id] = item;
            }
        }
        if (db.Commands.Reads != ids.Length + 1) throw new InvalidOperationException("Distinct key cache cost changed");
        db.Commands.Reads = 0;
        _ = q.ToList();
        calls = db.Commands.Reads;
        db.Commands.Reads = 0;
        _ = await q.ToListAsync();
        Pair(8, "synchronous reader calls", calls, db.Commands.Reads);
        db.ChangeTracker.Clear();
        _ = db.Items.ToList();
        int entries = db.ChangeTracker.Entries().Count();
        db.ChangeTracker.Clear();
        _ = q.ToList();
        Pair(9, "tracked entries", entries, db.ChangeTracker.Entries().Count());
        using (var writes = Seed())
        {
            foreach (var item in writes.Items.ToList()) { item.Price++; writes.SaveChanges(); }
            calls = writes.Saves;
            writes.Saves = 0;
            foreach (var item in writes.Items.ToList()) item.Price++;
            writes.SaveChanges();
            Pair(10, "save calls", calls, writes.Saves);
        }
        using (var invalid = new Keyless())
            Pair(11, "model failure", Failed<InvalidOperationException>(() => _ = invalid.Model),
                Failed<InvalidOperationException>(() => _ = db.Model));
        using (var deletes = Seed())
        {
            deletes.RemoveRange(deletes.Lines.Where(x => x.ItemId == 1));
            entries = deletes.ChangeTracker.Entries().Count();
            deletes.ChangeTracker.Clear();
            deletes.Lines.Where(x => x.ItemId == 1).ExecuteDelete();
            Pair(12, "tracked deletes", entries, deletes.ChangeTracker.Entries().Count());
        }
        Pair(13, "disposed query failure", Failed<ObjectDisposedException>(() => Deferred().ToList()),
            Failed<ObjectDisposedException>(() => Snapshot().ToList()));
        Pair(14, "lower function in SQL", Sql(q.Where(i => i.Name.ToLower() == "item"), "lower("),
            Sql(q.Where(i => i.Name == "item"), "lower("));
        Pair(15, "unordered Last failure", Failed<InvalidOperationException>(() => q.Last()),
            Failed<InvalidOperationException>(() => q.OrderBy(x => x.Id).Last()));
        var now = DateTime.Now;
        Pair(16, "provider clock in SQL", Sql(q.Where(x => x.Created < DateTime.Now), "'now'"),
            Sql(q.Where(x => x.Created < now), "'now'"));
        Pair(17, "projected columns", Fields(q), Fields(q.Select(i => i.Name)));
        var name = "Item 2";
        using (var literal = db.Items.FromSqlRaw("SELECT * FROM Items WHERE Name = 'Item 2'").CreateDbCommand())
        using (var bound = db.Items.FromSql($"SELECT * FROM Items WHERE Name = {name}").CreateDbCommand())
        {
            Pair(18, "bound read parameters", literal.Parameters.Count, bound.Parameters.Count);
        }
        bool include = true;
        Pair(19, "conditional include failure",
            Failed<InvalidOperationException>(() => q.Include(i => include ? (object)i.Lines : i.Notes).ToList()),
            Failed<InvalidOperationException>(() => q.Include(i => i.Lines).ToList()));
        Pair(20, "comparison overload failure",
            Failed<InvalidOperationException>(() => q.Where(i => i.Name.Contains("I", StringComparison.Ordinal)).ToList()),
            Failed<InvalidOperationException>(() => q.Where(i => i.Name.Contains("I")).ToList()));
        Pair(21, "visible rows", q.IgnoreQueryFilters().Count(), q.Count());
        await More(db, Pair);
        if (seen.Count != 63 || errors != 0) throw new InvalidOperationException($"{seen.Count} observations, {errors} differences");
    }

    private sealed class InvalidEntity { public int Value { get; set; } }
    private sealed class Keyless : Store
    {
        protected override void OnModelCreating(ModelBuilder model) => model.Entity<InvalidEntity>();
    }

    private static IQueryable<Item> Deferred()
    {
        using var db = Seed();
        return db.Items.Where(x => x.Price > 1);
    }
    private static IEnumerable<Item> Snapshot()
    {
        using var db = Seed();
        return db.Items.Where(x => x.Price > 1).ToList();
    }
}
