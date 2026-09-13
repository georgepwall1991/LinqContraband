using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LinqContraband.Analyzers.LC049_DecimalMissingPrecision;

/// <summary>
/// Detects decimal entity properties that rely on EF Core's implicit decimal(18,2) mapping.
/// The default scale silently truncates values that need more than two fractional digits.
/// Diagnostic ID: LC049
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class DecimalMissingPrecisionAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "LC049";
    private const string Category = "Reliability";
    private static readonly LocalizableString Title = "Decimal property relies on implicit EF Core precision";

    private static readonly LocalizableString MessageFormat =
        "Decimal property '{0}' on entity '{1}' has no explicit precision and maps to decimal(18,2). Add [Precision], HasPrecision, or HasColumnType to prevent silent truncation.";

    private static readonly LocalizableString Description =
        "EF Core maps decimal properties to decimal(18,2) by default. Values with more than two fractional digits are silently truncated on save. Declare precision explicitly with the Precision attribute, HasPrecision, or HasColumnType.";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        Title,
        MessageFormat,
        Category,
        DiagnosticSeverity.Warning,
        true,
        Description,
        helpLinkUri: "https://github.com/georgepwall1991/LinqContraband/blob/master/docs/LC049_DecimalMissingPrecision.md");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(InitializeCompilation);
    }

    private static void InitializeCompilation(CompilationStartAnalysisContext context)
    {
        var compilationModel = new CompilationModel(context.Compilation);
        context.RegisterSymbolAction(
            symbolContext => AnalyzeDbContext(symbolContext, compilationModel),
            SymbolKind.NamedType);
    }

    private static void AnalyzeDbContext(SymbolAnalysisContext context, CompilationModel compilationModel)
    {
        context.CancellationToken.ThrowIfCancellationRequested();
        var namedType = (INamedTypeSymbol)context.Symbol;

        if (!namedType.IsDbContext()) return;
        // An abstract context is never instantiated; its model is only realized through
        // concrete derived contexts, which collect inherited DbSets and base configuration.
        if (namedType.IsAbstract) return;
        if (namedType.Name == "DbContext" &&
            namedType.ContainingNamespace?.ToString() == "Microsoft.EntityFrameworkCore")
            return;

        var dbSetEntities = CollectDbSetEntityTypes(namedType);
        // Owned types join the model set during expansion but are not DbSet
        // entities; keep the real DbSet membership for per-entity checks.
        var entityTypes = new HashSet<INamedTypeSymbol>(dbSetEntities, SymbolEqualityComparer.Default);

        var scan = new ConfigurationScan();
        scan.ModelEntities.UnionWith(dbSetEntities);

        // [EntityTypeConfiguration] on a discovered entity runs when EF maps the
        // entity — before OnModelCreating — so its Configure executes before any
        // fluent call and later calls override it. A [NotMapped] entity is never
        // mapped, so its attribute configuration never runs.
        ApplyAttributeConfigurations(
            entityTypes.Where(e => !HasNotMappedAttribute(e)),
            compilationModel, scan, context.CancellationToken);

        // UseModel(prebuilt) in OnConfiguring replaces the model EF would build
        // through OnModelCreating/ConfigureConventions: the supplied model's
        // configuration is opaque to this scan, so reporting would guess.
        if (UsesSuppliedModel(namedType, compilationModel, context.CancellationToken))
            return;

        ScanOnModelCreating(namedType, compilationModel, scan, context.CancellationToken);

        // Entities mapped only via Entity<T>() (no DbSet) join the model too:
        // they need checking and seed owned-type expansion.
        entityTypes.UnionWith(scan.ModelEntities);

        // Owned types discovered late (via OwnsOne or [Owned]) may themselves carry
        // [EntityTypeConfiguration] attributes or declare further owned navigations,
        // so collect, scan, and expand until the entity set stops growing.
        while (true)
        {
            var before = entityTypes.Count;
            CollectAttributeAppliedConfigurations(entityTypes, scan);
            ScanEntityTypeConfigurations(compilationModel, scan, context.CancellationToken);
            ExpandOwnedEntities(entityTypes, scan, context.CancellationToken);
            if (entityTypes.Count == before)
                break;
        }
        // A property shared across a hierarchy warns once: the same declaration
        // location reported for Base and Derived is one defect.
        var reportedLocations = new HashSet<(SyntaxTree, int)>();
        foreach (var entityType in entityTypes)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (scan.IgnoredEntities.Contains(entityType)) continue;
            CheckEntityForMissingPrecision(entityType, dbSetEntities, entityTypes, scan,
                context, reportedLocations);
        }
    }

    /// <summary>
    /// Whether any OnConfiguring override in the context's hierarchy calls
    /// UseModel(...): EF then uses the supplied model instead of running
    /// OnModelCreating, so the scanned configuration does not describe the
    /// runtime model.
    /// </summary>
    private static bool UsesSuppliedModel(
        INamedTypeSymbol dbContextType,
        CompilationModel compilationModel,
        System.Threading.CancellationToken cancellationToken)
    {
        for (var current = dbContextType;
             current != null && current.SpecialType != SpecialType.System_Object;
             current = current.BaseType)
        {
            foreach (var method in current.GetMembers("OnConfiguring")
                         .OfType<IMethodSymbol>())
            {
                foreach (var syntaxRef in method.DeclaringSyntaxReferences)
                {
                    var syntax = syntaxRef.GetSyntax(cancellationToken);
                    if (!compilationModel.Compilation.SyntaxTrees.Contains(
                            syntax.SyntaxTree))
                        continue;

                    var model = compilationModel.Compilation.GetSemanticModel(
                        syntax.SyntaxTree);
                    foreach (var invocation in syntax.DescendantNodes()
                                 .OfType<InvocationExpressionSyntax>())
                    {
                        if (invocation.Expression is MemberAccessExpressionSyntax
                            {
                                Name.Identifier.Text: "UseModel"
                            } &&
                            model.GetSymbolInfo(invocation, cancellationToken).Symbol
                                is IMethodSymbol useModel &&
                            useModel.ContainingType?.Name == "DbContextOptionsBuilder")
                            return true;
                    }
                }
            }
        }

        return false;
    }

    private static HashSet<INamedTypeSymbol> CollectDbSetEntityTypes(INamedTypeSymbol dbContextType)
    {
        var entityTypes = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        // DbSet properties may be declared on a base context; the concrete context's
        // model includes them, so walk the base chain.
        var current = dbContextType;
        while (current != null && current.SpecialType != SpecialType.System_Object)
        {
            foreach (var member in current.GetMembers())
            {
                if (member is IPropertySymbol { IsStatic: false } property &&
                    property.Type is INamedTypeSymbol namedType &&
                    namedType.IsDbSet() &&
                    namedType.TypeArguments.Length == 1 &&
                    namedType.TypeArguments[0] is INamedTypeSymbol entityType)
                {
                    entityTypes.Add(entityType);
                }
            }

            current = current.BaseType;
        }

        return entityTypes;
    }

    private static void ExpandOwnedEntities(
        HashSet<INamedTypeSymbol> entityTypes,
        ConfigurationScan scan,
        System.Threading.CancellationToken cancellationToken)
    {
        // Owned types contribute columns to the owner's table, so their decimals need precision too.
        // Traversal starts from mapped entities only: Owned<T>() registers the
        // ownership convention but maps no ownerless entity or its descendants.
        var queue = new Queue<INamedTypeSymbol>(entityTypes);
        while (queue.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entity = queue.Dequeue();

            // An ignored or [NotMapped] owner never materializes its owned navigations —
            // unless an explicit Entity<T>() call maps it anyway (fluent wins).
            if (scan.IgnoredEntities.Contains(entity) ||
                (HasNotMappedAttribute(entity) && !scan.ExplicitEntities.Contains(entity)))
                continue;

            // Walk the base chain: inherited navigations are mapped too.
            var seenNavigations = new HashSet<string>(System.StringComparer.Ordinal);
            var currentEntity = entity;
            while (currentEntity != null && currentEntity.SpecialType != SpecialType.System_Object)
            {
                foreach (var member in currentEntity.GetMembers())
                {
                    if (member is not IPropertySymbol property ||
                        !seenNavigations.Add(property.Name) ||
                        property.IsStatic ||
                        property.DeclaredAccessibility != Accessibility.Public ||
                        property.Type is not INamedTypeSymbol propertyType)
                        continue;

                    // A [NotMapped] or Ignore()'d navigation never materializes the owned
                    // mapping — unless an explicit OwnsOne/OwnsMany call maps it
                    // anyway (fluent wins). The Ignore may target the declaring base.
                    var explicitlyMappedNavigation =
                        scan.ExplicitOwnedNavigations.Contains(GetPropertyKey(entity, property.Name)) ||
                        scan.ExplicitOwnedNavigations.Contains(GetPropertyKey(currentEntity, property.Name));
                    if (!explicitlyMappedNavigation &&
                        (HasNotMappedAttribute(property) ||
                         scan.IgnoredProperties.Contains(GetPropertyKey(entity, property.Name)) ||
                         scan.IgnoredProperties.Contains(GetPropertyKey(currentEntity, property.Name))))
                        continue;

                    var ownedType = ResolveOwnedElementType(propertyType);
                    if (ownedType == null || !IsOwnedType(ownedType, scan.OwnedEntities)) continue;

                    // IgnoreAny<Money>() removes the type from convention
                    // discovery; an explicit OwnsOne/OwnsMany still maps it.
                    if (!explicitlyMappedNavigation &&
                        scan.IgnoredConventionTypes.Contains(ownedType))
                        continue;

                    // Properties<Money>().HaveConversion<C>() maps the type as
                    // a scalar — EF creates no owned entity for it.
                    if (!explicitlyMappedNavigation &&
                        scan.ScalarConventionTypes.Contains(ownedType))
                        continue;

                    // An explicit scalar mapping (HasConversion/HasColumnType on
                    // the navigation property) maps the value directly — EF
                    // creates no owned entity or per-member columns for it.
                    if (!explicitlyMappedNavigation &&
                        (scan.ConfiguredFacets.Contains(
                             GetPropertyKey(entity, property.Name) + "|conversion") ||
                         scan.ConfiguredFacets.Contains(
                             GetPropertyKey(entity, property.Name) + "|columntype") ||
                         scan.ConfiguredFacets.Contains(
                             GetPropertyKey(currentEntity, property.Name) + "|conversion") ||
                         scan.ConfiguredFacets.Contains(
                             GetPropertyKey(currentEntity, property.Name) + "|columntype")))
                        continue;

                    // Implicit [Owned] discovery follows EF's reference-navigation
                    // convention: a getter-only reference maps nothing. Explicit
                    // OwnsOne calls and collection navigations are unaffected.
                    var isCollection = !SymbolEqualityComparer.Default.Equals(ownedType, propertyType);
                    // EF convention discovery requires a public getter and a setter
                    // (any accessibility); private-get or getter-only navigations map
                    // nothing. Only an explicit OwnsOne/OwnsMany on THIS navigation
                    // bypasses the check — another navigation owning the same CLR
                    // type does not map a computed reference.
                    if (!explicitlyMappedNavigation &&
                        (property.GetMethod == null ||
                         property.GetMethod.DeclaredAccessibility != Accessibility.Public ||
                         (!isCollection && property.SetMethod == null)))
                        continue;


                    scan.AddOwnedUsage(ownedType, entity, property.Name);
                    ReplayModelWideWrites(scan, ownedType, entity, property.Name);
                    if (entityTypes.Add(ownedType))
                        queue.Enqueue(ownedType);
                }

                currentEntity = currentEntity.BaseType;
            }
        }
    }
    /// <summary>
    /// Applies each model-wide metadata write (Model.GetEntityTypes() →
    /// GetProperties() → SetPrecision/SetScale/...) to an owned usage that was
    /// registered before the write ran. Usages without a recorded position —
    /// convention-discovered navigations — map at model finalization, after
    /// every write, so no write covers them.
    /// </summary>
    private static void ReplayModelWideWrites(
        ConfigurationScan scan,
        INamedTypeSymbol ownedType,
        INamedTypeSymbol owner,
        string navigation)
    {
        if (scan.ModelWideMetadataWrites.Count == 0)
            return;

        var navigationKey = owner.ToDisplayString() + "|" + navigation;
        // An explicit OwnsOne registers at its call; a convention-discovered
        // navigation enters the model with its owner (RelationshipDiscovery
        // runs during model initialization, before OnModelCreating).
        var usagePosition = scan.OwnedNavigationPositions.TryGetValue(navigationKey,
            out var position)
            ? position
            : scan.EntityRegistrationPositions.TryGetValue(owner, out var ownerPosition)
                ? ownerPosition
                : -1;
        var usageContext = new PropertyContext
            { OwnedOwner = owner, OwnedNavigation = navigation };

        foreach (var (writePosition, filter, facets, removes) in
                 scan.ModelWideMetadataWrites)
        {
            // The write ran before this usage was registered — the owned entity
            // type was not in the model yet.
            if (usagePosition > writePosition)
                continue;

            if (filter != null)
            {
                ApplyModelWideWrite(scan, usageContext, filter, facets, removes,
                    writePosition);
                continue;
            }

            var currentOwned = ownedType;
            while (currentOwned != null &&
                   currentOwned.SpecialType != SpecialType.System_Object)
            {
                foreach (var member in currentOwned.GetMembers().OfType<IPropertySymbol>())
                {
                    if (member.IsStatic || !IsDecimal(member.Type))
                        continue;

                    ApplyModelWideWrite(scan, usageContext, member.Name, facets,
                        removes, writePosition);
                }

                currentOwned = currentOwned.BaseType;
            }
        }
    }


    private static void CollectAttributeAppliedConfigurations(
        HashSet<INamedTypeSymbol> entityTypes,
        ConfigurationScan scan)
    {
        foreach (var entity in entityTypes)
        {
            // A [NotMapped] entity is never mapped; its attribute configuration
            // never runs.
            if (HasNotMappedAttribute(entity))
                continue;

            foreach (var attribute in entity.GetAttributes())
            {
                var attributeClass = attribute.AttributeClass;
                if (attributeClass?.Name != "EntityTypeConfigurationAttribute" ||
                    attributeClass.ContainingNamespace?.ToString() != "Microsoft.EntityFrameworkCore")
                    continue;

                // [EntityTypeConfiguration(typeof(OrderConfiguration))]
                if (attribute.ConstructorArguments.Length == 1 &&
                    attribute.ConstructorArguments[0].Value is INamedTypeSymbol configType)
                {
                    scan.AppliedConfigTypes.Add((configType, entity));
                    continue;
                }

                // [EntityTypeConfiguration<OrderConfiguration, Order>] (EF Core 10):
                // the configuration type is the first generic argument.
                if (attributeClass.IsGenericType &&
                    attributeClass.TypeArguments.Length >= 1 &&
                    attributeClass.TypeArguments[0] is INamedTypeSymbol genericConfig)
                {
                    scan.AppliedConfigTypes.Add((genericConfig, entity));
                }
            }
        }
    }

    /// <summary>
    /// Executes [EntityTypeConfiguration] configurations for the given entities
    /// immediately — EF runs them when the entity type is mapped, so DbSet entity
    /// configurations precede OnModelCreating and owned-type configurations run at
    /// the OwnsOne/OwnsMany call that discovers them.
    /// </summary>
    private static void ApplyAttributeConfigurations(
        IEnumerable<INamedTypeSymbol> entityTypes,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        var configInterface =
            compilationModel.Compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.IEntityTypeConfiguration`1");
        if (configInterface == null)
            return;

        foreach (var entity in entityTypes)
        {
            foreach (var attribute in entity.GetAttributes())
            {
                var attributeClass = attribute.AttributeClass;
                if (attributeClass?.Name != "EntityTypeConfigurationAttribute" ||
                    attributeClass.ContainingNamespace?.ToString() != "Microsoft.EntityFrameworkCore")
                    continue;

                INamedTypeSymbol? configType = null;
                if (attribute.ConstructorArguments.Length == 1 &&
                    attribute.ConstructorArguments[0].Value is INamedTypeSymbol ctorConfig)
                {
                    configType = ctorConfig;
                }
                else if (attributeClass.IsGenericType &&
                         attributeClass.TypeArguments.Length >= 1 &&
                         attributeClass.TypeArguments[0] is INamedTypeSymbol genericConfig)
                {
                    configType = genericConfig;
                }

                if (configType == null)
                    continue;

                scan.AppliedConfigTypes.Add((configType, entity));
                ApplyConfigurationAtCallSite(configType, entity, compilationModel, scan,
                    cancellationToken);
            }
        }
    }


    private static INamedTypeSymbol? ResolveOwnedElementType(INamedTypeSymbol propertyType)
    {
        // OwnsMany navigations are collections; the owned type is the element type.
        // Check the type itself first: IEnumerable<Money> does not appear in its own
        // AllInterfaces.
        if (propertyType.IsGenericType &&
            propertyType.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T &&
            propertyType.TypeArguments[0] is INamedTypeSymbol directElement)
            return directElement;

        // A non-generic collection subclass (MoneyCollection : List<Money>)
        // still implements IEnumerable<Money>.
        var enumerable = propertyType.AllInterfaces.FirstOrDefault(
            i => i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T);
        if (enumerable?.TypeArguments.Length == 1 &&
            enumerable.TypeArguments[0] is INamedTypeSymbol elementType)
            return elementType;

        return propertyType;
    }

    private static bool IsOwnedType(INamedTypeSymbol type, HashSet<INamedTypeSymbol> ownedEntities)
    {
        if (ownedEntities.Contains(type)) return true;

        // [Owned] is inherited: a Money : BaseOwned type is owned too.
        for (var current = type; current != null; current = current.BaseType)
        {
            foreach (var attribute in current.GetAttributes())
            {
                var attributeClass = attribute.AttributeClass;
                if (attributeClass?.Name == "OwnedAttribute" &&
                    attributeClass.ContainingNamespace?.ToString() == "Microsoft.EntityFrameworkCore")
                    return true;
            }
        }

        return false;
    }

    private static void CheckEntityForMissingPrecision(
        INamedTypeSymbol entityType,
        HashSet<INamedTypeSymbol> dbSetEntities,
        HashSet<INamedTypeSymbol> modelEntities,
        ConfigurationScan scan,
        SymbolAnalysisContext context,
        HashSet<(SyntaxTree, int)>? reportedLocations = null)
    {
        var isOwned = scan.OwnedUsages.ContainsKey(entityType);
        // DbSet members and Entity<T>()-mapped types alike participate in EF's
        // entity configuration: fluent calls, hierarchy sharing, and explicit
        // Property() includes apply to both.
        var isDbSetEntity = dbSetEntities.Contains(entityType) ||
                            scan.ModelEntities.Contains(entityType);
        // A class-level [NotMapped] excludes the entity from the model entirely —
        // unless an explicit Entity<T>() call maps it anyway (fluent wins).
        if (isDbSetEntity && HasNotMappedAttribute(entityType) &&
            !scan.ExplicitEntities.Contains(entityType)) return;
        var seen = new HashSet<string>(System.StringComparer.Ordinal);
        // Once the walk crosses a detached boundary (HasBaseType(null)), types
        // above it share no columns with this entity.
        var detached = scan.DetachedEntities.Contains(entityType);

        var current = entityType;
        while (current != null && current.SpecialType != SpecialType.System_Object)
        {
            foreach (var member in current.GetMembers())
            {
                if (member is not IPropertySymbol property) continue;
                if (!seen.Add(property.Name)) continue;
                if (property.IsStatic || property.IsIndexer || property.SetMethod == null) continue;
                // EF convention discovery requires a public getter; a private-get or
                // set-only property maps no column.
                if (property.GetMethod == null ||
                    property.GetMethod.DeclaredAccessibility != Accessibility.Public) continue;
                if (property.DeclaredAccessibility != Accessibility.Public) continue;
                if (!IsDecimal(property.Type)) continue;
                if (!isOwned &&
                    (HasPrecisionSuppressingAttribute(property, scan, entityType, current) ||
                     // A `new` property hides the base member but EF keeps the
                     // shared base mapping: [Precision] on the base declaration
                     // still configures the column.
                     (property.OverriddenProperty == null && !detached &&
                      HasHiddenBasePrecisionAttribute(property, scan, entityType,
                          current, modelEntities))))
                    continue;
                // [NotMapped] suppresses convention mapping, but an explicit
                // Property() call maps the property anyway — fluent wins.
                if (HasNotMappedAttributeInChain(property) &&
                    !IsExplicitlyIncluded(scan, entityType, current, property, isDbSetEntity, isOwned, modelEntities))
                    continue;
                // IgnoreAny<decimal>() removes the type from convention mapping —
                // unless an explicit Property() call maps it anyway.
                if (IsConventionIgnored(property.Type, scan) &&
                    !IsExplicitlyIncluded(scan, entityType, current, property, isDbSetEntity, isOwned, modelEntities))
                    continue;
                if (scan.AmbiguousConfiguredNames.Contains(property.Name)) continue;

                // Properties<decimal>() conventions cover decimal AND decimal? properties;
                // Properties<decimal?>() covers only nullable decimals. Per-property
                // removals defeat the convention only when every facet it supplied
                // is gone for that property; an opaque global configuration cannot
                // be defeated.
                var globalFacets = new HashSet<string>(scan.GlobalDecimalFacets,
                    System.StringComparer.Ordinal);
                if (IsNullableDecimal(property.Type))
                    globalFacets.UnionWith(scan.GlobalNullableDecimalFacets);
                var globalSuppressed = scan.GlobalDecimalOpaque || globalFacets.Count > 0;
                if (globalSuppressed && !scan.GlobalDecimalOpaque &&
                    !AreAllFacetsRemoved(scan, entityType, current, property.Name, globalFacets))
                    continue;
                if (globalSuppressed && scan.GlobalDecimalOpaque)
                    continue;
                // Iterating one entity's metadata configures all of its decimals —
                // including inherited ones shared with mapped derived entities.
                var bulkConfigured = scan.ConfiguredEntityDecimals.Contains(entityType) ||
                    (scan.ConfiguredEntityDecimals.Contains(current) &&
                     IsTypeInModel(scan, current, modelEntities) &&
                     !detached);
                if (bulkConfigured)
                {
                    var bulkType = scan.ConfiguredEntityDecimals.Contains(entityType)
                        ? entityType
                        : current;
                    var entityPrefix = bulkType.ToDisplayString() + "|";
                    var entityFacets = scan.ConfiguredEntityFacets
                        .Where(f => f.StartsWith(entityPrefix, System.StringComparison.Ordinal))
                        .Select(f => f.Substring(entityPrefix.Length))
                        .ToList();
                    if (entityFacets.Count == 0 ||
                        !AreAllFacetsRemoved(scan, entityType, current, property.Name, entityFacets))
                        continue;
                }

                // Owned types need per-usage checks: a type-level configuration
                // (IEntityTypeConfiguration<Money>) does not cover a usage that
                // removed its facets.
                var configured = isOwned &&
                    IsOwnedPropertyConfigured(entityType, property, scan);
                if (!configured && !isOwned && isDbSetEntity)
                {
                    // HasBaseType(null) detaches the entity from its CLR base:
                    // the base's mapped properties are not shared with it.

                    // EF accepts configuration on either the concrete entity or the mapped
                    // base type that declares the property (Entity<Base>().Property(b => b.Price)).
                    configured = IsConfiguredOrIgnored(scan, entityType, property.Name) ||
                                 (!detached && IsConfiguredOrIgnored(scan, current, property.Name));

                    // An override shares the mapped property with its base
                    // declaration: Entity<Base>().Property(b => b.Price) configures
                    // the column Order.Price maps to.
                    var overridden = property.OverriddenProperty;
                    while (!configured && !detached && overridden != null)
                    {
                        if (IsTypeInModel(scan, overridden.ContainingType, modelEntities) &&
                            IsConfiguredOrIgnored(scan, overridden.ContainingType, overridden.Name))
                            configured = true;

                        overridden = overridden.OverriddenProperty;
                    }

                    // A `new` property hides the base member but EF keeps the
                    // shared base mapping: configuring
                    // Entity<Base>().Property(p => p.Price) covers Order.Price.
                    // OverriddenProperty is null for hidden members, so walk the
                    // CLR bases looking for a same-named mapped property.
                    if (!configured && !detached && property.OverriddenProperty == null)
                    {
                        var hiddenBase = current.BaseType;
                        while (hiddenBase != null &&
                               hiddenBase.SpecialType != SpecialType.System_Object)
                        {
                            if (scan.DetachedEntities.Contains(hiddenBase))
                                break;
                            if (hiddenBase.GetMembers(property.Name)
                                    .OfType<IPropertySymbol>()
                                    .Any(m => !m.IsStatic) &&
                                IsTypeInModel(scan, hiddenBase, modelEntities) &&
                                IsConfiguredOrIgnored(scan, hiddenBase, property.Name))
                            {
                                configured = true;
                                break;
                            }

                            hiddenBase = hiddenBase.BaseType;
                        }
                    }

                    // EF shares one mapped property across the hierarchy: configuring
                    // Entity<Derived>().Property(p => p.Price) also configures the
                    // property BaseOrder.Price maps to.
                    if (!configured && !detached)
                        configured = IsConfiguredOnHierarchy(scan, current, property.Name, modelEntities);
                }
                if (configured) continue;

                var location = property.Locations.Length > 0 ? property.Locations[0] : null;
                if (location == null || !location.IsInSource ||
                    !context.Compilation.SyntaxTrees.Contains(location.SourceTree))
                    continue;
                if (reportedLocations != null &&
                    !reportedLocations.Add((location.SourceTree!, location.SourceSpan.Start)))
                    continue;

                var fluentRemoved = HasRemovedPrecisionAndScale(scan, entityType, current, property.Name);
                var properties = fluentRemoved
                    ? ImmutableDictionary<string, string?>.Empty.Add("FluentRemoval", "true")
                    : null;
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, properties,
                    property.Name, entityType.Name));
            }

            // A detached intermediate base (Middle.HasBaseType(null)) ends the
            // EF hierarchy above it: types higher than the detached type share
            // no columns with this entity. The detached type's own members still
            // map, so the walk continues — only sharing stops.
            if (scan.DetachedEntities.Contains(current))
                detached = true;

            current = current.BaseType;
        }
    }

    private static bool IsOwnedPropertyConfigured(
        INamedTypeSymbol ownedType,
        IPropertySymbol property,
        ConfigurationScan scan)
    {
        var propertyName = property.Name;


        // Each owned navigation produces a separate EF mapping; the property is only
        // fully configured when every usage configures it — by fluent calls or by
        // an attribute the usage did not remove.
        if (!scan.OwnedUsages.TryGetValue(ownedType, out var usages))
            return false;

        // ToJson() usages serialize into a JSON column — no decimal(18,2)
        // mapping — so only relational usages need configuration. A nested
        // owned type inherits JSON storage when every usage of its owner is
        // JSON-mapped.
        usages = usages.Where(u => !IsJsonOwnedUsage(scan, u.Owner, u.Navigation))
            .ToList();
        if (usages.Count == 0)
            return true;

        var attributeFacets = AttributeSuppliedFacets(property);
        for (var overridden = property.OverriddenProperty;
             overridden != null && attributeFacets.Length == 0;
             overridden = overridden.OverriddenProperty)
        {
            attributeFacets = AttributeSuppliedFacets(overridden);
        }
        // An IEntityTypeConfiguration<Money> configures the owned type directly;
        // its key carries no owner or navigation. A usage whose removals cleared
        // every facet still needs configuration.
        if (IsConfiguredOrIgnored(scan, ownedType, propertyName))
        {
            if (scan.IgnoredProperties.Contains(GetPropertyKey(ownedType, propertyName)))
                return true;

            // A usage fails only when it removed every facet the type-level
            // configuration supplied; surviving facets still apply to it.
            var typeKey = GetPropertyKey(ownedType, propertyName);
            var typeFacets = scan.ConfiguredFacets
                .Where(f => f.StartsWith(typeKey + "|", System.StringComparison.Ordinal))
                .Select(f => f.Substring(typeKey.Length + 1))
                .ToList();
            foreach (var (owner, navigation) in usages)
            {
                var usageKey = GetOwnedPropertyKey(owner, navigation, propertyName);
                if (HasAnyConfiguredFacet(scan, usageKey))
                    continue;

                var allRemoved = typeFacets.Count > 0 && typeFacets.All(facet =>
                    scan.RemovedFacets.Contains(usageKey + "|" + facet));
                if (allRemoved)
                    return false;
            }

            return true;
        }

        foreach (var (owner, navigation) in usages)
        {
            var usageKey = GetOwnedPropertyKey(owner, navigation, propertyName);

            // A [NotMapped] or IgnoreAny-excluded property maps no column for
            // this usage unless the usage explicitly includes it.
            var usageExcluded =
                (HasNotMappedAttributeInChain(property) ||
                 IsConventionIgnored(property.Type, scan)) &&
                !scan.IncludedProperties.Contains(usageKey) &&
                !scan.ConfiguredProperties.Contains(usageKey);
            if (usageExcluded)
                continue;

            if (IsOwnedUsageConfigured(scan, owner, navigation, propertyName))
                continue;

            // The navigation may be declared on a base of the recorded owner:
            // Entity<Base>().OwnsOne(o => o.Total) configures Order.Total too.
            var declaringOwner = FindNavigationDeclaringType(owner, navigation);
            if (declaringOwner != null &&
                IsOwnedUsageConfigured(scan, declaringOwner, navigation, propertyName))
                continue;

            // The attribute covers this usage unless the usage removed every
            // facet the attribute supplies.
            var attributeCovered = attributeFacets.Length > 0 &&
                !attributeFacets.All(facet =>
                    scan.RemovedFacets.Contains(usageKey + "|" + facet));
            if (attributeCovered)
                continue;

            // A surviving Properties<decimal>() convention still covers this
            // usage: the earlier global shortcut was defeated by ANOTHER
            // usage's removal, not this one's.
            var usageGlobalFacets = new HashSet<string>(scan.GlobalDecimalFacets,
                System.StringComparer.Ordinal);
            if (IsNullableDecimal(property.Type))
                usageGlobalFacets.UnionWith(scan.GlobalNullableDecimalFacets);
            var conventionCovered = usageGlobalFacets.Count > 0 &&
                !usageGlobalFacets.All(facet =>
                    scan.RemovedFacets.Contains(usageKey + "|" + facet));
            if (conventionCovered)
                continue;

            return false;
        }

        return true;
    }

    /// <summary>
    /// Whether an owned usage serializes into a JSON column: either the
    /// navigation itself was ToJson()'d, or every usage of its owner type is
    /// JSON-mapped (a nested owned type lives inside the parent's JSON column).
    /// </summary>
    private static bool IsJsonOwnedUsage(
        ConfigurationScan scan,
        INamedTypeSymbol owner,
        string navigation)
    {
        return IsJsonOwnedUsage(scan, owner, navigation,
            new HashSet<string>(System.StringComparer.Ordinal));
    }

    private static bool IsJsonOwnedUsage(
        ConfigurationScan scan,
        INamedTypeSymbol owner,
        string navigation,
        HashSet<string> visited)
    {
        var key = owner.ToDisplayString() + "|" + navigation;
        if (scan.JsonOwnedNavigations.Contains(key))
            return true;

        if (!visited.Add(key))
            return false;

        // The owner is itself an owned type: this usage is JSON only when every
        // usage mapping the owner is JSON. The visited set is path-local —
        // unwind before returning so siblings can revisit shared ancestors.
        var result = scan.OwnedUsages.TryGetValue(owner, out var ownerUsages) &&
               ownerUsages.Count > 0 &&
               ownerUsages.All(u =>
                   IsJsonOwnedUsage(scan, u.Owner, u.Navigation, visited));
        visited.Remove(key);
        return result;
    }

    private static bool IsOwnedUsageConfigured(
        ConfigurationScan scan,
        INamedTypeSymbol owner,
        string navigation,
        string propertyName)
    {
        var key = GetOwnedPropertyKey(owner, navigation, propertyName);
        if (scan.IgnoredProperties.Contains(key))
            return true;

        if (!scan.ConfiguredProperties.Contains(key))
            return false;

        return HasAnyConfiguredFacet(scan, key);
    }

    private static INamedTypeSymbol? FindNavigationDeclaringType(INamedTypeSymbol owner, string navigation)
    {
        var current = owner;
        while (current != null && current.SpecialType != SpecialType.System_Object)
        {
            foreach (var member in current.GetMembers(navigation))
            {
                if (member is IPropertySymbol)
                    return current;
            }

            current = current.BaseType;
        }

        return null;
    }

    private static bool IsConfiguredOnHierarchy(
        ConfigurationScan scan,
        INamedTypeSymbol declaringType,
        string propertyName,
        HashSet<INamedTypeSymbol> modelEntities)
    {
        // Sharing applies only when the declaring base is itself part of the EF model;
        // an unmapped CLR base maps each derived property independently.
        if (!IsTypeInModel(scan, declaringType, modelEntities))
            return false;

        // The property must be mapped on the base too: [NotMapped] or an
        // ignored base member means each derived entity maps its own. Only a
        // direct include/configure on the base overrides the attribute — a
        // derived Property() call maps the derived copy, not the base's.
        var baseProperty = declaringType.GetMembers(propertyName)
            .OfType<IPropertySymbol>()
            .FirstOrDefault(m => !m.IsStatic);
        var baseKey = GetPropertyKey(declaringType, propertyName);
        if (baseProperty == null ||
            scan.IgnoredProperties.Contains(baseKey) ||
            (HasNotMappedAttributeInChain(baseProperty) &&
             !scan.IncludedProperties.Contains(baseKey) &&
             !scan.ConfiguredProperties.Contains(baseKey)))
            return false;

        // Any mapped entity deriving from the declaring type shares the mapped
        // property — DbSet members and types mapped via Entity<T>() alike.
        foreach (var entity in modelEntities.Concat(scan.ExplicitEntities))
        {
            if (SymbolEqualityComparer.Default.Equals(entity, declaringType))
                continue;
            // A detached entity (HasBaseType(null)) is not part of the EF
            // hierarchy: its configuration does not share the base column.
            if (scan.DetachedEntities.Contains(entity))
                continue;


            var current = entity.BaseType;
            while (current != null && current.SpecialType != SpecialType.System_Object)
            {
                if (SymbolEqualityComparer.Default.Equals(current, declaringType))
                {
                    if (IsConfiguredOrIgnored(scan, entity, propertyName))
                        return true;
                    break;
                }

                // A detached intermediate base (HasBaseType(null)) ends the EF
                // hierarchy: types above it are not shared with this entity.
                if (scan.DetachedEntities.Contains(current))
                    break;

                current = current.BaseType;
            }
        }

        return false;
    }

    private static bool IsTypeInModel(
        ConfigurationScan scan,
        INamedTypeSymbol type,
        HashSet<INamedTypeSymbol> modelEntities)
    {
        // Ignore<T>() drops the type from the model even when DbSet discovery
        // seeded it: derived entities then map inherited properties
        // independently.
        if (scan.IgnoredEntities.Contains(type))
            return false;

        if (modelEntities.Contains(type) || scan.OwnedEntities.Contains(type) ||
            scan.ExplicitEntities.Contains(type))
            return true;

        // Any configuration recorded against the type proves EF mapped it.
        var prefix = type.ToDisplayString() + "|";
        foreach (var key in scan.ConfiguredProperties)
        {
            if (key.StartsWith(prefix, System.StringComparison.Ordinal))
                return true;
        }

        foreach (var key in scan.IgnoredProperties)
        {
            if (key.StartsWith(prefix, System.StringComparison.Ordinal))
                return true;
        }

        return false;
    }


    private static bool IsDecimal(ITypeSymbol type)
    {
        if (type.SpecialType == SpecialType.System_Decimal) return true;

        return IsNullableDecimal(type);
    }

    private static bool IsNullableDecimal(ITypeSymbol type)
    {
        return type is INamedTypeSymbol named &&
               named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
               named.TypeArguments.Length == 1 &&
               named.TypeArguments[0].SpecialType == SpecialType.System_Decimal;
    }

    private static bool HasPrecisionSuppressingAttribute(
        IPropertySymbol property,
        ConfigurationScan scan,
        INamedTypeSymbol entityType,
        INamedTypeSymbol declaringType)
    {
        // Mapping attributes are inherited across overrides: check the override chain.
        var current = property;
        while (current != null)
        {
            var suppliedFacets = AttributeSuppliedFacets(current);
            if (suppliedFacets.Length > 0)
            {
                // Fluent configuration overrides attributes: a null-valued setter
                // that removed every facet the attribute supplies defeats it.
                var entityKey = GetPropertyKey(entityType, property.Name);
                var declaringKey = GetPropertyKey(declaringType, property.Name);
                // A detached entity maps inherited properties independently:
                // removal markers on the declaring base do not apply to it.
                var detached = PathCrossesDetached(scan, entityType, declaringType);
                var defeated = suppliedFacets.All(facet =>
                    scan.RemovedFacets.Contains(entityKey + "|" + facet) ||
                    (!detached &&
                     scan.RemovedFacets.Contains(declaringKey + "|" + facet)));
                if (!defeated)
                    return true;
            }

            current = current.OverriddenProperty;
        }

        return false;
    }

    /// <summary>
    /// Whether a `new`-hidden property's shared EF mapping is configured by a
    /// precision attribute on a mapped base declaration. EF keeps the base
    /// mapping for hidden members, so [Precision] on Base.Price covers
    /// Derived.Price when both entities are mapped.
    /// </summary>
    private static bool HasHiddenBasePrecisionAttribute(
        IPropertySymbol property,
        ConfigurationScan scan,
        INamedTypeSymbol entityType,
        INamedTypeSymbol declaringType,
        HashSet<INamedTypeSymbol> modelEntities)
    {
        var hiddenBase = declaringType.BaseType;
        while (hiddenBase != null && hiddenBase.SpecialType != SpecialType.System_Object)
        {
            if (scan.DetachedEntities.Contains(hiddenBase))
                break;

            var baseProperty = hiddenBase.GetMembers(property.Name)
                .OfType<IPropertySymbol>()
                .FirstOrDefault(m => !m.IsStatic);
            if (baseProperty != null &&
                IsTypeInModel(scan, hiddenBase, modelEntities) &&
                HasPrecisionSuppressingAttribute(baseProperty, scan, entityType, hiddenBase))
            {
                return true;
            }

            hiddenBase = hiddenBase.BaseType;
        }

        return false;
    }


    private static string[] AttributeSuppliedFacets(IPropertySymbol property)
    {
        List<string>? facets = null;
        foreach (var attribute in property.GetAttributes())
        {
            var attributeClass = attribute.AttributeClass;
            if (attributeClass == null) continue;

            var name = attributeClass.Name;
            var ns = attributeClass.ContainingNamespace?.ToString();

            // Derived attributes (MoneyPrecisionAttribute : PrecisionAttribute)
            // apply precision too; EF reads the base attribute.
            var isPrecision = false;
            for (var attributeBase = attributeClass;
                 attributeBase != null;
                 attributeBase = attributeBase.BaseType)
            {
                if (attributeBase.Name == "PrecisionAttribute" &&
                    attributeBase.ContainingNamespace?.ToString() == "Microsoft.EntityFrameworkCore")
                {
                    isPrecision = true;
                    break;
                }
            }

            if (isPrecision)
            {
                // [Precision(18)] supplies precision only; the two-argument
                // constructor supplies scale too. A derived attribute's own
                // constructor arguments do not map to the base's parameters, so
                // assume both facets are supplied.
                (facets ??= new List<string>()).Add("precision");
                if (attribute.ConstructorArguments.Length >= 2 ||
                    attributeClass.Name != "PrecisionAttribute")
                    facets.Add("scale");
            }

            // Derived column attributes (MoneyColumnAttribute : ColumnAttribute)
            // carry the inherited TypeName too.
            var isColumn = false;
            for (var attributeBase = attributeClass;
                 attributeBase != null;
                 attributeBase = attributeBase.BaseType)
            {
                if (attributeBase.Name == "ColumnAttribute" &&
                    attributeBase.ContainingNamespace?.ToString() ==
                    "System.ComponentModel.DataAnnotations.Schema")
                {
                    isColumn = true;
                    break;
                }
            }

            if (isColumn)
            {
                var hasTypeName = attribute.NamedArguments.Any(named => named.Key == "TypeName");
                if (!hasTypeName && attributeClass.Name != "ColumnAttribute")
                {
                    // A derived attribute may assign the inherited TypeName in its
                    // constructor ([MoneyColumn] with TypeName = "decimal(18,4)").
                    hasTypeName = attributeClass.InstanceConstructors
                        .SelectMany(c => c.DeclaringSyntaxReferences)
                        .Select(r => r.GetSyntax())
                        .OfType<ConstructorDeclarationSyntax>()
                        .SelectMany(c => c.DescendantNodes().OfType<AssignmentExpressionSyntax>())
                        .Any(a => a.Left is MemberAccessExpressionSyntax { Name.Identifier.Text: "TypeName" } ||
                                  a.Left is IdentifierNameSyntax { Identifier.Text: "TypeName" });
                }

                if (hasTypeName)
                    (facets ??= new List<string>()).Add("columntype");
            }
        }

        return facets?.ToArray() ?? System.Array.Empty<string>();
    }

    private static bool HasRemovedPrecisionAndScale(
        ConfigurationScan scan,
        INamedTypeSymbol entityType,
        INamedTypeSymbol declaringType,
        string propertyName)
    {
        return AreAllFacetsRemoved(scan, entityType, declaringType, propertyName,
            new[] { "precision", "scale" });
    }

    private static bool AreAllFacetsRemoved(
        ConfigurationScan scan,
        INamedTypeSymbol entityType,
        INamedTypeSymbol declaringType,
        string propertyName,
        IEnumerable<string> facets)
    {
        var entityKey = GetPropertyKey(entityType, propertyName);
        var declaringKey = GetPropertyKey(declaringType, propertyName);
        var facetList = facets as IList<string> ?? facets.ToList();
        // A detached entity maps inherited properties independently: removal
        // markers on the declaring base do not apply to it.
        var detached = PathCrossesDetached(scan, entityType, declaringType);
        var removed = facetList.All(facet =>
            scan.RemovedFacets.Contains(entityKey + "|" + facet) ||
            (!detached && scan.RemovedFacets.Contains(declaringKey + "|" + facet)));
        if (removed)
            return true;

        if (scan.OwnedUsages.TryGetValue(entityType, out var usages))
        {
            foreach (var usage in usages)
            {
                // A JSON-mapped usage has no relational column to remove facets
                // from.
                if (IsJsonOwnedUsage(scan, usage.Owner, usage.Navigation))
                    continue;

                var key = GetOwnedPropertyKey(usage.Owner, usage.Navigation, propertyName);
                if (facetList.All(facet =>
                        scan.RemovedFacets.Contains(key + "|" + facet)))
                    return true;
            }
        }

        return false;
    }

    private static bool IsConfiguredOrIgnored(ConfigurationScan scan, INamedTypeSymbol entityType, string propertyName)
    {
        var key = GetPropertyKey(entityType, propertyName);
        if (scan.IgnoredProperties.Contains(key))
            return true;

        if (!scan.ConfiguredProperties.Contains(key))
            return false;

        return HasAnyConfiguredFacet(scan, key);
    }

    private static bool HasNotMappedAttributeInChain(IPropertySymbol property)
    {
        // [NotMapped] is inherited across overrides like other mapping attributes.
        var current = property;
        while (current != null)
        {
            if (HasNotMappedAttribute(current))
                return true;

            current = current.OverriddenProperty;
        }

        return false;
    }

    private static bool IsConventionIgnored(ITypeSymbol type, ConfigurationScan scan)
    {
        // IgnoreAny<decimal?>() excludes only nullable decimals; IgnoreAny<decimal>()
        // excludes both — check the original type and its underlying type.
        if (type is INamedTypeSymbol named &&
            scan.IgnoredConventionTypes.Contains(named))
            return true;

        var normalized = IsNullableDecimal(type) && type is INamedTypeSymbol nullable
            ? nullable.TypeArguments[0]
            : type;

        return normalized is INamedTypeSymbol namedType &&
               scan.IgnoredConventionTypes.Contains(namedType);
    }

    private static bool IsExplicitlyIncluded(
        ConfigurationScan scan,
        INamedTypeSymbol entityType,
        INamedTypeSymbol declaringType,
        IPropertySymbol property,
        bool isDbSetEntity,
        bool isOwned,
        HashSet<INamedTypeSymbol> modelEntities)
    {
        if (scan.AmbiguousIncludedNames.Contains(property.Name))
            return true;

        if (isDbSetEntity)
        {
            if (scan.IncludedProperties.Contains(GetPropertyKey(entityType, property.Name)) ||
                scan.IncludedProperties.Contains(GetPropertyKey(declaringType, property.Name)))
                return true;

            var overridden = property.OverriddenProperty;
            while (overridden != null)
            {
                if (IsTypeInModel(scan, overridden.ContainingType, modelEntities) &&
                    scan.IncludedProperties.Contains(GetPropertyKey(overridden.ContainingType, overridden.Name)))
                    return true;

                overridden = overridden.OverriddenProperty;
            }

            if (IsTypeInModel(scan, declaringType, modelEntities))
            {
                foreach (var entity in modelEntities)
                {
                    if (SymbolEqualityComparer.Default.Equals(entity, declaringType))
                        continue;

                    var current = entity.BaseType;
                    while (current != null && current.SpecialType != SpecialType.System_Object)
                    {
                        if (SymbolEqualityComparer.Default.Equals(current, declaringType))
                        {
                            if (scan.IncludedProperties.Contains(GetPropertyKey(entity, property.Name)))
                                return true;
                            break;
                        }

                        current = current.BaseType;
                    }
                }
            }
        }

        if (isOwned && scan.OwnedUsages.TryGetValue(entityType, out var usages))
        {
            foreach (var (owner, navigation) in usages)
            {
                if (scan.IncludedProperties.Contains(GetOwnedPropertyKey(owner, navigation, property.Name)))
                    return true;

                var declaringOwner = FindNavigationDeclaringType(owner, navigation);
                if (declaringOwner != null &&
                    scan.IncludedProperties.Contains(GetOwnedPropertyKey(declaringOwner, navigation, property.Name)))
                    return true;
            }
        }

        return false;
    }

    private static bool HasNotMappedAttribute(ISymbol symbol)
    {
        // [NotMapped] is inherited: a type deriving from a [NotMapped] base is
        // excluded unless explicitly remapped.
        var current = symbol;
        while (current != null)
        {
            foreach (var attribute in current.GetAttributes())
            {
                // Walk the attribute's own base chain: a derived
                // [MyNotMapped : NotMapped] attribute excludes the member too.
                for (var attributeClass = attribute.AttributeClass;
                     attributeClass != null;
                     attributeClass = attributeClass.BaseType)
                {
                    if (attributeClass.Name == "NotMappedAttribute" &&
                        attributeClass.ContainingNamespace?.ToString() == "System.ComponentModel.DataAnnotations.Schema")
                        return true;
                }
            }

            current = current switch
            {
                INamedTypeSymbol type => type.BaseType,
                IPropertySymbol property => property.OverriddenProperty,
                _ => null
            };
        }

        return false;
    }

    private static string GetPropertyKey(INamedTypeSymbol entityType, string propertyName)
    {
        return entityType.ToDisplayString() + "|" + propertyName;
    }

    private static string GetOwnedPropertyKey(INamedTypeSymbol ownerType, string navigationName, string propertyName)
    {
        return ownerType.ToDisplayString() + "|" + navigationName + "|" + propertyName;
    }

    private sealed class ConfigurationScan
    {
        // Entity<T>().HasBaseType(null) detaches T from its CLR base in the EF
        // model: base-declared properties are not shared with it.
        public HashSet<INamedTypeSymbol> DetachedEntities { get; } =
            new(SymbolEqualityComparer.Default);

        public HashSet<INamedTypeSymbol> OwnedEntities { get; } =
            new(SymbolEqualityComparer.Default);


        // Scan-wide execution counter: invocation positions are sequence
        // numbers, not source offsets, so helper bodies declared earlier in a
        // file still order after the call that ran them.
        public int NextSequence { get; set; }

        // The execution position at which each entity entered the model:
        // DbSet-seeded entities and deferred configuration scans use -1
        // (present before OnModelCreating ran).
        public Dictionary<INamedTypeSymbol, int> EntityRegistrationPositions { get; } =
            new(SymbolEqualityComparer.Default);

        // Per-facet configuration (key|facet): HasColumnType(null) removes only
        // the column-type facet, leaving a recorded HasPrecision intact.
        public HashSet<string> ConfiguredFacets { get; } =
            new(System.StringComparer.Ordinal);

        // Facets explicitly removed by a null-valued setter (key|facet). Fluent
        // configuration overrides attributes, so a removed facet defeats a
        // [Precision]/[Column(TypeName)] annotation.
        public HashSet<string> RemovedFacets { get; } =
            new(System.StringComparer.Ordinal);

        // Every entity EF maps (DbSet members plus explicit Entity<T>() calls);
        // removals propagate across mapped hierarchies that share a property.
        public HashSet<INamedTypeSymbol> ModelEntities { get; } =
            new(SymbolEqualityComparer.Default);
        public HashSet<INamedTypeSymbol> IgnoredEntities { get; } =
            new(SymbolEqualityComparer.Default);

        public HashSet<string> ConfiguredProperties { get; } =
            new(System.StringComparer.Ordinal);

        public HashSet<string> IgnoredProperties { get; } =
            new(System.StringComparer.Ordinal);

        // Per-facet bulk configuration (entity|facet): iterating an entity's
        // metadata with SetScale(null) removes only the scale facet, leaving a
        // recorded SetPrecision intact.
        public HashSet<string> ConfiguredEntityFacets { get; } =
            new(System.StringComparer.Ordinal);

        public HashSet<string> AmbiguousConfiguredNames { get; } =
            new(System.StringComparer.Ordinal);

        // Explicit Property() calls map a property even when IgnoreAny<T>()
        // excludes its CLR type from convention discovery.
        public HashSet<string> IncludedProperties { get; } =
            new(System.StringComparer.Ordinal);

        public HashSet<string> AmbiguousIncludedNames { get; } =
            new(System.StringComparer.Ordinal);

        // Model-wide metadata iterations (Model.GetEntityTypes() →
        // GetProperties() → SetPrecision(...)) apply to entity types already in
        // the model. Owned usages are discovered after the scan, so each write
        // is replayed onto usages registered before it.
        public List<(int Position, string? Filter, string[] Facets, bool Removes)>
            ModelWideMetadataWrites { get; } = new();

        // The scan position of the last write to each property facet; a
        // model-wide write replayed later yields to per-key writes made after it.
        public Dictionary<string, int> FacetWritePositions { get; } =
            new(System.StringComparer.Ordinal);

        // OwnsOne/OwnsMany call positions by owner|navigation: a usage registered
        // after a model-wide write is not covered by it. Implicit usages (no
        // entry) are discovered at model finalization — after every write.
        public Dictionary<string, int> OwnedNavigationPositions { get; } =
            new(System.StringComparer.Ordinal);

        // The scan position at which a property's mapping was recreated after
        // an Ignore: a model-wide write that ran before the recreation never
        // saw the new mapping, so replay must skip it.
        public Dictionary<string, int> PropertyResetPositions { get; } =
            new(System.StringComparer.Ordinal);

        // The invocation currently being processed; facet writes stamp it.
        public int CurrentPosition { get; set; }

        // Iterating one entity's metadata (b.Entity<Order>().Metadata.GetProperties())
        // configures decimals for that entity only — not model-wide.
        public HashSet<INamedTypeSymbol> ConfiguredEntityDecimals { get; } =
            new(SymbolEqualityComparer.Default);

        // An explicit Entity<T>() call maps the entity even when the class carries
        // [NotMapped] — fluent configuration overrides the annotation.
        public HashSet<INamedTypeSymbol> ExplicitEntities { get; } =
            new(SymbolEqualityComparer.Default);

        // [EntityTypeConfiguration] on a [NotMapped] entity runs once — at the
        // first explicit Entity<T>() mapping; later lookups reuse the mapping.
        public HashSet<INamedTypeSymbol> AttributeConfiguredEntities { get; } =
            new(SymbolEqualityComparer.Default);

        // An explicit OwnsOne/OwnsMany call maps the navigation even when it
        // carries [NotMapped] or was Ignore()'d — fluent configuration wins.
        public HashSet<string> ExplicitOwnedNavigations { get; } =
            new(System.StringComparer.Ordinal);

        // Configuration types already scanned (config type, entity filter) — inline
        // call-site scans and the deferred queue share this set.
        public HashSet<(INamedTypeSymbol, INamedTypeSymbol?)> ScannedConfigTypes { get; } =
            new(ConfigTypeKeyComparer.Instance);

        // Recursion guard for call-site configuration scans: a configuration that
        // applies itself (directly or through a helper) must not recurse forever.
        // Unlike ScannedConfigTypes this is removed after the scan, so a repeated
        // ApplyConfiguration executes Configure again at each call site.
        public HashSet<(INamedTypeSymbol, INamedTypeSymbol?)> ScanningConfigs { get; } =
            new(ConfigTypeKeyComparer.Instance);

        // configurationBuilder.IgnoreAny<T>() removes the CLR type from convention
        // mapping; no implicit column exists to warn about.
        public HashSet<INamedTypeSymbol> IgnoredConventionTypes { get; } =
            new(SymbolEqualityComparer.Default);

        // Properties<T>().HaveConversion/HaveColumnType conventions on a
        // non-decimal CLR type map it as a scalar: EF creates no owned entity
        // for it, so [Owned] expansion must skip implicit navigations to it.
        public HashSet<INamedTypeSymbol> ScalarConventionTypes { get; } =
            new(SymbolEqualityComparer.Default);
        public Dictionary<INamedTypeSymbol, List<(INamedTypeSymbol Owner, string Navigation)>> OwnedUsages { get; } =
            new(SymbolEqualityComparer.Default);

        // Facets a Properties<decimal>() convention supplies to every decimal
        // column; a null-valued convention call removes them again.
        public HashSet<string> GlobalDecimalFacets { get; } =
            new(System.StringComparer.Ordinal);

        // An unresolvable metadata iteration configures decimals globally, but
        // its facets are unknown — property-level removals cannot defeat it.
        public bool GlobalDecimalOpaque { get; set; }

        // Recursion stack for source helper methods and stored callback lambdas:
        // (symbol, entity context). A helper may be scanned once per context, so
        // shared helpers called for different entities each record their
        // configuration.
        public HashSet<(ISymbol, INamedTypeSymbol?)> VisitingHelpers { get; } =
            new(HelperKeyComparer.Instance);

        public HashSet<string> GlobalNullableDecimalFacets { get; } =
            new(System.StringComparer.Ordinal);

        // IEntityTypeConfiguration<T> implementations only apply when the context
        // explicitly applies them; track the proven applications.
        public bool AppliesAllConfigurations { get; set; }

        // (Config, Entity): Entity is the IEntityTypeConfiguration<T> argument EF
        // selects for a direct ApplyConfiguration<TEntity>(config) call; null means
        // every implemented interface applies (assembly discovery, attributes).
        public List<(INamedTypeSymbol Config, INamedTypeSymbol? Entity)> AppliedConfigTypes { get; } =
            new();

        // Per-invocation exclusions: (assembly, excluded config types). Another call
        // may apply the same assembly unfiltered.
        public List<(IAssemblySymbol Assembly, List<INamedTypeSymbol> Excluded)> FilteredAssemblies { get; } =
            new();

        public HashSet<IAssemblySymbol> AppliedAssemblies { get; } =
            new(SymbolEqualityComparer.Default);


        // OwnsOne(o => o.Total, b => b.ToJson()) serializes the owned type into
        // a JSON column — its decimals never map to decimal(18,2) columns.
        public HashSet<string> JsonOwnedNavigations { get; } =
            new(System.StringComparer.Ordinal);

        public void AddOwnedUsage(INamedTypeSymbol ownedType, INamedTypeSymbol owner, string navigation)
        {
            if (!OwnedUsages.TryGetValue(ownedType, out var usages))
            {
                usages = new List<(INamedTypeSymbol, string)>();
                OwnedUsages[ownedType] = usages;
            }

            usages.Add((owner, navigation));
        }
    }
    private sealed class HelperKeyComparer
        : IEqualityComparer<(ISymbol, INamedTypeSymbol?)>
    {
        public static readonly HelperKeyComparer Instance = new();

        public bool Equals((ISymbol, INamedTypeSymbol?) x, (ISymbol, INamedTypeSymbol?) y)
        {
            return SymbolEqualityComparer.Default.Equals(x.Item1, y.Item1) &&
                   SymbolEqualityComparer.Default.Equals(x.Item2, y.Item2);
        }

        public int GetHashCode((ISymbol, INamedTypeSymbol?) obj)
        {
            return (SymbolEqualityComparer.Default.GetHashCode(obj.Item1),
                    obj.Item2 == null ? 0 : SymbolEqualityComparer.Default.GetHashCode(obj.Item2))
                .GetHashCode();
        }
    }

    private sealed class ConfigTypeKeyComparer
        : IEqualityComparer<(INamedTypeSymbol, INamedTypeSymbol?)>
    {
        public static readonly ConfigTypeKeyComparer Instance = new();

        public bool Equals((INamedTypeSymbol, INamedTypeSymbol?) x, (INamedTypeSymbol, INamedTypeSymbol?) y)
        {
            return SymbolEqualityComparer.Default.Equals(x.Item1, y.Item1) &&
                   SymbolEqualityComparer.Default.Equals(x.Item2, y.Item2);
        }

        public int GetHashCode((INamedTypeSymbol, INamedTypeSymbol?) obj)
        {
            return (SymbolEqualityComparer.Default.GetHashCode(obj.Item1),
                    obj.Item2 == null ? 0 : SymbolEqualityComparer.Default.GetHashCode(obj.Item2))
                .GetHashCode();
        }
    }
}
