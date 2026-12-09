using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC041_SingleEntityScalarProjection.SingleEntityScalarProjectionAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC041_SingleEntityScalarProjection;

public partial class SingleEntityScalarProjectionTests
{
    private const string EfCoreMock = @"
using System;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Microsoft.EntityFrameworkCore
{
    public class DbSet<TEntity>
    {
    }

    public static class EntityFrameworkQueryableExtensions
    {
        public static DbSet<TSource> Where<TSource>(this DbSet<TSource> source, Expression<Func<TSource, bool>> predicate) => source;
        public static DbSet<TResult> Select<TSource, TResult>(this DbSet<TSource> source, Expression<Func<TSource, TResult>> selector) => new DbSet<TResult>();
        public static TSource First<TSource>(this DbSet<TSource> source) => default(TSource);
        public static TSource First<TSource>(this DbSet<TSource> source, Expression<Func<TSource, bool>> predicate) => default(TSource);
        public static TSource FirstOrDefault<TSource>(this DbSet<TSource> source) => default(TSource);
        public static TSource FirstOrDefault<TSource>(this DbSet<TSource> source, Expression<Func<TSource, bool>> predicate) => default(TSource);
        public static TSource Single<TSource>(this DbSet<TSource> source) => default(TSource);
        public static TSource Single<TSource>(this DbSet<TSource> source, Expression<Func<TSource, bool>> predicate) => default(TSource);
        public static TSource SingleOrDefault<TSource>(this DbSet<TSource> source) => default(TSource);
        public static TSource SingleOrDefault<TSource>(this DbSet<TSource> source, Expression<Func<TSource, bool>> predicate) => default(TSource);
        public static Task<TSource> FirstAsync<TSource>(this DbSet<TSource> source, CancellationToken cancellationToken = default(CancellationToken)) => Task.FromResult(default(TSource));
        public static Task<TSource> FirstAsync<TSource>(this DbSet<TSource> source, Expression<Func<TSource, bool>> predicate, CancellationToken cancellationToken = default(CancellationToken)) => Task.FromResult(default(TSource));
        public static Task<TSource> FirstOrDefaultAsync<TSource>(this DbSet<TSource> source, CancellationToken cancellationToken = default(CancellationToken)) => Task.FromResult(default(TSource));
        public static Task<TSource> FirstOrDefaultAsync<TSource>(this DbSet<TSource> source, Expression<Func<TSource, bool>> predicate, CancellationToken cancellationToken = default(CancellationToken)) => Task.FromResult(default(TSource));
        public static Task<TSource> SingleAsync<TSource>(this DbSet<TSource> source, CancellationToken cancellationToken = default(CancellationToken)) => Task.FromResult(default(TSource));
        public static Task<TSource> SingleAsync<TSource>(this DbSet<TSource> source, Expression<Func<TSource, bool>> predicate, CancellationToken cancellationToken = default(CancellationToken)) => Task.FromResult(default(TSource));
        public static Task<TSource> SingleOrDefaultAsync<TSource>(this DbSet<TSource> source, CancellationToken cancellationToken = default(CancellationToken)) => Task.FromResult(default(TSource));
        public static Task<TSource> SingleOrDefaultAsync<TSource>(this DbSet<TSource> source, Expression<Func<TSource, bool>> predicate, CancellationToken cancellationToken = default(CancellationToken)) => Task.FromResult(default(TSource));
    }
}
";

