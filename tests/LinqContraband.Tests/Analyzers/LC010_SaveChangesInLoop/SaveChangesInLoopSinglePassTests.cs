using LinqContraband.Analyzers.LC010_SaveChangesInLoop;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using VerifyCS = Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
    LinqContraband.Analyzers.LC010_SaveChangesInLoop.SaveChangesInLoopAnalyzer>;

namespace LinqContraband.Tests.Analyzers.LC010_SaveChangesInLoop;

/// <summary>
/// A save that cannot run twice in the loop is one save: a <c>foreach</c> over a LanguageExt <c>Option&lt;T&gt;</c>,
/// a body that always ends in <c>return</c>/<c>throw</c>/<c>break</c>, or a save followed by an exit
/// (<c>SaveChanges(); return;</c>). ErsatzTV reported 23 of these.
/// </summary>
public partial class SaveChangesInLoopSinglePassTests
{
    private static string Program(string body) => @"
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

class Program
{
    private static readonly int[] Roles = { 1, 2, 3 };

    async Task<string> Run(AppDbContext db, List<int> ids, LanguageExt.Option<int> maybeId, Lookalike.Option<int> otherId, LanguageExt.Either<string, int> eitherId, Lookalike.Either<string, int> otherEither)
    {
        " + body + @"
        return null;
    }
}

class AppDbContext : DbContext { }

namespace Microsoft.EntityFrameworkCore
{
    public class DbContext : IDisposable
    {
        public int SaveChanges() => 0;
        public Task<int> SaveChangesAsync() => Task.FromResult(0);
        public void Dispose() { }
    }
}

namespace LanguageExt
{
    public struct Option<A> : IEnumerable<A>
    {
        public IEnumerator<A> GetEnumerator() => null;
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null;
        public IEnumerable<A> ToSeq() => null;
        public IEnumerable<A> ToList() => null;
        public IEnumerable<A> ToArray() => null;
        public IEnumerable<A> AsEnumerable() => null;
        public IEnumerable<A> Rest() => null;
    }

    public struct Either<L, R>
    {
        public IEnumerable<R> RightToSeq() => null;
        public IEnumerable<L> LeftToSeq() => null;
        public IEnumerable<R> RightToList() => null;
        public IEnumerable<L> LeftToList() => null;
        public IEnumerable<R> RightToArray() => null;
        public IEnumerable<L> LeftToArray() => null;
        public IEnumerable<R> RightAsEnumerable() => null;
        public IEnumerable<L> LeftAsEnumerable() => null;
        public IEnumerable<R> ToSeq() => null;
        public IEnumerable<R> ToList() => null;
        public IEnumerable<R> ToArray() => null;
        public IEnumerable<R> AsEnumerable() => null;
    }

    public struct EitherUnsafe<L, R>
    {
        public IEnumerable<R> RightToSeq() => null;
    }

    public struct OptionUnsafe<A> : IEnumerable<A>
    {
        public IEnumerator<A> GetEnumerator() => null;
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null;
    }
}

namespace Lookalike
{
    public struct Option<A> : IEnumerable<A>
    {
        public IEnumerator<A> GetEnumerator() => null;
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null;
        public IEnumerable<A> ToList() => null;
    }

    public struct Either<L, R>
    {
        public IEnumerable<R> RightToSeq() => null;
        public IEnumerable<L> LeftToSeq() => null;
    }

    public struct EitherUnsafe<L, R>
    {
        public IEnumerable<R> RightToSeq() => null;
    }

    public struct OptionUnsafe<A> : IEnumerable<A>
    {
        public IEnumerator<A> GetEnumerator() => null;
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null;
    }
}
";

