using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC022_ToListInSelectProjection.ToListInSelectProjectionAnalyzer>;
using VerifyFix = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.CodeFixVerifier<
    LinqContraband.Analyzers.LC022_ToListInSelectProjection.ToListInSelectProjectionAnalyzer,
    LinqContraband.Analyzers.LC022_ToListInSelectProjection.ToListInSelectProjectionFixer>;

namespace LinqContraband.Tests.Analyzers.LC022_ToListInSelectProjection;

/// <summary>
/// Leftover LC022 async materializer names the shipped
/// <c>ToList</c>/<c>ToArray</c>/<c>ToHashSet</c>/<c>ToDictionary</c> and
/// <c>ToListAsync</c> fixtures do not isolate. Dropping <c>ToArrayAsync</c>
/// from <c>IsCollectionMaterializer</c> FNs only
/// <see cref="LeftoverToArrayAsync_Reports"/>; dropping <c>ToHashSetAsync</c>
/// FNs only <see cref="LeftoverToHashSetAsync_Reports"/>. Dropping
/// <c>ToDictionaryAsync</c> from the collection set FNs
/// <see cref="LeftoverToDictionaryAsync_ReportsAsUntranslatable"/>; dropping
/// it from <c>IsDictionaryMaterializer</c> only keeps the report but with
/// advisory wording, so that pin uniquely isolates the untranslatable arm.
/// A lookalike <c>ToArrayAsync</c> that does not read the <c>Select</c>
/// parameter stays quiet through the parameter-reference gate (not unique
/// isolation: quiet either way). Does not restage leftover files on open
/// PRs #777, #780, #781, #782 or #783.
/// </summary>
public partial class ToListInSelectProjectionModernEfTests
{
    private static string LeftoverAsyncSource(string version, string body) =>
        Source(version, body).Replace(
            "        public static System.Threading.Tasks.Task<List<T>> ToListAsync<T>(this IQueryable<T> source) => null;",
            @"        public static System.Threading.Tasks.Task<List<T>> ToListAsync<T>(this IQueryable<T> source) => null;
        public static System.Threading.Tasks.Task<T[]> ToArrayAsync<T>(this IQueryable<T> source) => null;
        public static System.Threading.Tasks.Task<HashSet<T>> ToHashSetAsync<T>(this IQueryable<T> source) => null;
        public static System.Threading.Tasks.Task<Dictionary<TKey, T>> ToDictionaryAsync<T, TKey>(this IQueryable<T> source, Func<T, TKey> keySelector) => null;");

    [Fact]
    public async Task LeftoverToArrayAsync_Reports()
    {
        var expected = new DiagnosticResult("LC022", DiagnosticSeverity.Info)
            .WithLocation(0)
            .WithArguments(
                "ToArrayAsync",
                "can be expensive or provider-version sensitive. Consider projecting directly or using split queries.");
        await VerifyCS.VerifyAnalyzerAsync(
            LeftoverAsyncSource(
                "10.0.0.0",
                @"var a = users.Select(u => {|#0:u.Orders.AsQueryable().ToArrayAsync()|}).ToList();"),
            expected);
    }

    [Fact]
    public async Task LeftoverToHashSetAsync_Reports()
    {
        var expected = new DiagnosticResult("LC022", DiagnosticSeverity.Info)
            .WithLocation(0)
            .WithArguments(
                "ToHashSetAsync",
                "can be expensive or provider-version sensitive. Consider projecting directly or using split queries.");
        await VerifyCS.VerifyAnalyzerAsync(
            LeftoverAsyncSource(
                "10.0.0.0",
                @"var a = users.Select(u => {|#0:u.Orders.AsQueryable().ToHashSetAsync()|}).ToList();"),
            expected);
    }

    [Fact]
    public async Task LeftoverToDictionaryAsync_ReportsAsUntranslatable()
    {
        var expected = new DiagnosticResult("LC022", DiagnosticSeverity.Info)
            .WithLocation(0)
            .WithArguments(
                "ToDictionaryAsync",
                "cannot be translated by EF Core and throws at run time. Project a list and build the dictionary after the query.");
        await VerifyCS.VerifyAnalyzerAsync(
            LeftoverAsyncSource(
                "10.0.0.0",
                @"var a = users.Select(u => new { u.Id, ById = {|#0:u.Orders.AsQueryable().ToDictionaryAsync(o => o.Id)|} }).ToList();"),
            expected);
    }

    [Fact]
    public async Task LookalikeToArrayAsync_StaysQuiet()
    {
        var source = LeftoverAsyncSource(
            "10.0.0.0",
            @"var a = users.Select(u => Lookalikes.QueryExtensions.ToArrayAsync(new List<Order>())).ToList();");
        source = source.Replace(
            "class TestClass",
            @"namespace Lookalikes
{
    public static class QueryExtensions
    {
        public static System.Threading.Tasks.Task<Order[]> ToArrayAsync(System.Collections.Generic.List<Order> source) => null;
    }
}

class TestClass");

        await VerifyCS.VerifyAnalyzerAsync(source);
    }
}

public partial class ToListInSelectProjectionTests
{
    private const string LeftoverAsyncMocks = @"
using System.Threading.Tasks;

namespace Microsoft.EntityFrameworkCore
{
    public static class EntityFrameworkQueryableExtensions
    {
        public static Task<T[]> ToArrayAsync<T>(this IQueryable<T> source) => Task.FromResult(System.Array.Empty<T>());
        public static Task<Dictionary<TKey, T>> ToDictionaryAsync<T, TKey>(this IQueryable<T> source, Func<T, TKey> keySelector) =>
            Task.FromResult(new Dictionary<TKey, T>());
    }
}
";

    [Fact]
    public async Task LeftoverToArrayAsync_GetsNoFix()
    {
        var test = Usings + LeftoverAsyncMocks + @"
class TestClass
{
    void TestMethod(DbSet<User> users)
    {
        var result = users.Select(u => {|LC022:u.Orders.AsQueryable().ToArrayAsync()|});
    }
}" + MockNamespaces;

        await VerifyFix.VerifyCodeFixAsync(test, test);
    }

    [Fact]
    public async Task LeftoverToDictionaryAsync_GetsNoFix()
    {
        var test = Usings + LeftoverAsyncMocks + @"
class TestClass
{
    void TestMethod(DbSet<User> users)
    {
        var result = users.Select(u => {|LC022:u.Orders.AsQueryable().ToDictionaryAsync(o => o.Id)|});
    }
}" + MockNamespaces;

        await VerifyFix.VerifyCodeFixAsync(test, test);
    }
}
