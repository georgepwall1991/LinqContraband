using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC033_UseFrozenSetForStaticMembershipCaches.UseFrozenSetForStaticMembershipCachesAnalyzer>;
using CodeFixTest = Microsoft.CodeAnalysis.CSharp.Testing.CSharpCodeFixTest<
    LinqContraband.Analyzers.LC033_UseFrozenSetForStaticMembershipCaches.UseFrozenSetForStaticMembershipCachesAnalyzer,
    LinqContraband.Analyzers.LC033_UseFrozenSetForStaticMembershipCaches.UseFrozenSetForStaticMembershipCachesFixer,
    Microsoft.CodeAnalysis.Testing.Verifiers.XUnitVerifier>;
using VerifyFix = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.CodeFixVerifier<
    LinqContraband.Analyzers.LC033_UseFrozenSetForStaticMembershipCaches.UseFrozenSetForStaticMembershipCachesAnalyzer,
    LinqContraband.Analyzers.LC033_UseFrozenSetForStaticMembershipCaches.UseFrozenSetForStaticMembershipCachesFixer>;

namespace LinqContraband.Tests.Analyzers.LC033_UseFrozenSetForStaticMembershipCaches;

/// <summary>
/// Leftover LC033 source-constructor arms the shipped 1-arg
/// <c>new HashSet&lt;T&gt;(source)</c> and <c>ToHashSet(comparer)</c> fixtures
/// do not isolate. Dropping the 2-arg
/// <c>new HashSet&lt;T&gt;(source, comparer)</c> classification FNs only
/// <see cref="LeftoverSourceConstructorWithComparer_Reports"/> (and its
/// RealBcl / fixer twins). Dropping the 2-arg <c>IEnumerable</c> parameter
/// check FPs only <see cref="LeftoverCapacityComparerConstructor_StaysQuiet"/>.
/// A lookalike <c>Lookalikes.HashSet&lt;T&gt;</c> stays quiet through the
/// BCL <c>HashSet`1</c> type gate (not unique isolation: quiet either way).
/// Does not restage leftover files on open PRs #777, #780, #781 or #782.
/// </summary>
public partial class UseFrozenSetForStaticMembershipCachesTests
{
    [Fact]
    public async Task LeftoverSourceConstructorWithComparer_Reports()
    {
        var test = Usings + FrozenSupport + @"
class Program
{
    private static readonly string[] SeedValues = { ""admin"", ""ops"" };
    {|LC033:private static readonly HashSet<string> ElevatedRoles = new HashSet<string>(SeedValues, StringComparer.OrdinalIgnoreCase);|}

    static bool IsElevated(string role) => ElevatedRoles.Contains(role);
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task LeftoverSourceConstructorWithComparer_RealBcl_Reports()
    {
        var test = Usings + @"
class Program
{
    private static readonly string[] SeedValues = { ""admin"", ""ops"" };
    {|LC033:private static readonly HashSet<string> ElevatedRoles = new HashSet<string>(SeedValues, StringComparer.OrdinalIgnoreCase);|}

    static bool IsElevated(string role) => ElevatedRoles.Contains(role);
}";

        await VerifyAsync(test, ReferenceAssemblies.Net.Net80);
    }

    [Fact]
    public async Task LeftoverCapacityComparerConstructor_StaysQuiet()
    {
        var test = Usings + FrozenSupport + @"
class Program
{
    private static readonly HashSet<string> ElevatedRoles = new HashSet<string>(16, StringComparer.OrdinalIgnoreCase);

    static bool IsElevated(string role) => ElevatedRoles.Contains(role);
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task LookalikeSourceConstructorWithComparer_StaysQuiet()
    {
        var test = Usings + FrozenSupport + @"
namespace Lookalikes
{
    public sealed class HashSet<T>
    {
        public HashSet(System.Collections.Generic.IEnumerable<T> source, System.Collections.Generic.IEqualityComparer<T> comparer) { }
        public bool Contains(T item) => false;
    }
}

class Program
{
    private static readonly string[] SeedValues = { ""admin"", ""ops"" };
    private static readonly Lookalikes.HashSet<string> ElevatedRoles = new Lookalikes.HashSet<string>(SeedValues, StringComparer.OrdinalIgnoreCase);

    static bool IsElevated(string role) => ElevatedRoles.Contains(role);
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
}

/// <summary>
/// Fixer twin of the leftover 2-arg source constructor. Dropping the
/// comparer-copy arm in <c>TryRewriteSourceConstructor</c> still reports,
/// but rewrites to <c>ToFrozenSet()</c> and fails these pins by dropping
/// <c>StringComparer.OrdinalIgnoreCase</c>.
/// </summary>
public class UseFrozenSetForStaticMembershipCachesLeftoverSourceConstructorFixerCoverageTests
{
    private const string Usings = @"
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
";

    private const string UsingsWithFrozen = @"
using System;
using System.Collections;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
";

    private const string FrozenSupport = @"
namespace System.Collections.Frozen
{
    using System.Collections.Generic;

    public abstract class FrozenSet<T> : IEnumerable<T>
    {
        public abstract bool Contains(T item);
        public abstract IEnumerator<T> GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public static class FrozenSetExtensions
    {
        public static FrozenSet<T> ToFrozenSet<T>(this IEnumerable<T> source) => null;
        public static FrozenSet<T> ToFrozenSet<T>(this IEnumerable<T> source, IEqualityComparer<T> comparer) => null;
    }
}
";

    [Fact]
    public async Task LeftoverSourceConstructorWithComparer_GetsAFix()
    {
        var test = Usings + FrozenSupport + @"
class Program
{
    private static readonly string[] SeedValues = { ""admin"", ""ops"" };
    {|#0:private static readonly HashSet<string> ElevatedRoles = new HashSet<string>(SeedValues, StringComparer.OrdinalIgnoreCase);|}

    static bool IsElevated(string role) => ElevatedRoles.Contains(role);
}";

        var fixedCode = @"
using System;
using System.Collections;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;

namespace System.Collections.Frozen
{
    using System.Collections.Generic;

    public abstract class FrozenSet<T> : IEnumerable<T>
    {
        public abstract bool Contains(T item);
        public abstract IEnumerator<T> GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public static class FrozenSetExtensions
    {
        public static FrozenSet<T> ToFrozenSet<T>(this IEnumerable<T> source) => null;
        public static FrozenSet<T> ToFrozenSet<T>(this IEnumerable<T> source, IEqualityComparer<T> comparer) => null;
    }
}

class Program
{
    private static readonly string[] SeedValues = { ""admin"", ""ops"" };
    private static readonly FrozenSet<string> ElevatedRoles = SeedValues.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    static bool IsElevated(string role) => ElevatedRoles.Contains(role);
}";

        var expected = VerifyFix.Diagnostic("LC033").WithLocation(0).WithArguments("ElevatedRoles");
        await VerifyCodeFixAsync(test, expected, fixedCode);
    }

    [Fact]
    public async Task LeftoverSourceConstructorWithComparer_RealBcl_FixCompiles()
    {
        var test = Usings + @"
class Program
{
    private static readonly string[] SeedValues = { ""admin"", ""ops"" };
    {|#0:private static readonly HashSet<string> ElevatedRoles = new HashSet<string>(SeedValues, StringComparer.OrdinalIgnoreCase);|}

    static bool IsElevated(string role) => ElevatedRoles.Contains(role);
}";

        var fixedCode = UsingsWithFrozen + @"
class Program
{
    private static readonly string[] SeedValues = { ""admin"", ""ops"" };
    private static readonly FrozenSet<string> ElevatedRoles = SeedValues.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    static bool IsElevated(string role) => ElevatedRoles.Contains(role);
}";

        var testObj = new CodeFixTest
        {
            TestCode = test,
            FixedCode = fixedCode,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
            CodeFixTestBehaviors = CodeFixTestBehaviors.SkipLocalDiagnosticCheck
        };

        testObj.ExpectedDiagnostics.Add(VerifyFix.Diagnostic("LC033").WithLocation(0).WithArguments("ElevatedRoles"));
        await testObj.RunAsync();
    }

    private static async Task VerifyCodeFixAsync(string test, DiagnosticResult expected, string fixedCode)
    {
        var testObj = new CodeFixTest
        {
            TestCode = test,
            FixedCode = fixedCode,
            CodeFixTestBehaviors = CodeFixTestBehaviors.SkipLocalDiagnosticCheck,
            CompilerDiagnostics = CompilerDiagnostics.None
        };

        testObj.ExpectedDiagnostics.Add(expected);
        await testObj.RunAsync();
    }
}
