using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC060_AsyncOnInMemoryQuery.AsyncOnInMemoryQueryAnalyzer>;
using CodeFixTest = Microsoft.CodeAnalysis.CSharp.Testing.CSharpCodeFixTest<
    LinqContraband.Analyzers.LC060_AsyncOnInMemoryQuery.AsyncOnInMemoryQueryAnalyzer,
    LinqContraband.Analyzers.LC060_AsyncOnInMemoryQuery.AsyncOnInMemoryQueryFixer,
    Microsoft.CodeAnalysis.Testing.Verifiers.XUnitVerifier>;

namespace LinqContraband.Tests.Analyzers.LC060_AsyncOnInMemoryQuery;

/// <summary>
/// Leftover LC060 <c>SynchronousTwins</c> names the shipped
/// <c>ToList</c>/<c>ToArray</c>/<c>ToHashSet</c>/<c>ToDictionary</c>/<c>First</c>/
/// <c>FirstOrDefault</c>/<c>SingleOrDefault</c>/<c>LastOrDefault</c>/<c>Count</c>/
/// <c>LongCount</c>/<c>Any</c>/<c>All</c>/<c>Contains</c>/<c>Sum</c>/<c>Max</c>
/// fixtures do not isolate. Dropping one leftover twin from the fixer set FNs
/// only that pin's rewrite. The leftover operators still report through the
/// analyzer's <c>EntityFrameworkQueryableExtensions</c> + <c>...Async</c> gate
/// even if the twin is dropped. A leftover lookalike name on an unrelated type
/// stays quiet through the containing-type gate. Does not restage leftover
/// LC008 terminal or LC056 composer files.
/// </summary>
public class AsyncOnInMemoryQueryLeftoverTwinCoverageTests
{
    private static string LeftoverTwinWrap(string body)
    {
        return AsyncOnInMemoryQueryTests.Wrap(body).Replace(
            "        public static Task<TResult> MaxAsync<T, TResult>(this IQueryable<T> source, Expression<Func<T, TResult>> selector, CancellationToken cancellationToken = default) => null;",
            @"        public static Task<TResult> MaxAsync<T, TResult>(this IQueryable<T> source, Expression<Func<T, TResult>> selector, CancellationToken cancellationToken = default) => null;
        public static Task<T> SingleAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => null;
        public static Task<T> LastAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => null;
        public static Task<T> ElementAtAsync<T>(this IQueryable<T> source, int index, CancellationToken cancellationToken = default) => null;
        public static Task<T> ElementAtOrDefaultAsync<T>(this IQueryable<T> source, int index, CancellationToken cancellationToken = default) => null;
        public static Task<TResult> MinAsync<T, TResult>(this IQueryable<T> source, Expression<Func<T, TResult>> selector, CancellationToken cancellationToken = default) => null;
        public static Task<decimal> AverageAsync<T>(this IQueryable<T> source, Expression<Func<T, decimal>> selector, CancellationToken cancellationToken = default) => null;");
    }

    private static string LeftoverFixWrap(string body) => LeftoverTwinWrap("await Task.Yield();\n" + body);

    private static Task VerifyLeftoverFixAsync(string before, string after)
    {
        return new CodeFixTest { TestCode = LeftoverFixWrap(before), FixedCode = LeftoverFixWrap(after) }.RunAsync();
    }

    [Fact]
    public async Task LeftoverSingleAsync_Reports()
    {
        await VerifyCS.VerifyAnalyzerAsync(LeftoverTwinWrap(
            @"var item = await list.AsQueryable().{|LC060:SingleAsync|}(ct);"));
    }

    [Fact]
    public async Task LeftoverLastAsync_Reports()
    {
        await VerifyCS.VerifyAnalyzerAsync(LeftoverTwinWrap(
            @"var item = await list.AsQueryable().OrderBy(x => x.Id).{|LC060:LastAsync|}(ct);"));
    }

    [Fact]
    public async Task LeftoverElementAtAsync_Reports()
    {
        await VerifyCS.VerifyAnalyzerAsync(LeftoverTwinWrap(
            @"var item = await list.AsQueryable().{|LC060:ElementAtAsync|}(0, ct);"));
    }

    [Fact]
    public async Task LeftoverElementAtOrDefaultAsync_Reports()
    {
        await VerifyCS.VerifyAnalyzerAsync(LeftoverTwinWrap(
            @"var item = await list.AsQueryable().{|LC060:ElementAtOrDefaultAsync|}(0, ct);"));
    }

    [Fact]
    public async Task LeftoverMinAsync_Reports()
    {
        await VerifyCS.VerifyAnalyzerAsync(LeftoverTwinWrap(
            @"var min = await list.AsQueryable().{|LC060:MinAsync|}(x => x.Id, ct);"));
    }

    [Fact]
    public async Task LeftoverAverageAsync_Reports()
    {
        await VerifyCS.VerifyAnalyzerAsync(LeftoverTwinWrap(
            @"var average = await list.AsQueryable().{|LC060:AverageAsync|}(x => x.Price, ct);"));
    }

    [Fact]
    public Task LeftoverSingleAsync_GetsAFix() =>
        VerifyLeftoverFixAsync(
            @"var item = await list.AsQueryable().{|LC060:SingleAsync|}(ct);",
            @"var item = list.AsQueryable().Single();");

    [Fact]
    public Task LeftoverLastAsync_GetsAFix() =>
        VerifyLeftoverFixAsync(
            @"var item = await list.AsQueryable().OrderBy(x => x.Id).{|LC060:LastAsync|}(ct);",
            @"var item = list.AsQueryable().OrderBy(x => x.Id).Last();");

    [Fact]
    public Task LeftoverElementAtAsync_GetsAFix() =>
        VerifyLeftoverFixAsync(
            @"var item = await list.AsQueryable().{|LC060:ElementAtAsync|}(0, ct);",
            @"var item = list.AsQueryable().ElementAt(0);");

    [Fact]
    public Task LeftoverElementAtOrDefaultAsync_GetsAFix() =>
        VerifyLeftoverFixAsync(
            @"var item = await list.AsQueryable().{|LC060:ElementAtOrDefaultAsync|}(0, ct);",
            @"var item = list.AsQueryable().ElementAtOrDefault(0);");

    [Fact]
    public Task LeftoverMinAsync_GetsAFix() =>
        VerifyLeftoverFixAsync(
            @"var min = await list.AsQueryable().{|LC060:MinAsync|}(x => x.Id, ct);",
            @"var min = list.AsQueryable().Min(x => x.Id);");

    [Fact]
    public Task LeftoverAverageAsync_GetsAFix() =>
        VerifyLeftoverFixAsync(
            @"var average = await list.AsQueryable().{|LC060:AverageAsync|}(x => x.Price, ct);",
            @"var average = list.AsQueryable().Average(x => x.Price);");

    [Fact]
    public async Task LookalikeSingleAsync_OnUnrelatedQueryable_StaysQuiet()
    {
        // The leftover EF SingleAsync mock is omitted so this binds only to the
        // lookalike. IsEfCoreAsyncOperator stops unless the containing type is
        // EntityFrameworkQueryableExtensions.
        var lookalike = @"
public static class LeftoverTwinLookalikes
{
    public static Task<T> SingleAsync<T>(this IQueryable<T> source, CancellationToken cancellationToken = default) => null;
}
";
        await VerifyCS.VerifyAnalyzerAsync(
            AsyncOnInMemoryQueryTests.Wrap(@"var item = await list.AsQueryable().SingleAsync(ct);")
            + lookalike);
    }
}
