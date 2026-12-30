using System.Collections.Frozen;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

internal static partial class ProviderEvidence
{
    private static int Describe(IEnumerable<Item> group) => group.Count();
    private static async Task More(Store db, Action<int, string, int, int> pair)
    {
        var q = db.Items.AsNoTracking();
        pair(22, "nested dictionary translation failure",
            Failed<InvalidOperationException>(() => q.Select(i => new { i.Id, ById = i.Lines.ToDictionary(l => l.Id) }).ToList()),
            Failed<InvalidOperationException>(() => q.Select(i => new { i.Id, Lines = i.Lines.ToList() })
                .AsEnumerable().Select(i => i.Lines.ToDictionary(l => l.Id)).ToList()));
        db.ChangeTracker.Clear();
        _ = db.Items.Find(1);
        db.Commands.Reads = 0;
        _ = db.Items.FirstOrDefault(i => i.Id == 1);
        int reads = db.Commands.Reads;
        db.Commands.Reads = 0;
        _ = db.Items.Find(1);
        pair(23, "repeat key reads", reads, db.Commands.Reads);
        pair(24, "group translation failure",
            Failed<InvalidOperationException>(() => q.GroupBy(i => i.Price).Select(g => Describe(g)).ToList()),
            Failed<InvalidOperationException>(() => q.GroupBy(i => i.Price).Select(g => g.Count()).ToList()));
        using (var writes = Seed())
        {
            var copy = writes.Items.AsNoTracking().Single(i => i.Id == 1);
            copy.Price++;
            writes.Update(copy);
            int marked = writes.Entry(copy).Properties.Count(p => p.IsModified);
            writes.ChangeTracker.Clear();
            var item = writes.Items.Single(i => i.Id == 1);
            item.Price++;
            writes.ChangeTracker.DetectChanges();
            pair(25, "columns marked modified", marked, writes.Entry(item).Properties.Count(p => p.IsModified));
        }
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        pair(26, "cancellation observed", await ThrowsAsync<OperationCanceledException>(() => q.ToListAsync()),
            await ThrowsAsync<OperationCanceledException>(() => q.ToListAsync(canceled.Token)));
        int Shadow(Type type) => db.Model.FindEntityType(type)!.GetForeignKeys()
            .SelectMany(fk => fk.Properties).Count(p => p.IsShadowProperty());
        pair(27, "shadow FK properties", Shadow(typeof(Note)), Shadow(typeof(Line)));
        var shallow = db.Nodes.AsNoTracking().Include(n => n.Parent);
        var deep = shallow.ThenInclude(n => n!.Parent).ThenInclude(n => n!.Parent)
            .ThenInclude(n => n!.Parent).ThenInclude(n => n!.Parent);
        pair(28, "joins for four ThenIncludes", CountSql(deep, "JOIN"), CountSql(shallow, "JOIN"));
        pair(29, "equal ordered IDs", Number(q.OrderBy(i => i.Id).Select(i => i).ToList()
            .Select(i => i.Id).SequenceEqual(q.OrderBy(i => i.Id).Select(i => i.Id))), 1);
        var services = new ServiceCollection().AddScoped<Store>().AddSingleton<Owner>();
        using (var provider = services.BuildServiceProvider(validateScopes: true))
        using (var scope = provider.CreateScope())
            pair(30, "scope validation failure", Failed<InvalidOperationException>(() => provider.GetRequiredService<Owner>()),
                Failed<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<Store>()));
        pair(31, "materialized rows", q.ToList().Count, q.OrderBy(i => i.Id).Take(2).ToList().Count);
        using (var writes = Seed())
        {
            foreach (var i in writes.Items.ToList()) i.Price++;
            int tracked = writes.ChangeTracker.Entries().Count();
            writes.SaveChanges();
            writes.ChangeTracker.Clear();
            writes.Items.Where(i => i.Id > 0).ExecuteUpdate(s => s.SetProperty(i => i.Price, i => i.Price + 1));
            pair(32, "tracked updates", tracked, writes.ChangeTracker.Entries().Count());
        }
        var roles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Reader", "Admin" };
        var frozen = roles.ToFrozenSet(roles.Comparer);
        pair(33, "case-insensitive membership", Number(roles.Contains("admin")), Number(frozen.Contains("admin")));
        using (var writes = Seed())
        {
            writes.Database.ExecuteSqlRaw("UPDATE Items SET Price = 2 WHERE Id = 1");
            int price = 3;
            writes.Database.ExecuteSql($"UPDATE Items SET Price = {price} WHERE Id = 1");
            pair(34, "bound write parameters", writes.Commands.WriteParameters[0], writes.Commands.WriteParameters[1]);
        }
        using (var writes = Seed())
        {
            int limited = writes.Lines.Where(i => i.Id == 1).ExecuteDelete();
            pair(35, "affected rows", writes.Lines.ExecuteDelete(), limited);
        }
        await CheckConcurrentUse(pair);
        string name = "Item 2";
        using (var literal = db.Items.FromSqlRaw(string.Concat("SELECT * FROM Items ", "WHERE Name = 'Item 2'")).CreateDbCommand())
        using (var bound = db.Items.FromSqlRaw("SELECT * FROM Items WHERE Name = {0}", name).CreateDbCommand())
            pair(37, "bound parameters in constructed SQL", literal.Parameters.Count, bound.Parameters.Count);
        pair(38, "joins before projection", CountSql(deep, "JOIN"),
            CountSql(deep.Select(i => i.Id), "JOIN"));
        using (var writes = Seed())
        {
            writes.SaveChanges();
            writes.SaveChanges();
            int twice = writes.Saves;
            writes.Saves = 0;
            writes.SaveChanges();
            pair(39, "save invocations", twice, writes.Saves);
        }
        db.ChangeTracker.Clear();
        var first = db.Items.Single(i => i.Id == 1);
        pair(40, "distinct instances for one key", new[] { first, q.Single(i => i.Id == 1) }.Distinct().Count(),
            new[] { first, db.Items.Single(i => i.Id == 1) }.Distinct().Count());
        pair(41, "single row fields", Fields(q.Where(i => i.Id == 1).Take(1)),
            Fields(q.Where(i => i.Id == 1).Select(i => i.Name).Take(1)));
        pair(42, "tag in SQL", Sql(q, "-- sample"), Sql(q.TagWith("sample"), "-- sample"));
        var buffer = new List<Item>();
        await foreach (var row in q.AsAsyncEnumerable()) buffer.Add(row);
        int streamed = 0;
        await foreach (var row in q.AsAsyncEnumerable()) { streamed++; break; }
        pair(43, "rows consumed before first result", buffer.Count, streamed);
        using (var writes = Seed())
        {
            writes.Items.AsNoTracking().Single(i => i.Id == 1).Price++;
            int detached = writes.SaveChanges();
            writes.Items.Single(i => i.Id == 1).Price++;
            pair(44, "changes persisted", detached, writes.SaveChanges());
            writes.ChangeTracker.Clear();
            var row = writes.Items.AsNoTracking().Single(i => i.Id == 1);
            row.Name = "changed";
            writes.Attach(row);
            writes.Entry(row).Property(i => i.Name).IsModified = true;
            if (writes.SaveChanges() != 1 || writes.Items.AsNoTracking().Single(i => i.Id == 1).Name != "changed")
                throw new InvalidOperationException("Property flag failed to persist the detached change");
        }
        db.ChangeTracker.Clear();
        pair(45, "populated reference", Number(db.Lines.AsNoTracking().First().Item != null),
            Number(db.Lines.Include(l => l.Item).AsNoTracking().First().Item != null));
        await Remaining(db, pair);
    }

    private sealed class Owner(Store store)
    {
        public Store Context { get; } = store;
    }

    private static async Task<int> ThrowsAsync<T>(Func<Task> action) where T : Exception
    {
        try { await action(); return 0; }
        catch (T) { return 1; }
    }
}
