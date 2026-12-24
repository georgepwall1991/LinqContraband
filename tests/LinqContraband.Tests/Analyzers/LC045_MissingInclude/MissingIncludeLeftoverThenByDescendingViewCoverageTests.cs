using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<LinqContraband.Analyzers.LC045_MissingInclude.MissingIncludeAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC045_MissingInclude;

/// <summary>
/// Leftover LC045 <c>ThenByDescending</c> as an element-preserving in-memory
/// collection view. The shipped foreach-view theory isolates <c>ThenBy</c>,
/// not <c>ThenByDescending</c>. Dropping leftover <c>ThenByDescending</c>
/// from <c>ElementPreservingOperatorNames</c> FNs only
/// <see cref="LeftoverThenByDescending_ForeachView_Reports"/>; the shipped
/// <c>orders.OrderBy(...).ThenBy(...)</c> view, leftover query-root
/// <c>ThenByDescending</c> on <c>ShapePreservingQueryableOperators</c>, and
/// leftover <c>ThenByDescending</c> ordering callbacks stay green. A leftover
/// lookalike <c>ThenByDescending</c> on an unrelated type stays quiet through
/// the <c>System.Linq.Enumerable</c> containing-type gate. Does not restage
/// leftover collection-mutator, preload-wrap, sequence-copy,
/// Enumerable.ToArray, collection-callback, or MinBy files.
/// </summary>
public partial class MissingIncludeEdgeCasesTests
{
    private static string LeftoverThenByDescendingLookalikeWrap(string body)
    {
        return Usings
            + body
            + MockNamespace
            + @"
namespace LeftoverLooks
{
    public static class QueryLooks
    {
        public static System.Collections.Generic.IEnumerable<TSource> ThenByDescending<TSource, TKey>(
            System.Collections.Generic.List<TSource> source,
            System.Func<TSource, TKey> keySelector) => source;
    }
}
";
    }

    [Fact]
    public Task LeftoverThenByDescending_ForeachView_Reports() =>
        VerifyOriginFlowAsync(
            @"
    void Main()
    {
        var db = new MyDbContext();
        var orders = db.Orders.ToList();
        foreach (var order in orders.OrderBy(o => o.Id).ThenByDescending(o => o.Status))
        {
            Console.WriteLine({|#0:order.Customer|}.Name);
        }
    }
",
            Diagnostic(0, "Customer", "Order")
        );

    [Fact]
    public async Task LookalikeThenByDescending_OnUnrelatedSequence_StaysQuiet()
    {
        var test = LeftoverThenByDescendingLookalikeWrap(
            @"
class Program
{
    void Main()
    {
        var db = new MyDbContext();
        var orders = db.Orders.ToList();
        foreach (var order in LeftoverLooks.QueryLooks.ThenByDescending(orders, o => o.Status))
        {
            Console.WriteLine(order.Customer.Name);
        }
    }
}
"
        );

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
}
