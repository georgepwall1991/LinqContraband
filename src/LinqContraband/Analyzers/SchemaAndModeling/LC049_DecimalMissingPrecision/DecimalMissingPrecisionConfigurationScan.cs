using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LinqContraband.Analyzers.LC049_DecimalMissingPrecision;

public sealed partial class DecimalMissingPrecisionAnalyzer
{
    private static void ScanOnModelCreating(
        INamedTypeSymbol dbContextType,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        foreach (var methodName in new[] { "OnModelCreating", "ConfigureConventions" })
        {
            foreach (var method in dbContextType.GetMembers(methodName).OfType<IMethodSymbol>())
            {
                foreach (var syntaxRef in method.DeclaringSyntaxReferences)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var syntax = syntaxRef.GetSyntax(cancellationToken);
                    ProcessConfigurationSyntax(syntax, compilationModel, null, scan, cancellationToken);
                }
            }
        }
    }

    private static void ScanEntityTypeConfigurations(
        CompilationModel compilationModel,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        var configInterface =
            compilationModel.Compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.IEntityTypeConfiguration`1");
        if (configInterface == null)
            return;

        foreach (var type in compilationModel.GetAllTypes(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            foreach (var iface in type.AllInterfaces)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!SymbolEqualityComparer.Default.Equals(iface.OriginalDefinition, configInterface) ||
                    iface.TypeArguments.Length == 0 ||
                    iface.TypeArguments[0] is not INamedTypeSymbol entityType)
                {
                    continue;
                }

                var configureMethod = type.GetMembers("Configure").OfType<IMethodSymbol>().FirstOrDefault();
                if (configureMethod == null)
                    continue;

                foreach (var syntaxRef in configureMethod.DeclaringSyntaxReferences)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var syntax = syntaxRef.GetSyntax(cancellationToken);
                    ProcessConfigurationSyntax(syntax, compilationModel, entityType, scan, cancellationToken);
                }
            }
        }
    }

    private static void ProcessConfigurationSyntax(
        SyntaxNode syntax,
        CompilationModel compilationModel,
        INamedTypeSymbol? configuredEntityType,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        var builderLocals = BuildBuilderLocalMap(syntax, compilationModel, cancellationToken);

        foreach (var invocation in syntax.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
                continue;

            var methodName = memberAccess.Name.Identifier.Text;
            switch (methodName)
            {
                case "OwnsOne":
                case "OwnsMany":
                    var ownedType = ResolveOwnedType(invocation, compilationModel, configuredEntityType, cancellationToken);
                    if (ownedType != null)
                        scan.OwnedEntities.Add(ownedType);
                    break;

                case "HasPrecision":
                case "HasColumnType":
                case "HasConversion":
                case "HavePrecision":
                case "HaveColumnType":
                    RecordConfiguredProperty(invocation, compilationModel, configuredEntityType,
                        builderLocals, scan, cancellationToken);
                    break;

                case "Ignore":
                    RecordIgnoredProperty(invocation, compilationModel, configuredEntityType,
                        builderLocals, scan, cancellationToken);
                    break;
            }
        }
    }

    private static void RecordConfiguredProperty(
        InvocationExpressionSyntax invocation,
        CompilationModel compilationModel,
        INamedTypeSymbol? configuredEntityType,
        Dictionary<string, INamedTypeSymbol?> builderLocals,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        // modelBuilder.Properties<decimal>().HavePrecision(...) configures every decimal column.
        if (IsGlobalDecimalConfiguration(invocation))
        {
            scan.HasGlobalDecimalConfiguration = true;
            return;
        }

        var propertyCall = FindCallInReceiverChain(invocation, "Property");
        if (propertyCall == null)
            return;

        var propertyName = ExtractPropertyName(propertyCall);
        if (propertyName == null)
            return;

        var entityType = ResolveEntityContext(propertyCall, compilationModel, configuredEntityType,
            builderLocals, scan, cancellationToken);

        if (entityType == null)
            scan.AmbiguousConfiguredNames.Add(propertyName);
        else
            scan.ConfiguredProperties.Add(GetPropertyKey(entityType, propertyName));
    }

    private static void RecordIgnoredProperty(
        InvocationExpressionSyntax invocation,
        CompilationModel compilationModel,
        INamedTypeSymbol? configuredEntityType,
        Dictionary<string, INamedTypeSymbol?> builderLocals,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        var propertyName = ExtractPropertyName(invocation);
        if (propertyName == null)
            return;

        var entityType = ResolveEntityContext(invocation, compilationModel, configuredEntityType,
            builderLocals, scan, cancellationToken);

        if (entityType == null)
            scan.AmbiguousConfiguredNames.Add(propertyName);
        else
            scan.IgnoredProperties.Add(GetPropertyKey(entityType, propertyName));
    }

    private static bool IsGlobalDecimalConfiguration(InvocationExpressionSyntax invocation)
    {
        // Descend the receiver chain: configurationBuilder.Properties<decimal>().HavePrecision(...)
        var current = invocation;
        while (true)
        {
            if (IsPropertiesOfDecimalCall(current))
                return true;

            if (current.Expression is MemberAccessExpressionSyntax memberAccess &&
                memberAccess.Expression is InvocationExpressionSyntax inner)
            {
                current = inner;
                continue;
            }

            return false;
        }
    }

    private static bool IsPropertiesOfDecimalCall(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
            return false;

        if (memberAccess.Name is not GenericNameSyntax generic || generic.Identifier.Text != "Properties")
            return false;

        return generic.TypeArgumentList.Arguments.Count == 1 &&
               generic.TypeArgumentList.Arguments[0].ToString() == "decimal";
    }

    private static InvocationExpressionSyntax? FindCallInReceiverChain(
        ExpressionSyntax expression,
        string methodName)
    {
        var current = expression;
        while (true)
        {
            switch (current)
            {
                case InvocationExpressionSyntax invocation:
                    if (invocation.Expression is MemberAccessExpressionSyntax invocationAccess &&
                        invocationAccess.Name.Identifier.Text == methodName)
                        return invocation;
                    current = invocation.Expression;
                    continue;
                case MemberAccessExpressionSyntax memberAccess:
                    current = memberAccess.Expression;
                    continue;
                default:
                    return null;
            }
        }
    }

    private static string? ExtractPropertyName(InvocationExpressionSyntax propertyCall)
    {
        if (propertyCall.ArgumentList.Arguments.Count == 0)
            return null;

        var argument = propertyCall.ArgumentList.Arguments[0].Expression;

        // builder.Property("Price") / builder.Ignore("Price")
        if (argument is LiteralExpressionSyntax literal)
            return literal.Token.ValueText;

        // builder.Property(nameof(Order.Price))
        if (argument is InvocationExpressionSyntax nameofInvocation &&
            nameofInvocation.Expression is IdentifierNameSyntax nameofIdentifier &&
            nameofIdentifier.Identifier.Text == "nameof" &&
            nameofInvocation.ArgumentList.Arguments.Count == 1)
        {
            return ExtractLastMemberName(nameofInvocation.ArgumentList.Arguments[0].Expression);
        }

        // builder.Property(e => e.Price) / builder.Property(e => (object)e.Price)
        if (argument is LambdaExpressionSyntax lambda)
        {
            var body = lambda switch
            {
                SimpleLambdaExpressionSyntax simple => simple.Body,
                ParenthesizedLambdaExpressionSyntax parenthesized => parenthesized.Body,
                _ => null
            };

            return body is ExpressionSyntax bodyExpression
                ? ExtractLastMemberName(bodyExpression)
                : null;
        }

        return null;
    }

    private static string? ExtractLastMemberName(ExpressionSyntax expression)
    {
        while (true)
        {
            switch (expression)
            {
                case MemberAccessExpressionSyntax memberAccess:
                    return memberAccess.Name.Identifier.Text;
                case CastExpressionSyntax cast:
                    expression = cast.Expression;
                    continue;
                case ParenthesizedExpressionSyntax parenthesized:
                    expression = parenthesized.Expression;
                    continue;
                default:
                    return null;
            }
        }
    }

    private static INamedTypeSymbol? ResolveEntityContext(
        InvocationExpressionSyntax propertyCall,
        CompilationModel compilationModel,
        INamedTypeSymbol? configuredEntityType,
        Dictionary<string, INamedTypeSymbol?> builderLocals,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        // Inside an OwnsOne/OwnsMany configuration lambda the builder targets the owned type.
        var ownsCall = FindEnclosingOwnsCall(propertyCall);
        if (ownsCall != null)
        {
            var ownedType = ResolveOwnedType(ownsCall, compilationModel, configuredEntityType, cancellationToken);
            if (ownedType != null)
                return ownedType;

            // Inside an owned-type lambda but the owned type cannot be resolved: suppress by name.
            var name = ExtractPropertyName(propertyCall);
            if (name != null)
                scan.AmbiguousConfiguredNames.Add(name);
            return null;
        }

        // modelBuilder.Entity<T>().Property(...) chains name the entity directly.
        var entityCall = FindCallInReceiverChain(propertyCall, "Entity");
        if (entityCall != null)
            return ResolveEntityTypeArgument(entityCall, compilationModel, cancellationToken);

        // A single-assignment builder local (var order = modelBuilder.Entity<Order>(); order.Property(...)).
        var root = ExtractRootIdentifier(propertyCall);
        if (root != null && builderLocals.TryGetValue(root.Identifier.Text, out var localEntity))
            return localEntity;

        // Inside IEntityTypeConfiguration<T>.Configure the builder targets T.
        return configuredEntityType;
    }

    private static InvocationExpressionSyntax? FindEnclosingOwnsCall(SyntaxNode node)
    {
        var current = node.Parent;
        while (current != null)
        {
            if (current is LambdaExpressionSyntax lambda &&
                lambda.Parent is ArgumentSyntax argument &&
                argument.Parent is ArgumentListSyntax argumentList &&
                argumentList.Parent is InvocationExpressionSyntax ownsCall &&
                ownsCall.Expression is MemberAccessExpressionSyntax ownsAccess &&
                ownsAccess.Name.Identifier.Text is "OwnsOne" or "OwnsMany")
            {
                return ownsCall;
            }

            current = current.Parent;
        }

        return null;
    }

    private static INamedTypeSymbol? ResolveOwnedType(
        InvocationExpressionSyntax ownsCall,
        CompilationModel compilationModel,
        INamedTypeSymbol? configuredEntityType,
        CancellationToken cancellationToken)
    {
        if (ownsCall.Expression is not MemberAccessExpressionSyntax memberAccess)
            return null;

        // OwnsOne<T>() / OwnsMany<T>() generic overloads name the owned type directly.
        if (memberAccess.Name is GenericNameSyntax generic &&
            generic.TypeArgumentList.Arguments.Count == 1)
        {
            return ResolveTypeName(generic.TypeArgumentList.Arguments[0].ToString(), compilationModel, cancellationToken);
        }

        // OwnsOne(e => e.Address): resolve the navigation property's type on the owning entity.
        var navName = ExtractPropertyName(ownsCall);
        if (navName == null)
            return null;

        var ownerType = configuredEntityType;
        if (ownerType == null)
        {
            // modelBuilder.Entity<Order>().OwnsOne(o => o.Total, ...): the owner comes from the chain.
            var entityCall = FindCallInReceiverChain(memberAccess.Expression, "Entity");
            if (entityCall != null)
                ownerType = ResolveEntityTypeArgument(entityCall, compilationModel, cancellationToken);
        }

        if (ownerType == null)
            return null;

        var navProperty = FindProperty(ownerType, navName);
        return navProperty?.Type as INamedTypeSymbol;
    }

    private static IPropertySymbol? FindProperty(INamedTypeSymbol entityType, string name)
    {
        var current = entityType;
        while (current != null && current.SpecialType != SpecialType.System_Object)
        {
            foreach (var member in current.GetMembers(name))
            {
                if (member is IPropertySymbol property)
                    return property;
            }

            current = current.BaseType;
        }

        return null;
    }

    private static INamedTypeSymbol? ResolveEntityTypeArgument(
        InvocationExpressionSyntax entityCall,
        CompilationModel compilationModel,
        CancellationToken cancellationToken)
    {
        if (entityCall.Expression is MemberAccessExpressionSyntax memberAccess)
        {
            // modelBuilder.Entity<Order>()
            if (memberAccess.Name is GenericNameSyntax generic &&
                generic.TypeArgumentList.Arguments.Count == 1)
            {
                return ResolveTypeName(generic.TypeArgumentList.Arguments[0].ToString(), compilationModel, cancellationToken);
            }

            // modelBuilder.Entity("Namespace.Order")
            if (entityCall.ArgumentList.Arguments.Count > 0 &&
                entityCall.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax literal)
            {
                return compilationModel.FindTypeByName(literal.Token.ValueText, cancellationToken);
            }
        }

        return null;
    }

    private static INamedTypeSymbol? ResolveTypeName(
        string typeName,
        CompilationModel compilationModel,
        CancellationToken cancellationToken)
    {
        return compilationModel.FindTypeByName(typeName, cancellationToken);
    }

    private static IdentifierNameSyntax? ExtractRootIdentifier(ExpressionSyntax expression)
    {
        var current = expression;
        while (true)
        {
            switch (current)
            {
                case MemberAccessExpressionSyntax memberAccess:
                    current = memberAccess.Expression;
                    continue;
                case InvocationExpressionSyntax invocation:
                    current = invocation.Expression;
                    continue;
                case IdentifierNameSyntax identifier:
                    return identifier;
                default:
                    return null;
            }
        }
    }

    private static Dictionary<string, INamedTypeSymbol?> BuildBuilderLocalMap(
        SyntaxNode syntax,
        CompilationModel compilationModel,
        CancellationToken cancellationToken)
    {
        // Track single-assignment locals bound to Entity<T>() chains:
        //   var order = modelBuilder.Entity<Order>();
        //   order.Property(o => o.Price).HasPrecision(18, 4);
        var locals = new Dictionary<string, INamedTypeSymbol?>(System.StringComparer.Ordinal);
        var assigned = new HashSet<string>(System.StringComparer.Ordinal);

        foreach (var declarator in syntax.DescendantNodes().OfType<VariableDeclaratorSyntax>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (declarator.Initializer?.Value is not InvocationExpressionSyntax initializer)
                continue;

            var entityCall = FindCallInReceiverChain(initializer, "Entity");
            if (entityCall == null)
                continue;

            var entityType = ResolveEntityTypeArgument(entityCall, compilationModel, cancellationToken);
            locals[declarator.Identifier.Text] = entityType;
        }

        // A reassigned local is ambiguous: drop it so lookups fall back to configuredEntityType.
        foreach (var assignment in syntax.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.Left is IdentifierNameSyntax identifier)
                assigned.Add(identifier.Identifier.Text);
        }

        foreach (var name in assigned)
            locals.Remove(name);

        return locals;
    }
}
