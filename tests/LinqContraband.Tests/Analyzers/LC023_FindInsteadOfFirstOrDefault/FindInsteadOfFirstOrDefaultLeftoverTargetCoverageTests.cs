using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC023_FindInsteadOfFirstOrDefault.FindInsteadOfFirstOrDefaultAnalyzer>;
using VerifyFix = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.CodeFixVerifier<
    LinqContraband.Analyzers.LC023_FindInsteadOfFirstOrDefault.FindInsteadOfFirstOrDefaultAnalyzer,
    LinqContraband.Analyzers.LC023_FindInsteadOfFirstOrDefault.FindInsteadOfFirstOrDefaultFixer>;

namespace LinqContraband.Tests.Analyzers.LC023_FindInsteadOfFirstOrDefault;

/// <summary>
/// Leftover LC023 <c>TargetMethods</c> name the shipped
/// <c>FirstOrDefault</c>/<c>FirstOrDefaultAsync</c>/<c>SingleOrDefaultAsync</c>
/// fixtures do not isolate. Sync <c>SingleOrDefault</c> has no crime fixture, so
/// dropping it from the set previously failed nothing. A leftover lookalike on
/// an <c>IQueryable</c> that is not a <c>DbSet</c> stays quiet through the
/// receiver-type gate. Does not restage leftover LC008 terminal, LC041
/// scalar-projection, or LC056 composer files.
/// </summary>
public partial class FindInsteadOfFirstOrDefaultTests
{
    [Fact]
    public async Task LeftoverSingleOrDefault_WithId_Reports()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            var result = {|LC023:users.SingleOrDefault(x => x.Id == 1)|};
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task LeftoverSingleOrDefault_GetsAFix()
    {
        var test = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            var result = {|LC023:users.SingleOrDefault(x => x.Id == 123)|};
        }
    }
}";

        var fixedCode = @"using Microsoft.EntityFrameworkCore;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public void TestMethod(DbSet<User> users)
        {
            var result = users.Find(123);
        }
    }
}";

        await VerifyFix.VerifyCodeFixAsync(test, fixedCode);
    }

    [Fact]
    public async Task LookalikeSingleOrDefault_OnUnrelatedQueryable_StaysQuiet()
    {
        var test = @"using Microsoft.EntityFrameworkCore;
using System.Linq;" + EFCoreMock + @"
namespace LinqContraband.Test
{
    public class User { public int Id { get; set; } }

    public class TestClass
    {
        public User TestMethod(DbSet<User> users)
        {
            IQueryable<User> query = users;
            return query.SingleOrDefault(x => x.Id == 1);
        }
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
}
