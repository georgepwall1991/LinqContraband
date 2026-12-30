using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using LinqContraband.Analyzers.LC003_AnyOverCount;
using LinqContraband.Analyzers.LC005_MultipleOrderBy;
using LinqContraband.Analyzers.LC015_MissingOrderBy;
using LinqContraband.Analyzers.LC050_OrderByBeforeDistinct;
using LinqContraband.Analyzers.LC056_StoredProcedureComposed;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.EntityFrameworkCore;

internal static class QueryProbes
{
    // Generate each input once. Roslyn and EF execute the exact same C# source.
    private static string Chain(string ops) => "Users" + string.Concat(ops.Select(op => op switch
    {
        'S' => ".OrderBy(x => x.Age)",
        'H' => ".ThenBy(x => x.Id)",
        'R' => ".OrderByDescending(x => x.Id)",
        'D' => ".Distinct()",
        'T' => ".Take(2)",
        'K' => ".Skip(1)",
        'W' => ".Where(x => x.Age > 18)",
        'P' => ".Select(x => x)",
        'N' => ".AsNoTracking()",
        'G' => ".TagWith(\"probe\")",
        'A' => ".AsQueryable()",
        'V' => ".Reverse()",
        'U' => ".Union(Users)",
        'I' => ".Intersect(Users)",
        'E' => ".Except(Users.Where(x => x.Id == 1))",
        'C' => ".Concat(Users)",
        _ => throw new ArgumentException(ops)
    }));

