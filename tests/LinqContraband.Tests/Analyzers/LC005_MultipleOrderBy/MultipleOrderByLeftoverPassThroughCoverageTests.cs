using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC005_MultipleOrderBy.MultipleOrderByAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC005_MultipleOrderBy;

/// <summary>
/// Leftover LC005 <c>PreservesOrder</c> EF names the shipped
/// <c>Where</c>/<c>Select</c>/<c>AsNoTracking</c>/<c>AsQueryable</c>/<c>Reverse</c>
/// fixtures from the 5.21.0 overwritten-sort walk do not isolate. Dropping leftover
/// <c>AsTracking</c> FNs only
/// <see cref="LeftoverAsTracking_Reports"/>; leftover
/// <c>AsNoTrackingWithIdentityResolution</c>, leftover <c>TagWith</c>, leftover
/// <c>TagWithCallSite</c>, the lookalike, and the shipped <c>Take</c> quiet row
/// stay green. A leftover-named <c>AsTracking</c> on an unrelated type stays
/// quiet through the containing-type gate.
/// </summary>
public class MultipleOrderByLeftoverPassThroughCoverageTests
{
    private const string LeftoverLookalike = @"
namespace LeftoverLooks
{
    public static class QueryLooks
    {
        public static System.Linq.IQueryable<T> AsTracking<T>(this System.Linq.IQueryable<T> source) => source;
    }
}
";

    private static string Wrap(string body) =>
        LC050_OrderByBeforeDistinct.OrderByBeforeDistinctTests.Wrap(body);

    private static Task VerifyLeftoverPassThroughAsync(string operatorCall)
    {
        return VerifyCS.VerifyAnalyzerAsync(Wrap($@"
            var a = db.Orders.OrderBy(o => o.PlacedAt).{operatorCall}.{{|LC005:OrderBy|}}(o => o.Id);
            var b = db.Orders.OrderBy(o => o.PlacedAt).Take(2).OrderBy(o => o.Id);"));
    }

    [Fact]
    public Task LeftoverAsTracking_Reports() =>
        VerifyLeftoverPassThroughAsync("AsTracking()");

    [Fact]
    public Task LeftoverAsNoTrackingWithIdentityResolution_Reports() =>
        VerifyLeftoverPassThroughAsync("AsNoTrackingWithIdentityResolution()");

    [Fact]
    public Task LeftoverTagWith_Reports() =>
        VerifyLeftoverPassThroughAsync("TagWith(\"sorted\")");

    [Fact]
    public Task LeftoverTagWithCallSite_Reports() =>
        VerifyLeftoverPassThroughAsync("TagWithCallSite()");

    [Fact]
    public Task ShippedTakeBetweenSorts_StaysQuiet() =>
        VerifyCS.VerifyAnalyzerAsync(Wrap(@"
            var b = db.Orders.OrderBy(o => o.PlacedAt).Take(2).OrderBy(o => o.Id);"));

    [Fact]
    public async Task LookalikeAsTracking_OnUnrelatedQueryable_StaysQuiet()
    {
        await VerifyCS.VerifyAnalyzerAsync(Wrap(@"
            var a = LeftoverLooks.QueryLooks.AsTracking(db.Orders.OrderBy(o => o.PlacedAt)).OrderBy(o => o.Id);")
            + LeftoverLookalike);
    }
}
