using LinqContraband.Analyzers.LC045_MissingInclude;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace LinqContraband.Tests.Analyzers.LC045_MissingInclude;

/// <summary>
/// Leftover LC045 <c>IsSequenceCopy</c> <c>ToHashSet</c> the shipped
/// <c>orders.ToList()</c>/<c>orders.ToArray()</c> and
/// <c>order.Items.ToList()</c>/<c>order.Items.ToArray()</c> copy fixtures do
/// not isolate. <c>List&lt;T&gt;</c> has no <c>ToHashSet</c>, so
/// <c>orders.ToHashSet()</c> binds to <c>Enumerable.ToHashSet</c>. Dropping
/// leftover <c>ToHashSet</c> from the copy proof FNs only these leftover
/// pins; the shipped <c>ToList</c>/<c>ToArray</c> copies and the query-root
/// <c>ToHashSet</c> materializer stay green. A leftover lookalike
/// <c>ToHashSet</c> on an unrelated bag stays quiet so a later edit that
/// treats every matching name as a copy of the materialized collection is
/// visible. <c>ToHashSet</c> is a .NET Standard 2.1 Enumerable method; the
/// default VerifyCS references do not declare it, so these pins run on
/// Net80.
/// </summary>
public partial class MissingIncludeEdgeCasesTests
{
    private static async Task VerifyLeftoverCopyOnNet80Async(
        string programBody,
        params DiagnosticResult[] expected)
    {
        var test = new CSharpAnalyzerTest<MissingIncludeAnalyzer, DefaultVerifier>
        {
            TestCode = Usings
                + @"
class Program
{
"
                + programBody
                + @"
}
"
                + MockNamespace,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };

        foreach (var diagnostic in expected)
            test.ExpectedDiagnostics.Add(diagnostic);

        await test.RunAsync();
    }

    [Fact]
    public Task LeftoverToHashSetCopy_Reports() =>
        VerifyLeftoverCopyOnNet80Async(
            @"
    void Main()
    {
        var db = new MyDbContext();
        var orders = db.Orders.ToList();
        foreach (var order in orders.ToHashSet())
        {
            Console.WriteLine({|#0:order.Customer|}.Name);
        }
    }
",
            Diagnostic(0, "Customer", "Order"));

    [Fact]
    public Task LeftoverToHashSetNavigationCopy_Reports() =>
        VerifyLeftoverCopyOnNet80Async(
            @"
    void Main()
    {
        var db = new MyDbContext();
        var orders = db.Orders.Include(o => o.Items).ToList();
        foreach (var order in orders)
        {
            foreach (var item in order.Items.ToHashSet())
            {
                Console.WriteLine({|#0:item.Product|}.Name);
            }
        }
    }
",
            Diagnostic(0, "Items.Product", "Order"));

    [Fact]
    public Task LookalikeToHashSet_OnUnrelatedCollection_StaysQuiet() =>
        VerifyLeftoverCopyOnNet80Async(
            @"
    void Main()
    {
        var db = new MyDbContext();
        var orders = db.Orders.ToList();
        var other = new LeftoverBag<Order>();
        foreach (var order in other.ToHashSet())
        {
            Console.WriteLine(order.Customer.Name);
        }
    }

    private sealed class LeftoverBag<T>
    {
        public HashSet<T> ToHashSet() => new HashSet<T>();
    }
");
}
