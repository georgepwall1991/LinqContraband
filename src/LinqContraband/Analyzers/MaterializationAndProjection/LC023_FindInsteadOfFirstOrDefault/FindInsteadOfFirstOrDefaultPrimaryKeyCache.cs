using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC023_FindInsteadOfFirstOrDefault;

internal static partial class FindInsteadOfFirstOrDefaultKeyAnalysis
{
    internal sealed partial class PrimaryKeyCache
    {
        private readonly object syncRoot = new();
        private readonly Compilation compilation;
        private readonly bool allowFullScan;
        private readonly bool useConventionFallbackWhenConfigurationUnknown;
        private readonly ConcurrentDictionary<ITypeSymbol, ConfiguredPrimaryKey> configuredPrimaryKeys =
            new(SymbolEqualityComparer.Default);
        private readonly ConcurrentDictionary<SyntaxTree, byte> scannedTrees = new();
        private bool fullyScanned;

        internal PrimaryKeyCache(
            Compilation compilation,
            bool allowFullScan,
            bool useConventionFallbackWhenConfigurationUnknown)
        {
            this.compilation = compilation;
            this.allowFullScan = allowFullScan;
            this.useConventionFallbackWhenConfigurationUnknown = useConventionFallbackWhenConfigurationUnknown;
        }

        public string? TryFindSafePrimaryKey(ITypeSymbol entityType, CancellationToken cancellationToken)
        {
            var configuredKey = TryGetConfiguredPrimaryKey(entityType, cancellationToken, out var primaryKey)
                ? primaryKey
                : ConfiguredPrimaryKey.NotConfigured;

            if (configuredKey.IsConfigured)
                return configuredKey.PropertyName;

            if (!useConventionFallbackWhenConfigurationUnknown)
                return null;

            // A class-level [PrimaryKey] attribute outranks [Key]/convention
            // fallback: a single part names the key, multiple parts are a
            // composite key with no single lookup property.
            if (TryGetPrimaryKeyAttributeKey(entityType, out var attributeKey))
                return attributeKey;

            // A composite key declared with multiple [Key] properties has no
            // single key property: TryFindPrimaryKey would return the first
            // part and a single-part predicate would be misread as a complete
            // primary-key lookup (with a Find fix that cannot work).
            if (HasCompositeKeyAttribute(entityType))
                return null;

            return entityType.TryFindPrimaryKey();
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

                    var names = new List<string>();
                    foreach (var arg in attr.ConstructorArguments)
                    {
                        if (arg.Kind == TypedConstantKind.Array)
                        {
                            foreach (var value in arg.Values)
                            {
                                if (value.Value is string element)
                                    names.Add(element);
                            }
                        }
                        else if (arg.Value is string single)
                        {
                            names.Add(single);
                        }
                    }

                    if (names.Count != 1)
                        return true;

                    keyName = entityType.GetMembers(names[0]).OfType<IPropertySymbol>()
                        .Any(property => property.DeclaredAccessibility == Accessibility.Public)
                        ? names[0]
                        : null;
                    return true;
                }
            }

            return false;
        }

        private static bool HasCompositeKeyAttribute(ITypeSymbol entityType)
        {
            var count = 0;
            for (var current = entityType; current != null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
            {
                foreach (var member in current.GetMembers())
                {
                    if (member is not IPropertySymbol prop) continue;
                    if (prop.DeclaredAccessibility != Accessibility.Public) continue;

                    foreach (var attr in prop.GetAttributes())
                    {
                        if (attr.AttributeClass is { Name: "KeyAttribute" } attrClass &&
                            attrClass.ContainingNamespace?.ToString() == "System.ComponentModel.DataAnnotations" &&
                            ++count >= 2)
                            return true;
                    }
                }
            }

            return false;
        }

        public void RegisterConfiguredPrimaryKey(IInvocationOperation invocation)
        {
            if (invocation.TargetMethod.Name != "HasKey" ||
                !TryGetEntityTypeBuilderEntity(invocation.GetInvocationReceiverType(), out var entityType))
            {
                return;
            }

            configuredPrimaryKeys.TryAdd(
                entityType,
                AnalyzeKeyArgument(invocation.Arguments.FirstOrDefault()?.Value));
        }

        public void EnsureSyntaxTreeScanned(
            SyntaxTree syntaxTree,
            SemanticModel semanticModel,
            CancellationToken cancellationToken)
        {
            if (!scannedTrees.TryAdd(syntaxTree, 0))
                return;

            var root = syntaxTree.GetRoot(cancellationToken);
            foreach (var invocationSyntax in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (invocationSyntax.Expression is not MemberAccessExpressionSyntax memberAccess ||
                    memberAccess.Name.Identifier.ValueText is not ("HasKey" or "HasQueryFilter"))
                {
                    continue;
                }

                if (semanticModel.GetOperation(invocationSyntax, cancellationToken) is IInvocationOperation invocation)
                {
                    RegisterConfiguredPrimaryKey(invocation);
                    RegisterQueryFilter(invocation);
                }
            }
        }

        private bool TryGetConfiguredPrimaryKey(
            ITypeSymbol entityType,
            CancellationToken cancellationToken,
            out ConfiguredPrimaryKey primaryKey)
        {
            if (configuredPrimaryKeys.TryGetValue(entityType, out primaryKey))
                return true;

            if (!allowFullScan)
                return false;

            EnsureFullyScanned(cancellationToken);
            return configuredPrimaryKeys.TryGetValue(entityType, out primaryKey);
        }

        private void EnsureFullyScanned(CancellationToken cancellationToken)
        {
            if (fullyScanned)
                return;

            lock (syncRoot)
            {
                if (fullyScanned)
                    return;

                BuildConfiguredPrimaryKeys(compilation, this, cancellationToken);
                fullyScanned = true;
            }
        }
    }
}
