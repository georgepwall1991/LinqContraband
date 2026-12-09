using System.Threading.Tasks;
using LinqContraband.Analyzers.LC015_MissingOrderBy;
using Xunit;
using CodeFixTest = Microsoft.CodeAnalysis.CSharp.Testing.CSharpCodeFixTest<
    LinqContraband.Analyzers.LC015_MissingOrderBy.MissingOrderByAnalyzer,
    LinqContraband.Analyzers.LC015_MissingOrderBy.MissingOrderByFixer,
    Microsoft.CodeAnalysis.Testing.Verifiers.XUnitVerifier>;
using VerifyCS =
    Microsoft.CodeAnalysis.CSharp.Testing.XUnit.CodeFixVerifier<
        LinqContraband.Analyzers.LC015_MissingOrderBy.MissingOrderByAnalyzer,
        LinqContraband.Analyzers.LC015_MissingOrderBy.MissingOrderByFixer>;

namespace LinqContraband.Tests.Analyzers.LC015_MissingOrderBy;

public class MissingOrderByFixerTests
{
    private const string CommonUsings = @"
using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel.DataAnnotations; // Added for KeyAttribute tests
using Microsoft.EntityFrameworkCore;
";

    private const string MockEfCore = @"
namespace Microsoft.EntityFrameworkCore
{
    public class DbContext : IDisposable
    {
        public void Dispose() { }
        public DbSet<T> Set<T>() where T : class => new DbSet<T>();
    }
    public class DbSet<T> : IQueryable<T> where T : class
    {
        public Type ElementType => typeof(T);
        public System.Linq.Expressions.Expression Expression => System.Linq.Expressions.Expression.Constant(this);
        public IQueryProvider Provider => null;
        public IEnumerator<T> GetEnumerator() => null;
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null;
    }
}
namespace System.ComponentModel.DataAnnotations
{
    public class KeyAttribute : Attribute {}
}
";

    [Fact]
    public async Task Skips_AddsOrderBy_WithId()
    {
        var test = CommonUsings + MockEfCore + @"
class User { public int Id { get; set; } }
class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Users.Skip(10);
    }
}";

        var fixedCode = CommonUsings + MockEfCore + @"
class User { public int Id { get; set; } }
class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Users.OrderBy(x => x.Id).Skip(10);
    }
}";

        // Adjusted line number to 35 based on previous failure
        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule).WithLocation(35, 26).WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }

    [Fact]
    public async Task Last_AddsOrderBy_WithKeyAttribute()
    {
        // Removed 'using' from here as it's now in CommonUsings
        var test = CommonUsings + MockEfCore + @"
class Product { [Key] public int Code { get; set; } }
class AppDbContext : DbContext { public DbSet<Product> Products { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var p = db.Products.Last();
    }
}";

        var fixedCode = CommonUsings + MockEfCore + @"
class Product { [Key] public int Code { get; set; } }
class AppDbContext : DbContext { public DbSet<Product> Products { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var p = db.Products.OrderBy(x => x.Code).Last();
    }
}";

        // Line calc:
        // CommonUsings (7) + MockEfCore (17) = 24 lines preamble.
        // Test code:
        // 25: class Product...
        // 26: class AppCtx...
        // 27:
        // 28: class Program
        // 29: void Main
        // 30: var db
        // 31: var p = db.Products.Last();
        // So line should be around 31 + 24? No, file lines start from 1.
        // Wait, Skips_AddsOrderBy_WithId was 34.
        // Skips test structure is identical to Last test structure (just different class/method names).
        // So 34 should be correct here too.

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule).WithLocation(35, 29).WithArguments("Last");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }

    [Fact]
    public async Task ElementAt_AddsOrderBy_WithId()
    {
        var test = CommonUsings + MockEfCore + @"
class User { public int Id { get; set; } }
class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var u = db.Users.{|#0:ElementAt|}(5);
    }
}";

        var fixedCode = CommonUsings + MockEfCore + @"
