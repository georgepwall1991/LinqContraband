using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<LinqContraband.Analyzers.LC045_MissingInclude.MissingIncludeAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC045_MissingInclude;

/// <summary>
/// Leftover LC045 <c>IsSequenceCopy</c> <c>Enumerable.ToArray</c> the shipped
/// <c>orders.ToArray()</c> fixtures do not isolate. Those bind to
/// <c>List&lt;T&gt;.ToArray()</c>, the instance arm. Dropping leftover
/// <c>ToArray</c> from the <c>Enumerable</c> name list FNs only
/// <see cref="LeftoverEnumerableToArrayCopy_Reports"/> and
/// <see cref="LeftoverEnumerableToArrayNavigationCopy_Reports"/>; the shipped
/// <c>orders.ToArray()</c> and <c>order.Items.ToArray()</c> copies stay green,
/// as does leftover <c>ToList</c> (<c>List&lt;T&gt;</c> has no instance
/// <c>ToList</c>). A leftover lookalike <c>ToArray</c> stays quiet through
/// the <c>System.Linq.Enumerable</c> containing-type gate. Call it statically;
/// an extension would bind to <c>Enumerable</c>. Does not restage leftover
/// <c>ToHashSet</c> sequence-copy pins owned by draft #792.
/// </summary>
public partial class MissingIncludeEdgeCasesTests
{
    [Fact]
    public Task LeftoverEnumerableToArrayCopy_Reports() =>
        VerifyOriginFlowAsync(
            @"
    void Main()
    {
        var db = new MyDbContext();
        var orders = db.Orders.ToList();
        foreach (var order in Enumerable.ToArray(orders))
        {
            Console.WriteLine({|#0:order.Customer|}.Name);
        }
    }
",
            Diagnostic(0, "Customer", "Order")
        );

    [Fact]
    public Task LeftoverEnumerableToArrayNavigationCopy_Reports() =>
        VerifyOriginFlowAsync(
            @"
    void Main()
    {
        var db = new MyDbContext();
        var orders = db.Orders.Include(o => o.Items).ToList();
        foreach (var order in orders)
        {
            foreach (var item in Enumerable.ToArray(order.Items))
            {
                Console.WriteLine({|#0:item.Product|}.Name);
            }
        }
    }
",
            Diagnostic(0, "Items.Product", "Order")
        );

    [Fact]
    public async Task LookalikeToArray_OnUnrelatedCollection_StaysQuiet()
    {
        var test =
            Usings
            + @"
namespace LeftoverLooks
{
    public static class QueryLooks
    {
        public static T[] ToArray<T>(System.Collections.Generic.IEnumerable<T> source) =>
            System.Linq.Enumerable.ToArray(source);
    }
}

class Program
{
    void Main()
    {
        var db = new MyDbContext();
        var orders = db.Orders.ToList();
        foreach (var order in LeftoverLooks.QueryLooks.ToArray(orders))
        {
            Console.WriteLine(order.Customer.Name);
        }
    }
}
"
            + MockNamespace;

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
}
