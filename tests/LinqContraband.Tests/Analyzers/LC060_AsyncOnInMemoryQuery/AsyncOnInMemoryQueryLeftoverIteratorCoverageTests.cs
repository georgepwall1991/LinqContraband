using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC060_AsyncOnInMemoryQuery.AsyncOnInMemoryQueryAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC060_AsyncOnInMemoryQuery;

/// <summary>
/// Leftover LC060 <c>IsLinqToObjectsIterator</c> names the shipped
/// <c>Where</c>/<c>Select</c>/<c>OrderBy</c>/<c>Skip</c>/<c>Take</c>,
/// coverage <c>SelectMany</c>/<c>Concat</c>/<c>ThenBy</c>/<c>Distinct</c>,
/// and Empty/Range/Repeat/Append/Prepend/DefaultIfEmpty/TakeWhile/SkipWhile
/// fixtures do not isolate. Dropping leftover <c>Union</c> FNs only
/// <see cref="LeftoverUnion_Reports"/>; leftover Intersect, Except,
/// Reverse, GroupBy, Zip, OrderByDescending, the lookalike, and the
/// shipped Distinct sibling stay green. A leftover-named <c>Union</c> on
/// an unrelated type stays quiet through the containing-type gate.
/// <c>DistinctBy</c> stays unpinned (later framework pin). Does not
/// restage leftover LC060 fixer twins.
/// </summary>
public class AsyncOnInMemoryQueryLeftoverIteratorCoverageTests
{
    private const string LeftoverLookalike = @"
namespace LeftoverLooks
{
    public static class QueryLooks
    {
        public static System.Collections.Generic.IEnumerable<T> Union<T>(this System.Collections.Generic.IEnumerable<T> source, System.Collections.Generic.IEnumerable<T> other) => source;
    }
}
";

    private static Task VerifyLeftoverIteratorAsync(string iteratorCall)
    {
        return VerifyCS.VerifyAnalyzerAsync(AsyncOnInMemoryQueryTests.Wrap(
            $@"var items = await {iteratorCall}.AsQueryable().{{|LC060:ToListAsync|}}(ct);"));
    }

    [Fact]
    public Task LeftoverUnion_Reports() =>
        VerifyLeftoverIteratorAsync("list.Union(array)");

    [Fact]
    public Task LeftoverIntersect_Reports() =>
        VerifyLeftoverIteratorAsync("list.Intersect(array)");

    [Fact]
    public Task LeftoverExcept_Reports() =>
        VerifyLeftoverIteratorAsync("list.Except(array)");

    [Fact]
    public Task LeftoverReverse_Reports() =>
        VerifyLeftoverIteratorAsync("sequence.Reverse()");

    [Fact]
    public Task LeftoverGroupBy_Reports() =>
        VerifyLeftoverIteratorAsync("list.GroupBy(x => x.Id)");

    [Fact]
    public Task LeftoverZip_Reports() =>
        VerifyLeftoverIteratorAsync("list.Zip(array, (a, b) => a)");

    [Fact]
    public Task LeftoverOrderByDescending_Reports() =>
        VerifyLeftoverIteratorAsync("list.OrderByDescending(x => x.Id)");

    [Fact]
    public Task ShippedDistinct_Reports() =>
        VerifyLeftoverIteratorAsync("list.Distinct()");

    [Fact]
    public async Task LookalikeUnion_OnUnrelatedSequence_StaysQuiet()
    {
        await VerifyCS.VerifyAnalyzerAsync(AsyncOnInMemoryQueryTests.Wrap(
            @"var items = await LeftoverLooks.QueryLooks.Union(list, array).AsQueryable().ToListAsync(ct);")
            + LeftoverLookalike);
    }
}
