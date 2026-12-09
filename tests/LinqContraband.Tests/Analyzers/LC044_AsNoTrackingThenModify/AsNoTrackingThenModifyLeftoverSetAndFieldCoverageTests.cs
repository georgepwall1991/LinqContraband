using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC044_AsNoTrackingThenModify.AsNoTrackingThenModifyAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC044_AsNoTrackingThenModify;

/// <summary>
/// Leftover LC044 reattach receivers the shipped
/// <c>ctx.Attach</c> and post-mutation <c>ctx.Users.Attach</c> fixtures do
/// not isolate. Dropping <c>Name == "Set"</c> from
/// <c>TryResolveInvocationContext</c> FNs only
/// <see cref="LeftoverSetAttach_BeforeMutation_IsQuiet"/>. Dropping the
/// <c>IFieldReferenceOperation</c> arm FNs only
/// <see cref="LeftoverFieldDbSetAttach_BeforeMutation_IsQuiet"/>. Dropping
/// the property arm FNs only
/// <see cref="LeftoverPropertyDbSetAttach_BeforeMutation_IsQuiet"/>; the
/// shipped post-mutation <c>ctx.Users.Attach</c> row still reports.
/// A lookalike <c>Set</c> on a non-context helper still reports, so a later
/// edit that treats every <c>Set</c>-named factory as the save context is
/// visible.
/// </summary>
public partial class AsNoTrackingThenModifyEdgeCasesTests
{
    private static string LeftoverSetMock => EfCoreMock.Replace(
        "        public EntityEntry Entry(object entity) => new EntityEntry();",
        @"        public EntityEntry Entry(object entity) => new EntityEntry();
        public DbSet<TEntity> Set<TEntity>() where TEntity : class => new DbSet<TEntity>();");

    [Fact]
    public async Task LeftoverSetAttach_BeforeMutation_IsQuiet()
    {
        var test = Preamble + LeftoverSetMock + @"
namespace Test
{
    public class User { public int Id { get; set; } public string Name { get; set; } }
    public class TestCtx : DbContext { public DbSet<User> Users { get; set; } }
    public class C
    {
        public void M(TestCtx ctx)
        {
            var u = ctx.Users.AsNoTracking().First();
            ctx.Set<User>().Attach(u);
            u.Name = ""persisted"";
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task LeftoverFieldDbSetAttach_BeforeMutation_IsQuiet()
    {
        var test = Preamble + EfCoreMock + @"
namespace Test
{
    public class User { public int Id { get; set; } public string Name { get; set; } }
    public class TestCtx : DbContext { public DbSet<User> Users; }
    public class C
    {
        public void M(TestCtx ctx)
        {
            var u = ctx.Users.AsNoTracking().First();
            ctx.Users.Attach(u);
            u.Name = ""persisted"";
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task LeftoverPropertyDbSetAttach_BeforeMutation_IsQuiet()
    {
        var test = Preamble + EfCoreMock + @"
namespace Test
{
    public class User { public int Id { get; set; } public string Name { get; set; } }
    public class TestCtx : DbContext { public DbSet<User> Users { get; set; } }
    public class C
    {
        public void M(TestCtx ctx)
        {
            var u = ctx.Users.AsNoTracking().First();
            ctx.Users.Attach(u);
            u.Name = ""persisted"";
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task LookalikeSetOnHelper_AttachBeforeMutation_StillReports()
    {
        var test = Preamble + LeftoverSetMock + @"
namespace Test
{
    public class User { public int Id { get; set; } public string Name { get; set; } }
    public class TestCtx : DbContext { public DbSet<User> Users { get; set; } }
    public class Helper
    {
        public DbSet<User> Set<T>() where T : class => new DbSet<User>();
    }
    public class C
    {
        public void M(TestCtx ctx)
        {
            var u = ctx.Users.AsNoTracking().First();
            var helper = new Helper();
            helper.Set<User>().Attach(u);
            {|LC044:u.Name|} = ""lost"";
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }
}
