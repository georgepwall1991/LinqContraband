using VerifyCS =
    Microsoft.CodeAnalysis.CSharp.Testing.XUnit.AnalyzerVerifier<
        LinqContraband.Analyzers.LC015_MissingOrderBy.MissingOrderByAnalyzer>;
using LinqContraband.Analyzers.LC015_MissingOrderBy;

namespace LinqContraband.Tests.Analyzers.LC015_MissingOrderBy;

public partial class MissingOrderByTests
{
    private const string Usings = @"
using System;
using System.Collections.Generic;
using System.Linq;
using TestNamespace;
";

    private const string MockNamespace = @"
namespace Microsoft.EntityFrameworkCore
{
    public class DbContext : System.IDisposable
    {
        public void Dispose() {}
        public DbSet<T> Set<T>() where T : class => null;
    }

    public class DbSet<T> : IQueryable<T> where T : class
    {
        public Type ElementType => typeof(T);
        public System.Linq.Expressions.Expression Expression => System.Linq.Expressions.Expression.Constant(this);
        public IQueryProvider Provider => null;
        public IEnumerator<T> GetEnumerator() => null;
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null;
    }
}

namespace TestNamespace
{
    public class User { public int Id { get; set; } public string Name { get; set; } }

    public class DbContext : Microsoft.EntityFrameworkCore.DbContext {}

    public class DbSet<T> : Microsoft.EntityFrameworkCore.DbSet<T> where T : class {}
}
";

    [Fact]
    public async Task Skip_WithoutOrderBy_ShouldTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : TestNamespace.DbContext { public TestNamespace.DbSet<User> Users { get; set; } }

