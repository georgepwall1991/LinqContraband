using LinqContraband.Analyzers.LC048_LostUpdateRisk;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Testing.Verifiers;

namespace LinqContraband.Tests.Analyzers.LC048_LostUpdateRisk;

/// <summary>
/// Leftover LC048 <c>SingleEntityTerminals</c> names the shipped
/// <c>First</c>/<c>Single</c>/<c>Last</c>/<c>FirstAsync</c>/<c>LastAsync</c>/
/// <c>SingleOrDefault</c>/<c>SingleOrDefaultAsync</c>/<c>Find</c>/<c>FindAsync</c>
/// fixtures do not isolate. Dropping leftover <c>FirstOrDefault</c> FNs only
/// <see cref="LeftoverFirstOrDefault_Reports"/>; the shipped <c>First</c>
/// compound-assignment fixture stays green. The same holds for leftover
/// <c>LastOrDefault</c>, <c>FirstOrDefaultAsync</c>, <c>SingleAsync</c> and
/// <c>LastOrDefaultAsync</c>. The predicate <c>FirstOrDefaultAsync</c> pin is
/// the three-argument EF arm; dropping <c>IsEntityPredicateParameter</c>
/// FNs only that pin. A leftover lookalike name on an unrelated type stays
/// quiet through the <c>System.Linq</c> / <c>EntityFrameworkQueryableExtensions</c>
/// gate. Does not restage leftover shape-preserving operator pins.
/// </summary>
public sealed partial class LostUpdateRiskAnalyzerTests
{
    private static string LeftoverAsyncMock =>
        EfCoreMock.Replace(
            "        public static Task<T> LastAsync<T>(",
            """
        public static Task<T> FirstOrDefaultAsync<T>(
            this IQueryable<T> source,
            CancellationToken cancellationToken = default) => Task.FromResult(default(T));
        public static Task<T> FirstOrDefaultAsync<T>(
            this IQueryable<T> source,
            Expression<Func<T, bool>> predicate,
            CancellationToken cancellationToken = default) => Task.FromResult(default(T));
        public static Task<T> SingleAsync<T>(
            this IQueryable<T> source,
            CancellationToken cancellationToken = default) => Task.FromResult(default(T));
        public static Task<T> LastOrDefaultAsync<T>(
            this IQueryable<T> source,
            CancellationToken cancellationToken = default) => Task.FromResult(default(T));
        public static Task<T> LastAsync<T>(
""");

    private static Task VerifyLeftoverTerminalAsync(string terminalCall, bool async = false)
    {
        var signature = async
            ? "async Task Update(AppDbContext db)"
            : "void Update(AppDbContext db)";
        var awaitPrefix = async ? "await " : string.Empty;
        var save = async ? "await db.SaveChangesAsync();" : "db.SaveChanges();";
        return VerifyLeftoverAsync(
            Domain
                + $$"""
    public sealed class Service
    {
        public {{signature}}
        {
            var order = {{awaitPrefix}}db.Orders.{{terminalCall}};
            {|LC048:order.Quantity|}++;
            {{save}}
        }
    }
}
"""
        );
    }

    private static async Task VerifyLeftoverAsync(string source)
    {
        var test = new CSharpAnalyzerTest<LostUpdateRiskAnalyzer, XUnitVerifier>
        {
            TestCode = LeftoverAsyncMock + source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };
        test.TestState.AnalyzerConfigFiles.Add(
            (
                "/.globalconfig",
                """
is_global = true
dotnet_diagnostic.LC048.severity = warning
"""
            )
        );
        await test.RunAsync();
    }

    [Fact]
    public Task LeftoverFirstOrDefault_Reports() =>
        VerifyLeftoverTerminalAsync("FirstOrDefault()");

    [Fact]
    public Task LeftoverLastOrDefault_Reports() =>
        VerifyLeftoverTerminalAsync("LastOrDefault()");

    [Fact]
    public Task LeftoverFirstOrDefaultAsync_Reports() =>
        VerifyLeftoverTerminalAsync("FirstOrDefaultAsync()", async: true);

    [Fact]
    public Task LeftoverFirstOrDefaultAsync_WithPredicate_Reports() =>
        VerifyLeftoverTerminalAsync("FirstOrDefaultAsync(x => x.Id == 1)", async: true);

    [Fact]
    public Task LeftoverSingleAsync_Reports() =>
        VerifyLeftoverTerminalAsync("SingleAsync()", async: true);

    [Fact]
    public Task LeftoverLastOrDefaultAsync_Reports() =>
        VerifyLeftoverTerminalAsync("LastOrDefaultAsync()", async: true);

    [Fact]
    public Task LookalikeFirstOrDefault_OnOtherType_StaysQuiet() =>
        VerifyLeftoverAsync(
            Domain
                + """
    public sealed class Service
    {
        public void Update(AppDbContext db)
        {
            var order = OtherLinq.Extensions.FirstOrDefault(db.Orders);
            order.Quantity++;
            db.SaveChanges();
        }
    }
}

namespace OtherLinq
{
    public static class Extensions
    {
        public static T FirstOrDefault<T>(this System.Linq.IQueryable<T> source) => default;
    }
}
"""
        );

    [Fact]
    public Task LookalikeFirstOrDefaultAsync_OnOtherType_StaysQuiet() =>
        VerifyLeftoverAsync(
            Domain
                + """
    public sealed class Service
    {
        public async Task Update(AppDbContext db)
        {
            var order = await OtherOrm.QueryExtensions.FirstOrDefaultAsync(db.Orders);
            order.Quantity++;
            await db.SaveChangesAsync();
        }
    }
}

namespace OtherOrm
{
    public static class QueryExtensions
    {
        public static System.Threading.Tasks.Task<T> FirstOrDefaultAsync<T>(
            this System.Linq.IQueryable<T> source,
            System.Threading.CancellationToken cancellationToken = default) =>
            System.Threading.Tasks.Task.FromResult(default(T));
    }
}
"""
        );
}
