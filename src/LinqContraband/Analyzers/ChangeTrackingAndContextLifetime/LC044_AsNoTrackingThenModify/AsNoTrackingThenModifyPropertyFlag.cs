using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC044_AsNoTrackingThenModify;

public sealed partial class AsNoTrackingThenModifyAnalyzer
{
    // Attach snapshots the changed value. Marking that exact property as modified
    // then tells EF to write it. Other mutations on the same entity can still be lost.
    private static bool IsExplicitlyMarkedModified(
        MutationEntry mutation, ILocalSymbol local, ISymbol context, IOperation save)
    {
        if (!mutation.ReceiverPath.IsEmpty ||
            mutation.Operation.Parent is not IExpressionStatementOperation { Parent: IBlockOperation block } statement ||
            mutation.Operation is not ISimpleAssignmentOperation { Target: IPropertyReferenceOperation changed })
            return false;

        var i = block.Operations.IndexOf(statement);
        if (i < 0 || i + 3 >= block.Operations.Length ||
            !block.Operations[i + 3].Syntax.Span.Contains(save.Syntax.Span) ||
            block.Operations[i + 1] is not IExpressionStatementOperation
                { Operation: IInvocationOperation { TargetMethod.Name: "Attach" } attach } ||
            !IsCallOnEntity(attach, local, context) ||
            block.Operations[i + 2] is not IExpressionStatementOperation
            {
                Operation: ISimpleAssignmentOperation
                {
                    Value.ConstantValue: { HasValue: true, Value: true },
                    Target: IPropertyReferenceOperation
                    {
                        Property.Name: "IsModified",
                        Instance: IInvocationOperation
                        {
                            TargetMethod.Name: "Property", Arguments.Length: 1,
                            Instance: IInvocationOperation { TargetMethod.Name: "Entry" } entry
                        } property
                    }
                }
            } || !IsCallOnEntity(entry, local, context))
            return false;

        var selector = property.Arguments[0].Value.UnwrapConversions();
        if (selector.ConstantValue is { HasValue: true, Value: string name })
            return name == mutation.PropertyName;

        return selector is IAnonymousFunctionOperation { Body.Operations.Length: 1 } lambda &&
               lambda.Body.Operations[0] is IReturnOperation
               {
                   ReturnedValue: IPropertyReferenceOperation { Instance: IParameterReferenceOperation parameter } selected
               } &&
               SymbolEqualityComparer.Default.Equals(parameter.Parameter, lambda.Symbol.Parameters[0]) &&
               SymbolEqualityComparer.Default.Equals(changed.Property, selected.Property);
    }

    private static bool IsCallOnEntity(IInvocationOperation call, ILocalSymbol local, ISymbol context)
        => call.TargetMethod.ContainingType.IsDbContext() && call.Arguments.Length == 1 &&
           call.Arguments[0].Value.UnwrapConversions() is ILocalReferenceOperation entity &&
           SymbolEqualityComparer.Default.Equals(entity.Local, local) &&
           AsNoTrackingThenModifyRootScan.TryGetSymbol(call.Instance, out var receiver) &&
           SymbolEqualityComparer.Default.Equals(receiver, context);
}
