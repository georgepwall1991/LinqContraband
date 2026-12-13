using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC007_NPlusOneLooper.NPlusOneLooperAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC007_NPlusOneLooper;

/// <summary>
/// Leftover LC007 <c>SetBasedExecutorMethods</c> name the shipped
/// <c>ExecuteDelete</c> crime and leftover <c>ExecuteUpdate</c>/
/// <c>ExecuteUpdateAsync</c> fixtures do not isolate.
/// Dropping leftover <c>ExecuteDeleteAsync</c> fails only these pins; the
/// shipped <c>ExecuteDelete</c> while-loop crime stays green, and the drain
/// <c>ExecuteDeleteAsync</c> quiet fixtures stay quiet either way (drain
/// detection, not the leftover name). A lookalike leftover name on a proven
/// EF receiver still reports (name-only gate) so a later edit that requires
/// an EF-declared method is visible. Does not restage leftover mediator,
/// leftover terminal, leftover per-element operator, leftover load-once wrap,
/// leftover filtered-include, leftover LC044 reattach, leftover LC061
/// <c>System.Lazy</c>2, leftover LC033 source constructor or leftover LC022
/// async materializer files.
/// </summary>
public partial class NPlusOneLooperTests
{
    private const string LeftoverExecuteDeleteAsyncMocks = @"
namespace OtherOrm
{
    public static class DeleteExtensions
    {
        public static Task<int> ExecuteDeleteAsync<T>(this IQueryable<T> source) => Task.FromResult(0);
    }
}
";

    private static string LeftoverExecuteDeleteAsyncProgram(string body) =>
        LoopProgram(body) + LeftoverExecuteDeleteAsyncMocks;

    private static Task VerifyLeftoverExecuteDeleteAsyncAsync(string body) =>
        VerifyCS.VerifyAnalyzerAsync(LeftoverExecuteDeleteAsyncProgram(body));

    [Fact]
    public Task LeftoverExecuteDeleteAsync_Reports() =>
        VerifyLeftoverExecuteDeleteAsyncAsync(@"foreach (var id in ids)
        {
            await {|LC007:db.Users.Where(u => u.Id == id).ExecuteDeleteAsync()|};
        }");

    [Fact]
    public Task LeftoverExecuteDeleteAsync_InForLoop_Reports() =>
        VerifyLeftoverExecuteDeleteAsyncAsync(@"for (var i = 0; i < ids.Length; i++)
        {
            await {|LC007:db.Users.Where(u => u.Id == ids[i]).ExecuteDeleteAsync()|};
        }");

    [Fact]
    public Task LeftoverExecuteDeleteAsync_InPerElementSelect_Reports() =>
        VerifyLeftoverExecuteDeleteAsyncAsync(@"_ = ids.Select(id => {|LC007:db.Users.Where(u => u.Id == id).ExecuteDeleteAsync()|});");

    [Fact]
    public Task LookalikeExecuteDeleteAsync_OnEfReceiver_StillReports() =>
        VerifyLeftoverExecuteDeleteAsyncAsync(@"foreach (var id in ids)
        {
            await {|LC007:OtherOrm.DeleteExtensions.ExecuteDeleteAsync(db.Users.Where(u => u.Id == id))|};
        }");
}
