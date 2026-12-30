using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC057_EmptyQueryAggregate;

public sealed partial class EmptyQueryAggregateAnalyzer
{
    /// <summary>
    /// True when the same member checks the query for rows before the aggregate runs: an <c>Any</c>,
    /// <c>AnyAsync</c>, <c>Count</c>, <c>CountAsync</c>, <c>LongCount</c> or <c>LongCountAsync</c> call earlier in
    /// the code whose query starts from the same local, or from the same expression, as the aggregate's source.
    /// That covers <c>if (q.Any())</c>, <c>if (!q.Any()) return;</c>, <c>q.Any() ? q.Max(...) : 0</c> and
    /// <c>var count = q.Count(); if (count == 0) return;</c>. How the result is used is not checked: the rule
    /// prefers a missed report to a false one.
    /// </summary>
    private static bool HasNonEmptyGuard(IInvocationOperation aggregate, IOperation source)
    {
        var sourceRoot = GetQueryRoot(source);
        // A default scalar row makes even an empty projection aggregatable.
        // Stop at later filters so they can remove that row again.
        if (sourceRoot is IInvocationOperation { TargetMethod: { Name: "DefaultIfEmpty", TypeArguments.Length: 1 } } fallback &&
            fallback.TargetMethod.ContainingType is { Name: "Queryable" } type &&
            type.ContainingNamespace.ToDisplayString() == "System.Linq" &&
            fallback.TargetMethod.TypeArguments[0].IsValueType)
            return true;

        var root = (IOperation)aggregate;
        while (root.Parent != null)
            root = root.Parent;

        var aggregateStart = aggregate.Syntax.SpanStart;

        foreach (var descendant in root.Descendants())
        {
            if (descendant is not IInvocationOperation candidate ||
                candidate.Syntax.SpanStart >= aggregateStart ||
                !IsRowCheck(candidate.TargetMethod))
            {
                continue;
            }

            var candidateSource = candidate.GetInvocationReceiver();
            if (candidateSource != null && ChecksRowsFor(candidate, candidateSource, sourceRoot))
                return true;
        }

        return false;
    }

    private static bool ChecksRowsFor(IInvocationOperation check, IOperation checkedSource, IOperation source)
    {
        var root = GetQueryRoot(checkedSource);
        // Any(predicate) proves that Where(predicate) has a row as well.
        if (source is IInvocationOperation { TargetMethod.Name: "Where", Arguments.Length: 2 } where &&
            where.GetInvocationReceiver() is { } beforeWhere &&
            IsSameQueryRoot(root, GetQueryRoot(beforeWhere)))
        {
            foreach (var argument in check.Arguments)
            {
                if (argument.Parameter?.Name == "predicate" &&
                    argument.Value.Syntax.IsEquivalentTo(where.Arguments[1].Value.Syntax))
                    return true;
            }
        }

        // A successful check of a subset also proves its parent is nonempty.
        for (int depth = 0; depth < 32; depth++)
        {
            if (IsSameQueryRoot(root, source))
                return true;
            if (root is not IInvocationOperation filter ||
                filter.TargetMethod.Name is not ("Where" or "Skip" or "Take" or "SkipWhile" or "TakeWhile" or
                    "OfType" or "Intersect" or "Except") ||
                filter.GetInvocationReceiver() is not { } parent)
                break;
            root = GetQueryRoot(parent);
        }

        return false;
    }

    private static bool IsRowCheck(IMethodSymbol method)
    {
        return method.Name is "Any" or "AnyAsync" or "Count" or "CountAsync" or "LongCount" or "LongCountAsync";
    }

    /// <summary>Keep row-removing operators in the comparison. Checking a broader
    /// query before applying a filter does not prove the filtered query has rows.</summary>
    private static IOperation GetQueryRoot(IOperation operation)
    {
        var current = operation.UnwrapConversions();
        for (var depth = 0; depth < 32; depth++)
        {
            if (current is not IInvocationOperation invocation || !invocation.Type.IsIQueryable())
                break;

            if (invocation.TargetMethod.Name is "Where" or "Skip" or "Take" or "SkipWhile" or "TakeWhile" or
                "OfType" or "Intersect" or "Except" or "Join" or "SelectMany" or "DefaultIfEmpty")
                break;

            var receiver = invocation.GetInvocationReceiver();
            if (receiver == null || !receiver.Type.IsIQueryable() || invocation.TargetMethod.Name == "Set")
                break;

            current = receiver;
        }

        return current;
    }

    private static bool IsSameQueryRoot(IOperation left, IOperation right)
    {
        if (left is ILocalReferenceOperation leftLocal && right is ILocalReferenceOperation rightLocal)
            return SymbolEqualityComparer.Default.Equals(leftLocal.Local, rightLocal.Local);

        return left.Syntax.IsEquivalentTo(right.Syntax, topLevel: false);
    }
}
