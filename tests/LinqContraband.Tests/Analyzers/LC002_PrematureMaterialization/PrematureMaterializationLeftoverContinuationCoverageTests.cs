using LinqContraband.Analyzers.LC002_PrematureMaterialization;
using VerifyAnalyzer = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC002_PrematureMaterialization.PrematureMaterializationAnalyzer>;
using VerifyFix = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.CodeFixVerifier<
    LinqContraband.Analyzers.LC002_PrematureMaterialization.PrematureMaterializationAnalyzer,
    LinqContraband.Analyzers.LC002_PrematureMaterialization.PrematureMaterializationFixer>;

namespace LinqContraband.Tests.Analyzers.LC002_PrematureMaterialization;

/// <summary>
/// Leftover LC002 continuation names the shipped fixtures do not isolate.
/// <c>Where</c>, <c>OrderBy</c>, <c>Count</c>, <c>Any</c>, <c>Last</c>,
/// <c>LastOrDefault</c> and <c>SingleOrDefault</c> already have crime cases.
/// Dropping a leftover sequence or terminal name FNs only that pin; the shipped
/// <c>Where</c>/<c>Count</c> fixtures stay green. Dropping leftover
/// <c>Select</c> from the fixer set fails only the Select fix pin. A lookalike
/// <c>First</c> on another <c>Enumerable</c> type stays quiet so a later edit
/// that treats every matching name as a continuation is visible.
/// <c>ThenBy</c>/<c>ThenByDescending</c> stay unpinned: they do not bind after
/// <c>ToList</c>/<c>ToArray</c>/<c>AsEnumerable</c>.
/// </summary>
public sealed class PrematureMaterializationLeftoverContinuationCoverageTests
{
    private const string CommonUsings = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using TestNamespace;
        """;

    private const string MockTypes = """
        namespace TestNamespace
        {
            public class User
            {
                public int Id { get; set; }
                public int Age { get; set; }
                public string Name { get; set; } = "";
            }

            public class DbContext
            {
                public IQueryable<User> Users => new List<User>().AsQueryable();
            }
        }
        """;

    private static string Wrap(string body)
    {
        return CommonUsings + """

            class Program
            {
                void Main()
                {
                    var db = new DbContext();
            """ + body + """
                }
            }
            """ + MockTypes;
    }

    private static Task VerifyReportsAsync(string continuation, string methodName)
    {
        var test = Wrap($"var result = {{|#0:db.Users.ToList().{continuation}|}};");
        return VerifyAnalyzer.VerifyAnalyzerAsync(
            test,
            VerifyAnalyzer.Diagnostic(PrematureMaterializationAnalyzer.Rule)
                .WithLocation(0)
                .WithArguments(methodName));
    }

    private static Task VerifyFixAsync(string continuation, string rewritten, string methodName)
    {
        var test = Wrap($"var result = {{|#0:db.Users.ToList().{continuation}|}};");
        var fixedCode = Wrap($"var result = db.Users.{rewritten};");
        return VerifyFix.VerifyCodeFixAsync(
            test,
            VerifyFix.Diagnostic(PrematureMaterializationAnalyzer.Rule)
                .WithLocation(0)
                .WithArguments(methodName),
            fixedCode);
    }

    [Fact]
    public Task LeftoverSelect_Reports() =>
        VerifyReportsAsync("Select(x => x.Name)", "Select");

    [Fact]
    public Task LeftoverSelect_GetsAFix() =>
        VerifyFixAsync("Select(x => x.Name)", "Select(x => x.Name).ToList()", "Select");

    [Fact]
    public Task LeftoverOrderByDescending_Reports() =>
        VerifyReportsAsync("OrderByDescending(x => x.Name)", "OrderByDescending");

    [Fact]
    public Task LeftoverOrderByDescending_GetsAFix() =>
        VerifyFixAsync("OrderByDescending(x => x.Name)", "OrderByDescending(x => x.Name).ToList()", "OrderByDescending");

    [Fact]
    public Task LeftoverSkip_Reports() =>
        VerifyReportsAsync("Skip(1)", "Skip");

    [Fact]
    public Task LeftoverSkip_GetsAFix() =>
        VerifyFixAsync("Skip(1)", "Skip(1).ToList()", "Skip");

    [Fact]
    public Task LeftoverTake_Reports() =>
        VerifyReportsAsync("Take(10)", "Take");

    [Fact]
    public Task LeftoverTake_GetsAFix() =>
        VerifyFixAsync("Take(10)", "Take(10).ToList()", "Take");

    [Fact]
    public Task LeftoverLongCount_Reports() =>
        VerifyReportsAsync("LongCount()", "LongCount");

    [Fact]
    public Task LeftoverAll_Reports() =>
        VerifyReportsAsync("All(x => x.Age > 0)", "All");

    [Fact]
    public Task LeftoverFirst_Reports() =>
        VerifyReportsAsync("First()", "First");

    [Fact]
    public Task LeftoverFirst_GetsAFix() =>
        VerifyFixAsync("First()", "First()", "First");

    [Fact]
    public Task LeftoverFirstOrDefault_Reports() =>
        VerifyReportsAsync("FirstOrDefault()", "FirstOrDefault");

    [Fact]
    public Task LeftoverSingle_Reports() =>
        VerifyReportsAsync("Single()", "Single");

    [Fact]
    public Task LeftoverMin_Reports() =>
        VerifyReportsAsync("Min(x => x.Age)", "Min");

    [Fact]
    public Task LeftoverMax_Reports() =>
        VerifyReportsAsync("Max(x => x.Age)", "Max");

    [Fact]
    public Task LeftoverSum_Reports() =>
        VerifyReportsAsync("Sum(x => x.Age)", "Sum");

    [Fact]
    public Task LeftoverAverage_Reports() =>
        VerifyReportsAsync("Average(x => x.Age)", "Average");

    [Fact]
    public Task LookalikeFirst_OnOtherEnumerable_StaysQuiet()
    {
        const string lookalike = """
            namespace OtherLinq
            {
                public static class Enumerable
                {
                    public static T First<T>(this System.Collections.Generic.IEnumerable<T> source) =>
                        System.Linq.Enumerable.First(source);
                }
            }
            """;

        return VerifyAnalyzer.VerifyAnalyzerAsync(
            CommonUsings + lookalike + """

            class Program
            {
                void Main()
                {
                    var db = new DbContext();
                    var user = OtherLinq.Enumerable.First(db.Users.ToList());
                }
            }
            """ + MockTypes);
    }

    [Fact]
    public Task LeftoverAll_RecheckOfUpstreamFilter_StaysQuiet()
    {
        return VerifyAnalyzer.VerifyAnalyzerAsync(Wrap("""
                var query = db.Users.Where(x => x.Age > 18);
                var allAdults = query.ToList().All(x => x.Age > 18);
            """));
    }

    [Fact]
    public Task LeftoverLongCount_RecheckOfUpstreamFilter_StaysQuiet()
    {
        return VerifyAnalyzer.VerifyAnalyzerAsync(Wrap("""
                var query = db.Users.Where(x => x.Age > 18);
                var n = query.ToList().LongCount(x => x.Age > 18);
            """));
    }
}
