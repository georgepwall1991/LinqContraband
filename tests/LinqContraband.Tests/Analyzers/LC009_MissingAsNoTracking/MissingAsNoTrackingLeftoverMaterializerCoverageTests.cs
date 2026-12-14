using VerifyCS =
    Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
        LinqContraband.Analyzers.LC009_MissingAsNoTracking.MissingAsNoTrackingAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC009_MissingAsNoTracking;

/// <summary>
/// Leftover LC009 <c>IsEntityMaterializer</c> names the shipped
/// <c>ToList</c>/<c>ToArray</c>/<c>ToListAsync</c>/<c>ToArrayAsync</c>/
/// <c>First</c>/<c>FirstOrDefault</c>/<c>FirstOrDefaultAsync</c>/
/// <c>AsEnumerable</c> fixtures do not isolate. Dropping leftover
/// <c>Last</c> fails only that pin; the shipped <c>ToList</c>/<c>First</c>
/// crimes stay green. The same holds for leftover <c>LastOrDefault</c>,
/// leftover <c>Single</c> families, leftover <c>FirstAsync</c>, leftover
/// <c>ToHashSet</c>/<c>ToDictionary</c> and leftover async twins.
/// A lookalike leftover name on an unrelated helper still reports
/// (name-only gate) so a later edit that requires an EF-declared method
/// is visible. Does not restage leftover attached-entity wrap files.
/// </summary>
public sealed class MissingAsNoTrackingLeftoverMaterializerCoverageTests
{
    private const string Usings = @"
using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using TestNamespace;
";

    private const string LeftoverMocks = @"
namespace Microsoft.EntityFrameworkCore
{
    public class DbContext : IDisposable
    {
        public void Dispose() { }
        public DbSet<T> Set<T>() where T : class => new DbSet<T>();
        public int SaveChanges() => 0;
    }

    public class DbSet<T> : IQueryable<T> where T : class
    {
        public Type ElementType => typeof(T);
        public System.Linq.Expressions.Expression Expression => System.Linq.Expressions.Expression.Constant(this);
        public IQueryProvider Provider => null;
        public IEnumerator<T> GetEnumerator() => null;
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null;
    }

    public static class EntityFrameworkQueryableExtensions
    {
        public static IQueryable<T> AsNoTracking<T>(this IQueryable<T> source) => source;
        public static HashSet<T> ToHashSet<T>(this IQueryable<T> source) => new HashSet<T>();
        public static Task<HashSet<T>> ToHashSetAsync<T>(this IQueryable<T> source) =>
            Task.FromResult(new HashSet<T>());
        public static Task<Dictionary<TKey, T>> ToDictionaryAsync<T, TKey>(
            this IQueryable<T> source,
            Func<T, TKey> keySelector) => Task.FromResult(new Dictionary<TKey, T>());
        public static Task<T> FirstAsync<T>(this IQueryable<T> source) => Task.FromResult(default(T));
        public static Task<T> SingleAsync<T>(this IQueryable<T> source) => Task.FromResult(default(T));
        public static Task<T> SingleOrDefaultAsync<T>(this IQueryable<T> source) => Task.FromResult(default(T));
        public static Task<T> LastAsync<T>(this IQueryable<T> source) => Task.FromResult(default(T));
        public static Task<T> LastOrDefaultAsync<T>(this IQueryable<T> source) => Task.FromResult(default(T));
    }
}

namespace OtherOrm
{
    public static class QueryExtensions
    {
        public static T Last<T>(this IQueryable<T> source) => default(T);
    }
}

namespace TestNamespace
{
    public class User { public int Id { get; set; } public string Name { get; set; } }

    public class MyDbContext : DbContext
    {
        public DbSet<User> Users { get; set; }
    }
}";

    private static string LeftoverProgram(string body, bool async = false)
    {
        var signature = async ? "async Task Run()" : "void Run()";
        return Usings + @"
class Program
{
    " + signature + @"
    {
        var db = new MyDbContext();
        " + body + @"
    }
}
" + LeftoverMocks;
    }

    private static Task VerifyLeftoverAsync(string body, bool async = false) =>
        VerifyCS.VerifyAnalyzerAsync(LeftoverProgram(body, async));

    [Fact]
    public Task LeftoverLast_Reports() =>
        VerifyLeftoverAsync(@"var user = {|LC009:db.Users.Last()|};
        Console.WriteLine(user.Id);");

    [Fact]
    public Task LeftoverLastOrDefault_Reports() =>
        VerifyLeftoverAsync(@"var user = {|LC009:db.Users.LastOrDefault()|};
        Console.WriteLine(user.Id);");

    [Fact]
    public Task LeftoverLastAsync_Reports() =>
        VerifyLeftoverAsync(@"var user = await {|LC009:db.Users.LastAsync()|};
        Console.WriteLine(user.Id);", async: true);

    [Fact]
    public Task LeftoverLastOrDefaultAsync_Reports() =>
        VerifyLeftoverAsync(@"var user = await {|LC009:db.Users.LastOrDefaultAsync()|};
        Console.WriteLine(user.Id);", async: true);

    [Fact]
    public Task LeftoverSingle_Reports() =>
        VerifyLeftoverAsync(@"var user = {|LC009:db.Users.Single()|};
        Console.WriteLine(user.Id);");

    [Fact]
    public Task LeftoverSingleOrDefault_Reports() =>
        VerifyLeftoverAsync(@"var user = {|LC009:db.Users.SingleOrDefault()|};
        Console.WriteLine(user.Id);");

    [Fact]
    public Task LeftoverSingleAsync_Reports() =>
        VerifyLeftoverAsync(@"var user = await {|LC009:db.Users.SingleAsync()|};
        Console.WriteLine(user.Id);", async: true);

    [Fact]
    public Task LeftoverSingleOrDefaultAsync_Reports() =>
        VerifyLeftoverAsync(@"var user = await {|LC009:db.Users.SingleOrDefaultAsync()|};
        Console.WriteLine(user.Id);", async: true);

    [Fact]
    public Task LeftoverFirstAsync_Reports() =>
        VerifyLeftoverAsync(@"var user = await {|LC009:db.Users.FirstAsync()|};
        Console.WriteLine(user.Id);", async: true);

    [Fact]
    public Task LeftoverToHashSet_Reports() =>
        VerifyLeftoverAsync(@"var users = {|LC009:db.Users.ToHashSet()|};
        Console.WriteLine(users.Count);");

    [Fact]
    public Task LeftoverToHashSetAsync_Reports() =>
        VerifyLeftoverAsync(@"var users = await {|LC009:db.Users.ToHashSetAsync()|};
        Console.WriteLine(users.Count);", async: true);

    [Fact]
    public Task LeftoverToDictionary_Reports() =>
        VerifyLeftoverAsync(@"var users = {|LC009:db.Users.ToDictionary(u => u.Id)|};
        Console.WriteLine(users.Count);");

    [Fact]
    public Task LeftoverToDictionaryAsync_Reports() =>
        VerifyLeftoverAsync(@"var users = await {|LC009:db.Users.ToDictionaryAsync(u => u.Id)|};
        Console.WriteLine(users.Count);", async: true);

    [Fact]
    public Task LookalikeLast_OnEfReceiver_StillReports() =>
        VerifyLeftoverAsync(@"var user = {|LC009:OtherOrm.QueryExtensions.Last(db.Users)|};
        Console.WriteLine(user.Id);");
}
