using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC063_TransactionUnderRetryingStrategy.TransactionUnderRetryingStrategyAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC063_TransactionUnderRetryingStrategy;

/// <summary>
/// Leftover LC063 <c>IsStrategyExecute</c> name the shipped fixtures do not
/// isolate. <c>Execute</c>, <c>ExecuteAsync</c> and
/// <c>ExecuteInTransaction</c> already wrap a user transaction and stay quiet.
/// The mock declares <c>ExecuteInTransactionAsync</c> and
/// <c>IsStrategyExecute</c> lists it, but no fixture uses that spelling.
/// Dropping leftover <c>ExecuteInTransactionAsync</c> FNs only
/// <see cref="LeftoverExecuteInTransactionAsync_StaysQuiet"/>; the shipped
/// <c>ExecuteInTransaction</c> InlineData and leftover lookalike stay green.
/// A leftover lookalike <c>ExecuteInTransactionAsync</c> on an unrelated type
/// still reports through the <c>IExecutionStrategy</c> type gate.
/// </summary>
public sealed class TransactionUnderRetryingStrategyLeftoverExecuteInTransactionAsyncCoverageTests
{
    private const string Lookalike = @"
namespace LeftoverLooks
{
    public static class StrategyLooks
    {
        public static System.Threading.Tasks.Task ExecuteInTransactionAsync(
            System.Func<System.Threading.Tasks.Task> operation,
            System.Func<System.Threading.Tasks.Task<bool>> verifySucceeded) =>
            System.Threading.Tasks.Task.CompletedTask;
    }
}
";

    private static Task VerifyAsync(string body) =>
        VerifyCS.VerifyAnalyzerAsync(TransactionUnderRetryingStrategyTests.Wrap(body));

    [Fact]
    public Task LeftoverExecuteInTransactionAsync_StaysQuiet() =>
        VerifyAsync(@"var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteInTransactionAsync(async () => { await using var tx = await db.Database.BeginTransactionAsync(ct); await tx.CommitAsync(ct); }, () => Task.FromResult(true));");

    [Fact]
    public Task LookalikeExecuteInTransactionAsync_StillReports() =>
        VerifyCS.VerifyAnalyzerAsync(
            TransactionUnderRetryingStrategyTests.Wrap(
                @"await LeftoverLooks.StrategyLooks.ExecuteInTransactionAsync(async () => { await using var tx = await db.Database.{|LC063:BeginTransactionAsync|}(ct); await tx.CommitAsync(ct); }, () => Task.FromResult(true));")
            + Lookalike);
}
