using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC054_MigrateInsideTransaction.MigrateInsideTransactionAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC054_MigrateInsideTransaction;

/// <summary>
/// Leftover LC054 facade-end names in <c>IsStillOpen</c> the shipped
/// <c>CommitTransaction</c>/<c>RollbackTransaction</c> fixtures do not isolate.
/// Dropping leftover <c>UseTransaction</c> FNs only
/// <see cref="LeftoverUseTransaction_ThenMigrate_StaysQuiet"/>; leftover
/// <c>UseTransactionAsync</c>, leftover <c>CommitTransactionAsync</c>, the
/// lookalike, and the shipped <c>CommitTransaction</c> quiet fixture stay
/// green. Dropping leftover <c>UseTransactionAsync</c> FNs only leftover
/// UseTransactionAsync. Dropping leftover <c>CommitTransactionAsync</c>
/// FNs only leftover CommitTransactionAsync. A leftover lookalike name
/// <c>LookalikeUseTransaction</c> still reports, so a later edit that treats
/// every *Transaction helper as ending the facade transaction is visible.
/// Leftover-named <c>UseTransaction</c> on an unrelated type stays unpinned:
/// the name-only gate would keep it quiet, and dropping leftover
/// <c>UseTransaction</c> would FN both that lookalike and the leftover pin.
/// </summary>
public partial class MigrateInsideTransactionTests
{
    private const string LeftoverLookalikeMembers = @"
    static class LeftoverLooks
    {
        public static class FacadeLooks
        {
            public static void LookalikeUseTransaction(object transaction) { }
        }
    }
";

    [Fact]
    public async Task LeftoverUseTransaction_ThenMigrate_StaysQuiet()
    {
        await VerifyCS.VerifyAnalyzerAsync(Wrap(@"
        db.Database.BeginTransaction();
        db.Database.UseTransaction(null);
        db.Database.Migrate();"));
    }

    [Fact]
    public async Task LeftoverUseTransactionAsync_ThenMigrate_StaysQuiet()
    {
        await VerifyCS.VerifyAnalyzerAsync(Wrap(@"
        await db.Database.BeginTransactionAsync(ct);
        await db.Database.UseTransactionAsync(null, ct);
        await db.Database.MigrateAsync(ct);"));
    }

    [Fact]
    public async Task LeftoverCommitTransactionAsync_ThenMigrate_StaysQuiet()
    {
        await VerifyCS.VerifyAnalyzerAsync(Wrap(@"
        await db.Database.BeginTransactionAsync(ct);
        await db.Database.CommitTransactionAsync(ct);
        await db.Database.MigrateAsync(ct);"));
    }

    [Fact]
    public async Task LookalikeUseTransaction_ThenMigrate_StillReports()
    {
        await VerifyCS.VerifyAnalyzerAsync(Wrap(@"
        db.Database.BeginTransaction();
        LeftoverLooks.FacadeLooks.LookalikeUseTransaction(null);
        db.Database.{|LC054:Migrate|}();", extraMembers: LeftoverLookalikeMembers));
    }
}
