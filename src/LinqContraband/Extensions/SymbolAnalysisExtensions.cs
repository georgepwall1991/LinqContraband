using Microsoft.CodeAnalysis;

namespace LinqContraband.Extensions;

public static partial class AnalysisExtensions
{
    // Match complete namespace segments without formatting a symbol on each operation.
    internal static bool IsSystemRoot(this INamespaceSymbol? ns)
        => ns is { Name: "System", ContainingNamespace.IsGlobalNamespace: true };

    internal static bool IsEfCoreRoot(this INamespaceSymbol? ns)
        => ns is { Name: "EntityFrameworkCore", ContainingNamespace: { Name: "Microsoft", ContainingNamespace.IsGlobalNamespace: true } };

    internal static bool IsSystemLinq(this INamespaceSymbol? ns)
        => ns is { Name: "Linq" } && ns.ContainingNamespace.IsSystemRoot();

    internal static bool IsSystemThreading(this INamespaceSymbol? ns)
        => ns is { Name: "Threading" } && ns.ContainingNamespace.IsSystemRoot();

    internal static bool IsSystemTasks(this INamespaceSymbol? ns)
        => ns is { Name: "Tasks" } && ns.ContainingNamespace.IsSystemThreading();

    internal static bool IsLinqExpressions(this INamespaceSymbol? ns)
        => ns is { Name: "Expressions" } && ns.ContainingNamespace.IsSystemLinq();

    internal static bool IsGenericCollections(this INamespaceSymbol? ns)
        => ns is { Name: "Generic", ContainingNamespace.Name: "Collections" } &&
           ns.ContainingNamespace.ContainingNamespace.IsSystemRoot();

    public static bool IsFrameworkMethod(this IMethodSymbol method)
    {
        var ns = method.ContainingNamespace;
        while (ns?.ContainingNamespace is { IsGlobalNamespace: false } parent)
            ns = parent;
        return ns?.Name is "System" or "Microsoft";
    }

    public static bool IsIQueryable(this ITypeSymbol? type)
    {
        if (type == null) return false;

        if (IsIQueryableType(type)) return true;

        foreach (var i in type.AllInterfaces)
            if (IsIQueryableType(i))
                return true;
        return false;
    }

    private static bool IsIQueryableType(ITypeSymbol type)
    {
        return type.Name == "IQueryable" && type.ContainingNamespace.IsSystemLinq();
    }

    public static bool IsDbContext(this ITypeSymbol? type)
    {
        var current = type;
        while (current != null)
        {
            if (current.Name == "DbContext" &&
                current.ContainingNamespace.IsEfCoreRoot())
                return true;

            current = current.BaseType;
        }

        return false;
    }

    public static bool IsDbSet(this ITypeSymbol? type)
    {
        var current = type;
        while (current != null)
        {
            if (current.Name == "DbSet" &&
                current.ContainingNamespace.IsEfCoreRoot())
                return true;

            current = current.BaseType;
        }

        return false;
    }

    public static bool IsMaterializerMethod(this string methodName)
    {
        return methodName is
            "ToList" or "ToListAsync" or
            "ToArray" or "ToArrayAsync" or
            "ToDictionary" or "ToDictionaryAsync" or
            "ToHashSet" or "ToHashSetAsync" or
            "AsEnumerable" or
            "First" or "FirstOrDefault" or
            "FirstAsync" or "FirstOrDefaultAsync" or
            "Single" or "SingleOrDefault" or
            "SingleAsync" or "SingleOrDefaultAsync" or
            "Last" or "LastOrDefault" or
            "LastAsync" or "LastOrDefaultAsync" or
            "Count" or "LongCount" or
            "CountAsync" or "LongCountAsync" or
            "Any" or "All" or
            "AnyAsync" or "AllAsync" or
            "Sum" or "Average" or "Min" or "Max" or
            "SumAsync" or "AverageAsync" or "MinAsync" or "MaxAsync" or
            "Load" or "LoadAsync" or
            "ForEachAsync" or
            "ExecuteDelete" or "ExecuteDeleteAsync" or
            "ExecuteUpdate" or "ExecuteUpdateAsync";
    }

}
