using Microsoft.CodeAnalysis.Testing;
using CodeFixTest = Microsoft.CodeAnalysis.CSharp.Testing.CSharpCodeFixTest<
    LinqContraband.Analyzers.LC049_DecimalMissingPrecision.DecimalMissingPrecisionAnalyzer,
    LinqContraband.Analyzers.LC049_DecimalMissingPrecision.DecimalMissingPrecisionFixer,
    Microsoft.CodeAnalysis.Testing.Verifiers.XUnitVerifier>;

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LinqContraband.Tests.Analyzers.LC049_DecimalMissingPrecision;

/// <summary>
/// Direct fixer tests. LC049 reports on the entity property, which is outside the analyzed
/// DbContext declaration span, so the standard harness classifies the diagnostic as non-local.
/// These tests drive the fixer through an AdhocWorkspace instead.
/// </summary>
public class DecimalMissingPrecisionFixerTests
{
    private const string Mocks = @"
namespace Microsoft.EntityFrameworkCore
{
    public class PrecisionAttribute : System.Attribute
    {
        public PrecisionAttribute(int precision, int scale) {}
    }
    public class DbContext : System.IDisposable
    {
        public void Dispose() {}
        protected virtual void OnModelCreating(ModelBuilder modelBuilder) {}
    }
    public enum EntityState { Detached, Unchanged }
    public class IndexAttribute : System.Attribute {}
    public class DbSet<T> where T : class {}
    public class ModelBuilder
    {
        public Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> Entity<T>() where T : class
            => new Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T>();
    }
    public static class EntityFrameworkQueryableExtensions
    {
        public static System.Collections.Generic.List<T> ToListAsync<T>(
            this System.Linq.IQueryable<T> source) => null;
    }
}
namespace Microsoft.EntityFrameworkCore.Metadata
{
    public interface IMutableProperty
    {
        void SetPrecision(int? precision);
        void SetScale(int? scale);
    }
}
namespace Microsoft.EntityFrameworkCore.Metadata.Builders
{
    public class EntityTypeBuilder<T> where T : class
    {
        public PropertyBuilder Property<TProperty>(
            System.Linq.Expressions.Expression<System.Func<T, TProperty>> expression)
            => new PropertyBuilder();
    }
    public class PropertyBuilder
    {
        public Microsoft.EntityFrameworkCore.Metadata.IMutableProperty Metadata => null;
    }
}
namespace System.ComponentModel.DataAnnotations
{
    public class KeyAttribute : System.Attribute {}
}
";

    [Fact]
    public async Task Fixer_ShouldAddPrecisionAttribute()
    {
        var source = @"
using Microsoft.EntityFrameworkCore;
namespace TestNamespace
{
    public class MyDbContext : DbContext
    {
        public DbSet<Order> Orders { get; set; }
    }
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}
" + Mocks;

        var fixedText = await ApplySingleFixAsync(source);

        Assert.Contains("[Precision(18, 2)]", fixedText);
        Assert.Contains("public decimal Price { get; set; }", fixedText);
        var attributeIndex = fixedText.IndexOf("[Precision(18, 2)]", StringComparison.Ordinal);
        var propertyIndex = fixedText.IndexOf("public decimal Price", StringComparison.Ordinal);
        Assert.True(attributeIndex >= 0 && attributeIndex < propertyIndex);
    }

    [Fact]
    public async Task Fixer_ShouldAddPrecisionAttribute_NullableDecimal()
    {
        var source = @"
using Microsoft.EntityFrameworkCore;
namespace TestNamespace
{
    public class MyDbContext : DbContext
    {
        public DbSet<Order> Orders { get; set; }
    }
    public class Order
    {
        public int Id { get; set; }
        public decimal? Discount { get; set; }
    }
}
" + Mocks;

        var fixedText = await ApplySingleFixAsync(source);

        Assert.Contains("[Precision(18, 2)]", fixedText);
        Assert.Contains("public decimal? Discount { get; set; }", fixedText);
    }