class User { public int Id { get; set; } }
class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var u = db.Users.OrderBy(x => x.Id).ElementAt(5);
    }
}";

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule).WithLocation(0).WithArguments("ElementAt");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }

    [Fact]
    public async Task LastAsync_AddsOrderBy_WithId()
    {
        var test = CommonUsings + @"using System.Threading.Tasks;
" + MockEfCore + @"
static class EfAsyncExtensions
{
    public static Task<T> LastAsync<T>(this IQueryable<T> source) => Task.FromResult(source.Last());
}
class User { public int Id { get; set; } }
class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

class Program {
    async Task Main() {
        var db = new AppDbContext();
        var u = await db.Users.{|#0:LastAsync|}();
    }
}";

        var fixedCode = CommonUsings + @"using System.Threading.Tasks;
" + MockEfCore + @"
static class EfAsyncExtensions
{
    public static Task<T> LastAsync<T>(this IQueryable<T> source) => Task.FromResult(source.Last());
}
class User { public int Id { get; set; } }
class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

class Program {
    async Task Main() {
        var db = new AppDbContext();
        var u = await db.Users.OrderBy(x => x.Id).LastAsync();
    }
}";

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule).WithLocation(0).WithArguments("LastAsync");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }

    /// <summary>
    /// Tests that the fixer does NOT generate code when the entity has no detectable primary key.
    /// This prevents generating invalid code like OrderBy(x => x.Id) when Id doesn't exist.
    /// The entity uses unconventional property names to ensure TryFindPrimaryKey returns null.
    /// </summary>
    [Fact]
    public async Task Skips_NoFix_WhenNoPrimaryKeyDetectable()
    {
        var test = CommonUsings + MockEfCore + @"
// Entity with no conventional key (no Id, no OrderId, no [Key] attribute)
class OrderLine { public string Description { get; set; } public decimal Amount { get; set; } public int Quantity { get; set; } }
class AppDbContext : DbContext { public DbSet<OrderLine> OrderLines { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.OrderLines.Skip(10);
    }
}";

        // Diagnostic is raised but no code fix should be applied (code remains unchanged)
        // since the entity has no Id, OrderLineId, or [Key] attribute property.
        // NumberOfFixAllIterations = 0 tells the test we expect NO fix to be applied.
        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule).WithLocation(36, 31).WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }

    [Fact]
    public async Task OrderByAfterSkip_HasNoFix()
    {
        var test = CommonUsings + MockEfCore + @"
class User { public int Id { get; set; } public string Name { get; set; } }
class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Users.Skip(10).OrderBy(u => u.Name);
    }
}";

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.MisplacedRule).WithLocation(35, 35).WithArguments("OrderBy");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }

    /// <summary>
    /// Tests that the fixer does NOT register on a composite-keyed entity
    /// (two `[Key]`-annotated properties). The shared `TryFindPrimaryKey`
    /// helper returns the first key it encounters, so without an explicit
    /// composite-key check the fixer would offer a partial-key `OrderBy`
    /// that does not guarantee deterministic pagination — the very
    /// behaviour LC015 is meant to surface.
    /// </summary>
    [Fact]
    public async Task Skip_NoFix_WhenCompositeKeyDetected()
    {
        var test = CommonUsings + MockEfCore + @"
class OrderLine { [Key] public int OrderId { get; set; } [Key] public int LineNumber { get; set; } public string Description { get; set; } }
class AppDbContext : DbContext { public DbSet<OrderLine> OrderLines { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.OrderLines.Skip(10);
    }
}";

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule).WithLocation(35, 31).WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }

    /// <summary>
    /// Tests that the fixer does NOT register when the entity declares an
    /// EF Core 7+ class-level composite key via `[PrimaryKey(...)]` with two
    /// or more named parts, even when one part is named `Id`. Without this
    /// gate the existing convention-driven `TryFindPrimaryKey` returns "Id"
    /// and the fixer would insert a partial-key `OrderBy(x => x.Id)`.
    /// </summary>
    [Fact]
    public async Task Skip_NoFix_WhenClassLevelPrimaryKeyAttributeDeclaresCompositeKey()
    {
        // Inlines the EF Core 7+ class-level [PrimaryKey(...)] attribute
        // shape; declared inside this test's source rather than in the
        // shared MockEfCore so line-number assertions on the existing
        // fixer tests remain stable.
        var test = CommonUsings + MockEfCore + @"
namespace Microsoft.EntityFrameworkCore
{
    [AttributeUsage(AttributeTargets.Class)]
    public class PrimaryKeyAttribute : Attribute { public PrimaryKeyAttribute(string propertyName, params string[] additionalPropertyNames) { } }
}

[Microsoft.EntityFrameworkCore.PrimaryKey(nameof(Document.TenantId), nameof(Document.Id))]
class Document { public int TenantId { get; set; } public int Id { get; set; } public string Title { get; set; } }
class AppDbContext : DbContext { public DbSet<Document> Documents { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Documents.Skip(10);
    }
}";

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule).WithLocation(42, 30).WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }

    /// <summary>
    /// Tests that the fixer correctly uses EntityNameId convention.
    /// </summary>
    [Fact]
    public async Task Last_AddsOrderBy_WithEntityNameIdConvention()
    {
        var test = CommonUsings + MockEfCore + @"
class Invoice { public int InvoiceId { get; set; } public string Number { get; set; } }
class AppDbContext : DbContext { public DbSet<Invoice> Invoices { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var i = db.Invoices.Last();
    }
}";

        var fixedCode = CommonUsings + MockEfCore + @"
class Invoice { public int InvoiceId { get; set; } public string Number { get; set; } }
class AppDbContext : DbContext { public DbSet<Invoice> Invoices { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var i = db.Invoices.OrderBy(x => x.InvoiceId).Last();
    }
}";

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule).WithLocation(35, 29).WithArguments("Last");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }

    /// <summary>
    /// Tests that the fixer does NOT register on a [Keyless] entity that happens to expose an
    /// `Id` property. A keyless entity (a SQL view or query type) has no primary key, so `Id` is
    /// an ordinary column and ordering by it is no more deterministic than any other column. The
    /// convention-driven TryFindPrimaryKey returns "Id", so without a [Keyless] gate the fixer
    /// would offer a misleading OrderBy(x => x.Id). The analyzer still reports the missing order.
    /// </summary>
    [Fact]
    public async Task Skip_NoFix_WhenEntityIsKeyless()
    {
        // [Keyless] lives in Microsoft.EntityFrameworkCore; inline it here (like the [PrimaryKey]
        // test) so the shared MockEfCore stays untouched and other line-number assertions hold.
        var test = CommonUsings + MockEfCore + @"
namespace Microsoft.EntityFrameworkCore
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class KeylessAttribute : Attribute { }
}

