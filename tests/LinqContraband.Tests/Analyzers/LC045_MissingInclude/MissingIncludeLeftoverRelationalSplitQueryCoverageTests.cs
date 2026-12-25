using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC045_MissingInclude.MissingIncludeAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC045_MissingInclude;

/// <summary>
/// Leftover LC045 <c>RelationalQueryableExtensions</c> <c>AsSplitQuery</c> /
/// <c>AsSingleQuery</c> arms that the shipped
/// <c>TestCrime_SplitQueryWithoutInclude</c> /
/// <c>TestCrime_SingleQueryWithoutInclude</c> fixtures do not isolate: those
/// bind to <c>EntityFrameworkQueryableExtensions</c>. Real EF Core declares
/// both methods on <c>RelationalQueryableExtensions</c>, so dropping the
/// relational arm FNs production queries while the shipped EF-extension
/// crimes stay green. This file strips the EF-extension overloads from the
/// shared mock so fluent <c>.AsSplitQuery()</c> binds to the relational type.
/// A leftover lookalike <c>AsSplitQuery</c> stays quiet through the
/// <c>Microsoft.EntityFrameworkCore.RelationalQueryableExtensions</c> type
/// gate. Does not restage leftover collection-mutator, preload-wrap,
/// sequence-copy, grouping-callback, or ThenByDescending view files.
/// </summary>
public partial class MissingIncludeEdgeCasesTests
{
    private static string LeftoverRelationalSplitQueryMock =>
        MockNamespace.Replace(
            "        public static IQueryable<T> AsSplitQuery<T>(this IQueryable<T> source) => source;\n        public static IQueryable<T> AsSingleQuery<T>(this IQueryable<T> source) => source;\n",
            string.Empty
        )
        + @"
namespace Microsoft.EntityFrameworkCore
{
    public static class RelationalQueryableExtensions
    {
        public static IQueryable<T> AsSplitQuery<T>(this IQueryable<T> source) => source;
        public static IQueryable<T> AsSingleQuery<T>(this IQueryable<T> source) => source;
    }
}
";

    private static Task VerifyLeftoverRelationalSplitQueryAsync(
        string query,
        params DiagnosticResult[] expected
    )
    {
        var test =
            Usings
            + @"
class Program
{
    void Main()
    {
        var db = new MyDbContext();
        var orders = "
            + query
            + @".ToList();
        foreach (var o in orders)
        {
            Console.WriteLine({|#0:o.Customer|}.Name);
        }
    }
}
"
            + LeftoverRelationalSplitQueryMock;

        return VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public Task LeftoverRelationalAsSplitQuery_Reports() =>
        VerifyLeftoverRelationalSplitQueryAsync(
            "db.Orders.AsSplitQuery()",
            Diagnostic(0, "Customer", "Order")
        );

    [Fact]
    public Task LeftoverRelationalAsSingleQuery_Reports() =>
        VerifyLeftoverRelationalSplitQueryAsync(
            "db.Orders.AsSingleQuery()",
            Diagnostic(0, "Customer", "Order")
        );

    [Fact]
    public async Task LookalikeAsSplitQuery_OnUnrelatedHelper_StaysQuiet()
    {
        var test =
            Usings
            + @"
namespace LeftoverLooks
{
    public static class QueryLooks
    {
        public static System.Linq.IQueryable<T> AsSplitQuery<T>(System.Linq.IQueryable<T> source) => source;
    }
}

class Program
{
    void Main()
    {
        var db = new MyDbContext();
        var orders = LeftoverLooks.QueryLooks.AsSplitQuery(db.Orders).ToList();
        foreach (var o in orders)
        {
            Console.WriteLine(o.Customer.Name);
        }
    }
}
"
            + LeftoverRelationalSplitQueryMock;

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
}
