using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC044_AsNoTrackingThenModify.AsNoTrackingThenModifyAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC044_AsNoTrackingThenModify;

public class AsNoTrackingThenModifyAnalyzerTests
{
    internal const string EfCoreMock = @"
using System;
using System.Linq;
using System.Linq.Expressions;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Microsoft.EntityFrameworkCore
{
    public enum EntityState { Detached, Unchanged, Deleted, Modified, Added }

    public partial class EntityEntry
    {
        public EntityState State { get; set; }
    }

    public class ChangeTracker
    {
        public void Clear() { }
    }

    public class DbContext
    {
        public ChangeTracker ChangeTracker { get; } = new ChangeTracker();
        public int SaveChanges() => 0;
        public Task<int> SaveChangesAsync(CancellationToken ct = default) => Task.FromResult(0);
        public void Update(object entity) { }
        public void UpdateRange(params object[] entities) { }
        public void Attach(object entity) { }
        public void AttachRange(params object[] entities) { }
        public EntityEntry Entry(object entity) => new EntityEntry();
    }

    public class DbSet<TEntity> : IQueryable<TEntity> where TEntity : class
    {
        public void Update(TEntity entity) { }
        public void UpdateRange(params TEntity[] entities) { }
        public void Attach(TEntity entity) { }
        public void AttachRange(params TEntity[] entities) { }
        public Type ElementType => typeof(TEntity);
        public Expression Expression => null;
        public IQueryProvider Provider => null;
        public System.Collections.IEnumerator GetEnumerator() => null;
        IEnumerator<TEntity> IEnumerable<TEntity>.GetEnumerator() => null;
    }

    public static class EntityFrameworkQueryableExtensions
    {
        public static IQueryable<TSource> AsNoTracking<TSource>(this IQueryable<TSource> source) where TSource : class => source;
        public static IQueryable<TSource> AsTracking<TSource>(this IQueryable<TSource> source) where TSource : class => source;
        public static Task<TSource> FirstOrDefaultAsync<TSource>(this IQueryable<TSource> source, CancellationToken ct = default) => Task.FromResult(default(TSource));
        public static Task<TSource> FirstOrDefaultAsync<TSource>(this IQueryable<TSource> source, Expression<Func<TSource, bool>> predicate, CancellationToken ct = default) => Task.FromResult(default(TSource));
        public static Task<TSource> SingleOrDefaultAsync<TSource>(this IQueryable<TSource> source, CancellationToken ct = default) => Task.FromResult(default(TSource));
        public static Task<List<TSource>> ToListAsync<TSource>(this IQueryable<TSource> source, CancellationToken ct = default) => Task.FromResult(new List<TSource>());
    }
}
";

    private const string Preamble = @"using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;";