[Microsoft.EntityFrameworkCore.Keyless]
class UserStat { public int Id { get; set; } public int Count { get; set; } }
class AppDbContext : DbContext { public DbSet<UserStat> Stats { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Stats.Skip(10);
    }
}";

        var fixedCode = CommonUsings + MockEfCore + @"
namespace Microsoft.EntityFrameworkCore
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class KeylessAttribute : Attribute { }
}

[Microsoft.EntityFrameworkCore.Keyless]
class UserStat { public int Id { get; set; } public int Count { get; set; } }
class AppDbContext : DbContext { public DbSet<UserStat> Stats { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Stats.Skip(10);
    }
}";

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule).WithLocation(42, 26).WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }

    [Fact]
    public async Task FixAll_AddsOrderByToAllUnorderedSkips()
    {
        var test = CommonUsings + MockEfCore + @"
class User { public int Id { get; set; } }
class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q1 = db.Users.Skip(10);
        var q2 = db.Users.Skip(20);
    }
}";

        var fixedCode = CommonUsings + MockEfCore + @"
class User { public int Id { get; set; } }
class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q1 = db.Users.OrderBy(x => x.Id).Skip(10);
        var q2 = db.Users.OrderBy(x => x.Id).Skip(20);
    }
}";

        var testObj = new CodeFixTest
        {
            TestCode = test,
            FixedCode = fixedCode,
            BatchFixedCode = fixedCode,
            NumberOfIncrementalIterations = 2,
            CodeFixEquivalenceKey = nameof(MissingOrderByFixer)
        };

        testObj.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule).WithLocation(35, 27).WithArguments("Skip"));
        testObj.ExpectedDiagnostics.Add(
            VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule).WithLocation(36, 27).WithArguments("Skip"));

        await testObj.RunAsync();
    }
    /// <summary>
    /// The fixer declines composite keys declared via attributes, but a Fluent
    /// composite key (<c>HasKey(x =&gt; new { x.TenantId, x.Id })</c>) is invisible
    /// to that check: TryFindPrimaryKey returns "Id" by convention and the fixer
    /// inserts a partial-key OrderBy(x =&gt; x.Id), which does not guarantee
    /// deterministic pagination.
    /// </summary>
    [Fact]
    public async Task Skip_NoFix_WhenFluentCompositeKeyDetected()
    {
        var test =
            CommonUsings
            + MockEfCore
            + @"
namespace Microsoft.EntityFrameworkCore.Metadata.Builders
{
    public class EntityTypeBuilder<T>
    {
        public EntityTypeBuilder<T> HasKey<TProperty>(System.Linq.Expressions.Expression<System.Func<T, TProperty>> keyExpression) => this;
    }
}
namespace Microsoft.EntityFrameworkCore
{
    public class ModelBuilder
    {
        public Metadata.Builders.EntityTypeBuilder<T> Entity<T>() where T : class => null;
    }
}

class Document { public int TenantId { get; set; } public int Id { get; set; } public string Title { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Document> Documents { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Document>().HasKey(x => new { x.TenantId, x.Id });
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Documents.Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(57, 30)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }

    /// <summary>
    /// EF precedence: [Key] wins over the Id convention regardless of
    /// declaration order. TryFindPrimaryKey returns the first matching member,
    /// so with Id declared before [Key] Code the fixer orders by the non-key
    /// Id column instead of the actual primary key.
    /// </summary>
    [Fact]
    public async Task Skip_AddsOrderBy_WithKeyAttributeDeclaredAfterId()
    {
        var test =
            CommonUsings
            + MockEfCore
            + @"
class Product { public int Id { get; set; } [Key] public string Code { get; set; } }
class AppDbContext : DbContext { public DbSet<Product> Products { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.Skip(10);
    }
}";

        var fixedCode =
            CommonUsings
            + MockEfCore
            + @"
class Product { public int Id { get; set; } [Key] public string Code { get; set; } }
class AppDbContext : DbContext { public DbSet<Product> Products { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.OrderBy(x => x.Code).Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(35, 29)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }

    private const string FluentKeyMock =
        @"
namespace Microsoft.EntityFrameworkCore.Metadata.Builders
{
    public class EntityTypeBuilder<T>
    {
        public EntityTypeBuilder<T> HasKey<TProperty>(System.Linq.Expressions.Expression<System.Func<T, TProperty>> keyExpression) => this;
        public EntityTypeBuilder<T> HasKey(params string[] propertyNames) => this;
        public EntityTypeBuilder<T> HasNoKey() => this;
    }
}
namespace Microsoft.EntityFrameworkCore
{
    public class ModelBuilder
    {
        public Metadata.Builders.EntityTypeBuilder<T> Entity<T>() where T : class => null;
    }
}
";

    [Fact]
    public async Task Skip_AddsOrderBy_WithFluentSingleKey()
    {
        var test =
            CommonUsings
            + MockEfCore
            + FluentKeyMock
            + @"
class Product { public int Id { get; set; } public string Code { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Product> Products { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().HasKey(x => x.Code);
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.Skip(10);
    }
}";

        var fixedCode =
            CommonUsings
            + MockEfCore
            + FluentKeyMock
            + @"
class Product { public int Id { get; set; } public string Code { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Product> Products { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().HasKey(x => x.Code);
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.OrderBy(x => x.Code).Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(59, 29)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }

    [Fact]
    public async Task Skip_NoFix_WhenFluentStringCompositeKeyDetected()
    {
        var test =
            CommonUsings
            + MockEfCore
            + FluentKeyMock
            + @"
class Document { public int TenantId { get; set; } public int Id { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Document> Documents { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Document>().HasKey(""TenantId"", ""Id"");
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Documents.Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(59, 30)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }

    [Fact]
    public async Task Skip_NoFix_WhenFluentHasNoKeyDetected()
    {
        var test =
            CommonUsings
            + MockEfCore
            + FluentKeyMock
            + @"
class Document { public int Id { get; set; } public string Title { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Document> Documents { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Document>().HasNoKey();
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Documents.Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(59, 30)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }

    [Fact]
    public async Task Skip_NoFix_WhenFluentCompositeKeyOnBuilderLocal()
    {
        var test = CommonUsings + MockEfCore + FluentKeyMock + @"
class Document { public int TenantId { get; set; } public int Id { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Document> Documents { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        var builder = modelBuilder.Entity<Document>();
        builder.HasKey(x => new { x.TenantId, x.Id });
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Documents.Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(60, 30)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }

    [Fact]
    public async Task Skip_AddsOrderBy_WhenFluentCompositeKeyOnOtherEntity()
    {
        var test = CommonUsings + MockEfCore + FluentKeyMock + @"
class Other { public int TenantId { get; set; } public int Id { get; set; } }
class Document { public int Id { get; set; } public string Title { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Document> Documents { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Other>().HasKey(x => new { x.TenantId, x.Id });
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Documents.Skip(10);
    }
}";

        var fixedCode = CommonUsings + MockEfCore + FluentKeyMock + @"
class Other { public int TenantId { get; set; } public int Id { get; set; } }
class Document { public int Id { get; set; } public string Title { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Document> Documents { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Other>().HasKey(x => new { x.TenantId, x.Id });
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Documents.OrderBy(x => x.Id).Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(60, 30)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }

    [Fact]
    public async Task Skip_AddsOrderBy_WithFluentStringSingleKey()
    {
        var test = CommonUsings + MockEfCore + FluentKeyMock + @"
class Product { public int Id { get; set; } public string Code { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Product> Products { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().HasKey(""Code"");
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.Skip(10);
    }
}";

        var fixedCode = CommonUsings + MockEfCore + FluentKeyMock + @"
class Product { public int Id { get; set; } public string Code { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Product> Products { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().HasKey(""Code"");
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.OrderBy(x => x.Code).Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(59, 29)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }


    [Fact]
    public async Task Skip_AddsOrderBy_WithSinglePartPrimaryKeyAttribute()
    {
        var test = CommonUsings + MockEfCore + @"
namespace Microsoft.EntityFrameworkCore
{
    [AttributeUsage(AttributeTargets.Class)]
    public class PrimaryKeyAttribute : Attribute { public PrimaryKeyAttribute(string propertyName, params string[] additionalPropertyNames) { } }
}

[Microsoft.EntityFrameworkCore.PrimaryKey(nameof(Product.Code))]
class Product { public int Id { get; set; } public string Code { get; set; } }
class AppDbContext : DbContext { public DbSet<Product> Products { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.Skip(10);
    }
}";

        var fixedCode = CommonUsings + MockEfCore + @"
namespace Microsoft.EntityFrameworkCore
{
    [AttributeUsage(AttributeTargets.Class)]
    public class PrimaryKeyAttribute : Attribute { public PrimaryKeyAttribute(string propertyName, params string[] additionalPropertyNames) { } }
}

[Microsoft.EntityFrameworkCore.PrimaryKey(nameof(Product.Code))]
class Product { public int Id { get; set; } public string Code { get; set; } }
class AppDbContext : DbContext { public DbSet<Product> Products { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.OrderBy(x => x.Code).Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(42, 29)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }

    [Fact]
    public async Task Skip_NoFix_WhenFluentKeysConflict()
    {
        var test = CommonUsings + MockEfCore + FluentKeyMock + @"
class Product { public int Id { get; set; } public string Code { get; set; } public string Other { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Product> Products { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().HasKey(x => x.Code);
    }
    public void ConfigureMore(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().HasKey(x => x.Other);
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(63, 29)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }


    [Fact]
    public async Task Skip_NoFix_WhenFluentStringKeyNamesMissingProperty()
    {
        var test = CommonUsings + MockEfCore + FluentKeyMock + @"
class Product { public int Id { get; set; } public string Code { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Product> Products { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().HasKey(""Typo"");
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(59, 29)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }

    [Fact]
    public async Task Skip_NoFix_WhenFluentCompositeKeyInConfigurationClass()
    {
        var test = CommonUsings + MockEfCore + FluentKeyMock + @"
class Document { public int TenantId { get; set; } public int Id { get; set; } }
class DocumentConfiguration
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<Document> builder)
    {
        builder.HasKey(x => new { x.TenantId, x.Id });
    }
}
class AppDbContext : DbContext { public DbSet<Document> Documents { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Documents.Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(59, 30)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }


    // Iteration 1: single-element anonymous Fluent key orders by that member.
    [Fact]
    public async Task Skip_AddsOrderBy_WithFluentSingleElementAnonymousKey()
    {
        var test = CommonUsings + MockEfCore + FluentKeyMock + @"
class Product { public int Id { get; set; } public string Code { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Product> Products { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().HasKey(x => new { x.Code });
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.Skip(10);
    }
}";

        var fixedCode = CommonUsings + MockEfCore + FluentKeyMock + @"
class Product { public int Id { get; set; } public string Code { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Product> Products { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().HasKey(x => new { x.Code });
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.OrderBy(x => x.Code).Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(59, 29)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }

    // Iteration 2: computed Fluent key expression is unclassifiable -> decline.
    [Fact]
    public async Task Skip_NoFix_WhenFluentKeyExpressionIsComputed()
    {
        var test = CommonUsings + MockEfCore + FluentKeyMock + @"
class Product { public int Id { get; set; } public string Code { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Product> Products { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().HasKey(x => x.Code.Length);
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(59, 29)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }

    // Iteration 3: array-form single-part [PrimaryKey] names the key.
    [Fact]
    public async Task Skip_AddsOrderBy_WithArrayFormSinglePartPrimaryKeyAttribute()
    {
        var test = CommonUsings + MockEfCore + @"
namespace Microsoft.EntityFrameworkCore
{
    [AttributeUsage(AttributeTargets.Class)]
    public class PrimaryKeyAttribute : Attribute { public PrimaryKeyAttribute(params string[] propertyNames) { } }
}

[Microsoft.EntityFrameworkCore.PrimaryKey(new [] { nameof(Product.Code) })]
class Product { public int Id { get; set; } public string Code { get; set; } }
class AppDbContext : DbContext { public DbSet<Product> Products { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.Skip(10);
    }
}";

        var fixedCode = CommonUsings + MockEfCore + @"
namespace Microsoft.EntityFrameworkCore
{
    [AttributeUsage(AttributeTargets.Class)]
    public class PrimaryKeyAttribute : Attribute { public PrimaryKeyAttribute(params string[] propertyNames) { } }
}

[Microsoft.EntityFrameworkCore.PrimaryKey(new [] { nameof(Product.Code) })]
class Product { public int Id { get; set; } public string Code { get; set; } }
class AppDbContext : DbContext { public DbSet<Product> Products { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.OrderBy(x => x.Code).Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(42, 29)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }

    // Iteration 4: [PrimaryKey] naming a missing property -> decline.
    [Fact]
    public async Task Skip_NoFix_WhenPrimaryKeyAttributeNamesMissingProperty()
    {
        var test = CommonUsings + MockEfCore + @"
namespace Microsoft.EntityFrameworkCore
{
    [AttributeUsage(AttributeTargets.Class)]
    public class PrimaryKeyAttribute : Attribute { public PrimaryKeyAttribute(string propertyName, params string[] additionalPropertyNames) { } }
}

[Microsoft.EntityFrameworkCore.PrimaryKey(""Typo"")]
class Product { public int Id { get; set; } public string Code { get; set; } }
class AppDbContext : DbContext { public DbSet<Product> Products { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Products.Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(42, 29)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }


    // Iteration 11: DbContext.Set<T>() source + Fluent composite -> decline.
    [Fact]
    public async Task Skip_NoFix_WhenFluentCompositeKeyWithSetSource()
    {
        var test = CommonUsings + MockEfCore + FluentKeyMock + @"
class Document { public int TenantId { get; set; } public int Id { get; set; } }
class AppDbContext : DbContext
{
    public DbSet<Document> Documents { get; set; }
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Document>().HasKey(x => new { x.TenantId, x.Id });
    }
}

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Set<Document>().Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(59, 36)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }


    // Iteration 15: parenthesized source expression.
    [Fact]
    public async Task Skip_AddsOrderBy_WithParenthesizedSource()
    {
        var test = CommonUsings + MockEfCore + @"
class User { public int Id { get; set; } }
class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = (db.Users).Skip(10);
    }
}";

        var fixedCode = CommonUsings + MockEfCore + @"
class User { public int Id { get; set; } }
class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = (db.Users).OrderBy(x => x.Id).Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(35, 28)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, fixedCode);
    }

    // Iteration 18: Select projection source has no entity key -> no fix.
    [Fact]
    public async Task Skip_NoFix_WhenSourceIsScalarProjection()
    {
        var test = CommonUsings + MockEfCore + @"
class User { public int Id { get; set; } public string Name { get; set; } }
class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = db.Users.Select(u => u.Name).Skip(10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(35, 46)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }


    // Iteration 23: static Queryable.Skip form reports without a broken fix.
    [Fact]
    public async Task Skip_StaticQueryableForm_ReportsWithoutFix()
    {
        var test = CommonUsings + MockEfCore + @"
class User { public int Id { get; set; } }
class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

class Program {
    void Main() {
        var db = new AppDbContext();
        var q = System.Linq.Queryable.Skip(db.Users, 10);
    }
}";

        var expected = VerifyCS
            .Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(35, 39)
            .WithArguments("Skip");
        await VerifyCS.VerifyCodeFixAsync(test, expected, test);
    }

}
