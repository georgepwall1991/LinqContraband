using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC007_NPlusOneLooper.NPlusOneLooperAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC007_NPlusOneLooper;

/// <summary>
/// Leftover LC007 <c>IsCacheLookup</c> names the shipped
/// <c>TryGetValue</c> and <c>GetOrCreateAsync</c> fixtures do not isolate.
/// The shipped <c>GetOrCreateAsync</c> crime sits on <c>CacheExtensions</c>,
/// so the <c>*Cache*</c> type fallback keeps it quiet if the name is dropped.
/// The shipped <c>TryGetValue</c> fixture also matches the field-read early
/// return arm. Leftover pins call the leftover name, then run <c>Find</c>
/// outside any factory lambda and without an early return over a field, on
/// a type whose name does not contain <c>Cache</c>. Dropping leftover
/// <c>ContainsKey</c> FNs only <see cref="LeftoverContainsKey_ThenQuery_StaysQuiet"/>;
/// leftover <c>GetOrAdd</c>, leftover <c>GetOrCreate</c>, leftover
/// <c>GetOrCreateAsync</c>, leftover <c>TryGet</c>, the lookalike, and the
/// shipped <c>TryGetValue</c> fixture stay green. A leftover lookalike
/// <c>LookalikeGetOrAdd</c> still reports, so a later edit that treats every
/// <c>Get*</c> helper as a cache lookup is visible.
/// </summary>
public partial class NPlusOneLooperTests
{
    private const string LeftoverCacheLookupMocks = @"
namespace LeftoverLooks
{
    public static class BagLooks
    {
        public static TValue GetOrCreate<TKey, TValue>(
            System.Collections.Generic.Dictionary<TKey, TValue> bag,
            TKey key,
            System.Func<TKey, TValue> factory) => factory(key);

        public static System.Threading.Tasks.Task<TValue> GetOrCreateAsync<TKey, TValue>(
            System.Collections.Generic.Dictionary<TKey, TValue> bag,
            TKey key,
            System.Func<TKey, System.Threading.Tasks.Task<TValue>> factory) => factory(key);

        public static bool TryGet<TKey, TValue>(
            System.Collections.Generic.Dictionary<TKey, TValue> bag,
            TKey key,
            out TValue value)
        {
            value = default;
            return false;
        }

        public static TValue LookalikeGetOrAdd<TKey, TValue>(
            System.Collections.Generic.Dictionary<TKey, TValue> bag,
            TKey key,
            System.Func<TKey, TValue> factory) => factory(key);
    }
}
";

    private static string LeftoverCacheLookupProgram(string members) =>
        Usings
        + @"
using System.Collections.Concurrent;

class Program
{
    private readonly MyDbContext _db = new MyDbContext();
"
        + members
        + @"
}
"
        + MockNamespace
        + LeftoverCacheLookupMocks;

    [Fact]
    public Task LeftoverContainsKey_ThenQuery_StaysQuiet() =>
        VerifyCS.VerifyAnalyzerAsync(LeftoverCacheLookupProgram(@"
    private readonly Dictionary<int, User> _users = new Dictionary<int, User>();

    void Run(int[] ids)
    {
        foreach (var id in ids)
        {
            var user = GetViaContainsKey(id);
        }
    }

    private User GetViaContainsKey(int id)
    {
        _ = _users.ContainsKey(id);
        return _db.Users.Find(id);
    }"));

    [Fact]
    public Task LeftoverGetOrAdd_ThenQuery_StaysQuiet() =>
        VerifyCS.VerifyAnalyzerAsync(LeftoverCacheLookupProgram(@"
    private readonly ConcurrentDictionary<int, User> _users = new ConcurrentDictionary<int, User>();

    void Run(int[] ids)
    {
        foreach (var id in ids)
        {
            var user = GetViaGetOrAdd(id);
        }
    }

    private User GetViaGetOrAdd(int id)
    {
        _users.GetOrAdd(id, _ => null);
        return _db.Users.Find(id);
    }"));

    [Fact]
    public Task LeftoverGetOrCreate_ThenQuery_StaysQuiet() =>
        VerifyCS.VerifyAnalyzerAsync(LeftoverCacheLookupProgram(@"
    private readonly Dictionary<int, User> _users = new Dictionary<int, User>();

    void Run(int[] ids)
    {
        foreach (var id in ids)
        {
            var user = GetViaGetOrCreate(id);
        }
    }

    private User GetViaGetOrCreate(int id)
    {
        LeftoverLooks.BagLooks.GetOrCreate(_users, id, _ => null);
        return _db.Users.Find(id);
    }"));

    [Fact]
    public Task LeftoverGetOrCreateAsync_ThenQuery_StaysQuiet() =>
        VerifyCS.VerifyAnalyzerAsync(LeftoverCacheLookupProgram(@"
    private readonly Dictionary<int, User> _users = new Dictionary<int, User>();

    async Task Run(int[] ids)
    {
        foreach (var id in ids)
        {
            var user = await GetViaGetOrCreateAsync(id);
        }
    }

    private async Task<User> GetViaGetOrCreateAsync(int id)
    {
        await LeftoverLooks.BagLooks.GetOrCreateAsync(_users, id, _ => Task.FromResult<User>(null));
        return _db.Users.Find(id);
    }"));

    [Fact]
    public Task LeftoverTryGet_ThenQuery_StaysQuiet() =>
        VerifyCS.VerifyAnalyzerAsync(LeftoverCacheLookupProgram(@"
    private readonly Dictionary<int, User> _users = new Dictionary<int, User>();

    void Run(int[] ids)
    {
        foreach (var id in ids)
        {
            var user = GetViaTryGet(id);
        }
    }

    private User GetViaTryGet(int id)
    {
        LeftoverLooks.BagLooks.TryGet(_users, id, out _);
        return _db.Users.Find(id);
    }"));

    [Fact]
    public Task LookalikeGetOrAdd_ThenQuery_Reports() =>
        VerifyCS.VerifyAnalyzerAsync(
            LeftoverCacheLookupProgram(@"
    private readonly Dictionary<int, User> _users = new Dictionary<int, User>();

    void Run(int[] ids)
    {
        foreach (var id in ids)
        {
            var user = {|#0:GetViaLookalike(id)|};
        }
    }

    private User GetViaLookalike(int id)
    {
        LeftoverLooks.BagLooks.LookalikeGetOrAdd(_users, id, _ => null);
        return _db.Users.Find(id);
    }"),
            HelperCall(0, "GetViaLookalike", "Find"));
}