    [Theory]
    [InlineData(@"foreach (var id in maybeId)
        {
            Console.WriteLine(id);
            await db.SaveChangesAsync();
        }")]
    [InlineData(@"foreach (var id in eitherId.RightToSeq())
        {
            await db.SaveChangesAsync();
        }")]
    [InlineData(@"foreach (var id in maybeId.ToSeq())
        {
            db.SaveChanges();
        }")]
    [InlineData(@"foreach (var id in ids)
        {
            if (id < 0)
                return ""negative"";
            db.SaveChanges();
            return null;
        }")]
    [InlineData(@"foreach (var id in ids)
        {
            if (id == 3)
            {
                await db.SaveChangesAsync();
                return ""saved"";
            }
        }")]
    [InlineData(@"foreach (var id in ids)
        {
            if (id == 3)
            {
                db.SaveChanges();
                break;
            }
        }")]
    [InlineData(@"foreach (var id in ids.Take(1)) { db.SaveChanges(); }")]
    [InlineData(@"foreach (var id in ids.Take(0).Prepend(5)) { db.SaveChanges(); }")]
    [InlineData(@"foreach (var id in ids.Take(1).Select(x => x)) { await db.SaveChangesAsync(); }")]
    [InlineData(@"foreach (var id in Enumerable.Range(count: 1, start: 3)) { db.SaveChanges(); }")]
    [InlineData(@"foreach (var id in Enumerable.Empty<int>()) { db.SaveChanges(); }")]
    public Task SaveThatRunsAtMostOnce_IsQuiet(string body) =>
        VerifyCS.VerifyAnalyzerAsync(Program(body));

    [Theory]
    [InlineData(@"foreach (var id in otherId)
        {
            {|LC010:db.SaveChanges()|};
        }")]
    [InlineData(@"foreach (var id in otherEither.RightToSeq())
        {
            {|LC010:db.SaveChanges()|};
        }")]
    [InlineData(@"foreach (var id in maybeId.Rest())
        {
            {|LC010:db.SaveChanges()|};
        }")]
    [InlineData(@"foreach (var id in ids)
        {
            foreach (var other in maybeId)
            {
                {|LC010:db.SaveChanges()|};
            }
        }")]
    [InlineData(@"foreach (var id in ids)
        {
            {|LC010:db.SaveChanges()|};
            if (id > 0)
                continue;
            return null;
        }")]
    [InlineData(@"foreach (var id in ids)
        {
            try
            {
                {|LC010:db.SaveChanges()|};
            }
            catch (InvalidOperationException)
            {
                return ""failed"";
            }
        }")]
    [InlineData(@"foreach (var id in ids)
        {
            if ({|LC010:db.SaveChanges()|} > 0)
                continue;
            break;
        }")]
    [InlineData(@"foreach (var id in ids)
        {
            try
            {
                {|LC010:db.SaveChanges()|};
                throw new InvalidOperationException();
            }
            catch (InvalidOperationException)
            {
            }
        }")]
    [InlineData(@"foreach (var id in ids)
        {
            try
            {
                if (id > 0)
                {
                    {|LC010:db.SaveChanges()|};
                    if (id == 1)
                        throw new InvalidOperationException();
                    break;
                }
            }
            catch (InvalidOperationException)
            {
            }
        }")]
    [InlineData(@"foreach (var id in ids)
        {
            switch (id)
            {
                case 1:
                {
                    {|LC010:db.SaveChanges()|};
                    if (id > 0)
                        break;
                    return null;
                }
            }
        }")]
    [InlineData(@"foreach (var id in ids.Take(2)) { {|LC010:db.SaveChanges()|}; }")]
    [InlineData(@"foreach (var id in ids.Take(1).Concat(ids)) { {|LC010:db.SaveChanges()|}; }")]
    [InlineData(@"foreach (var outer in ids) foreach (var id in ids.Take(1)) { {|LC010:db.SaveChanges()|}; }")]
    public Task SaveThatCanRunAgain_StillReports(string body) =>
        VerifyCS.VerifyAnalyzerAsync(Program(body));
    [Theory]
    // A list written in the source, or the values of an enum: the code fixes the number of saves.
    [InlineData(@"foreach (var id in new[] { 1, 2, 3 })
        {
            db.SaveChanges();
        }")]
    [InlineData(@"foreach (var day in Enum.GetValues(typeof(DayOfWeek)))
        {
            await db.SaveChangesAsync();
        }")]
    [InlineData(@"var wanted = new[] { 1, 2, 3 };
        foreach (var id in wanted)
        {
            db.SaveChanges();
        }")]
    public Task SaveInALoopOverAListWrittenInTheSource_IsQuiet(string body) =>
        VerifyCS.VerifyAnalyzerAsync(Program(body));

    [Theory]
    [InlineData(@"foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            await db.SaveChangesAsync();
        }")]
    [InlineData(@"foreach (var name in Enum.GetNames<DayOfWeek>())
        {
            db.SaveChanges();
        }")]
    public Task SaveInALoopOverGenericEnumValues_IsQuiet(string body) =>
        VerifySaveOnNet80Async(body);

    [Fact]
    public Task SaveInALoopOverAListHeldInALocal_StillReports() =>
        VerifyCS.VerifyAnalyzerAsync(Program(@"var wanted = new List<int> { 1, 2, 3 };
        foreach (var id in wanted)
        {
            {|LC010:db.SaveChanges()|};
        }"));

    [Theory]
    [InlineData(@"foreach (var id in ids)
        {
            foreach (var attempt in new[] { 1, 2 })
            {
                {|LC010:db.SaveChanges()|};
            }
        }")]
    [InlineData(@"foreach (var id in new List<int>(ids) { 0 })
        {
            {|LC010:db.SaveChanges()|};
        }")]
    public Task SaveInAFixedListInsideAPerItemLoop_StillReports(string body) =>
        VerifyCS.VerifyAnalyzerAsync(Program(body));

    // Enum.GetValues<T>() / GetNames<T>() are .NET 5+. The default VerifyCS
    // references do not declare them, so those shapes compile as an error
    // (MissingMethodException = diagnostic/compile mismatch) unless we raise
    // the harness to Net80.
    private static Task VerifySaveOnNet80Async(string body)
    {
        var test = new CSharpAnalyzerTest<SaveChangesInLoopAnalyzer, DefaultVerifier>
        {
            TestCode = Program(body),
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };

        return test.RunAsync();
    }

    // Documented non-goals of IsSequenceFixedInSource / IteratesItemsFixedInSource:
    // still report. Pinning them as crime cases stops a later widening from going
    // quiet without a test.

    [Fact]
    public Task SaveInALoopOverImmutableArrayCreate_StillReports() =>
        VerifyCS.VerifyAnalyzerAsync(Program(@"foreach (var id in ImmutableArray.Create(1, 2, 3))
        {
            {|LC010:db.SaveChanges()|};
        }"));

    [Fact]
    public Task SaveInALoopOverAStaticReadonlyArrayField_StillReports() =>
        VerifyCS.VerifyAnalyzerAsync(Program(@"foreach (var id in Roles)
        {
            {|LC010:db.SaveChanges()|};
        }"));

    [Fact]
    public Task SaveInAConstantBoundForLoop_StillReports() =>
        VerifyCS.VerifyAnalyzerAsync(Program(@"for (var i = 0; i < 3; i++)
        {
            {|LC010:db.SaveChanges()|};
        }"));
}
