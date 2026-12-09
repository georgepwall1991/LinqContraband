using System.Linq;
using System.Threading;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC015_MissingOrderBy;

public sealed partial class MissingOrderByFixer
{
    private static bool HasCompositeKeyAttribute(ITypeSymbol entityType)
    {
        var propertyKeyCount = 0;
        for (var current = entityType; current != null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            // EF Core 7+ class-level composite-key declaration:
            //   [PrimaryKey(nameof(TenantId), nameof(Id))]
            // Treated as a composite key when two or more property names are
            // supplied, regardless of which key part the entity also exposes
            // through `[Key]` or the `Id` / `<Entity>Id` conventions.
            foreach (var attr in current.GetAttributes())
            {
                if (attr.AttributeClass is { Name: "PrimaryKeyAttribute" } primaryKeyAttr &&
                    primaryKeyAttr.ContainingNamespace?.ToString() == "Microsoft.EntityFrameworkCore" &&
                    CountPrimaryKeyParts(attr) >= 2)
                {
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
                        attrClass.ContainingNamespace?.ToString() == "System.ComponentModel.DataAnnotations")
                    {
                        propertyKeyCount++;
                        if (propertyKeyCount >= 2) return true;
                        break;
                    }
                }
            }
        }

        return false;
    }

    private static bool HasKeylessAttribute(ITypeSymbol entityType)
    {
        foreach (var attr in entityType.GetAttributes())
        {
            if (attr.AttributeClass is { Name: "KeylessAttribute" } attrClass &&
                attrClass.ContainingNamespace?.ToString() == "Microsoft.EntityFrameworkCore")
            {
                return true;
            }
        }

        return false;
    }

    // A class-level [PrimaryKey] with exactly one part names the key
    // explicitly and outranks the Id conventions (but not Fluent config).
    // Returns true when such an attribute is present; keyName is its single
    // property name when it resolves to a real public property, else null
    // (the caller declines rather than guessing by convention).
    private static bool TryGetSinglePrimaryKeyAttributeName(ITypeSymbol entityType, out string? keyName)
    {
        keyName = null;

        for (var current = entityType; current != null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var attr in current.GetAttributes())
            {
                if (attr.AttributeClass is not { Name: "PrimaryKeyAttribute" } primaryKeyAttr ||
                    primaryKeyAttr.ContainingNamespace?.ToString() != "Microsoft.EntityFrameworkCore" ||
                    CountPrimaryKeyParts(attr) != 1)
                    continue;

                string? name = null;
                foreach (var arg in attr.ConstructorArguments)
                {
                    if (arg.Kind == TypedConstantKind.Array)
                    {
                        if (arg.Values.Length == 1 && arg.Values[0].Value is string element)
                            name = element;
                    }
                    else if (arg.Value is string value)
                    {
                        name = value;
                    }
                }

                if (name == null)
                    return true;

                // Only honour the attribute when it names a real public
                // property; emitting OrderBy for a missing member would not
                // compile.
                if (entityType.GetMembers(name).OfType<IPropertySymbol>()
                        .Any(property => property.DeclaredAccessibility == Accessibility.Public))
                    keyName = name;

                return true;
            }
        }

        return false;
    }

    // Visible Fluent key configuration wins over attribute/convention
    // discovery, mirroring the LC027 fixer. A composite Fluent key
    // (HasKey(x => new { x.TenantId, x.Id })) or HasNoKey() means the
    // convention-driven TryFindPrimaryKey result ("Id") is not the entity
    // key, so the fixer must decline instead of inserting a partial-key
    // OrderBy that does not guarantee deterministic pagination. Returns
    // true when any Fluent key configuration for the entity was found;
    // fluentKeyName is then the single configured key property, or null
    // when the configuration is composite, keyless, or cannot be classified
    // (the caller declines the fix in that case).
    private static bool TryGetFluentKeyConfiguration(
        SemanticModel semanticModel,
        ITypeSymbol entityType,
        CancellationToken cancellationToken,
        out string? fluentKeyName
    )
    {
        fluentKeyName = null;
        var configured = false;

        foreach (var tree in semanticModel.Compilation.SyntaxTrees)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var model =
                tree == semanticModel.SyntaxTree
                    ? semanticModel
                    : semanticModel.Compilation.GetSemanticModel(tree);
            var root = tree.GetRoot(cancellationToken);

            foreach (
                var invocationSyntax in root.DescendantNodes().OfType<InvocationExpressionSyntax>()
            )
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (
                    invocationSyntax.Expression is not MemberAccessExpressionSyntax memberAccess
                    || memberAccess.Name.Identifier.ValueText is not ("HasKey" or "HasNoKey")
                    || model.GetOperation(invocationSyntax, cancellationToken)
                        is not IInvocationOperation invocation
                    || !TryGetEntityTypeBuilderEntity(
                        invocation.GetInvocationReceiverType(),
                        out var configuredEntity
                    )
                    || !SymbolEqualityComparer.Default.Equals(configuredEntity, entityType)
                )
                {
                    continue;
                }

                configured = true;

                if (memberAccess.Name.Identifier.ValueText == "HasNoKey")
                    return true;

                if (!TryClassifyFluentKeyArgument(invocation, configuredEntity, out var keyName))
                    return true;

                if (fluentKeyName != null && fluentKeyName != keyName)
                {
                    // Conflicting single-key configurations: no key can be
                    // proven, so decline (null name with configured = true).
                    fluentKeyName = null;
                    return true;
                }

                fluentKeyName ??= keyName;
            }
        }

        return configured;
    }

    // Classifies the first HasKey argument. Returns false when the argument
    // is composite or cannot be proven to name exactly one key property.
    private static bool TryClassifyFluentKeyArgument(
        IInvocationOperation invocation,
        ITypeSymbol entityType,
        out string keyName
    )
    {
        keyName = null!;

        var argument = invocation.Arguments.FirstOrDefault()?.Value.UnwrapConversions();
        if (argument == null)
            return false;

        if (argument is IAnonymousFunctionOperation lambda)
        {
            var body = lambda.Body.Operations.FirstOrDefault();
            if (body is IReturnOperation returnOperation)
                body = returnOperation.ReturnedValue;

            body = body?.UnwrapConversions();
            if (body == null)
                return false;

            if (body.Type is { IsAnonymousType: true } anonymousType)
            {
                var properties = anonymousType
                    .GetMembers()
                    .OfType<IPropertySymbol>()
                    .Where(property => !property.IsImplicitlyDeclared)
                    .ToList();
                if (properties.Count != 1)
                    return false;

                keyName = properties[0].Name;
                return true;
            }

            if (
                body is IPropertyReferenceOperation propertyReference
                && propertyReference.Instance?.UnwrapConversions()
                    is IParameterReferenceOperation parameterReference
                && SymbolEqualityComparer.Default.Equals(
                    parameterReference.Parameter,
                    lambda.Symbol.Parameters.FirstOrDefault()
                )
            )
            {
                keyName = propertyReference.Property.Name;
                return true;
            }

            return false;
        }

        if (argument is ILiteralOperation)
        {
            // string form: HasKey("Id") or HasKey("TenantId", "Id")
            var names = invocation
                .Arguments.Select(arg => arg.Value.UnwrapConversions())
                .OfType<ILiteralOperation>()
                .Select(literal =>
                    literal.ConstantValue.HasValue ? literal.ConstantValue.Value as string : null
                )
                .ToList();
            if (names.Count != 1 || names[0] == null)
                return false;

            // A string-form key naming no real public property (typo or
            // stale rename) would emit a non-compiling OrderBy: decline.
            if (
                !entityType
                    .GetMembers(names[0]!)
                    .OfType<IPropertySymbol>()
                    .Any(property => property.DeclaredAccessibility == Accessibility.Public)
            )
                return false;

            keyName = names[0]!;
            return true;
        }

        if (argument is IArrayCreationOperation arrayCreation && arrayCreation.Initializer != null)
        {
            var names = arrayCreation
                .Initializer.ElementValues.Select(value => value.UnwrapConversions())
                .OfType<ILiteralOperation>()
                .Select(literal =>
                    literal.ConstantValue.HasValue ? literal.ConstantValue.Value as string : null
                )
                .ToList();
            if (names.Count != 1 || names[0] == null)
                return false;

            // A string-form key naming no real public property (typo or
            // stale rename) would emit a non-compiling OrderBy: decline.
            if (
                !entityType
                    .GetMembers(names[0]!)
                    .OfType<IPropertySymbol>()
                    .Any(property => property.DeclaredAccessibility == Accessibility.Public)
            )
                return false;

            keyName = names[0]!;
            return true;
        }

        return false;
    }

    private static bool TryGetEntityTypeBuilderEntity(
        ITypeSymbol? receiverType,
        out ITypeSymbol entityType
    )
    {
        entityType = null!;

        if (
            receiverType is not INamedTypeSymbol namedType
            || !namedType.IsGenericType
            || namedType.TypeArguments.Length != 1
            || namedType.Name != "EntityTypeBuilder"
        )
        {
            return false;
        }

        var namespaceName = namedType.ContainingNamespace?.ToString();
        if (
            namespaceName
            is not (
                "Microsoft.EntityFrameworkCore"
                or "Microsoft.EntityFrameworkCore.Metadata.Builders"
            )
        )
            return false;

        entityType = namedType.TypeArguments[0];
        return true;
    }

    private static int CountPrimaryKeyParts(AttributeData attribute)
    {
        // [PrimaryKey] accepts either a params string[] of property names or
        // a single property name plus additional names. Count both positional
        // and array-valued arguments.
        var count = 0;
        foreach (var arg in attribute.ConstructorArguments)
        {
            if (arg.Kind == TypedConstantKind.Array)
                count += arg.Values.Length;
            else
                count += 1;
        }

        return count;
    }
}
