using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace LinqContraband.Analyzers.LC049_DecimalMissingPrecision;

public sealed partial class DecimalMissingPrecisionAnalyzer
{
    private sealed class CompilationModel
    {
        private readonly object syncRoot = new();
        private readonly Compilation compilation;
        private readonly Dictionary<string, INamedTypeSymbol?> typeLookupCache = new(StringComparer.Ordinal);
        private TypeIndex? typeIndex;

        public CompilationModel(Compilation compilation)
        {
            this.compilation = compilation;
        }

        public Compilation Compilation => compilation;

        public IReadOnlyList<INamedTypeSymbol> GetAllTypes(CancellationToken cancellationToken)
        {
            return GetTypeIndex(cancellationToken).AllTypes;
        }

        public INamedTypeSymbol? FindTypeByName(string typeName, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            lock (syncRoot)
            {
                if (!typeLookupCache.TryGetValue(typeName, out var cachedType))
                {
                    cachedType = FindTypeByNameCore(typeName, cancellationToken);
                    typeLookupCache[typeName] = cachedType;
                }

                return cachedType;
            }
        }

        /// <summary>
        /// EF binds a string entity name to a CLR type only on an exact full-name
        /// match; anything else is a shared-type entity. Short-name and suffix
        /// matches must not resolve here.
        /// </summary>
        public INamedTypeSymbol? FindTypeByNameExact(string typeName, CancellationToken cancellationToken)
        {
            foreach (var type in GetAllTypes(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                // EF names nested types with the CLR '+' separator
                // (Outer+Order), not the C# display form.
                if (type.ToDisplayString() == typeName || EfEntityName(type) == typeName)
                    return type;
            }

            return null;
        }

        /// <summary>
        /// Ignore("Order")/Ignore(nameof(Order)) resolves a unique short name too;
        /// unlike Entity(string), an ambiguous short name binds nothing.
        /// </summary>
        public INamedTypeSymbol? FindTypeByNameOrUniqueShortName(
            string typeName, CancellationToken cancellationToken)
        {
            var exact = FindTypeByNameExact(typeName, cancellationToken);
            if (exact != null)
                return exact;

            INamedTypeSymbol? match = null;
            foreach (var type in GetAllTypes(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (type.Name != typeName)
                    continue;

                if (match != null)
                    return null;

                match = type;
            }

            return match;
        }

        /// <summary>
        /// EF's entity-name form: namespace-qualified with '+' between nested
        /// types (Namespace.Outer+Order).
        /// </summary>
        private static string EfEntityName(INamedTypeSymbol type)
        {
            var name = type.Name;
            var containing = type.ContainingType;
            while (containing != null)
            {
                name = containing.Name + "+" + name;
                containing = containing.ContainingType;
            }

            var ns = type.ContainingNamespace;
            return ns is { IsGlobalNamespace: false } ? ns.ToDisplayString() + "." + name : name;
        }

        private TypeIndex GetTypeIndex(CancellationToken cancellationToken)
        {
            if (typeIndex != null)
                return typeIndex;

            lock (syncRoot)
            {
                typeIndex ??= BuildTypeIndex(cancellationToken);
                return typeIndex;
            }
        }

        private INamedTypeSymbol? FindTypeByNameCore(string typeName, CancellationToken cancellationToken)
        {
            var type = compilation.GetTypeByMetadataName(typeName);
            if (type != null)
                return type;

            return GetTypeIndex(cancellationToken).TryFind(typeName, out var indexedType)
                ? indexedType
                : null;
        }

        private TypeIndex BuildTypeIndex(CancellationToken cancellationToken)
        {
            var result = new List<INamedTypeSymbol>();
            AddNamespaceTypes(compilation.Assembly.GlobalNamespace, result, cancellationToken);
            var lookup = new Dictionary<string, INamedTypeSymbol>(StringComparer.Ordinal);

            foreach (var type in result)
            {
                cancellationToken.ThrowIfCancellationRequested();
                AddLookupName(lookup, type.Name, type);

                var fullName = type.ToDisplayString();
                AddLookupName(lookup, fullName, type);

                for (var index = fullName.IndexOf(".", StringComparison.Ordinal);
                     index >= 0;
                     index = fullName.IndexOf(".", index + 1, StringComparison.Ordinal))
                {
                    if (index + 1 < fullName.Length)
                        AddLookupName(lookup, fullName.Substring(index + 1), type);
                }
            }

            return new TypeIndex(result, lookup);
        }

        private static void AddNamespaceTypes(
            INamespaceSymbol ns,
            List<INamedTypeSymbol> result,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            foreach (var type in ns.GetTypeMembers())
            {
                AddTypeAndNestedTypes(type, result, cancellationToken);
            }

            foreach (var childNs in ns.GetNamespaceMembers())
            {
                AddNamespaceTypes(childNs, result, cancellationToken);
            }
        }

        private static void AddTypeAndNestedTypes(
            INamedTypeSymbol type,
            List<INamedTypeSymbol> result,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            result.Add(type);

            foreach (var nested in type.GetTypeMembers())
            {
                AddTypeAndNestedTypes(nested, result, cancellationToken);
            }
        }

        private static void AddLookupName(
            Dictionary<string, INamedTypeSymbol> lookup,
            string name,
            INamedTypeSymbol type)
        {
            if (name.Length > 0 && !lookup.ContainsKey(name))
                lookup.Add(name, type);
        }
    }

    private sealed class TypeIndex
    {
        private readonly Dictionary<string, INamedTypeSymbol> lookup;

        public TypeIndex(List<INamedTypeSymbol> allTypes, Dictionary<string, INamedTypeSymbol> lookup)
        {
            AllTypes = allTypes;
            this.lookup = lookup;
        }

        public List<INamedTypeSymbol> AllTypes { get; }

        public bool TryFind(string typeName, out INamedTypeSymbol type)
        {
            return lookup.TryGetValue(typeName, out type!);
        }
    }
}
