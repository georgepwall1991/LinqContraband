using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC061_UncachedCompiledQuery.UncachedCompiledQueryAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC061_UncachedCompiledQuery;

/// <summary>
/// Leftover LC061 <c>LazyTypes</c> name the shipped <c>System.Lazy&lt;T&gt;</c> and
/// <c>AsyncLazy&lt;T&gt;</c> fixtures do not isolate. <c>System.Lazy&lt;T, TMetadata&gt;</c>
/// (<c>System.Lazy`2</c>) is listed beside them, but no fixture constructs it.
/// Dropping that metadata name FNs only the leftover per-call pins: a factory
/// lambda that returns the delegate stays quiet when the type is not a known
/// lazy cache. A lookalike <c>Lazy&lt;T, TMetadata&gt;</c> in another namespace
/// stays quiet through the metadata-name gate. The field-held leftover stays
/// quiet either way and is not a unique isolation.
/// </summary>
public sealed class UncachedCompiledQueryLeftoverLazy2CoverageTests
{
    private const string LookalikeLazy2 = @"
namespace Lookalikes
{
    public class Lazy<T, TMetadata>
    {
        public Lazy(System.Func<T> valueFactory, TMetadata metadata) { }
        public T Value => default;
    }
}
";

    private static string WrapMembers(string members) => UncachedCompiledQueryTests.WrapMembers(members);

    [Fact]
    public async Task LeftoverLazy2_BuiltPerCall_Reports()
    {
        await VerifyCS.VerifyAnalyzerAsync(
            WrapMembers(@"
    public Blog Get(int id) => new System.Lazy<Func<Ctx, int, Blog>, string>(() => {|#0:EF.CompileQuery|}((Ctx c, int i) => c.Blogs.First(b => b.Id == i)), ""catalog"").Value(_db, id);"),
            VerifyCS.Diagnostic().WithLocation(0).WithArguments("CompileQuery"));
    }

    [Fact]
    public async Task LeftoverLazy2_CompileAsyncQuery_BuiltPerCall_Reports()
    {
        await VerifyCS.VerifyAnalyzerAsync(
            WrapMembers(@"
    public Task<Blog> Get(int id) => new System.Lazy<Func<Ctx, int, Task<Blog>>, string>(() => {|#0:EF.CompileAsyncQuery|}((Ctx c, int i) => c.Blogs.First(b => b.Id == i)), ""catalog"").Value(_db, id);"),
            VerifyCS.Diagnostic().WithLocation(0).WithArguments("CompileAsyncQuery"));
    }

    [Fact]
    public async Task LeftoverLazy2_ThreadSafetyMode_BuiltPerCall_Reports()
    {
        await VerifyCS.VerifyAnalyzerAsync(
            WrapMembers(@"
    public Blog Get(int id) => new System.Lazy<Func<Ctx, int, Blog>, string>(() => {|#0:EF.CompileQuery|}((Ctx c, int i) => c.Blogs.First(b => b.Id == i)), ""catalog"", System.Threading.LazyThreadSafetyMode.ExecutionAndPublication).Value(_db, id);"),
            VerifyCS.Diagnostic().WithLocation(0).WithArguments("CompileQuery"));
    }

    [Fact]
    public async Task LeftoverLazy2_UnguardedStore_Reports()
    {
        await VerifyCS.VerifyAnalyzerAsync(
            WrapMembers(@"
    private System.Lazy<Func<Ctx, int, Blog>, string> _byId;
    public Blog Get(int id) { _byId = new System.Lazy<Func<Ctx, int, Blog>, string>(() => {|#0:EF.CompileQuery|}((Ctx c, int i) => c.Blogs.First(b => b.Id == i)), ""catalog""); return _byId.Value(_db, id); }"),
            VerifyCS.Diagnostic().WithLocation(0).WithArguments("CompileQuery"));
    }

    [Fact]
    public async Task LeftoverLazy2_InAField_StaysQuiet()
    {
        await VerifyCS.VerifyAnalyzerAsync(WrapMembers(@"
    private static readonly System.Lazy<Func<Ctx, int, Blog>, string> ById = new(() => EF.CompileQuery((Ctx c, int i) => c.Blogs.First(b => b.Id == i)), ""catalog"");
    public Blog Get(int id) => ById.Value(_db, id);"));
    }

    [Fact]
    public async Task LookalikeLazy2_BuiltPerCall_StaysQuiet()
    {
        await VerifyCS.VerifyAnalyzerAsync(
            WrapMembers(@"
    public Blog Get(int id) => new Lookalikes.Lazy<Func<Ctx, int, Blog>, string>(() => EF.CompileQuery((Ctx c, int i) => c.Blogs.First(b => b.Id == i)), ""catalog"").Value(_db, id);")
            + LookalikeLazy2);
    }
}
