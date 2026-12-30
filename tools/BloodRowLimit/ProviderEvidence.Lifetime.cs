using System.Data.Common;
using System.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

internal static partial class ProviderEvidence
{
    private sealed class HoldReader : DbCommandInterceptor
    {
        public readonly TaskCompletionSource Resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken token = default)
        {
            await Resume.Task.WaitAsync(TimeSpan.FromSeconds(30), token);
            return result;
        }
    }

    private sealed class SlowStore : Store
    {
        public readonly HoldReader Gate = new();
        protected override void OnConfiguring(DbContextOptionsBuilder options)
        {
            base.OnConfiguring(options);
            options.AddInterceptors(Gate);
        }
    }

    private static async Task CheckConcurrentUse(Action<int, string, int, int> pair)
    {
        using var slow = new SlowStore();
        slow.Database.OpenConnection();
        slow.Database.EnsureCreated();
        using var other = Seed();
        var first = slow.Items.CountAsync();
        try
        {
            pair(36, "concurrent worker failure",
                await ThrowsAsync<InvalidOperationException>(() => Task.Run(() => slow.Items.Count())),
                await ThrowsAsync<InvalidOperationException>(() => Task.Run(() => other.Items.Count())));
            pair(46, "overlapping EF operation failure",
                await ThrowsAsync<InvalidOperationException>(() => slow.Items.CountAsync()),
                await ThrowsAsync<InvalidOperationException>(() => other.Items.CountAsync()));
        }
        finally
        {
            slow.Gate.Resume.TrySetResult();
            await first;
        }
    }

    private sealed class FilterStore : Store
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            base.OnModelCreating(model);
            model.Entity<Item>().HasQueryFilter(i => i.Id < 10);
        }
    }

    private sealed class NoBase : Store
    {
        protected override void OnModelCreating(ModelBuilder model) => model.Entity<Item>().ToTable("Items");
    }

    private sealed class RetryStore : Store
    {
        protected override void OnConfiguring(DbContextOptionsBuilder options)
            => options.UseSqlite("Data Source=:memory:", sqlite => sqlite.ExecutionStrategy(d => new Strategy(d)));
    }

    private sealed class Strategy(ExecutionStrategyDependencies dependencies)
        : ExecutionStrategy(dependencies, 2, TimeSpan.Zero)
    {
        protected override bool ShouldRetryOn(Exception exception) => exception is TimeoutException;
    }

    private static int Ambient(TransactionScopeAsyncFlowOption flow)
    {
        using var scope = new TransactionScope(TransactionScopeOption.Required, flow);
        // Dispose on the original thread even when the transaction does not flow.
        return Task.Factory.StartNew(() => Number(Transaction.Current != null), CancellationToken.None,
            TaskCreationOptions.LongRunning, TaskScheduler.Default).GetAwaiter().GetResult();
    }

    private static int ConnectionFailure(bool dispose)
    {
        using var db = Seed();
        var connection = db.Database.GetDbConnection();
        if (dispose) connection.Dispose();
        return Number(connection.State != System.Data.ConnectionState.Open);
    }

    private static int RetryFailure(bool wrapped)
    {
        using var db = new RetryStore();
        db.Database.OpenConnection();
        db.Database.EnsureCreated();
        void Read()
        {
            using var tx = db.Database.BeginTransaction();
            _ = db.Items.Count();
            tx.Commit();
        }
        return Failed<InvalidOperationException>(() =>
        {
            if (wrapped) db.Database.CreateExecutionStrategy().Execute(Read);
            else Read();
        });
    }

    private sealed class MigrationStore(bool strict = false, bool retry = false) : DbContext
    {
        public int Warnings;
        protected override void OnConfiguring(DbContextOptionsBuilder options)
        {
            options.UseSqlite("Data Source=:memory:", sqlite =>
                {
                    if (retry) sqlite.ExecutionStrategy(d => new Strategy(d));
                })
                .LogTo(_ => Warnings++, [RelationalEventId.MigrationsUserTransactionWarning]);
            if (strict)
                options.ConfigureWarnings(w => w.Throw(RelationalEventId.MigrationsUserTransactionWarning));
        }
    }

    [DbContext(typeof(MigrationStore))]
    [Microsoft.EntityFrameworkCore.Migrations.Migration("20260101000000_Initial")]
    public sealed class Initial : Microsoft.EntityFrameworkCore.Migrations.Migration
    {
        protected override void Up(Microsoft.EntityFrameworkCore.Migrations.MigrationBuilder builder)
            => builder.Sql("CREATE TABLE Example (Id INTEGER PRIMARY KEY)");
    }

    private static void VerifyRejectedMigration(bool retry)
    {
        using var db = new MigrationStore(strict: !retry, retry: retry);
        db.Database.OpenConnection();
        using var tx = db.Database.BeginTransaction();
        try { db.Database.Migrate(); }
        catch (InvalidOperationException ex) when (!retry && ex.Message.Contains("MigrationsUserTransactionWarning")) { return; }
        catch (NotSupportedException) when (retry) { return; }
        throw new InvalidOperationException($"Expected migration rejection with retry={retry}");
    }

    private static int MigrationWarnings(bool transaction)
    {
        using var db = new MigrationStore();
        db.Database.OpenConnection();
        using var tx = transaction ? db.Database.BeginTransaction() : null;
        db.Database.Migrate();
        if (db.Database.GetAppliedMigrations().Count() != 1)
            throw new InvalidOperationException("Expected one applied migration");
        return db.Warnings;
    }

    private static Guid SeedValue(Guid key)
    {
        var model = new ModelBuilder();
        model.Entity<SeedRow>().HasKey(row => row.Id);
        model.Entity<SeedRow>().HasData(new SeedRow { Id = key });
        return (Guid)model.Model.FindEntityType(typeof(SeedRow))!.GetSeedData().Single()["Id"]!;
    }

    private sealed class SeedRow { public Guid Id { get; set; } }

    private static async Task Remaining(Store db, Action<int, string, int, int> pair)
    {
        using (var writes = Seed())
        {
            writes.Lines.Where(i => i.Id == 1).ExecuteDelete();
            int bulk = writes.Saves;
            writes.Remove(writes.Lines.First());
            writes.SaveChanges();
            pair(47, "SaveChanges override calls", bulk, writes.Saves);
        }
        using (var writes = Seed())
        {
            var stale = writes.Items.Single(i => i.Id == 1);
            writes.Items.Where(i => i.Id == 1).ExecuteUpdate(s => s.SetProperty(i => i.Price, 10));
            stale.Price++;
            writes.SaveChanges();
            int overwritten = Number(writes.Items.AsNoTracking().Single(i => i.Id == 1).Price != 10);
            writes.Items.Where(i => i.Id == 1).ExecuteUpdate(s => s.SetProperty(i => i.Price, 10));
            int conditional = writes.Items.Where(i => i.Id == 1 && i.Price == 1).ExecuteUpdate(s => s.SetProperty(i => i.Price, 2));
            pair(48, "stale write accepted", overwritten, conditional);
        }
        var q = db.Items.AsNoTracking();
        pair(49, "include join retained", Sql(q.Include(i => i.Lines).Select(i => i.Id), "JOIN"),
            Sql(q.Include(i => i.Lines), "JOIN"));
        pair(50, "final ordering retained", Sql(q.OrderBy(i => i.Price).Distinct(), "ORDER BY"),
            Sql(q.Distinct().OrderBy(i => i.Price), "ORDER BY"));
        int sync = 0, asyncRows = 0;
        await foreach (var item in q.AsEnumerable().ToAsyncEnumerable()) sync++;
        await foreach (var item in q.AsAsyncEnumerable()) asyncRows++;
        pair(51, "enumerated rows", sync, asyncRows);
        var key = Guid.NewGuid();
        pair(52, "seed changed across model builds", Number(SeedValue(Guid.NewGuid()) != SeedValue(Guid.NewGuid())),
            Number(SeedValue(key) != SeedValue(key)));
        using (var overwritten = new FilterStore())
            pair(53, "first filter retained", Sql(overwritten.Items, "\"Price\" > 0"), Sql(q, "\"Price\" > 0"));
        pair(54, "migration transaction warnings", MigrationWarnings(true), MigrationWarnings(false));
        VerifyRejectedMigration(false);
        VerifyRejectedMigration(true);
        using (var child = new NoBase())
            pair(55, "base query filter retained", Sql(child.Items, "WHERE"), Sql(q, "WHERE"));
        pair(56, "composition rejected by relational provider",
            Failed<InvalidOperationException>(() => db.Items.FromSqlRaw("EXEC Example").Where(i => i.Id > 1).ToQueryString()),
            Failed<InvalidOperationException>(() => db.Items.FromSqlRaw("SELECT * FROM Items").Where(i => i.Id > 1).ToQueryString()));
        var empty = q.Where(i => i.Id < 0);
        pair(57, "empty maximum failure", Failed<InvalidOperationException>(() => empty.Max(i => i.Price)),
            Failed<InvalidOperationException>(() => empty.Max(i => (int?)i.Price)));
        pair(58, "ambient transaction flowed", Ambient(TransactionScopeAsyncFlowOption.Suppress),
            Ambient(TransactionScopeAsyncFlowOption.Enabled));
        pair(59, "context connection closed prematurely", ConnectionFailure(true), ConnectionFailure(false));
        pair(60, "async provider failure", await ThrowsAsync<InvalidOperationException>(() => q.ToList().AsQueryable().ToListAsync()),
            await ThrowsAsync<InvalidOperationException>(() => q.ToListAsync()));
        var cached = EF.CompileQuery((Store store) => store.Items.Count());
        pair(61, "compiled result", EF.CompileQuery((Store store) => store.Items.Count())(db), cached(db));
        pair(62, "blocking and awaited counts", q.CountAsync().GetAwaiter().GetResult(), await q.CountAsync());
        pair(63, "user transaction failure under retry", RetryFailure(false), RetryFailure(true));
    }
}
