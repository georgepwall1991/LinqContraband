using CodeFixTest = Microsoft.CodeAnalysis.CSharp.Testing.CSharpCodeFixTest<
    LinqContraband.Analyzers.LC006_CartesianExplosion.CartesianExplosionAnalyzer,
    LinqContraband.Analyzers.LC006_CartesianExplosion.CartesianExplosionFixer,
    Microsoft.CodeAnalysis.Testing.Verifiers.XUnitVerifier>;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC006_CartesianExplosion.CartesianExplosionAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC006_CartesianExplosion;

/// <summary>
/// Leftover <c>IncludePathParser.FilteredIncludeMethods</c> names the shipped
/// LC006 <c>Where</c>+<c>OrderBy</c> filtered-sibling fixture does not isolate.
/// Dropping leftover <c>OrderByDescending</c> FNs only
/// <see cref="LeftoverOrderByDescending_Reports"/> (and its fix pin);
/// dropping leftover <c>Skip</c> FNs only <see cref="LeftoverSkip_Reports"/>;
/// dropping leftover <c>Take</c> FNs only <see cref="LeftoverTake_Reports"/>.
/// The shipped <c>TestCrime_FilteredSiblingCollectionIncludes</c> fixture stays
/// green. <c>ThenBy</c>/<c>ThenByDescending</c> sit after <c>OrderBy</c>;
/// dropping <c>OrderBy</c> also FNs those leftover pins and the shipped
/// Where+OrderBy fixture. Lookalike helpers that share a leftover name still
/// report (name-only gate) and are not locked as quiet.
/// </summary>
public partial class CartesianExplosionTests
{
    private static string WrapLeftoverFilteredSibling(string ordersFilter)
    {
        return Usings + @"
class Program
{
    void Main()
    {
        var db = new DbContext();
        var query = {|LC006:db.Users.Include(u => u.Orders" + ordersFilter + @").Include(u => u.Roles)|}.ToList();
    }
}
" + MockNamespace;
    }

    [Fact]
    public Task LeftoverOrderByDescending_Reports() =>
        VerifyCS.VerifyAnalyzerAsync(WrapLeftoverFilteredSibling(".OrderByDescending(o => o.Id)"));

    [Fact]
    public Task LeftoverThenBy_Reports() =>
        VerifyCS.VerifyAnalyzerAsync(
            WrapLeftoverFilteredSibling(".OrderBy(o => o.Id).ThenBy(o => o.Id)"));

    [Fact]
    public Task LeftoverThenByDescending_Reports() =>
        VerifyCS.VerifyAnalyzerAsync(
            WrapLeftoverFilteredSibling(".OrderBy(o => o.Id).ThenByDescending(o => o.Id)"));

    [Fact]
    public Task LeftoverSkip_Reports() =>
        VerifyCS.VerifyAnalyzerAsync(WrapLeftoverFilteredSibling(".Skip(1)"));

    [Fact]
    public Task LeftoverTake_Reports() =>
        VerifyCS.VerifyAnalyzerAsync(WrapLeftoverFilteredSibling(".Take(5)"));

    [Fact]
    public async Task LeftoverOrderByDescending_GetsAFix()
    {
        await new CodeFixTest
        {
            TestCode = WrapLeftoverFilteredSibling(".OrderByDescending(o => o.Id)"),
            FixedCode = Usings + @"
class Program
{
    void Main()
    {
        var db = new DbContext();
        var query = db.Users.AsSplitQuery().Include(u => u.Orders.OrderByDescending(o => o.Id)).Include(u => u.Roles).ToList();
    }
}
" + MockNamespace
        }.RunAsync();
    }
}