    [Fact]
    public async Task PropertyFlag_AfterAttach_PersistsOnlyTheMarkedProperty()
    {
        await VerifyCS.VerifyAnalyzerAsync(Preamble + EfCoreMock + @"
namespace Microsoft.EntityFrameworkCore
{
    public partial class EntityEntry
    {
        public PropertyEntry Property(string name) => null;
    }
    public class PropertyEntry { public bool IsModified { get; set; } }
}
class User { public string Name { get; set; } public string Email { get; set; } }
class Context : DbContext { public DbSet<User> Users { get; set; } }
class C
{
    void Persist(Context db)
    {
        var user = db.Users.AsNoTracking().First();
        user.Name = ""updated"";
        db.Attach(user);
        db.Entry(user).Property(nameof(User.Name)).IsModified = true;
        db.SaveChanges();
    }

    void WrongProperty(Context db)
    {
        var user = db.Users.AsNoTracking().First();
        {|LC044:user.Name|} = ""updated"";
        db.Attach(user);
        db.Entry(user).Property(nameof(User.Email)).IsModified = true;
        db.SaveChanges();
    }
}");
    }

    [Fact]
    public async Task AsNoTracking_ThenMutateProperty_ThenSaveChanges_Triggers()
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
            var user = ctx.Users.AsNoTracking().FirstOrDefault(u => u.Id == 1);
            {|LC044:user.Name|} = ""new"";
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task AsNoTracking_ThenMutateNestedMemberProperty_ThenSaveChanges_Triggers()
    {
        var test = Preamble + EfCoreMock + @"
namespace Test
{
    public class Address { public string City { get; set; } }
    public class User { public int Id { get; set; } public Address Address { get; set; } }
    public class TestCtx : DbContext { public DbSet<User> Users { get; set; } }
    public class C
    {
        public void M(TestCtx ctx)
        {
            var user = ctx.Users.AsNoTracking().FirstOrDefault(u => u.Id == 1);
            {|LC044:user.Address.City|} = ""London"";
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task AsNoTracking_ThenMutateNestedUnconfiguredFieldMemberProperty_ThenSaveChanges_DoesNotTrigger()
    {
        var test = Preamble + EfCoreMock + @"
namespace Test
{
    public class Address { public string City { get; set; } }
    public class User { public int Id { get; set; } public Address AddressField; }
    public class TestCtx : DbContext { public DbSet<User> Users { get; set; } }
    public class C
    {
        public void M(TestCtx ctx)
        {
            var user = ctx.Users.AsNoTracking().FirstOrDefault(u => u.Id == 1);
            user.AddressField.City = ""London"";
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task AsNoTracking_ThenMutateNotMappedNestedMember_ThenSaveChanges_DoesNotTrigger()
    {
        var test = Preamble + EfCoreMock + @"
namespace Test
{
    public class UiState { public string Theme { get; set; } }
    public class User
    {
        public int Id { get; set; }

        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public UiState UiState { get; set; }
    }

    public class TestCtx : DbContext { public DbSet<User> Users { get; set; } }
    public class C
    {
        public void M(TestCtx ctx)
        {
            var user = ctx.Users.AsNoTracking().FirstOrDefault(u => u.Id == 1);
            user.UiState.Theme = ""dark"";
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task AsNoTrackingThenAsTracking_ThenMutate_ThenSave_DoesNotTrigger()
    {
        // AsTracking() overrides the earlier AsNoTracking() (last tracking directive wins), so the
        // entity is tracked and the mutation DOES persist — LC044 must stay quiet.
        var test = Preamble + EfCoreMock + @"
namespace Test
{
    public class User { public int Id { get; set; } public string Name { get; set; } }
    public class TestCtx : DbContext { public DbSet<User> Users { get; set; } }
    public class C
    {
        public void M(TestCtx ctx)
        {
            var user = ctx.Users.AsNoTracking().AsTracking().FirstOrDefault(u => u.Id == 1);
            user.Name = ""new"";
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task AsTrackingThenAsNoTracking_ThenMutate_ThenSave_Triggers()
    {
        // AsNoTracking() is applied last, so the entity is untracked and the mutation is silently lost.
        var test = Preamble + EfCoreMock + @"
namespace Test
{
    public class User { public int Id { get; set; } public string Name { get; set; } }
    public class TestCtx : DbContext { public DbSet<User> Users { get; set; } }
    public class C
    {
        public void M(TestCtx ctx)
        {
            var user = ctx.Users.AsTracking().AsNoTracking().FirstOrDefault(u => u.Id == 1);
            {|LC044:user.Name|} = ""new"";
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task AsNoTracking_CompoundAssignmentMutation_ThenSave_Triggers()
    {
        // entity.Prop += … mutates the untracked entity just like a plain assignment — silent loss.
        var test = Preamble + EfCoreMock + @"
namespace Test
{
    public class User { public int Id { get; set; } public int Count { get; set; } }
    public class TestCtx : DbContext { public DbSet<User> Users { get; set; } }
    public class C
    {
        public void M(TestCtx ctx)
        {
            var user = ctx.Users.AsNoTracking().FirstOrDefault(u => u.Id == 1);
            {|LC044:user.Count|} += 1;
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task AsNoTracking_IncrementMutation_ThenSave_Triggers()
    {
        // entity.Prop++ mutates the untracked entity just like a plain assignment — silent loss.
        var test = Preamble + EfCoreMock + @"
namespace Test
{
    public class User { public int Id { get; set; } public int Count { get; set; } }
    public class TestCtx : DbContext { public DbSet<User> Users { get; set; } }
    public class C
    {
        public void M(TestCtx ctx)
        {
            var user = ctx.Users.AsNoTracking().FirstOrDefault(u => u.Id == 1);
            {|LC044:user.Count|}++;
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task AsNoTracking_ThenMutate_ThenSaveChangesAsync_Triggers()
    {
        var test = Preamble + EfCoreMock + @"
namespace Test
{
    public class User { public int Id { get; set; } public string Name { get; set; } }
    public class TestCtx : DbContext { public DbSet<User> Users { get; set; } }
    public class C
    {
        public async Task M(TestCtx ctx)
        {
            var user = await ctx.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == 1);
            {|LC044:user.Name|} = ""new"";
            await ctx.SaveChangesAsync();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task AsNoTracking_Single_ThenMutate_ThenSave_Triggers()
    {
        var test = Preamble + EfCoreMock + @"
namespace Test
{
    public class User { public int Id { get; set; } public string Email { get; set; } }
    public class TestCtx : DbContext { public DbSet<User> Users { get; set; } }
    public class C
    {
        public void M(TestCtx ctx, int id, string newEmail)
        {
            var u = ctx.Users.AsNoTracking().Single(x => x.Id == id);
            {|LC044:u.Email|} = newEmail;
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task MultipleMutations_Flagged_AtFirst()
    {
        var test = Preamble + EfCoreMock + @"
namespace Test
{
    public class User { public int Id { get; set; } public string Name { get; set; } public string Email { get; set; } }
    public class TestCtx : DbContext { public DbSet<User> Users { get; set; } }
    public class C
    {
        public void M(TestCtx ctx)
        {
            var u = ctx.Users.AsNoTracking().First();
            {|LC044:u.Name|} = ""a"";
            u.Email = ""b"";
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ForeachOverAsNoTrackingList_MutateLoopVar_ThenSave_Triggers()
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
            foreach (var u in ctx.Users.AsNoTracking().ToList())
            {
                {|LC044:u.Name|} = ""x"";
            }
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task TrackedQuery_Mutate_ThenSave_DoesNotTrigger()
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
            var u = ctx.Users.FirstOrDefault(x => x.Id == 1);
            u.Name = ""new"";
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task AsNoTracking_ReadOnly_ThenSave_DoesNotTrigger()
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
            var u = ctx.Users.AsNoTracking().FirstOrDefault();
            var name = u.Name;
            ctx.SaveChanges();
        }
    }
}";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }
}
