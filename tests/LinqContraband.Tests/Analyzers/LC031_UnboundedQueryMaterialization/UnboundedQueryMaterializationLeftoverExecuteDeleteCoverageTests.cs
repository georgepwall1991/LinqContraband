using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC031_UnboundedQueryMaterialization.UnboundedQueryMaterializationAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC031_UnboundedQueryMaterialization;

/// <summary>
/// Leftover LC031 keyed-group exclusion names the shipped
/// <c>ExecuteUpdate</c>/<c>ExecuteUpdateAsync</c> fixtures do not isolate.
/// <c>ExecuteDelete</c> sits beside <c>ExecuteUpdate</c> in
/// <c>ReadsOnlyKeyAndAggregates</c>, but no fixture marked <c>{|LC031|}</c>
/// on a keyed-group <c>ExecuteDelete</c>. Dropping leftover
/// <c>ExecuteDelete</c> from that exclusion treats the call as a bounding
/// aggregate and FNs only
/// <see cref="LeftoverExecuteDelete_KeyedGroup_StillReports"/>; leftover
/// <c>ExecuteDeleteAsync</c> and shipped <c>ExecuteUpdate</c> stay green.
/// A leftover lookalike <c>ExecuteDelete</c> on an in-memory
/// <c>AsQueryable()</c> grouping stays quiet through the EF-backed source
/// walk. Does not restage leftover
/// materializer, bounding, or keyed-group aggregate pins already in
/// <c>UnboundedQueryMaterializationCoverageTests</c>.
/// </summary>
public sealed partial class UnboundedQueryMaterializationCoverageTests
{
    [Fact]
    public Task LeftoverExecuteDelete_KeyedGroup_StillReports() =>
        VerifyAsync("return {|LC031:db.Users.Where(u => ids.Contains(u.TeamId)).GroupBy(u => u.TeamId).Select(g => g.ExecuteDelete()).ToList()|};");

    [Fact]
    public Task LeftoverExecuteDeleteAsync_KeyedGroup_StillReports() =>
        VerifyAsync("return {|LC031:db.Users.Where(u => ids.Contains(u.TeamId)).GroupBy(u => u.TeamId).Select(g => g.ExecuteDeleteAsync()).ToList()|};");

    [Fact]
    public async Task LookalikeExecuteDelete_OnInMemoryAsQueryable_StaysQuiet()
    {
        var lookalike = @"
namespace LeftoverLooks
{
    public static class QueryLooks
    {
        public static int ExecuteDelete<TKey, T>(System.Linq.IGrouping<TKey, T> source) => 0;
    }
}
";

        await VerifyCS.VerifyAnalyzerAsync(
            Program(
                "var users = new List<User>(); return users.AsQueryable().Where(u => ids.Contains(u.TeamId)).GroupBy(u => u.TeamId).Select(g => LeftoverLooks.QueryLooks.ExecuteDelete(g)).ToList();")
            + lookalike);
    }
}
