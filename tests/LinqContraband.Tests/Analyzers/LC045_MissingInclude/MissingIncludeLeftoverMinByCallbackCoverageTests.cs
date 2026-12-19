using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<LinqContraband.Analyzers.LC045_MissingInclude.MissingIncludeAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC045_MissingInclude;

/// <summary>
/// Leftover LC045 <c>MinBy</c>/<c>MaxBy</c> collection-callback names in
/// <c>TryGetSupportedCollectionCallbackValue</c> that the shipped
/// <c>MinBy</c>/<c>MaxBy</c> extraction fixtures do not isolate. The
/// extraction pin reads a navigation on the chosen entity after
/// <c>orders.MinBy(x => x.Id)</c>; this leftover pin reports a navigation
/// read inside the key selector. Dropping leftover <c>MinBy</c> FNs only
/// <see cref="LeftoverMinBy_CallbackReadsMissingNavigation_Reports"/>;
/// leftover <c>MaxBy</c>, the lookalike, and shipped
/// <c>TestCrime_KeyBasedElementExtraction_Reports</c> stay green. A leftover
/// lookalike <c>MinBy</c> stays quiet through the
/// <c>System.Linq.Enumerable</c> containing-type gate. Does not restage
/// leftover <c>FirstOrDefault</c> collection-callback pins owned by draft
/// #795 or leftover <c>ToHashSet</c> sequence-copy pins owned by draft #792.
/// </summary>
public partial class MissingIncludeEdgeCasesTests
{
    private static Task VerifyLeftoverMinByCallbackReportsAsync(string statement) =>
        VerifyOnNet80Async(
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
    public Task LeftoverMinBy_CallbackReadsMissingNavigation_Reports() =>
        VerifyLeftoverMinByCallbackReportsAsync(
            "var cheapest = orders.MinBy(o => {|#0:o.Customer|}.Rating);"
        );

    [Fact]
    public Task LeftoverMaxBy_CallbackReadsMissingNavigation_Reports() =>
        VerifyLeftoverMinByCallbackReportsAsync(
            "var dearest = orders.MaxBy(o => {|#0:o.Customer|}.Rating);"
        );

    [Fact]
    public async Task LookalikeMinBy_OnUnrelatedHelper_StaysQuiet()
    {
        var test =
            Usings
            + @"
namespace LeftoverLooks
{
    public static class QueryLooks
    {
        public static T MinBy<T, TKey>(
            System.Collections.Generic.IEnumerable<T> source,
            System.Func<T, TKey> keySelector
        ) => default;
    }
}

class Program
{
    void Main()
    {
        var db = new MyDbContext();
        var orders = db.Orders.ToList();
        var cheapest = LeftoverLooks.QueryLooks.MinBy(
            orders,
            o => o.Customer.Rating
        );
    }
}
"
            + MockNamespace;

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
}
