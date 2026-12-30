using Microsoft.CodeAnalysis;

internal static class FixProbes
{
    public static Project Create(Project samples, string rule)
    {
        // LC022 deliberately leaves a relational EF 8+ ToList alone. Exercise
        // its conservative same-type rewrite with only EF's core assembly.
        if (rule == "LC022")
        {
            var project = samples.Solution.AddProject("NonRelational", "NonRelational", LanguageNames.CSharp)
                .WithCompilationOptions(samples.CompilationOptions!)
                .AddMetadataReferences(samples.MetadataReferences.Where(r =>
                    Path.GetFileName(r.Display) != "Microsoft.EntityFrameworkCore.Relational.dll"));
            return project.AddDocument("Collection.cs", """
                using Microsoft.EntityFrameworkCore;
                using System.Collections.Generic;
                using System.Linq;
                public class Parent
                {
                    public int Id { get; set; }
                    public List<Parent> Children { get; set; } = new();
                    public void Project(DbSet<Parent> rows)
                    {
                        var children = rows.Select(row => row.Children.ToList());
                    }
                }
                """).Project;
        }

        const string probes = """
            using Microsoft.EntityFrameworkCore;
            using LinqContraband.Sample.Data;
            class Eligible
            {
                void Load(AppDbContext db)
                {
                    foreach (var user in db.Users.ToList())
                    {
                        db.Entry(user).Collection(u => u.Orders).Load();
                    }
                }

                void Save()
                {
                    using var db = new AppDbContext();
                    int i = 0;
                    do
                    {
                        i++;
                        db.SaveChanges();
                    }
                    while (i < 10);
                }

                void BoundValues(AppDbContext db, int age)
                {
                    _ = db.Users.FromSqlRaw($"SELECT * FROM Users WHERE Age = {age}");
                    _ = db.Database.ExecuteSqlRaw($"UPDATE Users SET Age = {age}");
                }

                async Task Lookup(AppDbContext db, List<User> list)
                {
                    await Task.Yield();
                    var rows = await list.AsQueryable().ToListAsync();
                    var count = db.Users.CountAsync().Result;
                }

                void Scalar(IQueryable<User> users)
                {
                    var user = users.First(u => u.Age > 18);
                    Console.WriteLine(user.Name);
                }
            }
            """;
        return samples.AddDocument("Eligible.cs", probes).Project;
    }
}
