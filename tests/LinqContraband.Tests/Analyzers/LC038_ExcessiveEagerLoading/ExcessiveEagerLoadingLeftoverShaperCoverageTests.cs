using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC038_ExcessiveEagerLoading.ExcessiveEagerLoadingAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC038_ExcessiveEagerLoading;

/// <summary>
/// Leftover LC038 transparent query shapers and a <c>DbSet</c> field the shipped
/// <c>Where</c>/<c>OrderBy</c>/<c>Take</c>/<c>AsNoTracking</c>/<c>Set</c>
/// fixtures do not isolate. Dropping one leftover name or the field-root arm
/// FNs only that pin. <c>ThenBy</c> sits after <c>OrderBy</c>; dropping
/// <c>OrderBy</c> also FNs the ThenBy pins and the shipped
/// <c>FilteredQueryBeforeIncludeChain</c> row. A leftover lookalike
/// <c>Skip</c> stays quiet through the <c>System.Linq.Queryable</c> gate.
/// <c>SkipLast</c>/<c>TakeLast</c>/<c>Distinct</c>/<c>Reverse</c> stay
/// unpinned (current FNs). Does not restage leftover Include/ThenInclude
/// or leftover EF option names already isolated as a group.
/// </summary>
public partial class ExcessiveEagerLoadingTests
{
    [Fact]
    public Task LeftoverSkip_Reports() =>
        VerifyLeftoverShaper(".Skip(1)");

    [Fact]
    public Task LeftoverOrderByDescending_Reports() =>
        VerifyLeftoverShaper(".OrderByDescending(p => p.Id)");

    [Fact]
    public Task LeftoverThenBy_Reports() =>
        VerifyLeftoverShaper(".OrderBy(p => p.Id).ThenBy(p => p.Id)");

    [Fact]
    public Task LeftoverThenByDescending_Reports() =>
        VerifyLeftoverShaper(".OrderBy(p => p.Id).ThenByDescending(p => p.Id)");

    [Fact]
    public async Task LeftoverDbSetField_Reports()
    {
        var test = EFCoreMock + Types + @"

class Program
{
    void Run(LeftoverFieldContext db)
    {
        var parents = {|LC038:db.Parents
            .Include(p => p.Child1)
            .Include(p => p.Child2)
            .Include(p => p.Child3)
            .Include(p => p.Child4)|}
            .ToList();
    }
}

class LeftoverFieldContext : Microsoft.EntityFrameworkCore.DbContext
{
    public Microsoft.EntityFrameworkCore.DbSet<TestApp.Parent> Parents;
}
";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task LookalikeSkip_OnUnrelatedHelper_StaysQuiet()
    {
        var test = EFCoreMock + Types + @"

namespace LeftoverLooks
{
    public static class QueryLooks
    {
        public static System.Linq.IQueryable<T> Skip<T>(System.Linq.IQueryable<T> source, int count) => source;
    }
}

class Program
{
    void Run(TestApp.AppDbContext db)
    {
        var parents = LeftoverLooks.QueryLooks.Skip(db.Parents, 1)
            .Include(p => p.Child1)
            .Include(p => p.Child2)
            .Include(p => p.Child3)
            .Include(p => p.Child4)
            .ToList();
    }
}
";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    private static Task VerifyLeftoverShaper(string chain) =>
        VerifyCS.VerifyAnalyzerAsync(EFCoreMock + Types + @"

class Program
{
    void Run(TestApp.AppDbContext db)
    {
        var parents = {|LC038:db.Parents
            " + chain + @"
            .Include(p => p.Child1)
            .Include(p => p.Child2)
            .Include(p => p.Child3)
            .Include(p => p.Child4)|}
            .ToList();
    }
}");
}
