using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<LinqContraband.Analyzers.LC045_MissingInclude.MissingIncludeAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC045_MissingInclude;

/// <summary>
/// Leftover LC045 collection-callback names in
/// <c>TryGetSupportedCollectionCallbackValue</c> that the shipped
/// <c>First</c>/<c>Where</c>/<c>All</c> callback fixtures and the
/// extraction predicates that do not read a navigation do not isolate.
/// Dropping leftover <c>FirstOrDefault</c> FNs only
/// <see cref="LeftoverFirstOrDefault_CallbackReadsMissingNavigation_Reports"/>;
/// shipped <c>orders.First(x => x.Customer.Name == "a")</c> and
/// <c>orders.FirstOrDefault(x => x.Id == 1)</c> stay green. The same
/// holds for leftover <c>Single</c>, <c>SingleOrDefault</c>, <c>Last</c>
/// and <c>LastOrDefault</c>. A leftover lookalike <c>FirstOrDefault</c>
/// stays quiet through the <c>System.Linq.Enumerable</c> containing-type
/// gate. Does not restage leftover <c>ToHashSet</c> sequence-copy pins
/// owned by draft #792.
/// </summary>
public partial class MissingIncludeEdgeCasesTests
{
    private static Task VerifyLeftoverCallbackReportsAsync(string statement) =>
        VerifyOriginFlowAsync(
            @"
    void Main()
    {
        var db = new MyDbContext();
        var orders = db.Orders.ToList();
        "
                + statement
                + @"
    }
",
            Diagnostic(0, "Customer", "Order")
        );

    [Fact]
    public Task LeftoverFirstOrDefault_CallbackReadsMissingNavigation_Reports() =>
        VerifyLeftoverCallbackReportsAsync(
            "var found = orders.FirstOrDefault(o => {|#0:o.Customer|}.Name != null);"
        );

    [Fact]
    public Task LeftoverSingle_CallbackReadsMissingNavigation_Reports() =>
        VerifyLeftoverCallbackReportsAsync(
            "var found = orders.Single(o => {|#0:o.Customer|}.Name != null);"
        );

    [Fact]
    public Task LeftoverSingleOrDefault_CallbackReadsMissingNavigation_Reports() =>
        VerifyLeftoverCallbackReportsAsync(
            "var found = orders.SingleOrDefault(o => {|#0:o.Customer|}.Name != null);"
        );

    [Fact]
    public Task LeftoverLast_CallbackReadsMissingNavigation_Reports() =>
        VerifyLeftoverCallbackReportsAsync(
            "var found = orders.Last(o => {|#0:o.Customer|}.Name != null);"
        );

    [Fact]
    public Task LeftoverLastOrDefault_CallbackReadsMissingNavigation_Reports() =>
        VerifyLeftoverCallbackReportsAsync(
            "var found = orders.LastOrDefault(o => {|#0:o.Customer|}.Name != null);"
        );

    [Fact]
    public async Task LookalikeFirstOrDefault_OnUnrelatedHelper_StaysQuiet()
    {
        var test =
            Usings
            + @"
namespace LeftoverLooks
{
    public static class QueryLooks
    {
        public static T FirstOrDefault<T>(
            System.Collections.Generic.IEnumerable<T> source,
            System.Func<T, bool> predicate
        ) => default;
    }
}

class Program
{
    void Main()
    {
        var db = new MyDbContext();
        var orders = db.Orders.ToList();
        var found = LeftoverLooks.QueryLooks.FirstOrDefault(
            orders,
            o => o.Customer.Name != null
        );
    }
}
"
            + MockNamespace;

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
}
