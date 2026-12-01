using CodeFixTest = Microsoft.CodeAnalysis.CSharp.Testing.CSharpCodeFixTest<
    LinqContraband.Analyzers.LC050_OrderByBeforeDistinct.OrderByBeforeDistinctAnalyzer,
    LinqContraband.Analyzers.LC050_OrderByBeforeDistinct.OrderByBeforeDistinctFixer,
    Microsoft.CodeAnalysis.Testing.Verifiers.XUnitVerifier>;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC050_OrderByBeforeDistinct.OrderByBeforeDistinctAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC050_OrderByBeforeDistinct;

/// <summary>
/// Leftover LC050 walk and fixer names the shipped fixtures do not isolate.
/// <c>OrderBy</c>, <c>OrderByDescending</c>, <c>ThenBy</c>, <c>Where</c>,
/// <c>Select</c>, <c>AsNoTracking</c> and <c>TagWith</c> already sit between a
/// sort and <c>Distinct</c>. Dropping a leftover pass-through name from
/// <c>IsEfPassThrough</c> or <c>ThenByDescending</c> from the Queryable walk
/// FNs only that pin; the shipped <c>OrderByThenDistinct</c> and
/// <c>PassThroughOperatorsBetween</c> fixtures stay green. A leftover
/// lookalike <c>AsTracking</c> stays quiet through the containing-namespace
/// gate. Extra <c>ThenInclude</c> on <c>IQueryable</c> lives in this file so
/// that pin does not depend on <c>Include</c>. <c>Skip</c>/<c>Take</c> stay
/// documented non-goals.
/// </summary>
public partial class OrderByBeforeDistinctTests
{
    private const string LeftoverThenIncludeOnQueryable = @"
        public static IQueryable<TEntity> ThenInclude<TEntity, TProperty>(this IQueryable<TEntity> source, Expression<Func<TEntity, TProperty>> navigation) where TEntity : class => source;";

    private const string LeftoverLookalike = @"
namespace LeftoverLinq
{
    public static class LeftoverPassThroughExtensions
    {
        public static System.Linq.IQueryable<T> AsTracking<T>(this System.Linq.IQueryable<T> source) => source;
    }
}
";

    private static string WrapThenInclude(string body)
    {
        return Wrap(body).Replace(
            "        public static IIncludableQueryable<TEntity, TProperty> ThenInclude<TEntity, TPreviousProperty, TProperty>(this IIncludableQueryable<TEntity, TPreviousProperty> source, Expression<Func<TPreviousProperty, TProperty>> navigationPropertyPath) where TEntity : class => new IncludableQueryable<TEntity, TProperty>();",
            "        public static IIncludableQueryable<TEntity, TProperty> ThenInclude<TEntity, TPreviousProperty, TProperty>(this IIncludableQueryable<TEntity, TPreviousProperty> source, Expression<Func<TPreviousProperty, TProperty>> navigationPropertyPath) where TEntity : class => new IncludableQueryable<TEntity, TProperty>();" +
            LeftoverThenIncludeOnQueryable);
    }

    private static Task VerifyLeftoverPassThroughAsync(string operatorCall)
    {
        return VerifyCS.VerifyAnalyzerAsync(Wrap($@"
            var result = db.Orders.OrderBy(o => o.PlacedAt).{operatorCall}.{{|LC050:Distinct|}}().ToList();"));
    }

    [Fact]
    public Task LeftoverThenByDescending_Reports() =>
        VerifyLeftoverPassThroughAsync("ThenByDescending(o => o.Id)");

    [Fact]
    public Task LeftoverAsNoTrackingWithIdentityResolution_Reports() =>
        VerifyLeftoverPassThroughAsync("AsNoTrackingWithIdentityResolution()");

    [Fact]
    public Task LeftoverAsTracking_Reports() =>
        VerifyLeftoverPassThroughAsync("AsTracking()");

    [Fact]
    public Task LeftoverTagWithCallSite_Reports() =>
        VerifyLeftoverPassThroughAsync("TagWithCallSite()");

    [Fact]
    public Task LeftoverIgnoreQueryFilters_Reports() =>
        VerifyLeftoverPassThroughAsync("IgnoreQueryFilters()");

    [Fact]
    public Task LeftoverIgnoreAutoIncludes_Reports() =>
        VerifyLeftoverPassThroughAsync("IgnoreAutoIncludes()");

    [Fact]
    public Task LeftoverInclude_Reports() =>
        VerifyLeftoverPassThroughAsync("Include(o => o.Customer)");

    [Fact]
    public async Task LeftoverThenInclude_Reports()
    {
        // ThenInclude is an IsEfPassThrough name of its own. The leftover
        // IQueryable mock binds without Include, so dropping Include leaves
        // this pin green.
        await VerifyCS.VerifyAnalyzerAsync(WrapThenInclude(@"
            var result = db.Orders.OrderBy(o => o.PlacedAt).ThenInclude(o => o.Customer).{|LC050:Distinct|}().ToList();"));
    }

    [Fact]
    public Task LeftoverAsSplitQuery_Reports() =>
        VerifyLeftoverPassThroughAsync("AsSplitQuery()");

    [Fact]
    public Task LeftoverAsSingleQuery_Reports() =>
        VerifyLeftoverPassThroughAsync("AsSingleQuery()");

    [Fact]
    public async Task LookalikeAsTracking_OnUnrelatedQueryable_StaysQuiet()
    {
        await VerifyCS.VerifyAnalyzerAsync(Wrap(@"
            var result = LeftoverLinq.LeftoverPassThroughExtensions.AsTracking(db.Orders.OrderBy(o => o.PlacedAt)).Distinct().ToList();") + LeftoverLookalike);
    }

    [Fact]
    public async Task LeftoverThenByDescending_MovesWithSortChain()
    {
        await new CodeFixTest
        {
            TestCode = Wrap(@"
            var result = db.Orders.OrderBy(o => o.PlacedAt).ThenByDescending(o => o.Id).{|LC050:Distinct|}().ToList();"),
            FixedCode = Wrap(@"
            var result = db.Orders.Distinct().OrderBy(o => o.PlacedAt).ThenByDescending(o => o.Id).ToList();")
        }.RunAsync();
    }
}
