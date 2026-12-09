using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using CodeFixTest = Microsoft.CodeAnalysis.CSharp.Testing.CSharpCodeFixTest<
    LinqContraband.Analyzers.LC023_FindInsteadOfFirstOrDefault.FindInsteadOfFirstOrDefaultAnalyzer,
    LinqContraband.Analyzers.LC023_FindInsteadOfFirstOrDefault.FindInsteadOfFirstOrDefaultFixer,
    Microsoft.CodeAnalysis.Testing.Verifiers.XUnitVerifier>;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC023_FindInsteadOfFirstOrDefault.FindInsteadOfFirstOrDefaultAnalyzer>;
using VerifyFix = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.CodeFixVerifier<
    LinqContraband.Analyzers.LC023_FindInsteadOfFirstOrDefault.FindInsteadOfFirstOrDefaultAnalyzer,
    LinqContraband.Analyzers.LC023_FindInsteadOfFirstOrDefault.FindInsteadOfFirstOrDefaultFixer>;

namespace LinqContraband.Tests.Analyzers.LC023_FindInsteadOfFirstOrDefault;

public partial class FindInsteadOfFirstOrDefaultTests
{
    private const string EFCoreMock = @"
using System;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Microsoft.EntityFrameworkCore
{
    public class DbContext
    {
        protected virtual void OnModelCreating(ModelBuilder modelBuilder) { }
    }

    public class ModelBuilder
    {
        public EntityTypeBuilder<TEntity> Entity<TEntity>() where TEntity : class => null;
        public EntityTypeBuilder Entity(Type entityType) => null;
    }

    public class EntityTypeBuilder
    {
        public EntityTypeBuilder HasQueryFilter(LambdaExpression filter) => this;
    }

    public class EntityTypeBuilder<TEntity> where TEntity : class
    {
        public void HasKey<TProperty>(Expression<Func<TEntity, TProperty>> keyExpression) { }
        public EntityTypeBuilder<TEntity> HasQueryFilter(Expression<Func<TEntity, bool>> filter) => this;
    }

    public class DbSet<TEntity> : IQueryable<TEntity> where TEntity : class
    {
        public TEntity Find(params object[] keyValues) => null;
        public ValueTask<TEntity> FindAsync(params object[] keyValues) => default;
        public ValueTask<TEntity> FindAsync(object[] keyValues, CancellationToken cancellationToken) => default;

        public Type ElementType => typeof(TEntity);
        public Expression Expression => null;
        public IQueryProvider Provider => null;
        public System.Collections.IEnumerator GetEnumerator() => null;
        System.Collections.Generic.IEnumerator<TEntity> System.Collections.Generic.IEnumerable<TEntity>.GetEnumerator() => null;
    }

    public static class EntityFrameworkQueryableExtensions
    {
        public static Task<TSource> FirstOrDefaultAsync<TSource>(this IQueryable<TSource> source, Expression<Func<TSource, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(default(TSource));
        public static Task<TSource> SingleOrDefaultAsync<TSource>(this IQueryable<TSource> source, Expression<Func<TSource, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(default(TSource));
        public static IQueryable<TSource> AsNoTracking<TSource>(this IQueryable<TSource> source) => source;
    }
}
";

    [Fact]
    public async Task FirstOrDefault_WithId_ShouldTriggerLC023()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            var result = {|LC023:users.FirstOrDefault(x => x.Id == 1)|};
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task SingleOrDefaultAsync_WithId_ShouldTriggerLC023()
    {
        var test = @"using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public async Task TestMethod(DbSet<User> users)
        {
            var result = await {|LC023:users.SingleOrDefaultAsync(x => x.Id == 1)|};
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task Fixer_ShouldReplaceFirstOrDefaultWithFind()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            var result = {|LC023:users.FirstOrDefault(x => x.Id == 123)|};
        }
    }
}";

        var fixedCode = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            var result = users.Find(123);
        }
    }
}";

        await VerifyFix.VerifyCodeFixAsync(test, fixedCode);
    }

    [Fact]
    public async Task Fixer_ShouldReplaceSingleOrDefaultAsyncWithFindAsync()
    {
        var test = @"using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public async Task TestMethod(DbSet<User> users)
        {
            var result = await {|LC023:users.SingleOrDefaultAsync(x => x.Id == 456)|};
        }
    }
}";

        var fixedCode = @"using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public async Task TestMethod(DbSet<User> users)
        {
            var result = await users.FindAsync(456);
        }
    }
}";

        await VerifyFix.VerifyCodeFixAsync(test, fixedCode);
    }

    [Fact]
    public async Task Fixer_ShouldPreserveCancellationTokenWhenReplacingAwaitedAsyncLookup()
    {
        var test = @"using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public async Task TestMethod(DbSet<User> users, int userId, CancellationToken cancellationToken)
        {
            var result = await {|LC023:users.FirstOrDefaultAsync(x => x.Id == userId, cancellationToken)|};
        }
    }
}";

        var fixedCode = @"using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public async Task TestMethod(DbSet<User> users, int userId, CancellationToken cancellationToken)
        {
            var result = await users.FindAsync(new object[] { userId }, cancellationToken);
        }
    }
}";

        await VerifyFix.VerifyCodeFixAsync(test, fixedCode);
    }

    [Fact]
    public async Task Fixer_ShouldNotRewriteWhenKeyValueReferencesLambdaParameter()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } public int OtherId { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            var result = {|LC023:users.FirstOrDefault(x => x.Id == x.OtherId)|};
        }
    }
}";

        await VerifyFix.VerifyCodeFixAsync(test, test);
    }

    [Fact]
    public async Task Fixer_ShouldNotRewriteAsyncLookupWhenCallIsNotAwaited()
    {
        var test = @"using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public Task<User> TestMethod(DbSet<User> users, int userId, CancellationToken cancellationToken)
        {
            return {|LC023:users.SingleOrDefaultAsync(x => x.Id == userId, cancellationToken)|};
        }
    }
}";

        await VerifyFix.VerifyCodeFixAsync(test, test);
    }

    [Fact]
    public async Task First_WithId_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;
