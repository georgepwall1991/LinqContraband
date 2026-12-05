using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC008_SyncBlocker.SyncBlockerAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC008_SyncBlocker;

/// <summary>
/// Leftover LC008 <c>SyncToAsyncMap</c> names the shipped
/// <c>ToList</c>/<c>ToArray</c>/<c>Count</c>/<c>First</c>/<c>FirstOrDefault</c>/
/// <c>SaveChanges</c>/<c>Find</c> fixtures do not isolate. Dropping leftover
/// <c>Last</c> fails only that pin; the shipped <c>ToList</c> crime stays green.
/// The same holds for leftover <c>ToDictionary</c>/<c>ToHashSet</c>, the
/// leftover <c>Single</c>/<c>Last</c> families, leftover aggregates, leftover
/// <c>LongCount</c>/<c>Any</c>/<c>All</c>, and leftover
/// <c>ExecuteUpdate</c>/<c>ExecuteDelete</c>. A lookalike leftover name on an
/// unrelated <c>IQueryable</c> helper still reports (name-only gate) so a later
/// edit that requires an EF-declared method is visible. In-memory
/// <c>Count</c>/<c>ToList</c> stay quiet in the shipped AsQueryable fixtures.
/// </summary>
public sealed class SyncBlockerLeftoverTerminalCoverageTests
{
    private static string LeftoverMockNamespace =>
        SyncBlockerEdgeCasesTests.MockNamespace.Replace(
            "        public static Task<T> FirstAsync<T>(this IQueryable<T> source) => Task.FromResult<T>(default);",
            @"        public static Task<T> FirstAsync<T>(this IQueryable<T> source) => Task.FromResult<T>(default);
        public static int ExecuteUpdate<T>(this IQueryable<T> source, object updates) => 0;
        public static int ExecuteDelete<T>(this IQueryable<T> source) => 0;
        public static System.Collections.Generic.HashSet<T> ToHashSet<T>(this IQueryable<T> source) => null;");

    private static string LeftoverProgram(string body) =>
        SyncBlockerEdgeCasesTests.Usings + @"
class Program
{
    async Task Run()
    {
        var db = new MyDbContext();
        " + body + @"
        await Task.Delay(1);
    }
}
" + LeftoverMockNamespace;

    private static Task VerifyLeftoverAsync(string body) =>
        VerifyCS.VerifyAnalyzerAsync(LeftoverProgram(body));

    [Fact]
    public Task LeftoverToDictionary_Reports() =>
        VerifyLeftoverAsync(@"var users = {|LC008:db.Users.ToDictionary(u => u.Id)|};");

    [Fact]
    public Task LeftoverToHashSet_Reports() =>
        VerifyLeftoverAsync(@"var users = {|LC008:db.Users.ToHashSet()|};");

    [Fact]
    public Task LeftoverSingle_Reports() =>
        VerifyLeftoverAsync(@"var user = {|LC008:db.Users.Single()|};");

    [Fact]
    public Task LeftoverSingleOrDefault_Reports() =>
        VerifyLeftoverAsync(@"var user = {|LC008:db.Users.SingleOrDefault()|};");

    [Fact]
    public Task LeftoverLast_Reports() =>
        VerifyLeftoverAsync(@"var user = {|LC008:db.Users.Last()|};");

    [Fact]
    public Task LeftoverLastOrDefault_Reports() =>
        VerifyLeftoverAsync(@"var user = {|LC008:db.Users.LastOrDefault()|};");

    [Fact]
    public Task LeftoverLongCount_Reports() =>
        VerifyLeftoverAsync(@"var n = {|LC008:db.Users.LongCount()|};");

    [Fact]
    public Task LeftoverAny_Reports() =>
        VerifyLeftoverAsync(@"var any = {|LC008:db.Users.Any()|};");

    [Fact]
    public Task LeftoverAll_Reports() =>
        VerifyLeftoverAsync(@"var all = {|LC008:db.Users.All(u => u.Id > 0)|};");

    [Fact]
    public Task LeftoverMin_Reports() =>
        VerifyLeftoverAsync(@"var min = {|LC008:db.Users.Min(u => u.Id)|};");

    [Fact]
    public Task LeftoverMax_Reports() =>
        VerifyLeftoverAsync(@"var max = {|LC008:db.Users.Max(u => u.Id)|};");

    [Fact]
    public Task LeftoverSum_Reports() =>
        VerifyLeftoverAsync(@"var sum = {|LC008:db.Users.Sum(u => u.Id)|};");

    [Fact]
    public Task LeftoverAverage_Reports() =>
        VerifyLeftoverAsync(@"var avg = {|LC008:db.Users.Average(u => u.Id)|};");

    [Fact]
    public Task LeftoverExecuteUpdate_Reports() =>
        VerifyLeftoverAsync(@"{|LC008:db.Users.ExecuteUpdate(null)|};");

    [Fact]
    public Task LeftoverExecuteDelete_Reports() =>
        VerifyLeftoverAsync(@"{|LC008:db.Users.ExecuteDelete()|};");

    [Fact]
    public Task LookalikeLast_OnUnrelatedQueryable_StillReports() =>
        VerifyCS.VerifyAnalyzerAsync(
            SyncBlockerEdgeCasesTests.Usings + @"
namespace OtherOrm
{
    public static class QueryExtensions
    {
        public static T Last<T>(this IQueryable<T> source) => default;
    }
}

class Program
{
    async Task Run()
    {
        var db = new MyDbContext();
        var user = {|LC008:OtherOrm.QueryExtensions.Last(db.Users)|};
        await Task.Delay(1);
    }
}
" + LeftoverMockNamespace);
}
