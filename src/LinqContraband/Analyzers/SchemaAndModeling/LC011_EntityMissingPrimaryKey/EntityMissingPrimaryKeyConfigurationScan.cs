using System.Collections.Generic;
using System.Linq;
using System.Threading;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LinqContraband.Analyzers.LC011_EntityMissingPrimaryKey;

public sealed partial class EntityMissingPrimaryKeyAnalyzer
{
    private static void ScanOnModelCreating(
        INamedTypeSymbol dbContextType,
        HashSet<INamedTypeSymbol> configuredEntities,
        HashSet<INamedTypeSymbol> keylessEntities,
        HashSet<INamedTypeSymbol> ownedEntities,
        CompilationModel compilationModel,
        CancellationToken cancellationToken)
    {
        var methods = dbContextType.GetMembers("OnModelCreating");
        if (methods.IsEmpty || methods[0] is not IMethodSymbol onModelCreating)
            return;

        var visitedMethods = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        ScanModelConfigurationMethod(
            onModelCreating,
            dbContextType,
            configuredEntities,
            keylessEntities,
            ownedEntities,
            compilationModel,
            visitedMethods,
            depth: 0,
            cancellationToken);
    }

    private static bool IsEntityFrameworkCoreMethod(
        InvocationExpressionSyntax invocation,
        SyntaxNode methodSyntax,
        CompilationModel compilationModel,
        ref SemanticModel? semanticModel,
        ref bool semanticModelResolved,
        CancellationToken cancellationToken)
    {
        if (!semanticModelResolved)
        {
            semanticModelResolved = true;
            semanticModel = compilationModel.GetSemanticModel(methodSyntax.SyntaxTree);
        }

        if (semanticModel == null)
            return false;

        // A lambda argument that does not bind yet leaves only candidates; accept them when all are EF Core's.
        var compilationAssembly = compilationModel.Compilation.Assembly;
        var symbolInfo = semanticModel.GetSymbolInfo(invocation, cancellationToken);
        if (symbolInfo.Symbol is IMethodSymbol method)
            return IsDeclaredByEntityFrameworkCore(method, compilationAssembly);

        return !symbolInfo.CandidateSymbols.IsEmpty &&
               symbolInfo.CandidateSymbols.All(candidate =>
                   candidate is IMethodSymbol && IsDeclaredByEntityFrameworkCore(candidate, compilationAssembly));
    }

    // The namespace alone is not enough: a project can declare its own method inside
    // Microsoft.EntityFrameworkCore. The method must also come from the referenced core EF Core
    // assembly, which is where EF Core declares UsingEntity; a name prefix would admit third-party
    // packages such as Microsoft.EntityFrameworkCore.Extensions.
    private static bool IsDeclaredByEntityFrameworkCore(ISymbol method, IAssemblySymbol compilationAssembly)
    {
        var assembly = method.ContainingAssembly;
        if (assembly == null ||
            SymbolEqualityComparer.Default.Equals(assembly, compilationAssembly) ||
            !string.Equals(assembly.Name, "Microsoft.EntityFrameworkCore", System.StringComparison.Ordinal))
        {
            return false;
        }

        var ns = method.ContainingType?.ContainingNamespace?.ToDisplayString();
        return ns != null &&
               (ns == "Microsoft.EntityFrameworkCore" ||
                ns.StartsWith("Microsoft.EntityFrameworkCore.", System.StringComparison.Ordinal));
    }

    // OnModelCreating often hands the ModelBuilder to helpers, such as a static
    // `AddressData.OnModelCreating(builder)` on each entity or a `builder.ConfigureUsers()`
    // extension, or passes `builder.Entity<User>()` to one, so source methods that take a
    // ModelBuilder or an EntityTypeBuilder<T> are scanned as part of it.
    private const int MaxModelConfigurationHelperDepth = 4;