using System.Linq;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public User TestMethod(DbSet<User> users)
        {
            return users.First(x => x.Id == 1);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task FirstOrDefault_WithAsNoTracking_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;
using System.Linq;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public User TestMethod(DbSet<User> users)
        {
            return users.AsNoTracking().FirstOrDefault(x => x.Id == 1);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task FirstOrDefault_WithNonId_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;
using System.Linq;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } public string Name { get; set; } }

    public class TestClass
    {
        public User TestMethod(DbSet<User> users)
        {
            return users.FirstOrDefault(x => x.Name == ""abc"");
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task FixAll_RewritesAllSyncLookups()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            var result1 = {|#0:users.FirstOrDefault(x => x.Id == 1)|};
            var result2 = {|#1:users.FirstOrDefault(x => x.Id == 2)|};
        }
    }
}";

        var fixedCode = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            var result1 = users.Find(1);
            var result2 = users.Find(2);
        }
    }
}";

        var testObj = new CodeFixTest
        {
            TestCode = test,
            FixedCode = fixedCode,
            BatchFixedCode = fixedCode,
            NumberOfIncrementalIterations = 2,
            CodeFixEquivalenceKey = "UseFind"
        };

        testObj.ExpectedDiagnostics.Add(
            VerifyFix.Diagnostic("LC023")
                .WithLocation(0)
                .WithArguments("FirstOrDefault"));
        testObj.ExpectedDiagnostics.Add(
            VerifyFix.Diagnostic("LC023")
                .WithLocation(1)
                .WithArguments("FirstOrDefault"));

        await testObj.RunAsync();
    }
    // EF precedence: a [Key] attribute wins over the Id convention regardless of
    // declaration order. TryFindPrimaryKey currently returns the first matching
    // member in declaration order, so an Id declared before [Key] Code is
    // mistaken for the primary key: Id predicates false-positive and Code
    // predicates (the real key lookup) are missed.
    private const string KeyAttributeMock =
        @"
