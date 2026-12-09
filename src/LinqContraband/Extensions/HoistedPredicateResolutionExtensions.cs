using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Extensions;

public static partial class AnalysisExtensions
{
    // A predicate hoisted into a single-assignment Expression<Func<,>> local
    // (Expression<Func<T, bool>> byId = x => x.Id == 1; ...FirstOrDefault(byId))
    // is the same predicate shape as the inline form, so the primary-key
    // exemption must reach it. Resolution is deliberately narrow: exactly one
    // declaration whose initializer is a lambda, and no write to the local
    // anywhere in the enclosing operation tree (assignment, compound,
    // increment, deconstruction, or by-ref argument). Parameters, fields, and
    // locals assigned after declaration stay unresolved.
    public static bool TryResolveHoistedPredicateLambda(
        this ILocalReferenceOperation localReference,
        out IAnonymousFunctionOperation lambda
    )
    {
        lambda = null!;
        var local = localReference.Local;

        IOperation root = localReference;
        while (root.Parent != null)
            root = root.Parent;

        IAnonymousFunctionOperation? resolved = null;
        var resolvedCount = 0;

        foreach (var operation in root.Descendants())
        {
            if (
                operation is ISimpleAssignmentOperation simpleAssignment
                && IsLocalTarget(simpleAssignment.Target, local)
            )
                return false;

            if (
                operation is ICompoundAssignmentOperation compoundAssignment
                && IsLocalTarget(compoundAssignment.Target, local)
            )
                return false;

            if (
                operation is ICoalesceAssignmentOperation coalesceAssignment
                && IsLocalTarget(coalesceAssignment.Target, local)
            )
                return false;

            if (
                operation is IIncrementOrDecrementOperation incrementOrDecrement
                && IsLocalTarget(incrementOrDecrement.Target, local)
            )
                return false;

            if (
                operation is IDeconstructionAssignmentOperation
                && operation
                    .DescendantsAndSelf()
                    .OfType<ILocalReferenceOperation>()
                    .Any(reference => SymbolEqualityComparer.Default.Equals(reference.Local, local))
            )
                return false;

            if (
                operation is IArgumentOperation argument
                && argument.Parameter?.RefKind != RefKind.None
                && argument.Value.UnwrapConversions() is ILocalReferenceOperation refTarget
                && SymbolEqualityComparer.Default.Equals(refTarget.Local, local)
            )
                return false;

            if (operation is IVariableDeclarationOperation declaration)
            {
                foreach (var declarator in declaration.Declarators)
                {
                    if (!SymbolEqualityComparer.Default.Equals(declarator.Symbol, local))
                        continue;

                    if (
                        declarator.Initializer?.Value.UnwrapConversions()
                        is IAnonymousFunctionOperation anonymousFunction
                    )
                    {
                        resolved = anonymousFunction;
                        resolvedCount++;
                    }
                    else
                    {
                        return false;
                    }
                }
            }
        }

        // Writes through a ref alias (ref var alias = ref byId; alias = ...;)
        // target a different symbol, so the operation scan above cannot see
        // them. Any `ref <name>` expression inside the enclosing member is a
        // potential aliasing write and defeats resolution (conservative:
        // a same-named local's ref expression in a nested executable also
        // bails, which only forfeits the exemption).
        var syntax = localReference.Syntax;
        var scanRoot = (SyntaxNode)syntax.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault()
            ?? syntax.SyntaxTree.GetRoot();
        foreach (var refExpression in scanRoot.DescendantNodes().OfType<RefExpressionSyntax>())
        {
            var target = refExpression.Expression;
            while (target is ParenthesizedExpressionSyntax parenthesized)
                target = parenthesized.Expression;

            if (target is IdentifierNameSyntax identifier &&
                identifier.Identifier.ValueText == local.Name)
                return false;
        }

        if (resolvedCount != 1 || resolved == null)
            return false;

        lambda = resolved;
        return true;
    }

    private static bool IsLocalTarget(IOperation target, ILocalSymbol local)
    {
        return target.UnwrapConversions() is ILocalReferenceOperation localReference
            && SymbolEqualityComparer.Default.Equals(localReference.Local, local);
    }
}