    public class Program
    {
        public void Main()
        {
            using var db = new AppDbContext();

            // Trigger: Skip without OrderBy
            var result = db.Users.Skip(10);
        }
    }
}" + MockNamespace;

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(18, 35)
            .WithArguments("Skip");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task Skip_AfterProjectSortHelper_ShouldNotTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : TestNamespace.DbContext { public TestNamespace.DbSet<User> Users { get; set; } }

    public class Program
    {
        public List<User> Page(string sortBy, bool descending, int page)
        {
            using var db = new AppDbContext();
            IQueryable<User> query = db.Users;
            query = ApplySort(query, sortBy, descending);
            return query.Skip(page * 10).Take(10).ToList();
        }

        private static IQueryable<User> ApplySort(IQueryable<User> query, string sortBy, bool descending)
        {
            if (sortBy == ""name"")
                return descending ? query.OrderByDescending(u => u.Name) : query.OrderBy(u => u.Name);

            return descending ? query.OrderByDescending(u => u.Id) : query.OrderBy(u => u.Id);
        }
    }
}" + MockNamespace;

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task Take_AfterExtensionSortHelper_ShouldNotTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : TestNamespace.DbContext { public TestNamespace.DbSet<User> Users { get; set; } }

    public static class QueryExtensions
    {
        public static IQueryable<User> SortBy(this IQueryable<User> query, string field) =>
            field == ""name"" ? query.OrderBy(u => u.Name) : query.OrderBy(u => u.Id);
    }

    public class Program
    {
        public List<User> Top(string field)
        {
            using var db = new AppDbContext();
            return db.Users.SortBy(field).Take(10).ToList();
        }
    }
}" + MockNamespace;

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task Take_AfterHelperReturningOrderedQueryable_ShouldNotTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : TestNamespace.DbContext { public TestNamespace.DbSet<User> Users { get; set; } }

    public static class QueryExtensions
    {
        public static IOrderedQueryable<User> ApplyStandardFilter(this IQueryable<User> query) =>
            query.Where(u => u.Name != null).OrderBy(u => u.Name);
    }

    public class Program
    {
        public List<User> Top()
        {
            using var db = new AppDbContext();
            return db.Users.ApplyStandardFilter().Take(10).ToList();
        }
    }
}" + MockNamespace;

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task Skip_AfterFilterOnlyHelper_ShouldTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : TestNamespace.DbContext { public TestNamespace.DbSet<User> Users { get; set; } }

    public class Program
    {
        public List<User> Page(string name)
        {
            using var db = new AppDbContext();
            var query = OnlyNamed(db.Users, name);
            return query.{|#0:Skip|}(10).ToList();
        }

        private static IQueryable<User> OnlyNamed(IQueryable<User> query, string name) =>
            query.Where(u => u.Name == name);
    }
}" + MockNamespace;

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(0)
            .WithArguments("Skip");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task Skip_OnIQueryableAliasFromDbSet_ShouldTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : TestNamespace.DbContext { public TestNamespace.DbSet<User> Users { get; set; } }

    public class Program
    {
        public void Main()
        {
            using var db = new AppDbContext();
            IQueryable<User> query = db.Users;

            var result = query.Skip(10);
        }
    }
}" + MockNamespace;

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(18, 32)
            .WithArguments("Skip");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task Skip_OnComposedIQueryableAliasFromDbSet_ShouldTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : TestNamespace.DbContext { public TestNamespace.DbSet<User> Users { get; set; } }

    public class Program
    {
        public void Main()
        {
            using var db = new AppDbContext();
            IQueryable<User> query = db.Users;
            query = query.Where(u => u.Id > 0);

            var result = query.{|#0:Skip|}(10);
        }
    }
}" + MockNamespace;

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(0)
            .WithArguments("Skip");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task Last_WithoutOrderBy_ShouldTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : TestNamespace.DbContext { public TestNamespace.DbSet<User> Users { get; set; } }

    public class Program
    {
        public void Main()
        {
            using var db = new AppDbContext();

            // Trigger: Last without OrderBy
            var result = db.Users.Last();
        }
    }
}" + MockNamespace;

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(18, 35)
            .WithArguments("Last");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task Skip_WithOrderBy_ShouldNotTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

    public class Program
    {
        public void Main()
        {
            using var db = new AppDbContext();

            // Valid: OrderBy present
            var result = db.Users.OrderBy(u => u.Id).Skip(10);
        }
    }
}" + MockNamespace;

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task Skip_OnOrderedIQueryableAlias_ShouldNotTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

    public class Program
    {
        public void Main()
        {
            using var db = new AppDbContext();
            IQueryable<User> query = db.Users.OrderBy(u => u.Id);

            var result = query.Skip(10);
        }
    }
}" + MockNamespace;

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task Skip_OnList_ShouldNotTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class Program
    {
        public void Main()
        {
            var list = new List<User>();

            // Valid: IEnumerable (in-memory)
            var result = list.Skip(10);
        }
    }
}" + MockNamespace;

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task Skip_OnLinqToObjectsAsQueryable_ShouldNotTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class Program
    {
        public void Main()
        {
            var query = new List<User>().AsQueryable();
            var result = query.Skip(10);
        }
    }
}" + MockNamespace;

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task OrderBy_AfterSkip_ShouldTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

    public class Program
    {
        public void Main()
        {
            using var db = new AppDbContext();

            // Trigger: OrderBy after Skip
            var result = db.Users.Skip(10).OrderBy(u => u.Name);
        }
    }
}" + MockNamespace;

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.MisplacedRule)
            .WithLocation(18, 44)
            .WithArguments("OrderBy");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task Skip_WithOnlyDownstreamOrderBy_ShouldTriggerMissingOrderAndMisplacedOrder()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

    public class Program
    {
        public void Main()
        {
            using var db = new AppDbContext();

            var result = db.Users.{|#0:Skip|}(10).{|#1:OrderBy|}(u => u.Name).Take(5);
        }
    }
}" + MockNamespace;

        var missingOrder = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(0)
            .WithArguments("Skip");
        var misplacedOrder = VerifyCS.Diagnostic(MissingOrderByAnalyzer.MisplacedRule)
            .WithLocation(1)
            .WithArguments("OrderBy");

        await VerifyCS.VerifyAnalyzerAsync(test, missingOrder, misplacedOrder);
    }

    [Fact]
    public async Task SkipAlias_WithOnlyDownstreamOrderBy_ShouldTriggerMissingOrderAndMisplacedOrder()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

    public class Program
    {
        public void Main()
        {
            using var db = new AppDbContext();

            var page = db.Users.{|#0:Skip|}(10);
            var result = page.{|#1:OrderBy|}(u => u.Name).Take(5);
        }
    }
}" + MockNamespace;

        var missingOrder = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(0)
            .WithArguments("Skip");
        var misplacedOrder = VerifyCS.Diagnostic(MissingOrderByAnalyzer.MisplacedRule)
            .WithLocation(1)
            .WithArguments("OrderBy");

        await VerifyCS.VerifyAnalyzerAsync(test, missingOrder, misplacedOrder);
    }

    [Fact]
    public async Task SkipAlias_WithSortedAliasLaterPaginated_ShouldTriggerMissingOrderAndMisplacedOrder()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

    public class Program
    {
        public void Main()
        {
            using var db = new AppDbContext();

            var page = db.Users.{|#0:Skip|}(10);
            var sorted = page.{|#1:OrderBy|}(u => u.Name);
            var result = sorted.Take(5);
        }
    }
}" + MockNamespace;

        var missingOrder = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(0)
            .WithArguments("Skip");
        var misplacedOrder = VerifyCS.Diagnostic(MissingOrderByAnalyzer.MisplacedRule)
            .WithLocation(1)
            .WithArguments("OrderBy");

        await VerifyCS.VerifyAnalyzerAsync(test, missingOrder, misplacedOrder);
    }

    [Fact]
    public async Task OrderBy_AfterTake_ShouldTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

    public class Program
    {
        public void Main()
        {
            using var db = new AppDbContext();

            // Trigger: OrderBy after Take
            var result = db.Users.Take(5).OrderBy(u => u.Name);
        }
    }
}" + MockNamespace;

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.MisplacedRule)
            .WithLocation(18, 43)
            .WithArguments("OrderBy");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task OrderBy_AfterSkipThroughIQueryableAlias_ShouldTrigger()
    {
        var test = Usings + @"
namespace TestApp
{
    public class AppDbContext : DbContext { public DbSet<User> Users { get; set; } }

    public class Program
    {
        public void Main()
        {
            using var db = new AppDbContext();
            IQueryable<User> page = db.Users.Skip(10);

            var result = page.{|#0:OrderBy|}(u => u.Name);
        }
    }
}" + MockNamespace;

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.MisplacedRule)
            .WithLocation(0)
            .WithArguments("OrderBy");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task Skip_Take_WithToListAsync_WithoutOrderBy_ShouldTrigger()
    {
        var test = Usings + @"
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Microsoft.EntityFrameworkCore
{
    public static class EntityFrameworkQueryableExtensions
    {
        public static Task<List<T>> ToListAsync<T>(this IQueryable<T> source) => Task.FromResult(source.ToList());
    }
}
namespace TestApp
{
    public class AppDbContext : TestNamespace.DbContext { public TestNamespace.DbSet<User> Users { get; set; } }

    public class Program
    {
        public async Task Main()
        {
            using var db = new AppDbContext();

            // Trigger: Skip/Take without OrderBy, materialized with ToListAsync
            var result = await db.Users.Skip(10).Take(5).ToListAsync();
        }
    }
}" + MockNamespace;

        var expected = VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule)
            .WithLocation(28, 41)
            .WithArguments("Skip");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }


    [Theory]
    [InlineData("Distinct()")]
    [InlineData("Take(1).Distinct()")]
    [InlineData("Skip(1).Distinct().Where(u => u.Id > 0)")]
    [InlineData("Union(db.Set<User>())")]
    [InlineData("Intersect(db.Set<User>())")]
    [InlineData("Except(db.Set<User>())")]
    [InlineData("Concat(db.Set<User>())")]
    public Task SetOperation_ResetsOrder(string operation) =>
        VerifyCS.VerifyAnalyzerAsync(Usings + MockNamespace +
            "class C { void Run(DbContext db) { var q = db.Set<User>().OrderBy(u => u.Name)." +
            operation + "; var a = q.{|#0:Take|}(3); var b = q.OrderBy(u => u.Id).Take(3); } }",
            VerifyCS.Diagnostic(MissingOrderByAnalyzer.Rule).WithLocation(0).WithArguments("Take"));
}
