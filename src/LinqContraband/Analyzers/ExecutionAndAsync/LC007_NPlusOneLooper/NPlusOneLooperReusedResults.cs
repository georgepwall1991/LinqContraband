using System.Linq;
using System.Threading;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC007_NPlusOneLooper;

internal static partial class NPlusOneLooperAnalysis
{
    // Match the same memoization policy as source helpers, but require the actual
    // miss branch to store this query's result under the same key.
    private static bool IsCachedLookup(IInvocationOperation call, IForEachLoopOperation loop, CancellationToken token)
    {
        if (call.Parent is not ISimpleAssignmentOperation { Target: ILocalReferenceOperation result } assignment ||
            assignment.Parent?.Parent is not IBlockOperation { Operations.Length: 2 } block ||
            block.Operations[0] != assignment.Parent ||
            block.Parent is not IConditionalOperation
            {
                Condition: IUnaryOperation
                {
                    OperatorKind: UnaryOperatorKind.Not,
                    Operand: IInvocationOperation
                    {
                        TargetMethod.Name: "TryGetValue", Instance: ILocalReferenceOperation cache, Arguments.Length: 2
                    } lookup
                }
            } guard || guard.WhenTrue != block ||
            cache.Type?.OriginalDefinition.ToDisplayString() != "System.Collections.Generic.Dictionary<TKey, TValue>" ||
            !TryGetSingleAssignedLocalValue(cache.Local, call, token, out var initial) ||
            initial is not IObjectCreationOperation || initial.Syntax.SpanStart >= loop.Syntax.SpanStart ||
            lookup.Arguments[0].Value is not IPropertyReferenceOperation { Instance: ILocalReferenceOperation item } key ||
            !loop.Locals.Contains(item.Local, SymbolEqualityComparer.Default) ||
            // A row's own key can miss once per row, even with a perfect cache.
            item.Type?.TryFindPrimaryKey() == key.Property.Name ||
            block.Operations[1] is not IExpressionStatementOperation
            {
                Operation: ISimpleAssignmentOperation
                {
                    Target: IPropertyReferenceOperation { Property.IsIndexer: true, Arguments.Length: 1, Instance: ILocalReferenceOperation destination } index,
                    Value: ILocalReferenceOperation stored
                }
            } ||
            !SymbolEqualityComparer.Default.Equals(destination.Local, cache.Local) ||
            !SymbolEqualityComparer.Default.Equals(stored.Local, result.Local) ||
            index.Arguments[0].Value is not IPropertyReferenceOperation { Instance: ILocalReferenceOperation row } written ||
            !SymbolEqualityComparer.Default.Equals(row.Local, item.Local) ||
            !SymbolEqualityComparer.Default.Equals(key.Property, written.Property))
            return false;

        // Escaping, clearing, or replacing the cache can rearm a miss every iteration.
        foreach (var op in loop.Body.DescendantsAndSelf())
        {
            token.ThrowIfCancellationRequested();
            if (op is ILocalReferenceOperation reference && reference != cache && reference != destination &&
                SymbolEqualityComparer.Default.Equals(reference.Local, cache.Local))
                return false;
        }

        return true;
    }

    // Under EF's default tracking and key conventions, Include(o => o.Customer)
    // primes the identity map for Customers.Find(o.CustomerId). Require nearby
    // statements and the first loop operation to avoid intervening tracker changes.
    private static bool IsIncludedFind(IInvocationOperation call, IForEachLoopOperation loop, CancellationToken token)
    {
        if (call.TargetMethod.Name != "Find" ||
            call.Instance is not IPropertyReferenceOperation
            {
                Instance: IParameterReferenceOperation db, Type: INamedTypeSymbol { TypeArguments.Length: 1 } set
            } ||
            call.Arguments.Length != 1 ||
            call.Arguments[0].Value is not IArrayCreationOperation { Initializer.ElementValues.Length: 1 } keys ||
            keys.Initializer.ElementValues[0].UnwrapConversions() is not IPropertyReferenceOperation
                { Instance: ILocalReferenceOperation row } key ||
            !loop.Locals.Contains(row.Local, SymbolEqualityComparer.Default) ||
            loop.Collection.UnwrapConversions() is not ILocalReferenceOperation rows ||
            !TryGetSingleAssignedLocalValue(rows.Local, call, token, out var value) ||
            value is not IInvocationOperation { TargetMethod.Name: "ToList" } list ||
            !IsLinqOrEfCoreMethod(list.TargetMethod) ||
            list.GetInvocationReceiver() is not IInvocationOperation { TargetMethod.Name: "Include", Arguments.Length: 2 } include ||
            include.TargetMethod.ContainingType.Name != "EntityFrameworkQueryableExtensions" ||
            include.GetInvocationReceiver() is not IPropertyReferenceOperation { Instance: IParameterReferenceOperation owner } root ||
            !root.Type.IsDbSet() || !SymbolEqualityComparer.Default.Equals(owner.Parameter, db.Parameter) ||
            include.Arguments[1].Value.UnwrapConversions() is not IAnonymousFunctionOperation lambda ||
            lambda.Body.Operations.FirstOrDefault() is not IReturnOperation
                { ReturnedValue: IPropertyReferenceOperation { Instance: IParameterReferenceOperation } navigation } ||
            !SymbolEqualityComparer.Default.Equals(navigation.Type, set.TypeArguments[0]) ||
            key.Property.Name != navigation.Property.Name + "Id" ||
            !IsFreshList(loop, list) ||
            loop.Body is not IBlockOperation body || body.Operations.Length == 0 ||
            !body.Operations[0].Syntax.Span.Contains(call.Syntax.Span))
            return false;

        foreach (var op in body.DescendantsAndSelf())
        {
            token.ThrowIfCancellationRequested();
            if (op is IParameterReferenceOperation other && other != db &&
                SymbolEqualityComparer.Default.Equals(other.Parameter, db.Parameter))
                return false;
        }

        return true;
    }

    private static bool IsFreshList(IForEachLoopOperation loop, IInvocationOperation list)
    {
        if (loop.Parent is not IBlockOperation parent)
            return false;

        for (var i = parent.Operations.IndexOf(loop) - 1; i >= 0; --i)
        {
            if (parent.Operations[i] is not IVariableDeclarationGroupOperation { Declarations.Length: 1 } group ||
                group.Declarations[0].Declarators.Length != 1 ||
                group.Declarations[0].Declarators[0].Initializer?.Value is not { } init)
                return false;
            if (init.Syntax == list.Syntax)
                return true;

            // An empty output list between the materialization and the loop is harmless.
            if (init is not IObjectCreationOperation { Arguments.Length: 0, Initializer: null } creation ||
                creation.Type?.OriginalDefinition.ToDisplayString() != "System.Collections.Generic.List<T>")
                return false;
        }

        return false;
    }
}