    private static void ScanModelConfigurationMethod(
        IMethodSymbol method,
        INamedTypeSymbol dbContextType,
        HashSet<INamedTypeSymbol> configuredEntities,
        HashSet<INamedTypeSymbol> keylessEntities,
        HashSet<INamedTypeSymbol> ownedEntities,
        CompilationModel compilationModel,
        HashSet<IMethodSymbol> visitedMethods,
        int depth,
        CancellationToken cancellationToken)
    {
        if (!visitedMethods.Add(method.OriginalDefinition))
            return;

        foreach (var syntaxRef in method.DeclaringSyntaxReferences)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var syntax = syntaxRef.GetSyntax(cancellationToken);
            var builderVariables = CollectConfigureBuilderParameters(method);
            if (TryGetExtensionBlockReceiver(method, compilationModel, cancellationToken, out var receiver) &&
                TryGetEntityTypeBuilderEntity(receiver.Type, out var receiverEntity))
            {
                builderVariables[receiver.Name] = receiverEntity;
            }

            SemanticModel? semanticModel = null;
            var semanticModelResolved = false;

            foreach (var invocation in syntax.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                cancellationToken.ThrowIfCancellationRequested();

                var methodName = invocation.Expression switch
                {
                    MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
                    IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                    GenericNameSyntax generic => generic.Identifier.ValueText,
                    _ => null
                };
                if (methodName == null)
                    continue;

                if (invocation.Expression is MemberAccessExpressionSyntax memberAccess)
                {
                    if (methodName == "HasKey" &&
                        TryResolveEntityTypeFromBuilderExpression(memberAccess.Expression, builderVariables, compilationModel, cancellationToken, out var configuredEntity))
                    {
                        configuredEntities.Add(configuredEntity);
                        continue;
                    }

                    if (methodName == "HasNoKey" &&
                        TryResolveEntityTypeFromBuilderExpression(memberAccess.Expression, builderVariables, compilationModel, cancellationToken, out var keylessEntity))
                    {
                        keylessEntities.Add(keylessEntity);
                        continue;
                    }

                    if (methodName is "OwnsOne" or "OwnsMany" &&
                        TryGetOwnedEntityType(invocation, memberAccess, builderVariables, compilationModel, cancellationToken, out var ownedEntity))
                    {
                        ownedEntities.Add(ownedEntity);
                        continue;
                    }

                    // HasMany(...).WithMany(...).UsingEntity<PostTag>(...): EF Core keys a many-to-many
                    // join entity by convention with the composite of its two foreign keys. The call must
                    // bind to EF Core's own UsingEntity, so a user method with the same name does not count.
                    if (methodName == "UsingEntity" &&
                        memberAccess.Name is GenericNameSyntax { TypeArgumentList.Arguments.Count: 1 } usingEntity &&
                        IsEntityFrameworkCoreMethod(invocation, syntax, compilationModel, ref semanticModel, ref semanticModelResolved, cancellationToken) &&
                        compilationModel.FindType(usingEntity.TypeArgumentList.Arguments[0], cancellationToken) is { } joinEntity)
                    {
                        configuredEntities.Add(joinEntity);
                        continue;
                    }

                    if (methodName == "ApplyConfiguration")
                    {
                        ScanAppliedConfiguration(invocation, dbContextType, compilationModel, configuredEntities, keylessEntities, cancellationToken);
                        continue;
                    }

                    if (methodName == "ApplyConfigurationsFromAssembly")
                    {
                        if (ShouldScanCurrentAssemblyConfigurations(invocation, dbContextType, compilationModel, cancellationToken))
                            ScanEntityTypeConfigurations(compilationModel, configuredEntities, keylessEntities, cancellationToken);
                        continue;
                    }
                }

                if (depth >= MaxModelConfigurationHelperDepth || methodName is "HasOne" or "HasMany" or "WithOne" or "WithMany" or "Property" or "HasIndex")
                    continue;

                if (!semanticModelResolved)
                {
                    semanticModelResolved = true;
                    semanticModel = compilationModel.GetSemanticModel(syntax.SyntaxTree);
                }

                if (semanticModel == null)
                    continue;

                // builder.Entity<Package>(BuildPackageEntity): the method group builds the entity.
                if (methodName == "Entity")
                {
                    foreach (var argument in invocation.ArgumentList.Arguments)
                    {
                        if (argument.Expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax) ||
                            GetMethodGroupSymbol(semanticModel, argument.Expression, cancellationToken) is not { } builderMethod ||
                            !TryGetModelConfigurationHelper(builderMethod, compilationModel, cancellationToken, out var builderDefinition))
                        {
                            continue;
                        }

                        ScanModelConfigurationMethod(
                            builderDefinition,
                            dbContextType,
                            configuredEntities,
                            keylessEntities,
                            ownedEntities,
                            compilationModel,
                            visitedMethods,
                            depth + 1,
                            cancellationToken);
                    }

                    continue;
                }

                if (semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is IMethodSymbol helper &&
                    TryGetModelConfigurationHelper(helper, compilationModel, cancellationToken, out var helperDefinition))
                {
                    ScanModelConfigurationMethod(
                        helperDefinition,
                        dbContextType,
                        configuredEntities,
                        keylessEntities,
                        ownedEntities,
                        compilationModel,
                        visitedMethods,
                        depth + 1,
                        cancellationToken);
                }
            }
        }
    }

    private static bool TryGetModelConfigurationHelper(
        IMethodSymbol method,
        CompilationModel compilationModel,
        CancellationToken cancellationToken,
        out IMethodSymbol helper)
    {
        helper = (method.ReducedFrom ?? method).OriginalDefinition;
        if (helper.DeclaringSyntaxReferences.IsEmpty)
            return false;

        foreach (var parameter in helper.Parameters)
        {
            if (IsModelConfigurationBuilderType(parameter.Type))
                return true;
        }

        return TryGetExtensionBlockReceiver(helper, compilationModel, cancellationToken, out var receiver) &&
               IsModelConfigurationBuilderType(receiver.Type);
    }

    private static bool IsModelConfigurationBuilderType(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { Name: "ModelBuilder" } namedType &&
            namedType.ContainingNamespace.IsEfCoreRoot())
        {
            return true;
        }

        return TryGetEntityTypeBuilderEntity(type, out _);
    }

    private static IMethodSymbol? GetMethodGroupSymbol(
        SemanticModel semanticModel,
        ExpressionSyntax expression,
        CancellationToken cancellationToken)
    {
        var symbolInfo = semanticModel.GetSymbolInfo(expression, cancellationToken);
        if (symbolInfo.Symbol is IMethodSymbol method)
            return method;

        return symbolInfo.CandidateSymbols.Length == 1 ? symbolInfo.CandidateSymbols[0] as IMethodSymbol : null;
    }

    private static void ScanAppliedConfiguration(
        InvocationExpressionSyntax invocation,
        INamedTypeSymbol dbContextType,
        CompilationModel compilationModel,
        HashSet<INamedTypeSymbol> configuredEntities,
        HashSet<INamedTypeSymbol> keylessEntities,
        CancellationToken cancellationToken)
    {
        var configurationExpression = invocation.ArgumentList.Arguments.FirstOrDefault()?.Expression;
        var configType = configurationExpression == null
            ? null
            : ResolveConfigurationType(configurationExpression, dbContextType, compilationModel, cancellationToken);
        if (configType == null)
            return;

        if (!TryGetConfiguredEntityType(configType, out var entityType))
            return;

        var (hasKey, hasNoKey) = CheckConfigureMethod(configType, entityType, compilationModel, configuredEntities, cancellationToken);

        if (hasKey)
            configuredEntities.Add(entityType);

        if (hasNoKey)
            keylessEntities.Add(entityType);
    }
}
