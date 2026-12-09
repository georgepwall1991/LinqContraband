using System.Linq;
using System.Threading;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC027_MissingExplicitForeignKey;

public sealed partial class MissingExplicitForeignKeyFixer
{
    private static IPropertySymbol? TryFindConventionPrimaryKey(INamedTypeSymbol entityType)
    {
        // A single-part class-level [PrimaryKey] names the key and outranks
        // the [Key]/convention discovery below, so the inserted foreign key
        // gets the configured key's type.
        if (TryGetSinglePrimaryKeyAttributeName(entityType, out var attributeKeyName))
        {
            return attributeKeyName == null
                ? null
                : entityType.GetMembers(attributeKeyName).OfType<IPropertySymbol>()
                    .FirstOrDefault(property => property.DeclaredAccessibility == Accessibility.Public);
        }

        var pkName = entityType.TryFindPrimaryKey();
        return pkName == null
            ? null
            : entityType.GetMembers(pkName).OfType<IPropertySymbol>().FirstOrDefault();
    }

    private static bool TryGetSinglePrimaryKeyAttributeName(INamedTypeSymbol entityType, out string? keyName)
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

                if (partCount != 1 || singleName == null)
                    return true;

                keyName = singleName;
                return true;
            }
        }

        return false;
    }

    private static IPropertySymbol? TryFindConfiguredPrimaryKey(
        INamedTypeSymbol entityType,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var tree in semanticModel.Compilation.SyntaxTrees)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var model = tree == semanticModel.SyntaxTree
                ? semanticModel
                : semanticModel.Compilation.GetSemanticModel(tree);
            var root = tree.GetRoot(cancellationToken);

            foreach (var invocationSyntax in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (invocationSyntax.Expression is not MemberAccessExpressionSyntax memberAccess ||
                    memberAccess.Name.Identifier.ValueText != "HasKey" ||
                    model.GetOperation(invocationSyntax, cancellationToken) is not IInvocationOperation invocation ||
                    !TryGetEntityTypeBuilderEntity(invocation.GetInvocationReceiverType(), out var configuredEntity) ||
                    !SymbolEqualityComparer.Default.Equals(configuredEntity, entityType) ||
                    invocation.Arguments.FirstOrDefault()?.Value.UnwrapConversions() is not IAnonymousFunctionOperation lambda)
                {
                    continue;
                }

                var body = lambda.Body.Operations.FirstOrDefault();
                if (body is IReturnOperation returnOperation)
                    body = returnOperation.ReturnedValue;

                if (body?.UnwrapConversions() is IPropertyReferenceOperation propertyReference &&
                    propertyReference.Instance?.UnwrapConversions() is IParameterReferenceOperation parameterReference &&
                    SymbolEqualityComparer.Default.Equals(parameterReference.Parameter, lambda.Symbol.Parameters.FirstOrDefault()))
                {
                    return propertyReference.Property;
                }
            }
        }

        return null;
    }

    private static bool TryGetEntityTypeBuilderEntity(ITypeSymbol? receiverType, out ITypeSymbol entityType)
    {
        entityType = null!;

        if (receiverType is not INamedTypeSymbol namedType ||
            !namedType.IsGenericType ||
            namedType.TypeArguments.Length != 1 ||
            namedType.Name != "EntityTypeBuilder")
        {
            return false;
        }

        var namespaceName = namedType.ContainingNamespace?.ToString();
        if (namespaceName is not ("Microsoft.EntityFrameworkCore" or "Microsoft.EntityFrameworkCore.Metadata.Builders"))
            return false;

        entityType = namedType.TypeArguments[0];
        return true;
    }
}