    public static async Task Run()
    {
        string[] prefixes = ["", "S", "SH", "SW", "SP", "SN", "SG", "SA", "SV", "ST", "SK",
            "SD", "SDW", "STD", "SKD", "SU", "SI", "SE", "SC"];
        var cases = prefixes.SelectMany(prefix => "RTD".Select(op => prefix + op)).ToArray();
        var all = prefixes.Concat(cases).Distinct().ToArray();
        var methods = all.Select(ops => $"public IQueryable<User> Q{ops}() => {Chain(ops)};");
        var counts = (from name in new[] { "Count", "LongCount", "CountAsync", "LongCountAsync" }
                      from op in new[] { "==", "!=", ">", "<", ">=", "<=" }
                      from threshold in new[] { 0, 1, 2 }
                      from reversed in new[] { false, true }
                      select new Comparison(name, op, threshold, reversed)).ToArray();
        var raw = (from sqlText in new[] { "EXEC dbo.GetUsers", "EXEC/* note */ dbo.GetUsers",
                       "-- note\nexecute dbo.GetUsers", "/* before */ EXECUTE/* note */dbo.GetUsers",
                       "SELECT Id, Age FROM Users" }
                   from pass in new[] { "", ".AsNoTracking()", ".Select(x => x)", ".Cast<User>()" }
                   from filtered in new[] { false, true }
                   select new RawQuery(sqlText, pass, filtered)).ToArray();
        var tree = CSharpSyntaxTree.ParseText($$"""
            using System.Linq;
            using System.Threading.Tasks;
            using Microsoft.EntityFrameworkCore;
            public class User { public int Id { get; set; } public int Age { get; set; } }
            public class Db(DbContextOptions options) : DbContext(options) {
                public DbSet<User> Users => Set<User>();
                {{string.Join(Environment.NewLine, methods)}}
                {{string.Join(Environment.NewLine, raw.Select((q, i) => q.Method(i)))}}
                {{string.Join(Environment.NewLine, counts.Select((c, i) => c.Method(i)))}}
            }
            """);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("OrderingQueries", [tree], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        var result = compilation.Emit(image);
        if (!result.Success) throw new InvalidOperationException(string.Join(Environment.NewLine, result.Diagnostics));

        var diagnostics = await compilation.WithAnalyzers([new MultipleOrderByAnalyzer(),
            new MissingOrderByAnalyzer(), new OrderByBeforeDistinctAnalyzer(), new AnyOverCountAnalyzer(),
            new StoredProcedureComposedAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        foreach (var diagnostic in diagnostics.Where(d => d.Id is not ("LC003" or "LC005" or "LC015" or "LC050" or "LC056")))
            throw new InvalidOperationException(diagnostic.ToString());
        var declarations = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>()
            .ToDictionary(m => m.Identifier.ValueText);

        var dbType = Assembly.Load(image.ToArray()).GetType("Db", true)!;
        var options = new DbContextOptionsBuilder().UseSqlite("Data Source=:memory:").Options;
        using var db = (DbContext)Activator.CreateInstance(dbType, options)!;
        db.Database.OpenConnection();
        db.Database.EnsureCreated();
        db.Database.ExecuteSqlRaw("INSERT INTO Users(Id, Age) VALUES (1, 32), (2, 19), (3, 27), (4, 32)");
        var sql = new Dictionary<string, string>();
        foreach (string ops in all)
        {
            var query = (IQueryable)dbType.GetMethod("Q" + ops)!.Invoke(db, null)!;
            sql.Add(ops, query.ToQueryString());
            foreach (var row in query) { } // Ensure the provider can execute every shape.
        }

        int orderingDifferences = 0;
        foreach (var (op, id) in new[] { ('R', 5), ('T', 15), ('D', 50) })
        {
            int differences = 0;
            foreach (string ops in cases.Where(s => s[^1] == op))
            {
                var call = (InvocationExpressionSyntax)declarations["Q" + ops].ExpressionBody!.Expression;
                var span = ((MemberAccessExpressionSyntax)call.Expression).Name.Span;
                bool reported = diagnostics.Any(d => d.Id == $"LC{id:000}" && d.Location.SourceSpan == span);
                int prediction = Predict(ops);
                // In this corpus every initial sort starts with Age. A sort inside
                // a window still matters even if the final SELECT loses it.
                bool expected = op == 'T'
                    ? !sql[ops].Split('\n').Any(line => line.StartsWith("ORDER BY ", StringComparison.Ordinal))
                    : HasAgeOrder(sql[ops[..^1]]) && !HasAgeOrder(sql[ops]);
                if (prediction != (expected ? id : 0))
                    throw new InvalidOperationException($"Blood/SQL mismatch for {Chain(ops)}\n{sql[ops]}");
                if (reported == expected) continue;
                differences++;
                orderingDifferences++;
                Console.WriteLine($"LC{id:000} reported={reported} expected={expected} {Chain(ops)}\n{sql[ops]}");
            }
            Console.WriteLine($"LC{id:000}: C# differences {differences}/{prefixes.Length}, Blood differences 0/{prefixes.Length}");
        }

        // Test EF's composability check at translation time. SQLite cannot
        // execute a SQL Server procedure, so never send these commands to it.
        int rawDifferences = 0;
        for (int i = 0; i < raw.Length; i++)
        {
            var probe = raw[i];
            var method = dbType.GetMethod($"Raw{i}")!;
            var span = declarations[method.Name].Span;
            bool reported = diagnostics.Any(d => d.Id == "LC056" && span.Contains(d.Location.SourceSpan));
            var query = (IQueryable)method.Invoke(db, null)!;
            bool rejected = false;
            try
            {
                _ = query.ToQueryString();
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("non-composable SQL", StringComparison.Ordinal))
            {
                rejected = true;
            }
            var predicted = ExecComposition(probe.Sql, (nuint)Encoding.UTF8.GetByteCount(probe.Sql), probe.Filtered ? 1 : 0);
            if (LastTrap() != 0 || (predicted == 1) != rejected)
                throw new InvalidOperationException($"Blood/EF mismatch for {probe.Method(i)}");
            if (reported == rejected) continue;
            rawDifferences++;
            Console.WriteLine($"LC056 reported={reported} rejected={rejected} {probe.Method(i)}");
        }
        Console.WriteLine($"LC056: C# differences {rawDifferences}/{raw.Length}, Blood differences 0/{raw.Length}");

        int countDifferences = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            var comparison = counts[i];
            var method = dbType.GetMethod($"CountCase{i}")!;
            var span = declarations[method.Name].Span;
            bool reported = diagnostics.Any(d => d.Id == "LC003" && span.Contains(d.Location.SourceSpan));
            // Counts 0..3 cover both sides and equality for every threshold in 0..2.
            bool any = true, empty = true;
            for (int rows = 0; rows <= 3; rows++)
            {
                var value = method.Invoke(db, [rows]);
                bool actual = value is Task<bool> task ? await task : (bool)value!;
                any &= actual == (rows > 0);
                empty &= actual == (rows == 0);
            }
            int expected = any ? 1 : empty ? -1 : 0;
            int prediction = CountExistence(comparison.Op, (nuint)comparison.Op.Length,
                comparison.Threshold, comparison.Reversed ? 1 : 0);
            if (LastTrap() != 0 || prediction != expected)
                throw new InvalidOperationException($"Blood/SQLite mismatch on {comparison.Method(i)}");
            if (reported == (expected != 0)) continue;
            countDifferences++;
            Console.WriteLine($"LC003 reported={reported} expected={expected} {comparison.Method(i)}");
        }
        Console.WriteLine($"LC003: C# differences {countDifferences}/{counts.Length}, Blood differences 0/{counts.Length}");
        if (orderingDifferences + countDifferences + rawDifferences != 0)
            throw new InvalidOperationException("Analyzer decisions differ from provider checks.");
    }

    private sealed record RawQuery(string Sql, string Pass, bool Filtered)
    {
        public string Method(int index)
        {
            var filter = Filtered ? ".Where(x => x.Id > 0)" : "";
            return $"public IQueryable<User> Raw{index}() => Users.FromSqlRaw({SymbolDisplay.FormatLiteral(Sql, true)}){Pass}{filter};";
        }
    }

    [DllImport("rowlimit", EntryPoint = "exec_composition")]
    private static extern int ExecComposition([MarshalAs(UnmanagedType.LPUTF8Str)] string sql, nuint length, int filtered);

    private sealed record Comparison(string Name, string Op, int Threshold, bool Reversed)
    {
        public string Method(int index)
        {
            bool asyncCall = Name.EndsWith("Async", StringComparison.Ordinal);
            var type = asyncCall ? "async Task<bool>" : "bool";
            var count = (asyncCall ? "await " : "") + $"Users.Where(x => x.Id <= rows).{Name}()";
            var expression = Reversed ? $"{Threshold} {Op} {count}" : $"{count} {Op} {Threshold}";
            return $"public {type} CountCase{index}(int rows) => {expression};";
        }
    }

    [DllImport("rowlimit", EntryPoint = "count_existence")]
    private static extern int CountExistence([MarshalAs(UnmanagedType.LPUTF8Str)] string op,
        nuint length, int threshold, int reversed);

    private static bool HasAgeOrder(string sql) => sql.Split('\n').Any(line =>
        line.TrimStart().StartsWith("ORDER BY ", StringComparison.Ordinal) && line.Contains("\"Age\""));

    private static unsafe int Predict(string ops)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(ops);
        fixed (byte* p = bytes)
        {
            int result = OrderDiagnostic(p, (nuint)bytes.Length);
            if (LastTrap() != 0 || result < 0) throw new InvalidOperationException($"Invalid Blood result for {ops}");
            return result;
        }
    }

    [DllImport("rowlimit", EntryPoint = "order_diagnostic")]
    private static extern unsafe int OrderDiagnostic(byte* ops, nuint length);

    [DllImport("rowlimit", EntryPoint = "blood_last_trap_code")]
    private static extern int LastTrap();
}