    [Fact]
    public async Task Fixer_ShouldAppendAfterExistingAttribute()
    {
        var source = @"
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
namespace TestNamespace
{
    public class MyDbContext : DbContext
    {
        public DbSet<Order> Orders { get; set; }
    }
    public class Order
    {
        [Key]
        public decimal Id { get; set; }
    }
}
" + Mocks;

        var fixedText = await ApplySingleFixAsync(source);

        var keyIndex = fixedText.IndexOf("[Key]", StringComparison.Ordinal);
        var precisionIndex = fixedText.IndexOf("[Precision(18, 2)]", StringComparison.Ordinal);
        var propertyIndex = fixedText.IndexOf("public decimal Id", StringComparison.Ordinal);
        Assert.True(keyIndex >= 0 && keyIndex < precisionIndex && precisionIndex < propertyIndex,
            "expected [Key] then [Precision(18, 2)] then the property, got:\n" + fixedText);
    }

    [Fact]
    public async Task Fixer_ShouldKeepDocCommentAboveAttribute()
    {
        var source = @"
using Microsoft.EntityFrameworkCore;
namespace TestNamespace
{
    public class MyDbContext : DbContext
    {
        public DbSet<Order> Orders { get; set; }
    }
    public class Order
    {
        public int Id { get; set; }
        /// <summary>The price.</summary>
        public decimal Price { get; set; }
    }
}
" + Mocks;

        var fixedText = await ApplySingleFixAsync(source);

        var docIndex = fixedText.IndexOf("/// <summary>The price.</summary>", StringComparison.Ordinal);
        var precisionIndex = fixedText.IndexOf("[Precision(18, 2)]", StringComparison.Ordinal);
        var propertyIndex = fixedText.IndexOf("public decimal Price", StringComparison.Ordinal);
        Assert.True(docIndex >= 0 && docIndex < precisionIndex && precisionIndex < propertyIndex,
            "expected doc comment then [Precision(18, 2)] then the property, got:\n" + fixedText);
    }

    [Fact]
    public async Task Fixer_ShouldAddUsing_WhenMissing()
    {
        var source = @"
using System;
namespace TestNamespace
{
    public class MyDbContext : Microsoft.EntityFrameworkCore.DbContext
    {
        public Microsoft.EntityFrameworkCore.DbSet<Order> Orders { get; set; }
    }
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}
" + Mocks;

        var fixedText = await ApplySingleFixAsync(source);

        Assert.Contains("using Microsoft.EntityFrameworkCore;", fixedText);
        Assert.Contains("[Precision(18, 2)]", fixedText);
    }

    [Fact]
    public async Task FixAll_ShouldFixMultipleDecimals()
    {
        var source = @"
using Microsoft.EntityFrameworkCore;
namespace TestNamespace
{
    public class MyDbContext : DbContext
    {
        public DbSet<Order> Orders { get; set; }
    }
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public decimal Tax { get; set; }
    }
}
" + Mocks;

        var fixedText = await ApplyFixAllAsync(source);

        Assert.Equal(2, CountOccurrences(fixedText, "[Precision(18, 2)]"));
        Assert.Contains("public decimal Price { get; set; }", fixedText);
        Assert.Contains("public decimal Tax { get; set; }", fixedText);
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    private static async Task<string> ApplySingleFixAsync(string source)
    {
        var (document, diagnostics) = await CreateDocumentWithDiagnosticsAsync(source);
        Assert.NotEmpty(diagnostics);

        var fixer = new LinqContraband.Analyzers.LC049_DecimalMissingPrecision.DecimalMissingPrecisionFixer();
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(
            document,
            diagnostics[0].Location.SourceSpan,
            ImmutableArray.Create(diagnostics[0]),
            (action, _) => actions.Add(action),
            CancellationToken.None);

        await fixer.RegisterCodeFixesAsync(context);
        Assert.NotEmpty(actions);

        return await ApplyActionAsync(document, actions[0]);
    }

    private static async Task<string> ApplyFixAllAsync(string source)
    {
        var (document, diagnostics) = await CreateDocumentWithDiagnosticsAsync(source);
        Assert.Equal(2, diagnostics.Length);

        var fixer = new LinqContraband.Analyzers.LC049_DecimalMissingPrecision.DecimalMissingPrecisionFixer();
        var fixAllProvider = fixer.GetFixAllProvider();
        Assert.NotNull(fixAllProvider);

        var fixAllContext = new FixAllContext(
            document,
            fixer,
            FixAllScope.Document,
            "AddPrecisionAttribute",
            ImmutableArray.Create(LinqContraband.Analyzers.LC049_DecimalMissingPrecision.DecimalMissingPrecisionAnalyzer.DiagnosticId),
            new TestDiagnosticProvider(diagnostics),
            CancellationToken.None);

        var action = await fixAllProvider.GetFixAsync(fixAllContext);
        Assert.NotNull(action);

        return await ApplyActionAsync(document, action);
    }

