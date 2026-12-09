using System.Linq;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC041_SingleEntityScalarProjection;

public sealed partial class SingleEntityScalarProjectionAnalyzer
{
    // A primary-key lookup is exempt whether the key predicate sits on the terminal operator
    // (First(x => x.Id == id)) or on a Where step in the receiver chain
    // (Where(x => x.Id == id).First()) - the two are the same single-row-by-key fetch, so flagging
    // only the terminal form is a false positive on one of the most common EF read patterns.
    private static bool IsPrimaryKeyLookupInChain(IInvocationOperation terminal, IOperation receiver, ITypeSymbol entityType)
    {
        if (TryGetPredicateLambda(terminal, out var terminalLambda) &&
            IsPrimaryKeyLookup(terminalLambda, entityType))
        {
            return true;
        }

        var current = receiver;
        while (current != null)
        {
            current = current.UnwrapConversions();
            if (current is not IInvocationOperation invocation)
                break;

            if (invocation.TargetMethod.Name == "Where" &&
                TryGetPredicateLambda(invocation, out var whereLambda) &&
                IsPrimaryKeyLookup(whereLambda, entityType))
            {
                return true;
            }

            if (QuerySteps.Contains(invocation.TargetMethod.Name))
            {
                current = invocation.GetInvocationReceiver();
                continue;
            }

            break;
        }

        return false;
    }

    private static bool IsPrimaryKeyLookup(IAnonymousFunctionOperation lambda, ITypeSymbol entityType)
    {
        // A single-part equality on one member of a composite key is not a
        // complete primary-key lookup, so the exemption must not apply.
        if (HasCompositeKey(entityType))
            return false;

        // A single-part class-level [PrimaryKey] names the key and outranks
        // the [Key]/convention discovery below.
        var primaryKey = TryGetPrimaryKeyAttributeKey(entityType, out var attributeKey)
            ? attributeKey
            : entityType.TryFindPrimaryKey();
        if (primaryKey == null)
            return false;

        var body = lambda.Body.Operations.FirstOrDefault();
        if (body is IReturnOperation returnOp)
            body = returnOp.ReturnedValue;

        if (body == null)
            return false;

        body = body.UnwrapConversions();
        if (body is not IBinaryOperation binary || binary.OperatorKind != BinaryOperatorKind.Equals)
            return false;

        return IsPrimaryKeyProperty(binary.LeftOperand, lambda, primaryKey) ||
               IsPrimaryKeyProperty(binary.RightOperand, lambda, primaryKey);
    }

    private static bool IsPrimaryKeyProperty(IOperation operation, IAnonymousFunctionOperation lambda, string primaryKey)
    {
        var current = operation.UnwrapConversions();
        if (current is not IPropertyReferenceOperation propertyReference)
            return false;

        if (propertyReference.Instance?.UnwrapConversions() is not IParameterReferenceOperation parameterReference)
            return false;

        if (!SymbolEqualityComparer.Default.Equals(parameterReference.Parameter, lambda.Symbol.Parameters.FirstOrDefault()))
            return false;

        return propertyReference.Property.Name == primaryKey;
    }

    private static bool TryGetPrimaryKeyAttributeKey(ITypeSymbol entityType, out string? keyName)
    {
        keyName = null;

        for (var current = entityType; current != null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var attr in current.GetAttributes())
            {
                if (attr.AttributeClass is not { Name: "PrimaryKeyAttribute" } primaryKeyAttr ||
                    primaryKeyAttr.ContainingNamespace?.ToString() != "Microsoft.EntityFrameworkCore")
                    continue;

                var partCount = 0;
                string? singleName = null;
                foreach (var arg in attr.ConstructorArguments)
                {
                    if (arg.Kind == TypedConstantKind.Array)
                    {
                        partCount += arg.Values.Length;
                        if (arg.Values.Length == 1 && arg.Values[0].Value is string element)
                            singleName = element;
                    }
                    else
                    {
                        partCount++;
                        if (arg.Value is string value)
                            singleName = value;
                    }
                }

                if (partCount != 1)
                    return true;

                keyName = singleName != null && entityType.GetMembers(singleName).OfType<IPropertySymbol>()
                        .Any(property => property.DeclaredAccessibility == Accessibility.Public)
                    ? singleName
                    : null;
                return true;
            }
        }

        return false;
    }

    private static bool HasCompositeKey(ITypeSymbol entityType)
    {
        var keyCount = 0;
        for (var current = entityType; current != null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var attr in current.GetAttributes())
            {
                if (attr.AttributeClass is { Name: "PrimaryKeyAttribute" } primaryKeyAttr &&
                    primaryKeyAttr.ContainingNamespace?.ToString() == "Microsoft.EntityFrameworkCore")
                {
                    var parts = 0;
                    foreach (var arg in attr.ConstructorArguments)
                        parts += arg.Kind == TypedConstantKind.Array ? arg.Values.Length : 1;
                    if (parts >= 2)
                        return true;
                }
            }

            foreach (var member in current.GetMembers())
            {
                if (member is not IPropertySymbol prop) continue;
                if (prop.DeclaredAccessibility != Accessibility.Public) continue;

                foreach (var attr in prop.GetAttributes())
                {
                    if (attr.AttributeClass is { Name: "KeyAttribute" } attrClass &&
                        attrClass.ContainingNamespace?.ToString() == "System.ComponentModel.DataAnnotations" &&
                        ++keyCount >= 2)
                        return true;
                }
            }
        }

        return false;
    }
}
