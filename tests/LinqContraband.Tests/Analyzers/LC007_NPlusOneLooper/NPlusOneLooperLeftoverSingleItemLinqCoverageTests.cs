using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC007_NPlusOneLooper.NPlusOneLooperAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC007_NPlusOneLooper;

/// <summary>
/// Leftover <c>IsSingleItemLinqSequence</c> pass-through names the shipped
/// <c>Take</c>/<c>Skip</c>/<c>Where</c>/<c>Select</c>/<c>ToArray</c>/<c>AsQueryable</c>
/// fixtures from the 5.21.0 single-item LINQ bound pass do not isolate.
/// The shipped <c>ids.AsQueryable().Take(1).Select(...)</c> quiet row never
/// walks <c>AsQueryable</c> because <c>Take(1)</c> returns first. Dropping
/// leftover <c>SkipLast</c> FNs only
/// <see cref="LeftoverSkipLast_SingleItem_StaysQuiet"/>; leftover
/// <c>TakeLast</c>, leftover <c>Distinct</c>, leftover <c>Reverse</c>, leftover
/// <c>OrderBy</c>, leftover <c>OrderByDescending</c>, leftover
/// <c>AsQueryable</c>, leftover <c>AsEnumerable</c>, leftover <c>ToList</c>,
/// the lookalike, and the shipped <c>Take(2).Skip(1)</c> quiet row stay green.
/// <c>ThenBy</c>/<c>ThenByDescending</c> stay unpinned because they require
/// <c>OrderBy</c>. A leftover-named <c>Distinct</c> on an unrelated type still
/// reports through the <c>System.Linq.Enumerable</c>/<c>Queryable</c>
/// containing-type gate.
/// </summary>
public partial class NPlusOneLooperTests
{
    private const string LeftoverSingleItemLinqLookalike = @"
namespace LeftoverLooks
{
    public static class QueryLooks
    {
        public static System.Collections.Generic.IEnumerable<int> Distinct(
            System.Collections.Generic.IEnumerable<int> source) => source;
    }
}
";

    private static Task VerifyLeftoverSingleItemLinqQuietAsync(string source) =>
        VerifyCS.VerifyAnalyzerAsync(FixedSourceProgram(@"foreach (var id in " + source + @")
        {
            var found = db.Users.Count(u => u.Id == id);
        }"));

    [Fact]
    public Task LeftoverSkipLast_SingleItem_StaysQuiet() =>
        VerifyLeftoverSingleItemLinqQuietAsync("ids.Take(2).SkipLast(1)");

    [Fact]
    public Task LeftoverTakeLast_SingleItem_StaysQuiet() =>
        VerifyLeftoverSingleItemLinqQuietAsync("ids.TakeLast(1)");

    [Fact]
    public Task LeftoverDistinct_SingleItem_StaysQuiet() =>
        VerifyLeftoverSingleItemLinqQuietAsync("ids.Take(1).Distinct()");

    [Fact]
    public Task LeftoverReverse_SingleItem_StaysQuiet() =>
        VerifyLeftoverSingleItemLinqQuietAsync("ids.Take(1).Reverse()");

    [Fact]
    public Task LeftoverOrderBy_SingleItem_StaysQuiet() =>
        VerifyLeftoverSingleItemLinqQuietAsync("ids.Take(1).OrderBy(id => id)");

    [Fact]
    public Task LeftoverOrderByDescending_SingleItem_StaysQuiet() =>
        VerifyLeftoverSingleItemLinqQuietAsync("ids.Take(1).OrderByDescending(id => id)");

    [Fact]
    public Task LeftoverAsQueryable_SingleItem_StaysQuiet() =>
        VerifyLeftoverSingleItemLinqQuietAsync("ids.Take(1).AsQueryable()");

    [Fact]
    public Task LeftoverAsEnumerable_SingleItem_StaysQuiet() =>
        VerifyLeftoverSingleItemLinqQuietAsync("ids.Take(1).AsEnumerable()");

    [Fact]
    public Task LeftoverToList_SingleItem_StaysQuiet() =>
        VerifyLeftoverSingleItemLinqQuietAsync("ids.Take(1).ToList()");

    [Fact]
    public Task LookalikeDistinct_OnUnrelatedSequence_StillReports() =>
        VerifyCS.VerifyAnalyzerAsync(
            FixedSourceProgram(@"foreach (var id in LeftoverLooks.QueryLooks.Distinct(ids.Take(1)))
        {
            var found = {|LC007:db.Users.Count(u => u.Id == id)|};
        }") + LeftoverSingleItemLinqLookalike);
}
