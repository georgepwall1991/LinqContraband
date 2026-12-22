using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC042_MissingQueryTags.MissingQueryTagsAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC042_MissingQueryTags;

/// <summary>
/// Leftover LC042 <c>QueryOptionOperators</c> and <c>AsQueryable</c> names the
/// shipped <c>QueryOptions_DoNotCount</c> quiet case and leftover
/// <c>AsTracking</c>/<c>AsSingleQuery</c>/<c>IgnoreAutoIncludes</c>/
/// <c>AsNoTrackingWithIdentityResolution</c> pins do not isolate. Dropping
/// leftover <c>AsNoTracking</c> FNs only
/// <see cref="LeftoverAsNoTracking_ThenFilterSortPage_Reports"/> because the
/// walk stops; the grouped quiet fixture stays quiet and leftover
/// <c>AsTracking</c> stays green. The same holds for leftover
/// <c>IgnoreQueryFilters</c> and leftover <c>AsSplitQuery</c>. Dropping
/// leftover <c>AsQueryable</c> from <c>ZeroWeightQueryableOperators</c> makes
/// <see cref="LeftoverAsQueryable_ThenTwoOperators_StaysQuiet"/> report
/// (weight 3) while <c>TwoOperators_BelowDefaultThreshold</c> stays quiet.
/// A leftover lookalike <c>AsNoTracking</c> stays quiet through the
/// containing-namespace gate. Does not restage leftover async terminals
/// owned by draft #793.
/// </summary>
public sealed class MissingQueryTagsLeftoverQueryOptionCoverageTests
{
    private static string Wrap(string body) =>
        MissingQueryTagsTests.EfCoreMock
        + @"
namespace TestApp
{
    using Microsoft.EntityFrameworkCore;

    public class Queries
    {
        public object Run(AppDbContext db)
        {
" + body + @"
        }
    }
}";

    private static Task VerifyLeftoverCrimeAsync(string optionCall) =>
        VerifyCS.VerifyAnalyzerAsync(Wrap(
            @"            return db.Orders." + optionCall + @".Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).{|LC042:ToList|}();"));

    [Fact]
    public Task LeftoverAsNoTracking_ThenFilterSortPage_Reports() =>
        VerifyLeftoverCrimeAsync("AsNoTracking()");

    [Fact]
    public Task LeftoverIgnoreQueryFilters_ThenFilterSortPage_Reports() =>
        VerifyLeftoverCrimeAsync("IgnoreQueryFilters()");

    [Fact]
    public Task LeftoverAsSplitQuery_ThenFilterSortPage_Reports() =>
        VerifyLeftoverCrimeAsync("AsSplitQuery()");

    [Fact]
    public Task LeftoverAsQueryable_ThenTwoOperators_StaysQuiet() =>
        VerifyCS.VerifyAnalyzerAsync(Wrap(
            @"            return db.Orders.AsQueryable().Where(o => o.Total > 0).Select(o => o.Id).ToList();"));

    [Fact]
    public Task LookalikeAsNoTracking_OnUnrelatedQueryable_StaysQuiet()
    {
        const string leftoverOrm = @"
namespace LeftoverOrm
{
    public static class QueryExtensions
    {
        public static System.Linq.IQueryable<T> AsNoTracking<T>(this System.Linq.IQueryable<T> source) => source;
    }
}
";
        return VerifyCS.VerifyAnalyzerAsync(
            Wrap(@"            return LeftoverOrm.QueryExtensions.AsNoTracking(db.Orders).Where(o => o.Total > 0).OrderBy(o => o.Id).Take(10).ToList();")
                .Replace(
                    "namespace Microsoft.EntityFrameworkCore",
                    leftoverOrm + "namespace Microsoft.EntityFrameworkCore"));
    }
}