    private static async Task<string> ApplyActionAsync(Document document, CodeAction action)
    {
        var operations = await action.GetOperationsAsync(CancellationToken.None);
        var applyChanges = operations.OfType<ApplyChangesOperation>().Single();
        var newSolution = applyChanges.ChangedSolution;
        var newDocument = newSolution.GetDocument(document.Id)!;
        return (await newDocument.GetTextAsync()).ToString();
    }

    private static async Task<(Document Document, ImmutableArray<Diagnostic> Diagnostics)> CreateDocumentWithDiagnosticsAsync(string source)
    {
        var workspace = new AdhocWorkspace();
        var project = workspace
            .AddProject("P", LanguageNames.CSharp)
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .AddMetadataReferences(
                ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))!
                    .Split(Path.PathSeparator)
                    .Select(path => MetadataReference.CreateFromFile(path)));

        var document = project.AddDocument("Test0.cs", SourceText.From(source));
        var compilation = await document.Project.GetCompilationAsync();
        Assert.NotNull(compilation);

        var analyzer = new LinqContraband.Analyzers.LC049_DecimalMissingPrecision.DecimalMissingPrecisionAnalyzer();
        var diagnostics = await compilation!
            .WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(analyzer))
            .GetAnalyzerDiagnosticsAsync();

        var ordered = diagnostics
            .Where(d => d.Id == LinqContraband.Analyzers.LC049_DecimalMissingPrecision.DecimalMissingPrecisionAnalyzer.DiagnosticId)
            .OrderBy(d => d.Location.SourceSpan.Start)
            .ToImmutableArray();

        return (document, ordered);
    }

    [Fact]
    public async Task Fixer_ShouldKeepQualifiedAttribute_WhenImportWouldAmbiguate()
    {
        // A domain EntityState collides with Microsoft.EntityFrameworkCore.EntityState;
        // adding the EF import would break the existing binding, so the attribute
        // stays fully qualified.
        var source = @"
using Contracts;
namespace Contracts
{
    public enum EntityState { Draft, Active }
}
namespace TestNamespace
{
    public class MyDbContext : Microsoft.EntityFrameworkCore.DbContext
    {
        public Microsoft.EntityFrameworkCore.DbSet<Order> Orders { get; set; }
    }
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public EntityState State { get; set; }
    }
}
" + Mocks;

        var fixedText = await ApplySingleFixAsync(source);

        Assert.DoesNotContain("using Microsoft.EntityFrameworkCore;", fixedText);
        Assert.Contains("Microsoft.EntityFrameworkCore.Precision", fixedText);
    }

    [Fact]
    public async Task Fixer_ShouldKeepQualifiedAttribute_WhenAttributeSuffixCollides()
    {
        // [Index] binds Custom.IndexAttribute; importing EF Core would make it
        // ambiguous with Microsoft.EntityFrameworkCore.IndexAttribute.
        var source = @"
using Custom;
namespace Custom
{
    public class IndexAttribute : System.Attribute {}
}
namespace TestNamespace
{
    public class MyDbContext : Microsoft.EntityFrameworkCore.DbContext
    {
        public Microsoft.EntityFrameworkCore.DbSet<Order> Orders { get; set; }
    }
    [Index]
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}
" + Mocks;

        var fixedText = await ApplySingleFixAsync(source);

        Assert.DoesNotContain("using Microsoft.EntityFrameworkCore;", fixedText);
        Assert.Contains("Microsoft.EntityFrameworkCore.Precision", fixedText);
    }
    [Fact]
    public async Task Fixer_ShouldKeepQualifiedAttribute_WhenExtensionMethodCollides()
    {
        // query.ToListAsync() binds OtherLib's extension; importing EF Core would
        // make it ambiguous with EntityFrameworkQueryableExtensions.ToListAsync.
        var source = @"
using OtherLib;
namespace OtherLib
{
    public static class OtherQueryableExtensions
    {
        public static System.Collections.Generic.List<T> ToListAsync<T>(
            this System.Linq.IQueryable<T> source) => null;
    }
}
namespace TestNamespace
{
    public class MyDbContext : Microsoft.EntityFrameworkCore.DbContext
    {
        public Microsoft.EntityFrameworkCore.DbSet<Order> Orders { get; set; }

        public object Load(System.Linq.IQueryable<Order> query) => query.ToListAsync();
    }
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}
" + Mocks;

        var fixedText = await ApplySingleFixAsync(source);

        Assert.DoesNotContain("using Microsoft.EntityFrameworkCore;", fixedText);
        Assert.Contains("Microsoft.EntityFrameworkCore.Precision", fixedText);
    }


    [Fact]
    public async Task Fixer_ShouldKeepQualifiedAttribute_WhenConditionalExtensionCollides()
    {
        // query?.ToListAsync() binds OtherLib's extension through a conditional
        // access; importing EF Core would make it ambiguous.
        var source = @"
using OtherLib;
namespace OtherLib
{
    public static class OtherQueryableExtensions
    {
        public static System.Collections.Generic.List<T> ToListAsync<T>(
            this System.Linq.IQueryable<T> source) => null;
    }
}
namespace TestNamespace
{
    public class MyDbContext : Microsoft.EntityFrameworkCore.DbContext
    {
        public Microsoft.EntityFrameworkCore.DbSet<Order> Orders { get; set; }

        public object Load(System.Linq.IQueryable<Order> query) => query?.ToListAsync();
    }
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}
" + Mocks;

        var fixedText = await ApplySingleFixAsync(source);

        Assert.DoesNotContain("using Microsoft.EntityFrameworkCore;", fixedText);
        Assert.Contains("Microsoft.EntityFrameworkCore.Precision", fixedText);
    }

    [Fact]
    public async Task Fixer_ShouldKeepQualifiedAttribute_WhenMethodGroupExtensionCollides()
    {
        // Func<...> f = query.ToListAsync binds OtherLib's extension as a method
        // group; importing EF Core would make the reference ambiguous.
        var source = @"
using OtherLib;
namespace OtherLib
{
    public static class OtherQueryableExtensions
    {
        public static System.Collections.Generic.List<T> ToListAsync<T>(
            this System.Linq.IQueryable<T> source) => null;
    }
}
namespace TestNamespace
{
    public class MyDbContext : Microsoft.EntityFrameworkCore.DbContext
    {
        public Microsoft.EntityFrameworkCore.DbSet<Order> Orders { get; set; }

        public System.Func<System.Collections.Generic.List<Order>> Load(
            System.Linq.IQueryable<Order> query) => query.ToListAsync;
    }
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}
" + Mocks;

        var fixedText = await ApplySingleFixAsync(source);

        Assert.DoesNotContain("using Microsoft.EntityFrameworkCore;", fixedText);
        Assert.Contains("Microsoft.EntityFrameworkCore.Precision", fixedText);
    }

    [Fact]
    public async Task Fixer_ShouldKeepQualifiedAttribute_WhenImportIsNamespaceScoped()
    {
        // An EF import inside namespace A does not cover namespace B; adding a
        // file-level import would ambiguate B's EntityState reference.
        var source = @"
namespace A
{
    using Microsoft.EntityFrameworkCore;
    public class Holder
    {
        public DbSet<int> Set { get; set; }
    }
}
namespace B
{
    public enum EntityState { Draft, Active }
    public class MyDbContext : Microsoft.EntityFrameworkCore.DbContext
    {
        public Microsoft.EntityFrameworkCore.DbSet<Order> Orders { get; set; }
    }
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public EntityState State { get; set; }
    }
}
" + Mocks;

        var fixedText = await ApplySingleFixAsync(source);

        // The only EF using is the pre-existing namespace-scoped one; no
        // file-level import was added.
        Assert.Equal(1, CountOccurrences(fixedText, "using Microsoft.EntityFrameworkCore;"));
        Assert.Contains("Microsoft.EntityFrameworkCore.Precision", fixedText);
    }
    [Fact]
    public async Task Fixer_ShouldKeepQualifiedAttribute_WhenGenericTypeCollides()
    {
        // Domain.DbSet<T> collides with EF's DbSet<TEntity>; the metadata-name
        // lookup must match generic types by arity-free name.
        var source = @"
using Domain;
namespace Domain
{
    public class DbSet<T> {}
}
namespace TestNamespace
{
    public class MyDbContext : Microsoft.EntityFrameworkCore.DbContext
    {
        public Microsoft.EntityFrameworkCore.DbSet<Order> Orders { get; set; }
    }
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
    public class Service
    {
        public DbSet<int> Values;
    }
}
" + Mocks;

        var fixedText = await ApplySingleFixAsync(source);

        Assert.DoesNotContain("using Microsoft.EntityFrameworkCore;", fixedText);
        Assert.Contains("Microsoft.EntityFrameworkCore.Precision", fixedText);
    }



    [Fact]
    public async Task FixAll_BatchFixer_ShouldFixMultipleDecimals()
    {
        var test = @"
using Microsoft.EntityFrameworkCore;
namespace TestNamespace
{
    public class MyDbContext : DbContext
    {
        public DbSet<Order> Orders { get; set; }
    }
    public class Order
    {
        public int Id { get; set; }
        public decimal {|LC049:Price|} { get; set; }
        public decimal {|LC049:Tax|} { get; set; }
    }
}
" + Mocks;

        var fixedCode = @"
using Microsoft.EntityFrameworkCore;
namespace TestNamespace
{
    public class MyDbContext : DbContext
    {
        public DbSet<Order> Orders { get; set; }
    }
    public class Order
    {
        public int Id { get; set; }
        [Precision(18, 2)]
        public decimal Price { get; set; }
        [Precision(18, 2)]
        public decimal Tax { get; set; }
    }
}
" + Mocks;

        var testObj = new CodeFixTest
        {
            TestCode = test,
            FixedCode = fixedCode,
            BatchFixedCode = fixedCode,
            CodeFixTestBehaviors = CodeFixTestBehaviors.SkipLocalDiagnosticCheck
        };

        await testObj.RunAsync();
    }

    [Fact]
    public async Task Fixer_ShouldNotOfferFix_WhenPrecisionAttributeAlreadyPresent()
    {
        // LC049 fires because fluent configuration removed the attribute's
        // facets; adding a second [Precision] would produce CS0579.
        var source = @"
using Microsoft.EntityFrameworkCore;
namespace TestNamespace
{
    public class MyDbContext : DbContext
    {
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p.Metadata.SetPrecision(null);
            p.Metadata.SetScale(null);
        }
    }
    public class Order
    {
        public int Id { get; set; }
        [Precision(18, 4)]
        public decimal Price { get; set; }
    }
}
" + Mocks;

        var (document, diagnostics) = await CreateDocumentWithDiagnosticsAsync(source);
        Assert.NotEmpty(diagnostics);

        var fixer = new LinqContraband.Analyzers.LC049_DecimalMissingPrecision.DecimalMissingPrecisionFixer();
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(
            document,
            diagnostics[0].Location.SourceSpan,
            ImmutableArray.Create(diagnostics[0]),
            (action, _) => actions.Add(action),
            CancellationToken.None);

        await fixer.RegisterCodeFixesAsync(context);
        Assert.Empty(actions);
    }

    [Fact]
    public async Task Fixer_ShouldNotOfferFix_WhenFluentRemovalDefeatsAttribute()
    {
        // The diagnostic is tagged FluentRemoval: [Precision] cannot undo a
        // removal that runs after it, so no fix is offered.
        var source = @"
using Microsoft.EntityFrameworkCore;
namespace TestNamespace
{
    public class MyDbContext : DbContext
    {
        public DbSet<Order> Orders { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var p = modelBuilder.Entity<Order>().Property(o => o.Price);
            p.Metadata.SetPrecision(null);
            p.Metadata.SetScale(null);
        }
    }
    public class Order
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
    }
}
" + Mocks;

        var (document, diagnostics) = await CreateDocumentWithDiagnosticsAsync(source);
        Assert.NotEmpty(diagnostics);

        var fixer = new LinqContraband.Analyzers.LC049_DecimalMissingPrecision.DecimalMissingPrecisionFixer();
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(
            document,
            diagnostics[0].Location.SourceSpan,
            ImmutableArray.Create(diagnostics[0]),
            (action, _) => actions.Add(action),
            CancellationToken.None);

        await fixer.RegisterCodeFixesAsync(context);
        Assert.Empty(actions);
    }

    private sealed class TestDiagnosticProvider : FixAllContext.DiagnosticProvider
    {
        private readonly ImmutableArray<Diagnostic> diagnostics;

        public TestDiagnosticProvider(ImmutableArray<Diagnostic> diagnostics)
        {
            this.diagnostics = diagnostics;
        }

        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(
            Project project, CancellationToken cancellationToken)
        {
            return Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);
        }

        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(
            Document document, CancellationToken cancellationToken)
        {
            return Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);
        }

        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(
            Project project, CancellationToken cancellationToken)
        {
            return Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);
        }
    }
}