    [Fact]
    public async Task FirstOrDefault_WithSinglePropertyUsage_Triggers()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            var user = {|LC041:users.FirstOrDefault(x => x.IsActive)|};
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task SingleAsync_WithPropertyChainUsage_Triggers()
    {
        var test = @"using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public async Task Run(DbSet<User> users)
        {
            var user = await {|LC041:users.SingleAsync(x => x.IsActive)|};
            System.Console.WriteLine(user.Name.Length);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task PrimaryKeyLookup_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            var user = users.FirstOrDefault(x => x.Id == 1);
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task PrimaryKeyLookupViaWhereStep_ShouldNotTrigger()
    {
        // Where(x => x.Id == id).First() is the same single-row-by-key fetch as First(x => x.Id == id),
        // which is already exempt — the PK guard must inspect the Where step in the chain too.
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            var user = users.Where(x => x.Id == 1).First();
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task NonKeyWhereStepThenFirst_ShouldStillTrigger()
    {
        // A non-key Where (x.IsActive) is not a primary-key lookup, so the single-property over-fetch
        // is still reported — guards against over-suppressing the new Where-chain PK exemption.
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            var user = {|LC041:users.Where(x => x.IsActive).First()|};
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task MultiplePropertyUsage_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            var user = users.FirstOrDefault(x => x.IsActive);
            System.Console.WriteLine(user.Name);
            System.Console.WriteLine(user.Email);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task PropertyAssignment_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            var user = users.First(x => x.IsActive);
            user.Name = ""Updated"";
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task EntityPassedToMethod_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            var user = users.First(x => x.IsActive);
            Touch(user);
            System.Console.WriteLine(user.Name);
        }

        private static void Touch(User user) { }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    // LC041 exempts primary-key lookups, but only when the predicate lambda is
    // inline. A hoisted single-assignment Expression<Func<,>> local holding the
    // same x => x.Id == 1 predicate still reports, even though it is the same
    // single-row-by-key fetch the exemption exists for.
    [Fact]
    public async Task HoistedTerminalPredicate_WithKeyLookup_ShouldNotTrigger()
    {
        var test =
            @"using Microsoft.EntityFrameworkCore;"
            + EfCoreMock
            + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            var user = users.FirstOrDefault(byId);
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task HoistedWherePredicate_WithKeyLookup_ShouldNotTrigger()
    {
        var test =
            @"using Microsoft.EntityFrameworkCore;"
            + EfCoreMock
            + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            var user = users.Where(byId).FirstOrDefault();
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task HoistedPredicate_ReassignedBeforeUse_ShouldStillTrigger()
    {
        var test =
            @"using Microsoft.EntityFrameworkCore;"
            + EfCoreMock
            + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            byId = x => x.IsActive;
            var user = {|LC041:users.FirstOrDefault(byId)|};
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    // Adversarial pins for hoisted-predicate resolution: writes that reach the
    // local outside the straight-line operation tree must still defeat the
    // exemption, because the runtime predicate is no longer the initializer.
    [Fact]
    public async Task HoistedPredicate_ReassignedInsideLocalFunction_ShouldStillTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            void Mutate()
            {
                byId = x => x.IsActive;
            }
            Mutate();
            var user = {|LC041:users.FirstOrDefault(byId)|};
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task HoistedPredicate_ReassignedThroughRefAlias_ShouldStillTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            ref var alias = ref byId;
            alias = x => x.IsActive;
            var user = {|LC041:users.FirstOrDefault(byId)|};
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task HoistedPredicate_ReassignedInsideInvokedLambda_ShouldStillTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            System.Action mutate = () => byId = x => x.IsActive;
            mutate();
            var user = {|LC041:users.FirstOrDefault(byId)|};
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    [Fact]
    public async Task CompositeKeyFirstPartPredicate_ShouldStillTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace System.ComponentModel.DataAnnotations
{
    public class KeyAttribute : System.Attribute { }
}

namespace TestApp
{
    public class OrderLine
    {
        [System.ComponentModel.DataAnnotations.Key]
        public int TenantId { get; set; }
        [System.ComponentModel.DataAnnotations.Key]
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<OrderLine> lines)
        {
            var line = {|LC041:lines.FirstOrDefault(x => x.TenantId == 1)|};
            System.Console.WriteLine(line.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task HoistedNullForgivingPredicate_WithKeyLookup_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            var user = users.FirstOrDefault(byId!);
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task HoistedPredicate_CoalesceAssignedBeforeUse_ShouldStillTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>>? byId = x => x.Id == 1;
            byId ??= x => x.IsActive;
            var user = {|LC041:users.FirstOrDefault(byId)|};
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task HoistedVarCastInitializer_WithKeyLookup_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            var byId = (System.Linq.Expressions.Expression<System.Func<User, bool>>)(x => x.Id == 1);
            var user = users.FirstOrDefault(byId);
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    [Fact]
    public async Task SinglePartPrimaryKeyAttribute_WithKeyLookup_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace Microsoft.EntityFrameworkCore
{
    [System.AttributeUsage(System.AttributeTargets.Class)]
    public class PrimaryKeyAttribute : System.Attribute { public PrimaryKeyAttribute(string propertyName, params string[] additionalPropertyNames) { } }
}

namespace TestApp
{
    [Microsoft.EntityFrameworkCore.PrimaryKey(nameof(User.Code))]
    public class User
    {
        public int Id { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            var user = users.FirstOrDefault(x => x.Code == ""A1"");
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task HoistedPredicate_AssignedFromOtherLocal_ShouldStillTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            var copy = byId;
            var user = {|LC041:users.FirstOrDefault(copy)|};
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task HoistedPredicate_ReassignedInBranch_ShouldStillTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users, bool flag)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            if (flag)
            {
                byId = x => x.IsActive;
            }
            var user = {|LC041:users.FirstOrDefault(byId)|};
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    [Fact]
    public async Task ArrayFormCompositePrimaryKeyAttributeFirstPartPredicate_ShouldStillTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace Microsoft.EntityFrameworkCore
{
    [System.AttributeUsage(System.AttributeTargets.Class)]
    public class PrimaryKeyAttribute : System.Attribute { public PrimaryKeyAttribute(params string[] propertyNames) { } }
}

namespace TestApp
{
    [Microsoft.EntityFrameworkCore.PrimaryKey(new [] { nameof(OrderLine.TenantId), nameof(OrderLine.Id) })]
    public class OrderLine
    {
        public int TenantId { get; set; }
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<OrderLine> lines)
        {
            var line = {|LC041:lines.FirstOrDefault(x => x.TenantId == 1)|};
            System.Console.WriteLine(line.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    // Iteration 9: tuple-deconstructed hoisted predicate stays unresolved.
    [Fact]
    public async Task HoistedPredicate_TupleDeconstructedDeclaration_ShouldStillTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            (System.Linq.Expressions.Expression<System.Func<User, bool>> byId, bool flag) =
                ((System.Linq.Expressions.Expression<System.Func<User, bool>>)(x => x.Id == 1), true);
            var user = {|LC041:users.FirstOrDefault(byId)|};
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    // Iteration 10: hoisted predicate declared and used in a nested block.
    [Fact]
    public async Task HoistedPredicate_DeclaredInNestedBlock_WithKeyLookup_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            {
                System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
                var user = users.FirstOrDefault(byId);
                System.Console.WriteLine(user.Name);
            }
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    // Iteration 14: async terminal with hoisted predicate + cancellation token.
    [Fact]
    public async Task HoistedAsyncPredicate_WithCancellationToken_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public async Task Run(DbSet<User> users, System.Threading.CancellationToken ct)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            var user = await users.FirstOrDefaultAsync(byId, ct);
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    // Iteration 16: key equality conjoined with another condition is not exempt.
    [Fact]
    public async Task KeyEqualityConjoinedWithOtherCondition_ShouldStillTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public bool IsActive { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            var user = {|LC041:users.FirstOrDefault(x => x.Id == 1 && x.IsActive)|};
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    [Fact]
    public async Task HoistedPredicate_StaticTerminalForm_WithKeyLookup_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EfCoreMock + @"
namespace TestApp
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public class TestClass
    {
        public void Run(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            var user = Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstOrDefault(users, byId);
            System.Console.WriteLine(user.Name);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

}
