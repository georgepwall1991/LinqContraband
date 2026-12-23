using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC056_StoredProcedureComposed.StoredProcedureComposedAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC056_StoredProcedureComposed;

/// <summary>
/// Leftover LC056 <c>StartsWithExec</c> arms the shipped
/// <c>EXEC dbo.GetBlogs</c> and combined whitespace/comment fixtures do not
/// isolate. Dropping the end-of-string keyword check FNs only
/// <see cref="ExecAtEndOfSql_Reports"/>; a following space still reports.
/// Replacing <c>char.IsWhiteSpace</c> with a space check FNs only
/// <see cref="ExecFollowedByTab_Reports"/>. Skipping an unclosed <c>--</c> or
/// <c>/*</c> and scanning the rest FPs the matching quiet pin; the shipped
/// <c>-- EXEC\nSELECT</c> fixture still has a newline. Does not restage leftover
/// composer or leftover pass-through files.
/// </summary>
public partial class StoredProcedureComposedTests
{
    [Fact]
    public async Task ExecAtEndOfSql_Reports()
    {
        // "EXEC dbo.GetBlogs" still has a following space if the end-of-string
        // keyword check is dropped.
        await VerifyCS.VerifyAnalyzerAsync(Wrap(
            @"var rows = db.Blogs.FromSqlRaw(""EXEC"").{|LC056:Where|}(b => b.Rating > 3).ToList();"));
    }

    [Fact]
    public async Task ExecFollowedByTab_Reports()
    {
        // A space after EXEC stays green if the terminator is changed to == ' '.
        await VerifyCS.VerifyAnalyzerAsync(Wrap(
            @"var rows = db.Blogs.FromSqlRaw(""EXEC\tdbo.GetBlogs"").{|LC056:Where|}(b => b.Rating > 3).ToList();"));
    }

    [Fact]
    public async Task UnclosedLineComment_StaysQuiet()
    {
        // Skipping "--" without a newline would see EXEC and report. The shipped
        // "-- EXEC\nSELECT" fixture still has a newline, so it stays quiet.
        await VerifyCS.VerifyAnalyzerAsync(Wrap(
            @"var rows = db.Blogs.FromSqlRaw(""-- EXEC dbo.GetBlogs"").Where(b => b.Rating > 3).ToList();"));
    }

    [Fact]
    public async Task UnclosedBlockComment_StaysQuiet()
    {
        // Skipping "/*" without a closing "*/" would see EXEC and report.
        await VerifyCS.VerifyAnalyzerAsync(Wrap(
            @"var rows = db.Blogs.FromSqlRaw(""/* EXEC dbo.GetBlogs"").Where(b => b.Rating > 3).ToList();"));
    }
}
