using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC042_MissingQueryTags.MissingQueryTagsAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC042_MissingQueryTags;

/// <summary>
/// Leftover LC042 <c>TerminalMethods</c> async twins the shipped
/// <c>ToListAsync</c>/<c>CountAsync</c> fixtures and leftover
/// <c>FirstAsync</c>/<c>LongCountAsync</c>/<c>ToHashSetAsync</c>/
/// <c>ToArrayAsync</c> pins do not isolate. Dropping leftover
/// <c>AnyAsync</c> FNs only <see cref="LeftoverAnyAsync_Reports"/>; the
/// shipped <c>ToListAsync</c> crime stays green. The same holds for leftover
/// <c>AllAsync</c>, leftover <c>FirstOrDefaultAsync</c>/<c>SingleAsync</c>/
/// <c>SingleOrDefaultAsync</c>/<c>LastAsync</c>/<c>LastOrDefaultAsync</c>,
/// leftover <c>SumAsync</c>/<c>MinAsync</c>/<c>MaxAsync</c>/<c>AverageAsync</c>,
/// leftover <c>ToDictionaryAsync</c>, and leftover <c>LastOrDefault</c>. A
/// lookalike leftover <c>AnyAsync</c> outside
/// <c>EntityFrameworkQueryableExtensions</c> stays quiet through the
/// containing-type gate. Extra async stubs live in this file only.
/// </summary>
public sealed class MissingQueryTagsLeftoverAsyncTerminalCoverageTests
{
    private static string Wrap(string body, string returnType = "object", bool isAsync = false)
    {
        var mock = MissingQueryTagsTests.EfCoreMock
            .Replace(
                "        public static Task<int> CountAsync<TSource>(this IQueryable<TSource> source, Expression<Func<TSource, bool>> predicate, CancellationToken cancellationToken = default) => null;",
                @"        public static Task<int> CountAsync<TSource>(this IQueryable<TSource> source, Expression<Func<TSource, bool>> predicate, CancellationToken cancellationToken = default) => null;
        public static Task<bool> AnyAsync<TSource>(this IQueryable<TSource> source, CancellationToken cancellationToken = default) => null;
        public static Task<bool> AllAsync<TSource>(this IQueryable<TSource> source, Expression<Func<TSource, bool>> predicate, CancellationToken cancellationToken = default) => null;
        public static Task<TSource> FirstOrDefaultAsync<TSource>(this IQueryable<TSource> source, CancellationToken cancellationToken = default) => null;
        public static Task<TSource> SingleAsync<TSource>(this IQueryable<TSource> source, CancellationToken cancellationToken = default) => null;
        public static Task<TSource> SingleOrDefaultAsync<TSource>(this IQueryable<TSource> source, CancellationToken cancellationToken = default) => null;
        public static Task<TSource> LastAsync<TSource>(this IQueryable<TSource> source, CancellationToken cancellationToken = default) => null;
        public static Task<TSource> LastOrDefaultAsync<TSource>(this IQueryable<TSource> source, CancellationToken cancellationToken = default) => null;
        public static Task<decimal> SumAsync<TSource>(this IQueryable<TSource> source, Expression<Func<TSource, decimal>> selector, CancellationToken cancellationToken = default) => null;
        public static Task<decimal> MinAsync<TSource>(this IQueryable<TSource> source, Expression<Func<TSource, decimal>> selector, CancellationToken cancellationToken = default) => null;
        public static Task<decimal> MaxAsync<TSource>(this IQueryable<TSource> source, Expression<Func<TSource, decimal>> selector, CancellationToken cancellationToken = default) => null;
        public static Task<decimal> AverageAsync<TSource>(this IQueryable<TSource> source, Expression<Func<TSource, decimal>> selector, CancellationToken cancellationToken = default) => null;
        public static Task<Dictionary<TKey, TSource>> ToDictionaryAsync<TSource, TKey>(this IQueryable<TSource> source, Func<TSource, TKey> keySelector, CancellationToken cancellationToken = default) => null;");

        return mock + @"
namespace TestApp
{
    using Microsoft.EntityFrameworkCore;

    public class Queries
    {
        public " + (isAsync ? "async System.Threading.Tasks.Task<" + returnType + ">" : returnType) + @" Run(AppDbContext db)
        {
" + body + @"
        }
    }
}";
    }

    private static Task VerifyLeftoverAsync(string body, string returnType = "object") =>
        VerifyCS.VerifyAnalyzerAsync(Wrap(body, returnType, isAsync: true));

    [Fact]
    public Task LeftoverAnyAsync_Reports() =>
        VerifyLeftoverAsync(
            @"            return await db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:AnyAsync|}();");

    [Fact]
    public Task LeftoverAllAsync_Reports() =>
        VerifyLeftoverAsync(
            @"            return await db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:AllAsync|}(o => o.CustomerId > 0);");

    [Fact]
    public Task LeftoverFirstOrDefaultAsync_Reports() =>
        VerifyLeftoverAsync(
            @"            return await db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:FirstOrDefaultAsync|}();",
            "Order");

    [Fact]
    public Task LeftoverSingleAsync_Reports() =>
        VerifyLeftoverAsync(
            @"            return await db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:SingleAsync|}();",
            "Order");

    [Fact]
    public Task LeftoverSingleOrDefaultAsync_Reports() =>
        VerifyLeftoverAsync(
            @"            return await db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:SingleOrDefaultAsync|}();",
            "Order");

    [Fact]
    public Task LeftoverLastAsync_Reports() =>
        VerifyLeftoverAsync(
            @"            return await db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:LastAsync|}();",
            "Order");

    [Fact]
    public Task LeftoverLastOrDefaultAsync_Reports() =>
        VerifyLeftoverAsync(
            @"            return await db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:LastOrDefaultAsync|}();",
            "Order");

    [Fact]
    public Task LeftoverLastOrDefault_Reports() =>
        VerifyCS.VerifyAnalyzerAsync(Wrap(
            @"            return db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:LastOrDefault|}();"));

    [Fact]
    public Task LeftoverSumAsync_Reports() =>
        VerifyLeftoverAsync(
            @"            return await db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:SumAsync|}(o => o.Total);");

    [Fact]
    public Task LeftoverMinAsync_Reports() =>
        VerifyLeftoverAsync(
            @"            return await db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:MinAsync|}(o => o.Total);");

    [Fact]
    public Task LeftoverMaxAsync_Reports() =>
        VerifyLeftoverAsync(
            @"            return await db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:MaxAsync|}(o => o.Total);");

    [Fact]
    public Task LeftoverAverageAsync_Reports() =>
        VerifyLeftoverAsync(
            @"            return await db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:AverageAsync|}(o => o.Total);");

    [Fact]
    public Task LeftoverToDictionaryAsync_Reports() =>
        VerifyLeftoverAsync(
            @"            return await db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:ToDictionaryAsync|}(o => o.Id);");

    [Fact]
    public async Task LookalikeAnyAsync_OnUnrelatedQueryable_StaysQuiet()
    {
        const string leftoverOrm = @"
namespace LeftoverOrm
{
    public static class QueryExtensions
    {
        public static System.Threading.Tasks.Task<bool> AnyAsync<T>(this System.Linq.IQueryable<T> source) =>
            System.Threading.Tasks.Task.FromResult(true);
    }
}
";
        var test = new CSharpAnalyzerTest<
            LinqContraband.Analyzers.LC042_MissingQueryTags.MissingQueryTagsAnalyzer,
            DefaultVerifier>
        {
            TestCode = Wrap(
                    @"            return await LeftoverOrm.QueryExtensions.AnyAsync(db.Orders.Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10));",
                    isAsync: true)
                .Replace(
                    "namespace Microsoft.EntityFrameworkCore",
                    leftoverOrm + "namespace Microsoft.EntityFrameworkCore")
        };
        await test.RunAsync();
    }
}