namespace System.ComponentModel.DataAnnotations
{
    public class KeyAttribute : System.Attribute { }
}
";

    [Fact]
    public async Task FirstOrDefault_OnNonKeyIdDeclaredBeforeKeyAttribute_ShouldNotTrigger()
    {
        var test =
            @"using Microsoft.EntityFrameworkCore;"
            + EFCoreMock
            + KeyAttributeMock
            + @"
namespace LinqContraband.Test
{
    public class Product
    {
        public int Id { get; set; }
        [System.ComponentModel.DataAnnotations.Key]
        public string Code { get; set; }
    }

    public class TestClass
    {
        public void TestMethod(DbSet<Product> products)
        {
            var result = products.FirstOrDefault(x => x.Id == 1);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task FirstOrDefault_OnKeyAttributeDeclaredAfterId_ShouldTrigger()
    {
        var test =
            @"using Microsoft.EntityFrameworkCore;"
            + EFCoreMock
            + KeyAttributeMock
            + @"
namespace LinqContraband.Test
{
    public class Product
    {
        public int Id { get; set; }
        [System.ComponentModel.DataAnnotations.Key]
        public string Code { get; set; }
    }

    public class TestClass
    {
        public void TestMethod(DbSet<Product> products)
        {
            var result = {|LC023:products.FirstOrDefault(x => x.Code == ""A1"")|};
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task FirstOrDefault_OnCompositeKeyAttributePartialPredicate_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + KeyAttributeMock + @"
namespace LinqContraband.Test
{
    public class OrderLine
    {
        [System.ComponentModel.DataAnnotations.Key]
        public int TenantId { get; set; }
        [System.ComponentModel.DataAnnotations.Key]
        public int Id { get; set; }
    }

    public class TestClass
    {
        public void TestMethod(DbSet<OrderLine> lines)
        {
            var result = lines.FirstOrDefault(x => x.Id == 1);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    [Fact]
    public async Task FirstOrDefault_OnCompositeKeyFirstPartPredicate_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + KeyAttributeMock + @"
namespace LinqContraband.Test
{
    public class OrderLine
    {
        [System.ComponentModel.DataAnnotations.Key]
        public int TenantId { get; set; }
        [System.ComponentModel.DataAnnotations.Key]
        public int Id { get; set; }
    }

    public class TestClass
    {
        public void TestMethod(DbSet<OrderLine> lines)
        {
            var result = lines.FirstOrDefault(x => x.TenantId == 1);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task FirstOrDefault_OnBaseKeyAttributeDerivedId_ShouldTriggerOnCodeAndNotOnId()
    {
        var codeTest = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + KeyAttributeMock + @"
namespace LinqContraband.Test
{
    public class BaseEntity
    {
        [System.ComponentModel.DataAnnotations.Key]
        public string Code { get; set; }
    }

    public class Product : BaseEntity
    {
        public int Id { get; set; }
    }

    public class TestClass
    {
        public void TestMethod(DbSet<Product> products)
        {
            var result = {|LC023:products.FirstOrDefault(x => x.Code == ""A1"")|};
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(codeTest);

        var idTest = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + KeyAttributeMock + @"
namespace LinqContraband.Test
{
    public class BaseEntity
    {
        [System.ComponentModel.DataAnnotations.Key]
        public string Code { get; set; }
    }

    public class Product : BaseEntity
    {
        public int Id { get; set; }
    }

    public class TestClass
    {
        public void TestMethod(DbSet<Product> products)
        {
            var result = products.FirstOrDefault(x => x.Id == 1);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(idTest);
    }


    private const string PrimaryKeyAttributeMock = @"
namespace Microsoft.EntityFrameworkCore
{
    [System.AttributeUsage(System.AttributeTargets.Class)]
    public class PrimaryKeyAttribute : System.Attribute { public PrimaryKeyAttribute(string propertyName, params string[] additionalPropertyNames) { } }
}
";

    [Fact]
    public async Task FirstOrDefault_WithSinglePartPrimaryKeyAttribute_ShouldTriggerOnCodeAndNotOnId()
    {
        var codeTest = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + PrimaryKeyAttributeMock + @"
namespace LinqContraband.Test
{
    [Microsoft.EntityFrameworkCore.PrimaryKey(nameof(Product.Code))]
    public class Product
    {
        public int Id { get; set; }
        public string Code { get; set; }
    }

    public class TestClass
    {
        public void TestMethod(DbSet<Product> products)
        {
            var result = {|LC023:products.FirstOrDefault(x => x.Code == ""A1"")|};
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(codeTest);

        var idTest = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + PrimaryKeyAttributeMock + @"
namespace LinqContraband.Test
{
    [Microsoft.EntityFrameworkCore.PrimaryKey(nameof(Product.Code))]
    public class Product
    {
        public int Id { get; set; }
        public string Code { get; set; }
    }

    public class TestClass
    {
        public void TestMethod(DbSet<Product> products)
        {
            var result = products.FirstOrDefault(x => x.Id == 1);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(idTest);
    }

    [Fact]
    public async Task FirstOrDefault_WithCompositePrimaryKeyAttributePartialPredicate_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + PrimaryKeyAttributeMock + @"
namespace LinqContraband.Test
{
    [Microsoft.EntityFrameworkCore.PrimaryKey(""TenantId"", ""Id"")]
    public class OrderLine
    {
        public int TenantId { get; set; }
        public int Id { get; set; }
    }

    public class TestClass
    {
        public void TestMethod(DbSet<OrderLine> lines)
        {
            var result = lines.FirstOrDefault(x => x.Id == 1);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    [Fact]
    public async Task FirstOrDefault_WithPrimaryKeyAttributeNamingMissingProperty_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + PrimaryKeyAttributeMock + @"
namespace LinqContraband.Test
{
    [Microsoft.EntityFrameworkCore.PrimaryKey(""Typo"")]
    public class Product
    {
        public int Id { get; set; }
        public string Code { get; set; }
    }

    public class TestClass
    {
        public void TestMethod(DbSet<Product> products)
        {
            var result = products.FirstOrDefault(x => x.Id == 1);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    // Iteration 12: reversed-operand key predicate.
    [Fact]
    public async Task FirstOrDefault_WithReversedKeyOperands_ShouldTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            var result = {|LC023:users.FirstOrDefault(x => 1 == x.Id)|};
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    // Iteration 13: hoisted single-assignment key predicate.
    [Fact]
    public async Task FirstOrDefault_WithHoistedKeyPredicate_ShouldTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            var result = {|LC023:users.FirstOrDefault(byId)|};
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    // Iteration 19: hoisted predicate reports diagnostic-only (no inline key
    // value for the fixer to lift), and reassigned hoists stay quiet.
    [Fact]
    public async Task HoistedKeyPredicate_FixerShouldNotRewrite()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            var result = {|LC023:users.FirstOrDefault(byId)|};
        }
    }
}";

        await VerifyFix.VerifyCodeFixAsync(test, test);
    }

    [Fact]
    public async Task FirstOrDefault_WithReassignedHoistedPredicate_ShouldNotTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } public bool IsActive { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            byId = x => x.IsActive;
            var result = users.FirstOrDefault(byId);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }


    [Fact]
    public async Task FirstOrDefault_StaticQueryableWithHoistedKeyPredicate_ShouldTrigger()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            System.Linq.Expressions.Expression<System.Func<User, bool>> byId = x => x.Id == 1;
            var result = {|LC023:System.Linq.Queryable.FirstOrDefault(users, byId)|};
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

}
