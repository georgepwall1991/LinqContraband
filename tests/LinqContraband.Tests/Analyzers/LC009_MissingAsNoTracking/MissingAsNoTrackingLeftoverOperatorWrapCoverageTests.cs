using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using VerifyCS =
    Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
        LinqContraband.Analyzers.LC009_MissingAsNoTracking.MissingAsNoTrackingAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC009_MissingAsNoTracking;

/// <summary>
/// Remaining LC009 <c>ElementPreservingOperators</c> names that
/// <c>MissingAsNoTrackingLeftoverOperatorCoverageTests</c> does not isolate.
/// Dropping leftover <c>OrderBy</c> FNs only
/// <see cref="LeftoverOrderBy_AssignedToCollectionNavigation_StaysQuiet"/>;
/// the shipped <c>First</c> lookup and leftover <c>Where</c> wrap stay green.
/// The same holds for leftover <c>OrderByDescending</c>, <c>Skip</c>,
/// <c>Take</c>, <c>Distinct</c>, <c>AsEnumerable</c>, <c>ToList</c>,
/// leftover <c>FirstOrDefault</c>/<c>Single</c>/<c>SingleOrDefault</c>/
/// <c>Last</c>/<c>LastOrDefault</c> lookups, leftover
/// <c>ElementAt</c>/<c>ElementAtOrDefault</c>, and leftover
/// <c>Enumerable.ToArray</c>. <c>List&lt;T&gt;.ToArray()</c> is an instance
/// mutator-style copy, so the leftover pin uses
/// <c>Enumerable.ToArray(categories)</c> the way leftover <c>Reverse</c>
/// does. <c>ThenBy</c>/<c>ThenByDescending</c> stay unpinned: they require
/// <c>OrderBy</c>, which is also in the set, so they cannot isolate. A leftover
/// lookalike <c>OrderBy</c> on an unrelated collection still reports. Does not
/// restage leftover materializer names owned by open PR #791.
/// </summary>
public sealed class MissingAsNoTrackingLeftoverOperatorWrapCoverageTests
{
    private const string Mocks = @"
namespace Microsoft.EntityFrameworkCore
{
    public class DbContext : System.IDisposable
    {
        public int SaveChanges() => 0;
        public void Dispose() { }
    }

    public class DbSet<T> : System.Linq.IQueryable<T> where T : class
    {
        public System.Type ElementType => typeof(T);
        public System.Linq.Expressions.Expression Expression => null;
        public System.Linq.IQueryProvider Provider => null;
        public System.Collections.Generic.IEnumerator<T> GetEnumerator() => null;
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null;
    }
}

namespace Shop
{
    public class Category { public int Id { get; set; } public string Alias { get; set; } }

    public class Product
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public Category Category { get; set; }
        public System.Collections.Generic.List<Category> Categories { get; set; } = new System.Collections.Generic.List<Category>();
        public System.Collections.Generic.IEnumerable<Category> Related { get; set; }
    }

    public class ShopContext : Microsoft.EntityFrameworkCore.DbContext
    {
        public Microsoft.EntityFrameworkCore.DbSet<Category> Categories { get; set; }
        public Microsoft.EntityFrameworkCore.DbSet<Product> Products { get; set; }
    }
}
";

    private const string Usings = @"using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Shop;
";

    private static string Code(string body) => Usings + @"
class Service
{
    private readonly ShopContext db = new ShopContext();

    void Seed()
    {
        " + body + @"
    }

    void Show(object value) { }
}
" + Mocks;

    private static Task VerifyQuietAsync(string body) =>
        VerifyCS.VerifyAnalyzerAsync(Code(body));

    private static string AttachLookup(string lookup) =>
        @"var categories = db.Categories.ToList();
        var product = new Product { Category = " + lookup + @" };
        Show(product);";

    private static string AttachRelated(string sequence) =>
        @"var categories = db.Categories.ToList();
        var product = new Product { Related = " + sequence + @" };
        Show(product);";

    [Fact]
    public Task LeftoverOrderBy_AssignedToCollectionNavigation_StaysQuiet() =>
        VerifyQuietAsync(AttachRelated("categories.OrderBy(c => c.Id)"));

    [Fact]
    public Task LeftoverOrderByDescending_AssignedToCollectionNavigation_StaysQuiet() =>
        VerifyQuietAsync(AttachRelated("categories.OrderByDescending(c => c.Id)"));

    [Fact]
    public Task LeftoverSkip_AssignedToCollectionNavigation_StaysQuiet() =>
        VerifyQuietAsync(AttachRelated("categories.Skip(0)"));

    [Fact]
    public Task LeftoverTake_AssignedToCollectionNavigation_StaysQuiet() =>
        VerifyQuietAsync(AttachRelated("categories.Take(1)"));

    [Fact]
    public Task LeftoverDistinct_AssignedToCollectionNavigation_StaysQuiet() =>
        VerifyQuietAsync(AttachRelated("categories.Distinct()"));

    [Fact]
    public Task LeftoverAsEnumerable_AssignedToCollectionNavigation_StaysQuiet() =>
        VerifyQuietAsync(AttachRelated("categories.AsEnumerable()"));

    [Fact]
    public Task LeftoverToList_AssignedToCollectionNavigation_StaysQuiet() =>
        VerifyQuietAsync(AttachRelated("categories.ToList()"));

    [Fact]
    public Task LeftoverToArray_AssignedToCollectionNavigation_StaysQuiet() =>
        VerifyQuietAsync(AttachRelated("Enumerable.ToArray(categories)"));

    [Fact]
    public Task LeftoverFirstOrDefault_Lookup_StaysQuiet() =>
        VerifyQuietAsync(AttachLookup(@"categories.FirstOrDefault(c => c.Alias == ""books"")"));

    [Fact]
    public Task LeftoverSingle_Lookup_StaysQuiet() =>
        VerifyQuietAsync(AttachLookup(@"categories.Single(c => c.Alias == ""books"")"));

    [Fact]
    public Task LeftoverSingleOrDefault_Lookup_StaysQuiet() =>
        VerifyQuietAsync(AttachLookup(@"categories.SingleOrDefault(c => c.Alias == ""books"")"));

    [Fact]
    public Task LeftoverLast_Lookup_StaysQuiet() =>
        VerifyQuietAsync(AttachLookup(@"categories.Last(c => c.Alias == ""books"")"));

    [Fact]
    public Task LeftoverLastOrDefault_Lookup_StaysQuiet() =>
        VerifyQuietAsync(AttachLookup(@"categories.LastOrDefault(c => c.Alias == ""books"")"));

    [Fact]
    public Task LeftoverElementAt_Lookup_StaysQuiet() =>
        VerifyQuietAsync(AttachLookup("categories.ElementAt(0)"));

    [Fact]
    public Task LeftoverElementAtOrDefault_Lookup_StaysQuiet() =>
        VerifyQuietAsync(AttachLookup("categories.ElementAtOrDefault(0)"));

    [Fact]
    public Task LookalikeOrderBy_OnUnrelatedCollection_StillReports()
    {
        var test = new CSharpAnalyzerTest<
            LinqContraband.Analyzers.LC009_MissingAsNoTracking.MissingAsNoTrackingAnalyzer,
            DefaultVerifier>
        {
            TestCode = Code(@"var categories = {|LC009:db.Categories.ToList()|};
        var others = new List<Category>();
        var product = new Product { Related = others.OrderBy(c => c.Id) };
        Show(product);
        Show(categories);"),
        };
        return test.RunAsync();
    }
}
