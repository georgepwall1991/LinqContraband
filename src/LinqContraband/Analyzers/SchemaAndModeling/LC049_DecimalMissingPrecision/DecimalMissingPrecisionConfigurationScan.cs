using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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
        // Walk the base chain so configuration inherited from a base context applies.
        // An override that never calls base.X replaces the base implementation.
        // EF runs ConfigureConventions before OnModelCreating: pre-conventions
        // (IgnoreAny<decimal>(), Properties<T>() facets) shape the model the
        // OnModelCreating scan must see.
        foreach (var methodName in new[] { "ConfigureConventions", "OnModelCreating" })
        {
            // The EF hooks take exactly one builder parameter; a same-named
            // overload (OnModelCreating()) is not the configuration entry point.
            var parameterTypeName = methodName == "OnModelCreating"
                ? "ModelBuilder"
                : "ModelConfigurationBuilder";
            var current = dbContextType;
            while (current != null && current.SpecialType != SpecialType.System_Object)
            {
                var method = current.GetMembers(methodName).OfType<IMethodSymbol>()
                    .FirstOrDefault(m => m.IsOverride &&
                                         m.Parameters.Length == 1 &&
                                         m.Parameters[0].Type.Name == parameterTypeName);
                if (method == null)
                {
                    current = current.BaseType;
                    continue;
                }

                // An override declared only in a referenced assembly has no
                // readable body; its configuration is unknown, not absent.
                if (method.DeclaringSyntaxReferences.Length == 0 ||
                    method.DeclaringSyntaxReferences.Any(r =>
                        !compilationModel.Compilation.SyntaxTrees.Contains(r.SyntaxTree)))
                {
                    scan.GlobalDecimalOpaque = true;
                    break;
                }

                // A hook inherited from a generic base context
                // (BaseContext<TValue>.ConfigureConventions) resolves its type
                // parameters through the constructed declaring type.
                Dictionary<ITypeParameterSymbol, ITypeSymbol>? hookSubstitutions = null;
                var hookDeclaringType = method.ContainingType;
                if (hookDeclaringType is { IsGenericType: true } &&
                    hookDeclaringType.TypeParameters.Length ==
                    hookDeclaringType.TypeArguments.Length)
                {
                    hookSubstitutions = new Dictionary<ITypeParameterSymbol, ITypeSymbol>(
                        SymbolEqualityComparer.Default);
                    for (var i = 0; i < hookDeclaringType.TypeParameters.Length; i++)
                        hookSubstitutions[hookDeclaringType.TypeParameters[i]] =
                            hookDeclaringType.TypeArguments[i];
                }

                foreach (var syntaxRef in method.DeclaringSyntaxReferences)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var syntax = syntaxRef.GetSyntax(cancellationToken);
                    ProcessConfigurationSyntax(syntax, compilationModel, null, scan,
                        cancellationToken, dispatchType: dbContextType,
                        typeSubstitutions: hookSubstitutions);
                }

                // Executed base.OnModelCreating calls are followed by
                // FollowHelperCall; an uninvoked local function calling base must
                // not pull the base implementation into the scan.
                break;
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

        // Directly applied configurations are scanned as their constructed symbols so
        // generic definitions like PriceConfig<Order> bind T to the real entity.
        // A work queue (not foreach) because scanning a Configure body can discover
        // more applied types.
        var queue = new Queue<(INamedTypeSymbol Config, INamedTypeSymbol? Entity)>(
            scan.AppliedConfigTypes);
        while (queue.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (applied, entityFilter) = queue.Dequeue();
            if (!scan.ScannedConfigTypes.Add((applied, entityFilter)))
                continue;

            ScanConfigurationType(applied, configInterface, compilationModel, scan,
                cancellationToken, entityFilter);

            foreach (var discovered in scan.AppliedConfigTypes)
            {
                if (!scan.ScannedConfigTypes.Contains(discovered))
                    queue.Enqueue(discovered);
            }
        }

        foreach (var type in compilationModel.GetAllTypes(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (scan.ScannedConfigTypes.Contains((type, (INamedTypeSymbol?)null)))
                continue;

            // EF only applies a configuration class when the context asks for it:
            // ApplyConfiguration(new X()) / ApplyConfiguration<T>() or
            // ApplyConfigurationsFromAssembly(...). An unused declaration configures nothing.
            var appliedViaAssembly = scan.AppliesAllConfigurations ||
                                     (type.ContainingAssembly != null &&
                                      IsAssemblyApplied(scan, type));
            if (!appliedViaAssembly)
                continue;

            // Assembly discovery requires a parameterless constructor on a concrete
            // class; EF skips abstract types and ctor-gated configurations.
            if (!scan.AppliesAllConfigurations && !IsInstantiableConfiguration(type))
                continue;

            scan.ScannedConfigTypes.Add((type, null));
            ScanConfigurationType(type, configInterface, compilationModel, scan, cancellationToken,
                entityFilter: null);
        }
    }

    private static bool IsAssemblyApplied(ConfigurationScan scan, INamedTypeSymbol type)
    {
        // An unfiltered application covers every configuration in the assembly.
        if (scan.AppliedAssemblies.Contains(type.ContainingAssembly))
            return true;

        // A filtered application covers everything except its exclusions.
        foreach (var (assembly, excluded) in scan.FilteredAssemblies)
        {
            if (SymbolEqualityComparer.Default.Equals(assembly, type.ContainingAssembly) &&
                !excluded.Contains(type))
                return true;
        }

        return false;
    }

    private static void ScanConfigurationType(
        INamedTypeSymbol type,
        INamedTypeSymbol configInterface,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        CancellationToken cancellationToken,
        INamedTypeSymbol? entityFilter = null,
        int registrationPosition = -1)
    {
        var matched = false;
        foreach (var iface in type.AllInterfaces)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!SymbolEqualityComparer.Default.Equals(iface.OriginalDefinition, configInterface) ||
                iface.TypeArguments.Length == 0 ||
                iface.TypeArguments[0] is not INamedTypeSymbol entityType)
            {
                continue;
            }

            // ApplyConfiguration<TEntity>(config) executes only the selected
            // interface; a multi-entity configuration's other implementations
            // do not run.
            if (entityFilter != null &&
                !SymbolEqualityComparer.Default.Equals(entityType, entityFilter))
            {
                continue;
            }
            matched = true;

            // ApplyConfiguration calls Entity<TEntity>() internally: the entity
            // is (re)mapped even when an earlier Ignore<T>() removed it.
            scan.IgnoredEntities.Remove(entityType);
            scan.ExplicitEntities.Add(entityType);
            if (scan.ModelEntities.Add(entityType))
                scan.EntityRegistrationPositions[entityType] = registrationPosition;


            // Resolve the interface member implementation so explicit implementations
            // (void IEntityTypeConfiguration<T>.Configure(...)) are found too.
            var interfaceConfigure = iface.GetMembers("Configure").OfType<IMethodSymbol>().FirstOrDefault();
            var configureMethod = interfaceConfigure != null
                ? type.FindImplementationForInterfaceMember(interfaceConfigure) as IMethodSymbol
                : type.GetMembers("Configure").OfType<IMethodSymbol>().FirstOrDefault();
            if (configureMethod == null)
                continue;

            // EF dispatches Configure virtually: when the implementation is a virtual
            // base member overridden further down, the runtime invokes the most
            // derived override. Scan that body, not the base implementation.
            configureMethod = FindMostDerivedOverride(type, configureMethod);

            // A Configure inherited from a referenced library has no readable
            // body; its configuration is unknown, not absent — treat the
            // entity's decimals as configured rather than warn.
            if (configureMethod.DeclaringSyntaxReferences.Length == 0 ||
                configureMethod.DeclaringSyntaxReferences.All(r =>
                    !compilationModel.Compilation.SyntaxTrees.Contains(r.SyntaxTree)))
            {
                scan.ConfiguredEntityDecimals.Add(entityType);
                continue;
            }

            foreach (var syntaxRef in configureMethod.DeclaringSyntaxReferences)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var syntax = syntaxRef.GetSyntax(cancellationToken);
                ProcessConfigurationSyntax(syntax, compilationModel,
                    new PropertyContext { EntityType = entityType }, scan, cancellationToken,
                    dispatchType: type);
            }
        }

        // ApplyConfiguration<TEntity>(config) names the entity even when the
        // implementation's interface cannot be resolved concretely (a generic
        // PriceConfiguration<T> constructed for Order): EF still runs its
        // Configure for the entity, so treat it as opaquely configured.
        if (!matched && entityFilter != null)
        {
            scan.IgnoredEntities.Remove(entityFilter);
            if (scan.ModelEntities.Add(entityFilter))
                scan.EntityRegistrationPositions[entityFilter] = registrationPosition;
            scan.ConfiguredEntityDecimals.Add(entityFilter);
        }
    }

    private static IMethodSymbol FindMostDerivedOverride(
        INamedTypeSymbol type,
        IMethodSymbol implementation)
    {
        var current = type;
        while (current != null &&
               !SymbolEqualityComparer.Default.Equals(current, implementation.ContainingType))
        {
            foreach (var member in current.GetMembers(implementation.Name).OfType<IMethodSymbol>())
            {
                var overridden = member.OverriddenMethod;
                while (overridden != null)
                {
                    if (SymbolEqualityComparer.Default.Equals(
                            overridden.OriginalDefinition, implementation.OriginalDefinition))
                        return member;

                    overridden = overridden.OverriddenMethod;
                }
            }

            current = current.BaseType;
        }

        return implementation;
    }

    private static bool IsInstantiableConfiguration(INamedTypeSymbol type)
    {
        // EF Core's assembly scanner skips open generic configuration types.
        if (type.IsAbstract || type.TypeKind != TypeKind.Class || type.TypeParameters.Length > 0)
            return false;

        // EF Core 10's assembly scanner accepts public and non-public parameterless ctors.
        return type.InstanceConstructors.Length == 0 ||
               type.InstanceConstructors.Any(c => !c.IsStatic && c.Parameters.Length == 0);
    }

    private static void ProcessConfigurationSyntax(
        SyntaxNode syntax,
        CompilationModel compilationModel,
        PropertyContext? defaultContext,
        ConfigurationScan scan,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<ISymbol, PropertyContext>? parameterEntities = null,
        HashSet<ISymbol>? unrootedParameters = null,
        INamedTypeSymbol? dispatchType = null,
        BuilderLocals? enclosingLocals = null,
        int enclosingCallSite = -1,
        IReadOnlyDictionary<ITypeParameterSymbol, ITypeSymbol>? typeSubstitutions = null,
        IReadOnlyDictionary<ISymbol, ExpressionSyntax>? parameterArguments = null)
    {
        // DeclaringSyntaxReferences can point into a referenced compilation
        // (inherited hooks, configurations from another project); this
        // compilation's semantic model cannot bind them.
        if (!compilationModel.Compilation.SyntaxTrees.Contains(syntax.SyntaxTree))
            return;

        var semanticModel = compilationModel.Compilation.GetSemanticModel(syntax.SyntaxTree);
        var locals = new BuilderLocals(syntax, compilationModel, defaultContext, scan,
            semanticModel, cancellationToken, parameterEntities, unrootedParameters,
            dispatchType, enclosingLocals, enclosingCallSite, typeSubstitutions,
            parameterArguments);

        // EF evaluates fluent receivers before the outer call and executes
        // configuration callbacks during it: a.Ignore(x).Property(y) runs Ignore
        // first, and OwnsOne(n, cb).Property(p) runs cb before Property. Sort by
        // (start, length); an invocation nested inside another call's argument
        // list inherits that call's span (bumped) so callbacks sort immediately
        // after the call that runs them and before anything chained after it.
        var invocations = syntax.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .OrderBy(i => EvaluationOrderKey(i).Start)
            .ThenBy(i => EvaluationOrderKey(i).Length)
            // Ties (calls inside the same callback) keep source order; a receiver
            // shares its outer call's start, so span length breaks that tie.
            .ThenBy(i => i.SpanStart)
            .ThenBy(i => i.Span.Length);
        foreach (var invocation in invocations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            scan.CurrentPosition = scan.NextSequence++;
            // Bodies that never execute (uninvoked local functions, lambdas stored in
            // unreferenced locals) configure nothing.
            if (!locals.IsExecuted(invocation))
                continue;

            // Invoked local functions are scanned by FollowHelperCall with their
            // bound argument contexts, not under the enclosing context.
            if (invocation.Ancestors().TakeWhile(a => a != syntax)
                    .OfType<LocalFunctionStatementSyntax>().Any())
                continue;

            // b.Entity<Order>().Property(o => o.Price)?.HasPrecision(18, 4):
            // the invocation binds through a conditional access whose left
            // side is the receiver.
            if (invocation.Expression is MemberBindingExpressionSyntax memberBinding &&
                invocation.Parent is ConditionalAccessExpressionSyntax conditional)
            {
                var conditionalName = memberBinding.Name.Identifier.Text;
                var conditionalContext = new PropertyContext();
                string? conditionalProperty = null;
                var resolvesProperty = IsConfigurationMethodName(conditionalName) &&
                    locals.IsBuilderRootedExpression(conditional.Expression) &&
                    TryResolvePropertyBuilderTarget(conditional.Expression, locals,
                        cancellationToken, out conditionalContext,
                        out conditionalProperty) &&
                    conditionalProperty != null;
                if (resolvesProperty)
                {
                    var conditionalFacets = GetConfigurationFacets(conditionalName, invocation);
                    if (RemovesConfigurationValue(invocation, semanticModel, cancellationToken))
                        RecordConfigurationRemoval(scan, conditionalContext,
                            conditionalProperty!, conditionalFacets);
                    else
                        RecordConfiguration(scan, conditionalContext, conditionalProperty!,
                            configured: true, conditionalFacets);
                }
                else
                {
                    FollowHelperCall(invocation, locals, compilationModel, scan,
                        semanticModel, cancellationToken);
                }

                continue;
            }

            if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
            {
                // A bare static call (using static, or a metadata-only helper)
                // carries the builder in its first argument, not a receiver.
                // Source-declared methods are scanned as helpers instead.
                if (invocation.Expression is IdentifierNameSyntax staticName &&
                    IsConfigurationMethodName(staticName.Identifier.Text) &&
                    semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol
                        is IMethodSymbol { IsStatic: true, DeclaringSyntaxReferences.Length: 0 })
                {
                    RecordConfiguredProperty(invocation, locals, scan, cancellationToken);
                    continue;
                }

                // ConfigurePrice(modelBuilder): a bare call into a source helper.
                FollowHelperCall(invocation, locals, compilationModel, scan,
                    semanticModel, cancellationToken);
                continue;
            }

            var methodName = memberAccess.Name.Identifier.Text;
            switch (methodName)
            {
                case "OwnsOne":
                case "OwnsMany":
                    if (locals.IsBuilderRooted(invocation))
                    {
                        var ownedType = ResolveOwnedType(invocation, locals, cancellationToken);
                        if (ownedType != null)
                        {
                            scan.OwnedEntities.Add(ownedType);
                            // An explicit OwnsOne/OwnsMany reintroduces a type an
                            // earlier Ignore<T>() dropped: EF maps it again.
                            scan.IgnoredEntities.Remove(ownedType);
                            // EF maps the owned type at this call: its
                            // [EntityTypeConfiguration] runs now, before anything
                            // chained after the invocation.
                            ApplyAttributeConfigurations(new[] { ownedType },
                                compilationModel, scan, cancellationToken);
                        }

                        // An explicit OwnsOne/OwnsMany maps the navigation even
                        // when it carries [NotMapped] or was Ignore()'d earlier.
                        var owner = ResolveOwnerEntity(invocation, locals, cancellationToken);
                        var navigation = ExtractNavigationName(invocation, locals.SemanticModel,
                            cancellationToken);
                        if (owner.Type != null && navigation != null)
                        {
                            var navigationKey = owner.Type.ToDisplayString() + "|" + navigation;
                            scan.ExplicitOwnedNavigations.Add(navigationKey);
                            // A repeated OwnsOne on an existing navigation does
                            // not recreate the mapping: keep the first position.
                            // Ignore(nav) clears it, so a recreated mapping
                            // starts a new lifetime.
                            if (!scan.OwnedNavigationPositions.ContainsKey(navigationKey))
                                scan.OwnedNavigationPositions[navigationKey] =
                                    scan.CurrentPosition;
                        }
                    }

                    // A method-group callback (OwnsOne(o => o.Total, ConfigureOwned))
                    // configures the owned type in a source method we must scan.
                    FollowCallbackArguments(invocation, locals, compilationModel, scan,
                        semanticModel, cancellationToken);
                    break;

                case "ToJson":
                    // OwnsOne(o => o.Total, b => b.ToJson()) serializes the owned
                    // type into a JSON column — no decimal(18,2) mapping.
                    // ToJson(null) removes the JSON container annotation: the
                    // owned properties map relationally again.
                    var jsonRemoves = invocation.ArgumentList.Arguments.Count > 0 &&
                        invocation.ArgumentList.Arguments.Any(a =>
                            locals.SemanticModel.GetConstantValue(a.Expression,
                                cancellationToken) is { HasValue: true, Value: null });
                    if (locals.IsBuilderRooted(invocation))
                    {
                        var ownsCall = FindCallInReceiverChain(invocation, "OwnsOne")
                            ?? FindCallInReceiverChain(invocation, "OwnsMany")
                            ?? FindEnclosingOwnsCall(invocation);
                        if (ownsCall != null)
                        {
                            var jsonOwner = ResolveOwnerEntity(ownsCall, locals,
                                cancellationToken);
                            var jsonNavigation = ExtractNavigationName(ownsCall,
                                locals.SemanticModel, cancellationToken);
                            if (jsonOwner.Type != null && jsonNavigation != null)
                            {
                                var jsonKey = jsonOwner.Type.ToDisplayString() + "|" + jsonNavigation;
                                if (jsonRemoves)
                                    scan.JsonOwnedNavigations.Remove(jsonKey);
                                else
                                    scan.JsonOwnedNavigations.Add(jsonKey);
                            }
                        }
                        else if (invocation.Expression is MemberAccessExpressionSyntax
                                 jsonAccess &&
                                 ExtractRootIdentifier(jsonAccess.Expression) is { } jsonRoot &&
                                 locals.SemanticModel.GetSymbolInfo(jsonRoot, cancellationToken)
                                     .Symbol is { } jsonSymbol)
                        {
                            string? jsonLocalKey = null;
                            if (jsonSymbol is ILocalSymbol jsonLocal &&
                                locals.ResolveLocal(jsonLocal, invocation.SpanStart) is
                                {
                                    Kind: LocalKind.Owned,
                                    OwnedOwner: { } jsonLocalOwner,
                                    OwnedNavigation: { } jsonLocalNavigation
                                })
                            {
                                // var owned = b.Entity<Order>().OwnsOne(o => o.Total);
                                // owned.ToJson() — the local carries the owned context.
                                jsonLocalKey = jsonLocalOwner.ToDisplayString() + "|" + jsonLocalNavigation;
                            }
                            else if (jsonSymbol is IParameterSymbol jsonParameter &&
                                     locals.ParameterEntities?.TryGetValue(jsonParameter,
                                         out var jsonBound) == true &&
                                     jsonBound.IsOwned &&
                                     jsonBound.OwnedOwner != null &&
                                     jsonBound.OwnedNavigation != null)
                            {
                                // OwnsOne(o => o.Total, ConfigureTotal): the
                                // callback parameter is the owned builder.
                                jsonLocalKey = jsonBound.OwnedOwner.ToDisplayString() + "|" +
                                    jsonBound.OwnedNavigation;
                            }
                            else if (jsonSymbol is IParameterSymbol &&
                                     locals.DefaultContext is { IsOwned: true } jsonDefault &&
                                     jsonDefault.OwnedOwner != null &&
                                     jsonDefault.OwnedNavigation != null)
                            {
                                jsonLocalKey = jsonDefault.OwnedOwner.ToDisplayString() + "|" +
                                    jsonDefault.OwnedNavigation;
                            }

                            if (jsonLocalKey != null)
                            {
                                if (jsonRemoves)
                                    scan.JsonOwnedNavigations.Remove(jsonLocalKey);
                                else
                                    scan.JsonOwnedNavigations.Add(jsonLocalKey);
                            }
                        }
                    }
                    break;


                case "Owned":
                    // modelBuilder.Owned<Money>() / Owned(typeof(Money)) registers
                    // an owned type without a navigation: its decimals map into
                    // every entity that exposes it.
                    if (locals.IsModelBuilderReceiver(invocation))
                    {
                        TypeSyntax? ownedSyntax = null;
                        if (memberAccess.Name is GenericNameSyntax ownedGeneric &&
                            ownedGeneric.TypeArgumentList.Arguments.Count == 1)
                        {
                            ownedSyntax = ownedGeneric.TypeArgumentList.Arguments[0];
                        }
                        else if (invocation.ArgumentList.Arguments.Count == 1 &&
                                 invocation.ArgumentList.Arguments[0].Expression
                                     is TypeOfExpressionSyntax ownedTypeOf)
                        {
                            ownedSyntax = ownedTypeOf.Type;
                        }

                        if (ownedSyntax != null &&
                            ResolveTypeSyntax(ownedSyntax, compilationModel, semanticModel,
                                cancellationToken, locals) is { } ownedRegistered)
                        {
                            scan.OwnedEntities.Add(ownedRegistered);
                            // An explicit Owned<T>() reintroduces a type an
                            // earlier Ignore<T>() dropped.
                            scan.IgnoredEntities.Remove(ownedRegistered);
                            // Owned<T>() registers a convention only: no
                            // ownership exists until a navigation maps the
                            // type, so its [EntityTypeConfiguration] must not
                            // run here — ExpandOwnedEntities applies it when a
                            // usage is discovered.
                        }
                    }

                    break;

                case "Entity":
                    // An explicit Entity<T>() call remaps an entity that an earlier
                    // Ignore<T>() removed, and maps an entity whose class carries
                    // [NotMapped] — fluent configuration overrides the annotation.
                    if (locals.IsModelBuilderReceiver(invocation))
                    {
                        var mapped = ResolveEntityTypeArgument(invocation, compilationModel,
                            semanticModel, cancellationToken, locals);
                        if (mapped.Type != null)
                        {
                            // EF runs [EntityTypeConfiguration] once, when the
                            // entity is first added to the model: a DbSet already
                            // mapped it, so only an Ignore-removal, a [NotMapped]
                            // remap, or a first explicit mapping re-runs it.
                            var wasIgnored = scan.IgnoredEntities.Remove(mapped.Type);
                            scan.ExplicitEntities.Add(mapped.Type);
                            var firstMapping = scan.ModelEntities.Add(mapped.Type);
                            if (firstMapping)
                                scan.EntityRegistrationPositions[mapped.Type] =
                                    scan.CurrentPosition;
                            var runsAttributeConfiguration = wasIgnored || firstMapping ||
                                HasNotMappedAttribute(mapped.Type);
                            if (runsAttributeConfiguration)
                                runsAttributeConfiguration =
                                    scan.AttributeConfiguredEntities.Add(mapped.Type) ||
                                    wasIgnored;
                            if (!runsAttributeConfiguration)
                            {
                                FollowCallbackArguments(invocation, locals, compilationModel,
                                    scan, semanticModel, cancellationToken);
                                break;
                            }

                            foreach (var attribute in mapped.Type.GetAttributes())
                            {
                                var attributeClass = attribute.AttributeClass;
                                if (attributeClass?.Name != "EntityTypeConfigurationAttribute" ||
                                    attributeClass.ContainingNamespace?.ToString() !=
                                    "Microsoft.EntityFrameworkCore")
                                    continue;

                                INamedTypeSymbol? configType = null;
                                if (attribute.ConstructorArguments.Length == 1 &&
                                    attribute.ConstructorArguments[0].Value
                                        is INamedTypeSymbol ctorConfig)
                                    configType = ctorConfig;
                                else if (attributeClass.IsGenericType &&
                                         attributeClass.TypeArguments.Length >= 1 &&
                                         attributeClass.TypeArguments[0]
                                             is INamedTypeSymbol genericConfig)
                                    configType = genericConfig;

                                if (configType != null)
                                    ApplyConfigurationAtCallSite(configType, mapped.Type,
                                        compilationModel, scan, cancellationToken);
                            }
                        }
                    }

                    FollowCallbackArguments(invocation, locals, compilationModel, scan,
                        semanticModel, cancellationToken);
                    break;

                case "HasPrecision":
                case "HasColumnType":
                case "HasConversion":
                case "HavePrecision":
                case "HaveColumnType":
                case "HaveConversion":
                case "SetPrecision":
                case "SetScale":
                case "SetColumnType":
                case "SetValueConverter":
                case "SetProviderClrType":
                case "HasAnnotation":
                case "SetAnnotation":
                    RecordConfiguredProperty(invocation, locals, scan, cancellationToken);
                    break;

                case "Property":
                    RecordIncludedProperty(invocation, locals, scan, cancellationToken);
                    break;

                case "Ignore":
                    RecordIgnore(invocation, compilationModel, locals, scan,
                        semanticModel, cancellationToken);
                    break;

                case "IgnoreAny":
                    RecordIgnoreAny(invocation, compilationModel, locals, scan,
                        semanticModel, cancellationToken);
                    break;

                case "ApplyConfiguration":
                    RecordApplyConfiguration(invocation, compilationModel, locals, scan,
                        semanticModel, cancellationToken);
                    break;

                case "HasBaseType":
                    // Entity<Derived>().HasBaseType(null) detaches the entity
                    // from its CLR base; a non-null call reattaches it. Only
                    // calls on this model's builder mutate this context's
                    // hierarchy.
                    if (!locals.IsBuilderRooted(invocation))
                        break;

                    var entityCall = FindCallInReceiverChain(invocation, "Entity");
                    INamedTypeSymbol? baseTarget = null;
                    if (entityCall != null)
                    {
                        baseTarget = ResolveEntityTypeArgument(entityCall, compilationModel,
                            semanticModel, cancellationToken, locals).Type;
                    }
                    else if (ExtractRootIdentifier(invocation) is { } rootIdentifier &&
                             semanticModel.GetSymbolInfo(rootIdentifier, cancellationToken)
                                 .Symbol is { } rootSymbol)
                    {
                        // builder.HasBaseType(null) inside a configuration or
                        // helper — the receiver is a bound parameter or a local.
                        if (rootSymbol is ILocalSymbol builderLocal &&
                            locals.ResolveLocal(builderLocal, invocation.SpanStart)
                                is { Kind: LocalKind.Entity, EntityType: { } localEntity })
                        {
                            baseTarget = localEntity;
                        }
                        else if (rootSymbol is IParameterSymbol builderParameter)
                        {
                            // A bound helper parameter resolves to its argument's
                            // entity; an unbound one (Configure's builder) targets
                            // the context's entity.
                            if (locals.ParameterEntities != null &&
                                locals.ParameterEntities.TryGetValue(builderParameter,
                                    out var boundEntity) &&
                                !boundEntity.IsOwned &&
                                boundEntity.EntityType != null)
                            {
                                baseTarget = boundEntity.EntityType;
                            }
                            else
                            {
                                baseTarget = locals.DefaultContext.EntityType;
                            }
                        }
                    }

                    if (baseTarget != null)
                    {
                        var isNull = invocation.ArgumentList.Arguments.Count == 1 &&
                            semanticModel.GetConstantValue(
                                invocation.ArgumentList.Arguments[0].Expression, cancellationToken)
                                is { HasValue: true, Value: null };
                        if (isNull)
                        {
                            scan.DetachedEntities.Add(baseTarget);
                        }
                        else
                        {
                            scan.DetachedEntities.Remove(baseTarget);

                            // HasBaseType(typeof(Base)) adds the base to the
                            // model even without a base DbSet: derived entities
                            // then share its mapped properties.
                            TypeSyntax? baseTypeSyntax = null;
                            if (invocation.ArgumentList.Arguments.Count == 1 &&
                                invocation.ArgumentList.Arguments[0].Expression
                                    is TypeOfExpressionSyntax baseTypeOf)
                            {
                                baseTypeSyntax = baseTypeOf.Type;
                            }
                            else if (invocation.Expression is MemberAccessExpressionSyntax
                                     { Name: GenericNameSyntax baseGeneric } &&
                                     baseGeneric.TypeArgumentList.Arguments.Count == 1)
                            {
                                baseTypeSyntax = baseGeneric.TypeArgumentList.Arguments[0];
                            }

                            if (baseTypeSyntax != null &&
                                ResolveTypeSyntax(baseTypeSyntax, compilationModel,
                                    semanticModel, cancellationToken, locals) is { } baseType)
                            {
                                if (scan.ModelEntities.Add(baseType))
                                    scan.EntityRegistrationPositions[baseType] =
                                        scan.CurrentPosition;
                                scan.ExplicitEntities.Add(baseType);
                            }
                        }
                    }

                    break;

                case "ApplyConfigurationsFromAssembly":
                    RecordApplyConfigurationsFromAssembly(invocation, compilationModel, locals, scan,
                        semanticModel, cancellationToken);
                    break;

                case "Add":
                    // configurationBuilder.Conventions.Add(_ => new MyConvention())
                    // registers a convention EF runs at model finalization; its
                    // configuration is opaque to this scan.
                    if (locals.IsBuilderRooted(invocation) &&
                        invocation.Expression is MemberAccessExpressionSyntax
                        {
                            Expression: MemberAccessExpressionSyntax
                            {
                                Name.Identifier.Text: "Conventions"
                            }
                        })
                    {
                        scan.GlobalDecimalOpaque = true;
                    }

                    break;

                default:
                    FollowHelperCall(invocation, locals, compilationModel, scan,
                        semanticModel, cancellationToken);
                    break;
            }
        }
    }

    /// <summary>
    /// The position an invocation executes at: its own span, unless it sits inside
    /// another call's argument list — a callback runs while that call executes, so
    /// it inherits the enclosing call's span with a bump per nesting level.
    /// </summary>
    private static (int Start, int Length) EvaluationOrderKey(InvocationExpressionSyntax invocation)
    {
        var start = invocation.SpanStart;
        var length = invocation.Span.Length;

        for (var node = (SyntaxNode)invocation; node.Parent != null; node = node.Parent)
        {
            if (node.Parent is not InvocationExpressionSyntax parent)
                continue;

            if (parent.ArgumentList.Span.Contains(node.Span))
            {
                // Eager arguments evaluate before the call; deferred callbacks
                // (lambdas) run inside it. Both inherit the parent's effective
                // key — not its raw span — so ordering holds inside callbacks
                // too: eager calls shrink below the parent's key, callbacks
                // inherit it with a bump.
                var deferred = invocation.Ancestors().TakeWhile(a => a != parent)
                    .Any(a => a is LambdaExpressionSyntax or AnonymousMethodExpressionSyntax);
                var parentKey = EvaluationOrderKey(parent);
                start = parentKey.Start;
                length = deferred ? parentKey.Length + 1 : parentKey.Length - 1;
                break;
            }
        }

        return (start, length);
    }

    /// <summary>
    /// configurationBuilder.IgnoreAny&lt;decimal&gt;() excludes the CLR type from
    /// convention mapping entirely — no implicit decimal column exists.
    /// </summary>
    private static void RecordIgnoreAny(
        InvocationExpressionSyntax invocation,
        CompilationModel compilationModel,
        BuilderLocals locals,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (!locals.IsModelBuilderReceiver(invocation))
            return;

        if (invocation.Expression is MemberAccessExpressionSyntax memberAccess &&
            memberAccess.Name is GenericNameSyntax generic &&
            generic.TypeArgumentList.Arguments.Count == 1 &&
            ResolveTypeSyntax(generic.TypeArgumentList.Arguments[0], compilationModel,
                semanticModel, cancellationToken, locals) is { } ignored)
        {
            scan.IgnoredConventionTypes.Add(ignored);
            return;
        }

        // configurationBuilder.IgnoreAny(typeof(decimal)) — the Type overload
        // excludes the CLR type the same way.
        if (invocation.ArgumentList.Arguments.Count == 1 &&
            invocation.ArgumentList.Arguments[0].Expression is TypeOfExpressionSyntax typeOf &&
            ResolveTypeSyntax(typeOf.Type, compilationModel, semanticModel, cancellationToken, locals)
                is { } ignoredType)
        {
            scan.IgnoredConventionTypes.Add(ignoredType);
        }
    }

    private static void RecordIncludedProperty(
        InvocationExpressionSyntax invocation,
        BuilderLocals locals,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        if (!locals.IsBuilderRooted(invocation))
            return;

        var propertyName = ExtractPropertyName(invocation, locals.SemanticModel, cancellationToken, locals);
        if (propertyName == null)
            return;

        var context = ResolvePropertyContext(invocation, locals, cancellationToken);
        if (context.IsShared)
            return;
        if (context.IsOwned)
        {
            var key = GetOwnedPropertyKey(context.OwnedOwner!, context.OwnedNavigation!, propertyName);
            // A re-add after Ignore recreates the mapping: model-wide writes
            // that ran while it was unmapped must not replay onto it.
            if (scan.IgnoredProperties.Contains(key))
                scan.PropertyResetPositions[key] = scan.CurrentPosition;
            scan.IncludedProperties.Add(key);
            // A later explicit mapping overrides an earlier Ignore.
            scan.IgnoredProperties.Remove(key);
        }
        else if (context.EntityType != null)
        {
            var key = GetPropertyKey(context.EntityType, propertyName);
            if (scan.IgnoredProperties.Contains(key))
                scan.PropertyResetPositions[key] = scan.CurrentPosition;
            scan.IncludedProperties.Add(key);
            scan.IgnoredProperties.Remove(key);
        }
        else
        {
            scan.AmbiguousIncludedNames.Add(propertyName);
        }
    }

    /// <summary>
    /// EF Core ships many PropertyBuilder extensions that configure facets
    /// unrelated to precision (HasDefaultValue, HasColumnName, ...). A
    /// metadata-only helper is assumed to configure precision; these known
    /// framework methods are not.
    /// </summary>
    private static bool IsKnownNonPrecisionExtension(IMethodSymbol? method)
    {
        if (method == null)
            return false;

        var ns = method.ContainingNamespace?.ToDisplayString();
        if (ns == null ||
            !(ns == "Microsoft.EntityFrameworkCore" ||
              ns.StartsWith("Microsoft.EntityFrameworkCore.", StringComparison.Ordinal)))
            return false;

        return method.Name is "HasDefaultValue" or "HasDefaultValueSql" or
            "HasColumnName" or "HasColumnOrder" or "HasComment" or "HasMaxLength" or
            "IsUnicode" or "IsFixedLength" or "IsRequired" or
            "HasSentinel" or "HasValueGenerator" or "ValueGeneratedOnAdd" or
            "ValueGeneratedNever" or "ValueGeneratedOnUpdate" or
            "HasField" or "HasComputedColumnSql" or
            "IsRowVersion" or "IsConcurrencyToken" or
            // Provider extensions that configure storage facets, not precision.
            "IsSparse";
    }

    /// <summary>
    /// Follows calls into source-visible helper methods when the model builder (or a
    /// builder derived from it) escapes as an argument or receiver — e.g.
    /// ConfigurePrice(modelBuilder) or order.ConfigurePrice().
    /// </summary>
    private static void FollowHelperCall(
        InvocationExpressionSyntax invocation,
        BuilderLocals locals,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // Method-group callbacks (Entity<Order>(ConfigureOrder)) name a source
        // method that configures the entity; scan it even when the invoked method
        // itself is metadata-only.
        FollowCallbackArguments(invocation, locals, compilationModel, scan,
            semanticModel, cancellationToken);

        var resolved = semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol
            as IMethodSymbol;

        // configure(b.Entity<Order>()) invokes a stored delegate directly: its
        // reaching lambda runs at this call site with the argument bound.
        if (resolved?.MethodKind == MethodKind.DelegateInvoke &&
            invocation.Expression is IdentifierNameSyntax delegateIdentifier &&
            semanticModel.GetSymbolInfo(delegateIdentifier, cancellationToken).Symbol
                is ILocalSymbol delegateLocal &&
            FindStoredLambda(delegateLocal, locals, invocation.SpanStart, cancellationToken)
                is { } invokedLambda)
        {
            var lambdaKey = ((ISymbol)delegateLocal.OriginalDefinition, (INamedTypeSymbol?)null);
            if (scan.VisitingHelpers.Add(lambdaKey))
            {
                try
                {
                    var boundParameters = new Dictionary<ISymbol, PropertyContext>(
                        SymbolEqualityComparer.Default);
                    var ownParameters = invokedLambda switch
                    {
                        SimpleLambdaExpressionSyntax simple => new[] { simple.Parameter },
                        ParenthesizedLambdaExpressionSyntax parenthesized =>
                            parenthesized.ParameterList.Parameters.ToArray(),
                        AnonymousMethodExpressionSyntax anonymous =>
                            anonymous.ParameterList?.Parameters.ToArray() ??
                            System.Array.Empty<ParameterSyntax>(),
                        _ => System.Array.Empty<ParameterSyntax>()
                    };
                    var arguments = invocation.ArgumentList.Arguments;
                    HashSet<ISymbol>? delegateUnrooted = null;
                    for (var i = 0; i < ownParameters.Length && i < arguments.Count; i++)
                    {
                        if (semanticModel.GetDeclaredSymbol(ownParameters[i], cancellationToken)
                                is not { } parameterSymbol)
                            continue;

                        var argumentContext = ResolveArgumentBuilderContext(
                            arguments[i].Expression, locals, cancellationToken);
                        if (argumentContext != null &&
                            locals.IsBuilderRootedExpression(arguments[i].Expression))
                        {
                            boundParameters[parameterSymbol] = argumentContext;
                        }
                        else
                        {
                            // configure(new ModelBuilder().Entity<Order>()) binds
                            // the parameter to an unrelated model's builder.
                            if (IsEfBuilderTypeExpression(arguments[i].Expression, locals,
                                    cancellationToken))
                                (delegateUnrooted ??= new HashSet<ISymbol>(
                                    SymbolEqualityComparer.Default)).Add(parameterSymbol);
                        }
                    }

                    ProcessConfigurationSyntax(invokedLambda, compilationModel, null, scan,
                        cancellationToken, parameterEntities: boundParameters,
                        unrootedParameters: delegateUnrooted,
                        dispatchType: locals.DispatchType, enclosingLocals: locals,
                        enclosingCallSite: invocation.SpanStart);
                }
                finally
                {
                    scan.VisitingHelpers.Remove(lambdaKey);
                }
            }

            return;
        }

        var method = resolved?.ReducedFrom ?? resolved;

        // A partial definition (OnModelCreatingPartial) has no body; the
        // implementation part carries the configuration.
        method = method?.PartialImplementationPart ?? method;

        var isLocalFunction = method?.MethodKind == MethodKind.LocalFunction;


        // A PropertyBuilder receiver (builder.Property(o => o.Price).ConfigureMoney())
        // configures that property even when the helper's body lives in a
        // referenced assembly; the helper may rename it, so assume it does.
        Dictionary<ISymbol, PropertyContext>? parameterEntities = null;
        HashSet<ISymbol>? unrootedParameters = null;
        var parameters = method?.OriginalDefinition.Parameters ??
            default(ImmutableArray<IParameterSymbol>);
        var offset = resolved?.ReducedFrom != null ? 1 : 0;

        if (offset == 1 &&
            invocation.Expression is MemberAccessExpressionSyntax receiverAccess &&
            parameters.Length > 0 &&
            !IsKnownNonPrecisionExtension(method) &&
            locals.IsBuilderRootedExpression(receiverAccess.Expression))
        {
            if (TryResolvePropertyBuilderTarget(receiverAccess.Expression, locals,
                    cancellationToken, out var receiverPropertyContext, out var receiverPropertyName) &&
                receiverPropertyName != null)
            {
                RecordConfiguration(scan, receiverPropertyContext, receiverPropertyName,
                    configured: true);
            }
            else
            {
                // An owned-navigation builder receiver (b.Entity<Order>()
                //     .OwnsOne(o => o.Total).ConfigureMoney()) carries its owned
                // context into the extension helper.
                var receiverContext = ResolveArgumentBuilderContext(receiverAccess.Expression,
                    locals, cancellationToken);
                if (receiverContext != null)
                {
                    parameterEntities ??= new Dictionary<ISymbol, PropertyContext>(
                        SymbolEqualityComparer.Default);
                    parameterEntities[parameters[0]] = receiverContext;
                }
                else
                {
                    var receiverEntity = GetEntityTypeOfBuilder(receiverAccess.Expression, locals,
                        cancellationToken);
                    if (receiverEntity != null)
                    {
                        parameterEntities ??= new Dictionary<ISymbol, PropertyContext>(
                            SymbolEqualityComparer.Default);
                        parameterEntities[parameters[0]] = new PropertyContext { EntityType = receiverEntity };
                    }
                }
            }
        }

        if (method == null ||
            (method.MethodKind != MethodKind.Ordinary && !isLocalFunction) ||
            method.DeclaringSyntaxReferences.Length == 0 ||
            method.DeclaringSyntaxReferences.All(r =>
                !compilationModel.Compilation.SyntaxTrees.Contains(r.SyntaxTree)))
        {
            // base.OnModelCreating(modelBuilder) into a referenced assembly runs
            // an unreadable hook: its configuration is unknown, not absent.
            // EF Core's own DbContext implementations are empty — exempt them.
            if (invocation.Expression is MemberAccessExpressionSyntax
                {
                    Expression: BaseExpressionSyntax,
                    Name.Identifier.Text: "OnModelCreating" or "ConfigureConventions"
                } &&
                method?.ContainingType?.ToDisplayString() !=
                "Microsoft.EntityFrameworkCore.DbContext")
            {
                scan.GlobalDecimalOpaque = true;
                return;
            }

            // An unreadable helper that receives the model/convention builder —
            // as receiver (configurationBuilder.ConfigureMoneyConventions()) or
            // as an argument — hides arbitrary configuration. EF Core's own
            // metadata-only methods (HasDefaultSchema, ...) are known not to
            // touch precision.
            var methodNs = method?.ContainingNamespace?.ToDisplayString();
            var isFrameworkMethod = methodNs != null &&
                (methodNs == "Microsoft.EntityFrameworkCore" ||
                 methodNs.StartsWith("Microsoft.EntityFrameworkCore.",
                     System.StringComparison.Ordinal));
            if (!isFrameworkMethod)
            {
                var escapesModelBuilder =
                    (invocation.Expression is MemberAccessExpressionSyntax receiver &&
                     BuilderLocals.IsModelBuilderType(
                         semanticModel.GetTypeInfo(receiver.Expression, cancellationToken).Type) &&
                     locals.IsBuilderRootedExpression(receiver.Expression)) ||
                    invocation.ArgumentList.Arguments.Any(a =>
                        BuilderLocals.IsModelBuilderType(
                            semanticModel.GetTypeInfo(a.Expression, cancellationToken).Type) &&
                        locals.IsBuilderRootedExpression(a.Expression));
                if (escapesModelBuilder)
                {
                    scan.GlobalDecimalOpaque = true;
                    return;
                }

                // A property or entity builder passed to an unreadable helper
                // may be configured inside it — conservatively mark the target.
                // The reduced receiver of an extension method is an implicit
                // first argument: ConfigurePrices(entityBuilder) escapes the
                // same way.
                if ((method == null || method.IsExtensionMethod) &&
                    invocation.Expression is MemberAccessExpressionSyntax
                        extensionAccess &&
                    IsEfBuilderTypeExpression(extensionAccess.Expression, locals,
                        cancellationToken) &&
                    locals.IsBuilderRootedExpression(extensionAccess.Expression))
                {
                    if (TryResolvePropertyBuilderTarget(extensionAccess.Expression,
                            locals, cancellationToken, out var receiverContext,
                            out var receiverName) &&
                        receiverName != null)
                    {
                        RecordConfiguration(scan, receiverContext, receiverName,
                            configured: true);
                    }
                    else if (GetEntityTypeOfBuilder(extensionAccess.Expression,
                                 locals, cancellationToken) is { } receiverEntity)
                    {
                        scan.ConfiguredEntityDecimals.Add(receiverEntity);
                    }
                }

                foreach (var argument in invocation.ArgumentList.Arguments)
                {
                    if (!locals.IsBuilderRootedExpression(argument.Expression))
                        continue;

                    if (TryResolvePropertyBuilderTarget(argument.Expression, locals,
                            cancellationToken, out var argumentContext,
                            out var argumentName) &&
                        argumentName != null)
                    {
                        RecordConfiguration(scan, argumentContext, argumentName,
                            configured: true);
                    }
                    else if (GetEntityTypeOfBuilder(argument.Expression, locals,
                                 cancellationToken) is { } argumentEntity)
                    {
                        scan.ConfiguredEntityDecimals.Add(argumentEntity);
                    }
                }
            }

            return;
        }

        // A virtual helper on the scanned type dispatches to the most derived
        // override — except through base., which bypasses virtual dispatch.
        if (!method.IsStatic &&
            method.ContainingType != null &&
            locals.DispatchType != null &&
            invocation.Expression is not MemberAccessExpressionSyntax
            {
                Expression: BaseExpressionSyntax
            } &&
            DerivesFrom(locals.DispatchType, method.ContainingType))
        {
            method = FindMostDerivedOverride(locals.DispatchType, method);
        }

        var rooted = locals.IsBuilderRooted(invocation);
        var entityContext = rooted
            ? GetEntityTypeOfBuilder(invocation.Expression, locals, cancellationToken)
            : null;

        // Map each builder argument to the helper parameter that receives it, so a
        var entityConflict = false;
        var argumentIndex = 0;
        // Every argument binds to its parameter — including non-builder
        // arguments like a property name (ConfigureMoney(b, nameof(X.Price))).
        Dictionary<ISymbol, ExpressionSyntax>? parameterBindings = null;
        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            var expression = argument.Expression;
            var parameterIndex = argumentIndex++ + offset;
            if (argument.NameColon?.Name.Identifier.Text is { } namedArg)
            {
                for (var i = offset; i < parameters.Length; i++)
                {
                    if (parameters[i].Name == namedArg)
                    {
                        parameterIndex = i;
                        break;
                    }
                }
            }

            if (parameterIndex < parameters.Length)
            {
                parameterBindings ??= new Dictionary<ISymbol, ExpressionSyntax>(
                    SymbolEqualityComparer.Default);
                parameterBindings[parameters[parameterIndex]] = expression;
            }


            var argumentRooted = locals.IsBuilderRootedExpression(expression);
            if (!argumentRooted)
            {
                // An EF-builder argument that is not part of this model binds an
                // unrooted parameter inside the helper.
                if (parameterIndex < parameters.Length &&
                    IsEfBuilderTypeExpression(expression, locals, cancellationToken))
                {
                    unrootedParameters ??= new HashSet<ISymbol>(SymbolEqualityComparer.Default);
                    unrootedParameters.Add(parameters[parameterIndex]);
                }

                continue;
            }

            rooted = true;

            // A PropertyBuilder argument configures a property whose name the helper
            // may change; assume it does (conservative suppression).
            if (TryResolvePropertyBuilderTarget(expression, locals, cancellationToken,
                    out var propertyContext, out var propertyName) &&
                propertyName != null)
            {
                RecordConfiguration(scan, propertyContext, propertyName, configured: true);
                continue;
            }

            // Resolve the argument's own context first: order.OwnsOne(o => o.Total)
            // targets the owned navigation even though its root local is an entity
            // builder.
            var argumentContext = ResolveArgumentBuilderContext(expression, locals, cancellationToken);
            // A forwarded bound parameter (Configure(order, invoice) →
            // Inner(order, invoice)) keeps its caller-side binding.
            if (argumentContext == null &&
                expression is IdentifierNameSyntax boundIdentifier &&
                locals.SemanticModel.GetSymbolInfo(boundIdentifier, cancellationToken)
                    .Symbol is IParameterSymbol boundParameter &&
                locals.ParameterEntities != null &&
                locals.ParameterEntities.TryGetValue(boundParameter, out var forwarded))
            {
                argumentContext = forwarded;
            }

            var argumentEntity = argumentContext?.EntityType
                ?? GetEntityTypeOfBuilder(expression, locals, cancellationToken);
            if (parameterIndex < parameters.Length)
            {
                // A convention-builder argument (configurationBuilder.Properties<
                // decimal>()) carries its convention target into the helper.
                var conventionTarget = expression is InvocationExpressionSyntax argCall
                    ? GetPropertiesConventionTarget(argCall, locals, cancellationToken,
                        out _)
                    : GlobalConventionTarget.None;
                if (conventionTarget != GlobalConventionTarget.None)
                {
                    parameterEntities ??= new Dictionary<ISymbol, PropertyContext>(
                        SymbolEqualityComparer.Default);
                    parameterEntities[parameters[parameterIndex]] =
                        new PropertyContext { ConventionTarget = conventionTarget };
                    continue;
                }

                if (argumentContext != null)
                {
                    parameterEntities ??= new Dictionary<ISymbol, PropertyContext>(
                        SymbolEqualityComparer.Default);
                    parameterEntities[parameters[parameterIndex]] = argumentContext;
                }
            }

            if (entityContext == null)
            {
                entityContext = argumentEntity;
            }
            else if (argumentEntity != null &&
                     !SymbolEqualityComparer.Default.Equals(entityContext, argumentEntity))
            {
                entityConflict = true;
            }
        }

        // Distinct entity arguments share no single fallback context.
        if (entityConflict)
            entityContext = null;

        // An invoked local function always runs its body under the enclosing
        // context; other helpers are scanned only when a rooted builder escapes.
        if (!rooted && !isLocalFunction)
            return;

        // Recursion guard keyed by (method, entity context): the same helper may be
        // scanned once per context, and the key is removed after scanning so
        // repeated independent calls still apply.
        var key = (method.OriginalDefinition, entityContext);
        if (!scan.VisitingHelpers.Add(key))
            return;
        try
        {
            // A generic helper (Configure<T>(b)) resolves its type parameters
            // through the constructed call's type arguments.
            Dictionary<ITypeParameterSymbol, ITypeSymbol>? typeSubstitutions = null;
            if (resolved is { IsGenericMethod: true } &&
                resolved.TypeParameters.Length == resolved.TypeArguments.Length)
            {
                typeSubstitutions = new Dictionary<ITypeParameterSymbol, ITypeSymbol>(
                    SymbolEqualityComparer.Default);
                for (var i = 0; i < resolved.TypeParameters.Length; i++)
                {
                    // Compose with the caller's substitutions: Inner<T>(b) inside
                    // Configure<Order> passes T, which the caller already bound
                    // to Order — resolve transitively.
                    var typeArgument = resolved.TypeArguments[i];
                    var hops = 0;
                    while (typeArgument is ITypeParameterSymbol parameter &&
                           locals.TypeSubstitutions != null &&
                           locals.TypeSubstitutions.TryGetValue(
                               parameter.OriginalDefinition, out var outer) &&
                           hops++ < 8)
                    {
                        typeArgument = outer;
                    }

                    typeSubstitutions[resolved.TypeParameters[i]] = typeArgument;
                }
            }

            foreach (var syntaxRef in method.DeclaringSyntaxReferences)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var helperSyntax = syntaxRef.GetSyntax(cancellationToken);
                ProcessConfigurationSyntax(helperSyntax, compilationModel,
                    new PropertyContext { EntityType = entityContext }, scan,
                    cancellationToken, parameterEntities, unrootedParameters,
                    locals.DispatchType,
                    // The caller's locals evaluate bound arguments: a helper in
                    // another file cannot resolve caller-tree expressions with
                    // its own semantic model.
                    locals,
                    isLocalFunction ? invocation.SpanStart : -1,
                    typeSubstitutions, parameterBindings);
            }
        }
        finally
        {
            scan.VisitingHelpers.Remove(key);
        }
    }

    private static bool DerivesFrom(INamedTypeSymbol type, INamedTypeSymbol baseType)
    {
        var current = type;
        while (current != null)
        {
            if (SymbolEqualityComparer.Default.Equals(current, baseType))
                return true;

            current = current.BaseType;
        }

        return false;
    }

    /// <summary>
    /// Scans method-group callback arguments (Entity&lt;T&gt;(ConfigureOrder),
    /// OwnsOne(o => o.Total, ConfigureOwned)) by resolving the referenced source
    /// method and processing its body under the callback's context.
    /// </summary>
    private static void FollowCallbackArguments(
        InvocationExpressionSyntax invocation,
        BuilderLocals locals,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // A callback on an unrooted builder (new ModelBuilder().Entity<Order>(
        // ConfigureOrder)) configures a different model; scanning it here would
        // suppress real warnings.
        if (!locals.IsBuilderRooted(invocation))
            return;

        foreach (var argument in invocation.ArgumentList.Arguments)
        {
            var expression = argument.Expression;
            if (expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax))
                continue;

            var context = ResolveCallbackContext(invocation, locals, cancellationToken);

            // A lambda stored in a local (var cb = e => ...; Entity<Order>(cb))
            // executes inside this call: scan its body now, with the call's
            // context bound to the lambda's parameter.
            if (semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol
                    is ILocalSymbol callbackLocal &&
                FindStoredLambda(callbackLocal, locals, invocation.SpanStart, cancellationToken)
                    is { } storedLambda)
            {
                var lambdaKey = ((ISymbol)callbackLocal.OriginalDefinition, context.EntityType);
                if (!scan.VisitingHelpers.Add(lambdaKey))
                    continue;

                try
                {
                    var parameterEntities = new Dictionary<ISymbol, PropertyContext>(
                        SymbolEqualityComparer.Default);
                    // Only the stored lambda's own parameters bind to this call's
                    // context; nested callback parameters (OwnsOne(b => ...))
                    var ownParameters = storedLambda switch
                    {
                        SimpleLambdaExpressionSyntax simple =>
                            new[] { simple.Parameter },
                        ParenthesizedLambdaExpressionSyntax parenthesized =>
                            parenthesized.ParameterList.Parameters.ToArray(),
                        AnonymousMethodExpressionSyntax anonymous =>
                            anonymous.ParameterList?.Parameters.ToArray() ??
                            System.Array.Empty<ParameterSyntax>(),
                        _ => System.Array.Empty<ParameterSyntax>()
                    };
                    foreach (var parameter in ownParameters)
                    {
                        if (semanticModel.GetDeclaredSymbol(parameter, cancellationToken)
                                is { } parameterSymbol)
                            parameterEntities[parameterSymbol] = context;
                    }

                    ProcessConfigurationSyntax(storedLambda, compilationModel, context, scan,
                        cancellationToken, parameterEntities: parameterEntities,
                        dispatchType: locals.DispatchType, enclosingLocals: locals,
                        enclosingCallSite: invocation.SpanStart);
                }
                finally
                {
                    scan.VisitingHelpers.Remove(lambdaKey);
                }

                continue;
            }

            // An unreadable callback — a field/property holding a delegate, a
            // method group from a referenced assembly — may configure the
            // entity. Mark it opaquely configured rather than warn.
            if (semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol
                    is not IMethodSymbol callback ||
                callback.DeclaringSyntaxReferences.Length == 0)
            {
                var converted = semanticModel.GetTypeInfo(expression, cancellationToken)
                    .ConvertedType;
                if (converted?.TypeKind == TypeKind.Delegate ||
                    semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol
                        is IMethodSymbol)
                {
                    if (context.EntityType != null)
                        scan.ConfiguredEntityDecimals.Add(context.EntityType);
                    else
                        scan.GlobalDecimalOpaque = true;
                }

                continue;
            }

            // A virtual callback dispatches to the concrete context's override;
            // explicit base. calls keep the base implementation.
            if (callback.IsVirtual && locals.DispatchType != null &&
                expression is not MemberAccessExpressionSyntax
                { Expression: BaseExpressionSyntax })
            {
                var overrideCandidate = callback;
                while (overrideCandidate.OverriddenMethod != null)
                    overrideCandidate = overrideCandidate.OverriddenMethod;

                var dispatchOverride = FindOverrideOn(locals.DispatchType, overrideCandidate);
                if (dispatchOverride != null &&
                    dispatchOverride.DeclaringSyntaxReferences.Length > 0)
                    callback = dispatchOverride;
            }

            var key = (callback.OriginalDefinition, context.EntityType);
            if (!scan.VisitingHelpers.Add(key))
                continue;

            try
            {
                foreach (var syntaxRef in callback.DeclaringSyntaxReferences)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var callbackSyntax = syntaxRef.GetSyntax(cancellationToken);
                    ProcessConfigurationSyntax(callbackSyntax, compilationModel, context, scan,
                        cancellationToken, dispatchType: locals.DispatchType);
                }
            }
            finally
            {
                scan.VisitingHelpers.Remove(key);
            }
        }
    }

    /// <summary>
    /// Finds the override of <paramref name="baseMethod"/> declared on
    /// <paramref name="type"/> or its bases, or null when the type does not
    /// override it.
    /// </summary>
    private static IMethodSymbol? FindOverrideOn(INamedTypeSymbol type, IMethodSymbol baseMethod)
    {
        for (var current = type; current != null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers(baseMethod.Name).OfType<IMethodSymbol>())
            {
                var root = member;
                while (root.OverriddenMethod != null)
                    root = root.OverriddenMethod;

                if (SymbolEqualityComparer.Default.Equals(
                        root.OriginalDefinition, baseMethod.OriginalDefinition))
                    return member;
            }
        }

        return null;
    }

    private static AnonymousFunctionExpressionSyntax? FindStoredLambda(
        ILocalSymbol local,
        BuilderLocals locals,
        int position,
        CancellationToken cancellationToken)
    {
        // The anonymous function that runs is the one reaching the call site —
        // a reassigned local (cb = b => {}) replaces the declaration
        // initializer, and delegate { } initializers bind the same way.
        return locals.FindReachingWrite(local, position)
            as AnonymousFunctionExpressionSyntax;
    }

    private static PropertyContext ResolveCallbackContext(
        InvocationExpressionSyntax invocation,
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        if (invocation.Expression is MemberAccessExpressionSyntax memberAccess)
        {
            switch (memberAccess.Name.Identifier.Text)
            {
                case "Entity":
                    var target = ResolveEntityTypeArgument(invocation, locals.CompilationModel,
                        locals.SemanticModel, cancellationToken, locals);
                    return new PropertyContext { EntityType = target.Type, IsShared = target.IsShared };
                case "OwnsOne":
                case "OwnsMany":
                    // The callback parameter is the owned-navigation builder.
                    var owner = ResolveOwnerEntity(invocation, locals, cancellationToken);
                    var navigation = ExtractNavigationName(invocation, locals.SemanticModel,
                        cancellationToken);
                    return new PropertyContext
                    {
                        OwnedOwner = owner.Type,
                        OwnedNavigation = navigation,
                        IsShared = owner.IsShared
                    };
            }
        }

        return new PropertyContext { EntityType = locals.DefaultContext.EntityType };
    }

    private static bool TryResolvePropertyBuilderTarget(
        ExpressionSyntax expression,
        BuilderLocals locals,
        CancellationToken cancellationToken,
        out PropertyContext context,
        out string? propertyName)
    {
        context = new PropertyContext();
        propertyName = null;

        InvocationExpressionSyntax? propertyCall;
        if (expression is InvocationExpressionSyntax direct &&
            FindCallInReceiverChain(direct, "Property") is { } chained)
        {
            propertyCall = chained;
        }
        else
        {
            var root = ExtractRootIdentifier(expression);
            if (root == null ||
                locals.SemanticModel.GetSymbolInfo(root, cancellationToken).Symbol is not { } symbol)
            {
                return false;
            }

            var resolution = locals.ResolveLocal(symbol, expression.SpanStart);
            if (resolution.Kind != LocalKind.Property)
                return false;

            context = resolution.Context;
            propertyName = resolution.PropertyName;
            return propertyName != null;
        }

        propertyName = ExtractPropertyName(propertyCall, locals.SemanticModel, cancellationToken, locals);
        if (propertyName == null)
            return false;

        context = ResolvePropertyContext(propertyCall, locals, cancellationToken);
        return true;
    }

    /// <summary>
    /// Whether the expression's type is an EF builder type (any *Builder in the
    /// EF Core namespaces), regardless of provenance.
    /// </summary>
    private static bool IsEfBuilderTypeExpression(
        ExpressionSyntax expression,
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        var type = locals.SemanticModel.GetTypeInfo(expression, cancellationToken).Type
            as INamedTypeSymbol;
        while (type != null)
        {
            if (type.Name.EndsWith("Builder", System.StringComparison.Ordinal) &&
                type.ContainingNamespace?.ToString() is { } ns &&
                (ns == "Microsoft.EntityFrameworkCore" ||
                 ns.StartsWith("Microsoft.EntityFrameworkCore.", System.StringComparison.Ordinal)))
            {
                return true;
            }

            type = type.BaseType;
        }

        return false;
    }

    /// <summary>
    /// The entity type a builder expression targets: EntityTypeBuilder&lt;T&gt; yields T,
    /// an entity-builder local resolves through its reaching write.
    /// </summary>
    private static INamedTypeSymbol? GetEntityTypeOfBuilder(
        ExpressionSyntax expression,
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        var root = ExtractRootIdentifier(expression);
        if (root != null &&
            locals.SemanticModel.GetSymbolInfo(root, cancellationToken).Symbol is { } symbol)
        {
            var resolution = locals.ResolveLocal(symbol, expression.SpanStart);
            if (resolution.Kind == LocalKind.Entity)
                return resolution.EntityType;
        }

        // For a member access (order.ConfigurePrice) the builder is the receiver.
        var receiver = expression is MemberAccessExpressionSyntax access
            ? access.Expression
            : expression;
        var type = locals.SemanticModel.GetTypeInfo(receiver, cancellationToken).Type
            as INamedTypeSymbol;
        if (type is { IsGenericType: true, Name: "EntityTypeBuilder" } &&
            type.TypeArguments.Length == 1 &&
            type.TypeArguments[0] is INamedTypeSymbol entityType)
        {
            return entityType;
        }

        return null;
    }

    /// <summary>
    /// Whether the receiver is EF model metadata (IMutableProperty, IMutableEntityType)
    /// rather than a fluent builder — precision setters on metadata configure the model.
    /// </summary>
    private static bool IsModelMetadataReceiver(
        InvocationExpressionSyntax invocation,
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax access)
            return false;

        var type = locals.SemanticModel.GetTypeInfo(access.Expression, cancellationToken).Type;
        // Exact namespace: Metadata.Builders holds the fluent builders.
        return type?.ContainingNamespace?.ToDisplayString() == "Microsoft.EntityFrameworkCore.Metadata";
    }

    private static bool IsConfigurationMethodName(string name)
    {
        return name is "HasPrecision" or "HasColumnType" or "HasConversion" or
            "HavePrecision" or "HaveColumnType" or "HaveConversion" or
            "SetPrecision" or "SetScale" or "SetColumnType" or
            "SetValueConverter" or "SetProviderClrType" or
            "HasAnnotation" or "SetAnnotation";
    }

    /// <summary>
    /// The facet an annotation key writes: "Precision"/"Scale" are the core
    /// annotation names; "Relational:ColumnType" is the relational one. Null
    /// when the key configures something unrelated.
    /// </summary>
    private static string? AnnotationFacet(string? key)
    {
        return key switch
        {
            "Precision" => "precision",
            "Scale" => "scale",
            "Relational:ColumnType" => "columntype",
            _ => null
        };
    }

    /// <summary>
    /// The annotation key of a HasAnnotation/SetAnnotation call: the first
    /// positional argument, or the name:/annotation: named argument.
    /// </summary>
    private static string? ExtractAnnotationKey(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var arguments = invocation.ArgumentList.Arguments;
        ExpressionSyntax? keyArgument = null;
        foreach (var candidate in arguments)
        {
            if (candidate.NameColon?.Name.Identifier.Text is "name" or "annotation")
            {
                keyArgument = candidate.Expression;
                break;
            }
        }

        keyArgument ??= arguments.Count > 0 && arguments[0].NameColon == null
            ? arguments[0].Expression
            : null;
        if (keyArgument == null)
            return null;

        var constant = semanticModel.GetConstantValue(keyArgument, cancellationToken);
        return constant.HasValue ? constant.Value as string : null;
    }

    private static string[] GetConfigurationFacets(string? methodName,
        InvocationExpressionSyntax invocation)
    {
        return methodName switch
        {
            // HasPrecision(18, 4) sets both facets; the single-argument overload
            // sets precision only.
            "HasPrecision" or "HavePrecision" =>
                invocation.ArgumentList.Arguments.Count >= 2
                    ? new[] { "precision", "scale" }
                    : new[] { "precision" },
            "SetPrecision" => new[] { "precision" },
            "SetScale" => new[] { "scale" },
            "HasColumnType" or "SetColumnType" or "HaveColumnType" => new[] { "columntype" },
            "HasConversion" or "HaveConversion" or "SetValueConverter" or
                "SetProviderClrType" => new[] { "conversion" },
            _ => new[] { "fluent" }
        };
    }

    private static void RecordConfiguredProperty(
        InvocationExpressionSyntax invocation,
        BuilderLocals locals,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        // HasColumnType(null)/SetPrecision(null) remove the explicit mapping value —
        // the property stays mapped but loses that facet's configuration.
        var removesConfiguration = RemovesConfigurationValue(invocation, locals.SemanticModel,
            cancellationToken);
        var methodName = (invocation.Expression as MemberAccessExpressionSyntax)?.Name.Identifier.Text ??
                         (invocation.Expression as IdentifierNameSyntax)?.Identifier.Text;

        // HasAnnotation("Precision", 18) writes the same annotation the fluent
        // setter does; unrelated annotation keys configure nothing we track.
        if (methodName is "HasAnnotation" or "SetAnnotation")
        {
            var facet = AnnotationFacet(ExtractAnnotationKey(invocation,
                locals.SemanticModel, cancellationToken));
            if (facet == null)
                return;

            // HasAnnotation("Precision", null) removes the annotation; named
            // arguments may reorder the value away from position one.
            var annotationArguments = invocation.ArgumentList.Arguments;
            ExpressionSyntax? valueArgument = null;
            foreach (var candidate in annotationArguments)
            {
                if (candidate.NameColon?.Name.Identifier.Text == "value")
                {
                    valueArgument = candidate.Expression;
                    break;
                }
            }

            valueArgument ??= annotationArguments.Count >= 2 &&
                annotationArguments[1].NameColon == null
                ? annotationArguments[1].Expression
                : null;
            if (valueArgument != null &&
                locals.SemanticModel.GetConstantValue(valueArgument, cancellationToken) is
                    { HasValue: true, Value: null })
                removesConfiguration = true;

            RecordConfiguredPropertyFacets(invocation, locals, scan,
                removesConfiguration, new[] { facet }, cancellationToken);
            return;
        }

        var facets = GetConfigurationFacets(methodName, invocation);
        RecordConfiguredPropertyFacets(invocation, locals, scan,
            removesConfiguration, facets, cancellationToken);
    }

    private static void RecordConfiguredPropertyFacets(
        InvocationExpressionSyntax invocation,
        BuilderLocals locals,
        ConfigurationScan scan,
        bool removesConfiguration,
        string[] facets,
        CancellationToken cancellationToken)
    {

        // Precision set on model metadata (b.Model.GetEntityTypes() iteration with
        // p.SetPrecision(18)/SetScale(4)/SetColumnType on IMutableProperty) configures
        // the model's decimals globally — unless the receiver chains to a specific
        // Property() call, which scopes it to that property.
        if (IsModelMetadataReceiver(invocation, locals, cancellationToken))
        {
            // Metadata setters on an unrelated model (new ModelBuilder(), another
            // context's builder) configure nothing here.
            if (!locals.IsBuilderRooted(invocation))
                return;

            var metadataProperty = FindCallInReceiverChain(invocation, "Property") ??
                                   FindCallInReceiverChain(invocation, "FindProperty");
            if (metadataProperty != null &&
                ExtractPropertyName(metadataProperty, locals.SemanticModel, cancellationToken, locals) is { } metadataName)
            {
                var metadataContext = ResolvePropertyContext(metadataProperty, locals, cancellationToken);
                if (removesConfiguration)
                    RecordConfigurationRemoval(scan, metadataContext, metadataName, facets);
                else
                    RecordConfiguration(scan, metadataContext, metadataName, configured: true, facets);
            }
            else if (invocation.Expression is MemberAccessExpressionSyntax metadataAccess &&
                     ExtractRootIdentifier(metadataAccess.Expression) is { } metadataRoot &&
                     locals.SemanticModel.GetSymbolInfo(metadataRoot, cancellationToken).Symbol
                         is ILocalSymbol metadataLocal &&
                     locals.ResolveLocal(metadataLocal, invocation.SpanStart) is
                         { Kind: LocalKind.Property, PropertyName: { } localName } localResolution)
            {
                // var p = b.Entity<Order>().Property(o => o.Price);
                // p.Metadata.SetPrecision(18) scopes to that property.
                if (removesConfiguration)
                    RecordConfigurationRemoval(scan, localResolution.Context, localName, facets);
                else
                    RecordConfiguration(scan, localResolution.Context, localName, configured: true, facets);
            }
            else
            {
                RecordMetadataIteration(invocation, locals, scan, removesConfiguration,
                    facets, cancellationToken);
            }

            return;
        }

        // Static calls (RelationalPropertyBuilderExtensions.HasColumnType(
        //     b.Entity<Order>().Property(x => x.Price), "decimal(18,4)") or a
        // using-static bare call) carry the builder in an argument, not the
        // receiver chain. A static method's receiver is never a builder, so
        // this path runs regardless of receiver rootedness.
        var isStaticCall = invocation.ArgumentList.Arguments.Count > 0 &&
            locals.SemanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol
                is IMethodSymbol { IsStatic: true };
        if (!locals.IsBuilderRooted(invocation) || isStaticCall)
        {
            if (!isStaticCall ||
                locals.SemanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol
                    is not IMethodSymbol { IsStatic: true } staticMethod)
            {
                return;
            }

            // The builder is bound to the extension's receiver parameter —
            // named arguments may reorder it away from position zero.
            var receiverParameter = staticMethod.ReducedFrom?.Parameters[0]
                ?? (staticMethod.Parameters.Length > 0 ? staticMethod.Parameters[0] : null);
            ExpressionSyntax? builderArgument = null;
            if (receiverParameter != null)
            {
                foreach (var candidate in invocation.ArgumentList.Arguments)
                {
                    if (candidate.NameColon?.Name.Identifier.Text == receiverParameter.Name)
                    {
                        builderArgument = candidate.Expression;
                        break;
                    }
                }

                builderArgument ??= invocation.ArgumentList.Arguments
                    .Where(a => a.NameColon == null)
                    .Skip(receiverParameter.Ordinal)
                    .FirstOrDefault()?.Expression;
            }

            if (builderArgument == null ||
                !locals.IsBuilderRootedExpression(builderArgument) ||
                !TryResolvePropertyBuilderTarget(builderArgument, locals, cancellationToken,
                    out var extensionContext, out var extensionPropertyName) ||
                extensionPropertyName == null)
            {
                return;
            }

            if (removesConfiguration)
                RecordConfigurationRemoval(scan, extensionContext, extensionPropertyName, facets);
            else
                RecordConfiguration(scan, extensionContext, extensionPropertyName, configured: true, facets);
            return;
        }

        // modelBuilder.Properties<decimal>().HavePrecision(...) configures every decimal column.
        var globalTarget = GetGlobalConventionTarget(invocation, locals, cancellationToken,
            out var globalConventionType);
        if (globalTarget == GlobalConventionTarget.Decimal)
        {
            RecordGlobalFacets(scan.GlobalDecimalFacets, facets, removesConfiguration);
            return;
        }

        if (globalTarget == GlobalConventionTarget.NullableDecimal)
        {
            RecordGlobalFacets(scan.GlobalNullableDecimalFacets, facets, removesConfiguration);
            return;
        }

        // Properties<Money>().HaveConversion<C>() maps the type as a scalar:
        // EF creates no owned entity for it, so owned expansion must skip it.
        if (globalTarget == GlobalConventionTarget.Other &&
            globalConventionType != null &&
            (facets.Contains("conversion") || facets.Contains("columntype")))
        {
            if (removesConfiguration)
                scan.ScalarConventionTypes.Remove(globalConventionType);
            else
                scan.ScalarConventionTypes.Add(globalConventionType);
            return;
        }

        var propertyCall = FindCallInReceiverChain(invocation, "Property");
        string? propertyName;
        PropertyContext context;

        if (propertyCall != null)
        {
            propertyName = ExtractPropertyName(propertyCall, locals.SemanticModel, cancellationToken, locals);
            if (propertyName == null)
                return;

            context = ResolvePropertyContext(propertyCall, locals, cancellationToken);
        }
        else
        {
            // var price = builder.Property(o => o.Price); price.HasPrecision(18, 4);
            // var decimals = cb.Properties<decimal>(); decimals.HavePrecision(18, 4);
            var root = ExtractRootIdentifier(invocation);
            if (root == null)
                return;

            var symbol = locals.SemanticModel.GetSymbolInfo(root, cancellationToken).Symbol;
            if (symbol == null)
                return;

            if (locals.ParameterEntities != null &&
                locals.ParameterEntities.TryGetValue(symbol, out var parameterContext) &&
                parameterContext.ConventionTarget != GlobalConventionTarget.None)
            {
                if (parameterContext.ConventionTarget == GlobalConventionTarget.Decimal)
                    RecordGlobalFacets(scan.GlobalDecimalFacets, facets, removesConfiguration);
                else if (parameterContext.ConventionTarget == GlobalConventionTarget.NullableDecimal)
                    RecordGlobalFacets(scan.GlobalNullableDecimalFacets, facets, removesConfiguration);
                return;
            }

            var resolution = locals.ResolveLocal(symbol, invocation.SpanStart);
            switch (resolution.Kind)
            {
                case LocalKind.Convention:
                    if (resolution.ConventionTarget == GlobalConventionTarget.Decimal)
                        RecordGlobalFacets(scan.GlobalDecimalFacets, facets, removesConfiguration);
                    else if (resolution.ConventionTarget == GlobalConventionTarget.NullableDecimal)
                        RecordGlobalFacets(scan.GlobalNullableDecimalFacets, facets, removesConfiguration);
                    return;
                case LocalKind.Property:
                    if (resolution.PropertyName == null)
                        return;
                    propertyName = resolution.PropertyName;
                    context = resolution.Context;
                    break;
                default:
                    return;
            }
        }

        if (removesConfiguration)
            RecordConfigurationRemoval(scan, context, propertyName, facets);
        else
            RecordConfiguration(scan, context, propertyName, configured: true, facets);
    }

    /// <summary>
    /// Whether the call passes null for the configuration-value parameter:
    /// HasColumnType(null), SetPrecision(null), SetScale(null), SetColumnType(null)
    /// remove the explicit mapping value. A null comparer (valueComparer: null)
    /// selects the default and keeps the configuration.
    /// </summary>
    private static bool RemovesConfigurationValue(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var arguments = invocation.ArgumentList.Arguments;
        if (arguments.Count == 0)
            return false;

        var method = semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol
            as IMethodSymbol;
        if (method != null)
        {
            foreach (var argument in arguments)
            {
                var constant = semanticModel.GetConstantValue(argument.Expression, cancellationToken);
                if (!constant.HasValue || constant.Value != null)
                    continue;

                var parameterName = argument.NameColon?.Name.Identifier.Text;
                if (parameterName == null)
                {
                    var index = arguments.IndexOf(argument);
                    if (index < method.Parameters.Length)
                        parameterName = method.Parameters[index].Name;
                }

                if (parameterName is "typeName" or "precision" or "scale" or "columnType" or
                    "providerType" or "storeType" or "conversion" or "converter" or
                    "conversionType" or "providerClrType")
                    return true;

                // SetColumnType(string? value) and friends name the nullable
                // argument "value"; HasDefaultValue(value: null) only changes the
                // default, so restrict the generic name to Set* methods.
                if (parameterName == "value" &&
                    method.Name.StartsWith("Set", StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        // Unresolved overload: only a null first positional argument removes the
        // mapping value.
        var first = arguments[0].Expression;
        var firstConstant = semanticModel.GetConstantValue(first, cancellationToken);
        return firstConstant.HasValue && firstConstant.Value == null;
    }

    /// <summary>
    /// A null-valued setter (HasColumnType(null)) removes that facet's recorded
    /// configuration without unmapping the property or erasing other facets.
    /// The removal is remembered: fluent configuration overrides attributes, so
    /// a removed facet also defeats a [Precision]/[Column(TypeName)] annotation.
    /// </summary>
    private static void RecordConfigurationRemoval(
        ConfigurationScan scan,
        PropertyContext context,
        string propertyName,
        string[] facets)
    {
        if (context.IsShared)
            return;

        if (context.IsOwned)
        {
            var key = GetOwnedPropertyKey(context.OwnedOwner!, context.OwnedNavigation!, propertyName);
            foreach (var facet in facets)
            {
                scan.ConfiguredFacets.Remove(key + "|" + facet);
                scan.RemovedFacets.Add(key + "|" + facet);
                scan.FacetWritePositions[key + "|" + facet] = scan.CurrentPosition;
            }

            if (!HasAnyConfiguredFacet(scan, key))
                scan.ConfiguredProperties.Remove(key);
        }
        else if (context.EntityType != null)
        {
            // EF shares one mapped property across a mapped hierarchy: a removal
            // recorded on Derived clears the same column configured via Base —
            // but only when the declaring base is itself mapped. Properties
            // inherited from an unmapped CLR base are mapped independently.
            var declaredOn = FindPropertyDeclaringType(context.EntityType, propertyName);
            if (declaredOn == null)
                return;

            // A detached source entity (HasBaseType(null)) shares no mapped
            // property with its CLR base: the removal stays local. An
            // intermediate detached base (Middle.HasBaseType(null) in
            // Derived : Middle : Base) breaks sharing the same way.
            var shared = IsTypeInModel(scan, declaredOn, scan.ModelEntities) &&
                         !PathCrossesDetached(scan, context.EntityType, declaredOn);
            foreach (var candidate in scan.ModelEntities.Concat(
                         new[] { context.EntityType }))
            {
                // A detached entity — or one whose chain to the declaring type
                // crosses a detached base — shares no mapped property with it:
                // removals stay on it alone.
                if (!SymbolEqualityComparer.Default.Equals(candidate, context.EntityType) &&
                    PathCrossesDetached(scan, candidate, declaredOn))
                    continue;

                if (!shared &&
                    !SymbolEqualityComparer.Default.Equals(candidate, context.EntityType))
                    continue;

                var candidateDeclares = FindPropertyDeclaringType(candidate, propertyName);
                if (!SymbolEqualityComparer.Default.Equals(candidateDeclares, declaredOn))
                    continue;

                var key = GetPropertyKey(candidate, propertyName);
                foreach (var facet in facets)
                {
                    scan.ConfiguredFacets.Remove(key + "|" + facet);
                    scan.RemovedFacets.Add(key + "|" + facet);
                    scan.FacetWritePositions[key + "|" + facet] = scan.CurrentPosition;
                }

                if (!HasAnyConfiguredFacet(scan, key))
                    scan.ConfiguredProperties.Remove(key);
            }
        }
    }

    /// <summary>
    /// Whether the CLR chain from <paramref name="type"/> up to
    /// <paramref name="declaredOn"/> crosses a detached entity
    /// (HasBaseType(null)). A detached boundary means EF maps the property
    /// independently below it.
    /// </summary>
    private static bool PathCrossesDetached(
        ConfigurationScan scan,
        INamedTypeSymbol type,
        INamedTypeSymbol declaredOn)
    {
        var current = type;
        while (current != null &&
               !SymbolEqualityComparer.Default.Equals(current, declaredOn) &&
               current.SpecialType != SpecialType.System_Object)
        {
            if (scan.DetachedEntities.Contains(current))
                return true;

            current = current.BaseType;
        }

        return false;
    }

    private static INamedTypeSymbol? FindPropertyDeclaringType(
        INamedTypeSymbol entityType,
        string propertyName)
    {
        var current = entityType;
        while (current != null && current.SpecialType != SpecialType.System_Object)
        {
            foreach (var member in current.GetMembers(propertyName))
            {
                if (member is IPropertySymbol property)
                {
                    // EF maps one column per property: an override shares the
                    // base declaration's column, so the declaring type is the
                    // rootmost override's containing type.
                    var root = property;
                    while (root.OverriddenProperty != null)
                        root = root.OverriddenProperty;

                    return root.ContainingType;
                }
            }

            current = current.BaseType;
        }

        return null;
    }
    private static bool HasAnyConfiguredFacet(ConfigurationScan scan, string key)
    {
        var prefix = key + "|";
        foreach (var facet in scan.ConfiguredFacets)
        {
            if (facet.StartsWith(prefix, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>
    /// A convention-level setter (Properties&lt;decimal&gt;().HavePrecision(...))
    /// supplies its facets to every matching property; a null-valued call
    /// removes them again.
    /// </summary>
    private static void RecordGlobalFacets(
        HashSet<string> globalFacets, string[] facets, bool removesConfiguration)
    {
        foreach (var facet in facets)
        {
            if (removesConfiguration)
                globalFacets.Remove(facet);
            else
                globalFacets.Add(facet);
        }
    }

    /// <summary>
    /// Detects an `if` guard between the invocation and its enclosing foreach:
    /// if (p.Name == "Tax") filters like a Where clause. Returns the filtered
    /// name, or marks the guard unparseable when its shape is not a simple
    /// name comparison against the loop variable.
    /// </summary>
    private static bool TryGetLoopGuardName(
        InvocationExpressionSyntax invocation,
        BuilderLocals locals,
        CancellationToken cancellationToken,
        out string? name,
        out bool unparseable)
    {
        name = null;
        unparseable = false;
        var foreachStatement = invocation.Ancestors()
            .OfType<ForEachStatementSyntax>().FirstOrDefault();
        if (foreachStatement == null)
            return false;

        var guards = invocation.Ancestors()
            .TakeWhile(a => !ReferenceEquals(a, foreachStatement))
            .OfType<IfStatementSyntax>()
            .ToList();
        if (guards.Count == 0)
            return false;

        // Multiple nested guards conjunctively filter; only a single simple
        // comparison is understood.
        if (guards.Count != 1)
        {
            unparseable = true;
            return true;
        }

        // An invocation in the guard's else branch targets the complement —
        // everything except the named property — which cannot be represented.
        if (guards[0].Else is { } elseClause &&
            elseClause.Statement.Contains(invocation))
        {
            unparseable = true;
            return true;
        }

        var loopVariable = locals.SemanticModel.GetDeclaredSymbol(foreachStatement,
            cancellationToken);
        name = ExtractNameFromCondition(guards[0].Condition, loopVariable,
            locals.SemanticModel, cancellationToken);
        unparseable = name == null;
        return true;
    }

    private static string? ExtractNameFromCondition(
        ExpressionSyntax condition,
        ISymbol? loopVariable,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (condition is not BinaryExpressionSyntax binary ||
            !binary.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.EqualsExpression))
            return null;

        foreach (var (value, member) in new[] { (binary.Right, binary.Left), (binary.Left, binary.Right) })
        {
            var constant = semanticModel.GetConstantValue(value, cancellationToken);
            if (!constant.HasValue || constant.Value is not string name)
                continue;

            if (member is MemberAccessExpressionSyntax memberAccess &&
                memberAccess.Name.Identifier.Text == "Name" &&
                memberAccess.Expression is IdentifierNameSyntax identifier &&
                (loopVariable == null || SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol,
                    loopVariable)))
            {
                return name;
            }
        }

        return null;
    }

    /// <summary>
    /// The entity type a Where(e => e.ClrType == typeof(X)) or
    /// Where(e => e.Name == "X") filter selects; null when the predicate is
    /// not a simple entity-type comparison.
    /// </summary>
    private static INamedTypeSymbol? ExtractEntityTypeFilter(
        InvocationExpressionSyntax whereCall,
        CompilationModel compilationModel,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (whereCall.ArgumentList.Arguments.Count != 1 ||
            whereCall.ArgumentList.Arguments[0].Expression is not LambdaExpressionSyntax lambda)
            return null;

        var body = lambda switch
        {
            SimpleLambdaExpressionSyntax simple => simple.Body,
            ParenthesizedLambdaExpressionSyntax parenthesized => parenthesized.Body,
            _ => null
        };
        if (body is not BinaryExpressionSyntax binary ||
            !binary.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.EqualsExpression))
            return null;

        foreach (var (value, member) in new[] { (binary.Right, binary.Left), (binary.Left, binary.Right) })
        {
            // e.ClrType == typeof(Order)
            if (value is TypeOfExpressionSyntax typeOf &&
                member is MemberAccessExpressionSyntax { Name.Identifier.Text: "ClrType" })
            {
                return ResolveTypeSyntax(typeOf.Type, compilationModel, semanticModel,
                    cancellationToken);
            }

            // e.Name == "Order" — EF's entity-name form binds the CLR type.
            if (member is MemberAccessExpressionSyntax { Name.Identifier.Text: "Name" } &&
                semanticModel.GetConstantValue(value, cancellationToken) is
                    { HasValue: true, Value: string entityName })
            {
                return compilationModel.FindTypeByNameExact(entityName, cancellationToken);
            }
        }

        return null;
    }

    private static void RecordMetadataIteration(
        InvocationExpressionSyntax invocation,
        BuilderLocals locals,
        ConfigurationScan scan,
        bool removesConfiguration,
        string[] facets,
        CancellationToken cancellationToken)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax access)
        {
            if (!removesConfiguration)
                scan.GlobalDecimalOpaque = true;
            return;
        }

        var root = ExtractRootIdentifier(access.Expression);
        var symbol = root == null
            ? null
            : locals.SemanticModel.GetSymbolInfo(root, cancellationToken).Symbol;

        ExpressionSyntax? write = null;
        // The iteration expression keeps its Where filter; entity provenance is
        // resolved separately so the filter survives local chasing.
        ExpressionSyntax? entityWrite = null;
        var guard = 0;
        while (symbol is ILocalSymbol local && guard++ < 8)
        {
            var reaching = locals.FindReachingWrite(local, invocation.SpanStart);
            if (reaching == null)
                break;

            // var p = ... .Metadata — the alias holds the property's metadata.
            if (reaching is MemberAccessExpressionSyntax metadataAlias &&
                metadataAlias.Name.Identifier.Text == "Metadata")
            {
                reaching = metadataAlias.Expression;
            }

            // The first non-identifier write is the iteration expression; keep it
            // for the Where filter while provenance resolution continues.
            if (write == null && reaching is not IdentifierNameSyntax)
                write = reaching;
            entityWrite = reaching;
            if (reaching is IdentifierNameSyntax identifier)
            {
                symbol = locals.SemanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol;
                continue;
            }

            // var order = modelBuilder.Entity<Order>(); order.Metadata.GetProperties()
            // — the invocation's root is another local; keep resolving for entity
            // provenance while retaining this expression's Where filter.
            if (ExtractRootIdentifier(reaching) is { } rootedIdentifier &&
                locals.SemanticModel.GetSymbolInfo(rootedIdentifier, cancellationToken).Symbol
                    is ILocalSymbol rootedLocal)
            {
                symbol = rootedLocal;
                continue;
            }

            break;
        }
        if (write == null)
        {
            if (!removesConfiguration)
                scan.GlobalDecimalOpaque = true;
            return;
        }

        // Iterating one entity's metadata scopes the configuration to it; the
        // entity may be provenance-resolved through a builder local. Entity()
        // and Model.FindEntityType() both name the entity.
        var entityCall = FindCallInReceiverChain(entityWrite ?? write, "Entity") ??
                         FindCallInReceiverChain(entityWrite ?? write, "FindEntityType");
        EntityTarget target;
        PropertyContext? ownedIteration = null;
        if (entityCall != null)
        {
            target = ResolveEntityTypeArgument(entityCall, locals.CompilationModel,
                locals.SemanticModel, cancellationToken, locals);
        }
        else if (ExtractRootIdentifier(entityWrite ?? write) is { } entityLoopRoot &&
                 locals.SemanticModel.GetSymbolInfo(entityLoopRoot, cancellationToken).Symbol
                     is ILocalSymbol entityLoopLocal &&
                 locals.FindReachingWrite(entityLoopLocal, invocation.SpanStart) is
                     { } entityLoopWrite &&
                 FindCallInReceiverChain(entityLoopWrite, "GetEntityTypes") != null &&
                 FindCallInReceiverChain(entityLoopWrite, "Where") is { } entityWhere)
        {
            // foreach (var e in model.Model.GetEntityTypes().Where(...)) — the
            // entity filter scopes the write to the matching entity.
            var filteredEntity = ExtractEntityTypeFilter(entityWhere,
                locals.CompilationModel, locals.SemanticModel, cancellationToken);
            if (filteredEntity == null)
            {
                // An entity filter we cannot parse selects a subset: applying
                // the write model-wide would touch unrelated entities.
                return;
            }

            target = new EntityTarget(filteredEntity);
        }
        else
        {
            // builder.Metadata.GetProperties() inside an applied configuration:
            // the builder parameter carries the entity context — the iteration
            // scopes to it, not the whole model.
            var iterationRoot = ExtractRootIdentifier(entityWrite ?? write);
            var rootSymbol = iterationRoot == null
                ? null
                : locals.SemanticModel.GetSymbolInfo(iterationRoot, cancellationToken).Symbol;
            if (rootSymbol is IParameterSymbol iterationParameter &&
                locals.ParameterEntities?.TryGetValue(iterationParameter,
                    out var iterationTarget) == true)
            {
                if (iterationTarget.IsOwned)
                {
                    ownedIteration = iterationTarget;
                    target = new EntityTarget(null);
                }
                else
                {
                    target = new EntityTarget(iterationTarget.EntityType,
                        iterationTarget.IsShared);
                }
            }
            else if (rootSymbol is IParameterSymbol lambdaIterationParameter &&
                     ResolveLambdaParameterContext(lambdaIterationParameter, locals,
                         cancellationToken) is { } lambdaContext)
            {
                // An inline Entity<Order>(e => ...) or OwnsOne(nav, owned => ...)
                if (lambdaContext.IsOwned)
                {
                    ownedIteration = lambdaContext;
                    target = new EntityTarget(null);
                }
                else
                {
                    target = new EntityTarget(lambdaContext.EntityType,
                        lambdaContext.IsShared);
                }
            }
            else if (rootSymbol is IParameterSymbol &&
                     locals.DefaultContext?.EntityType != null)
            {
                target = new EntityTarget(locals.DefaultContext.EntityType,
                    locals.DefaultContext.IsShared);
            }
            else
            {
                target = new EntityTarget(null);
            }
        }

        // A Where(p => p.Name == "Price") filter narrows to the named property;
        // an if (p.Name == "Tax") guard inside the loop filters the same way.
        // Both apply to entity and owned iterations alike.
        var whereCall = FindCallInReceiverChain(write, "Where");
        var filtered = whereCall != null
            ? ExtractNameFilter(whereCall, locals.SemanticModel, cancellationToken)
            : null;
        var unparseableWhere = whereCall != null && filtered == null;
        if (TryGetLoopGuardName(invocation, locals, cancellationToken,
                out var guardName, out var guardUnparseable))
        {
            if (guardUnparseable)
            {
                if (removesConfiguration)
                    return;
            }
            else if (filtered != null && filtered != guardName)
            {
                // Disjoint filters: nothing is affected.
                return;
            }
            else
            {
                filtered = guardName;
            }
        }

        if (ownedIteration is { } ownedContext)
        {
            // owned.OwnedEntityType.GetProperties() inside OwnsOne scopes to
            // that usage's owned members — not the whole model.
            var ownedType = ownedContext.OwnedOwner != null &&
                            ownedContext.OwnedNavigation != null
                ? FindProperty(ownedContext.OwnedOwner, ownedContext.OwnedNavigation)
                    ?.Type as INamedTypeSymbol
                : null;
            ownedType = ownedType == null ? null : ResolveOwnedElementType(ownedType);
            if (ownedType != null)
            {
                if (filtered != null)
                {
                    if (removesConfiguration)
                        RecordConfigurationRemoval(scan, ownedContext, filtered, facets);
                    else
                        RecordConfiguration(scan, ownedContext, filtered,
                            configured: true, facets);
                }
                else if (unparseableWhere && removesConfiguration)
                {
                    // An unparseable Where selects a subset: removing facets for
                    // every member would erase unrelated configuration.
                }
                else
                {
                    // GetMembers() excludes inherited members; walk the base
                    // chain so owned types inheriting decimals are covered.
                    var currentOwned = ownedType;
                    while (currentOwned != null &&
                           currentOwned.SpecialType != SpecialType.System_Object)
                    {
                        foreach (var member in currentOwned.GetMembers()
                                     .OfType<IPropertySymbol>())
                        {
                            if (member.IsStatic || !IsDecimal(member.Type) ||
                                !IsMappedAtScanPoint(scan, ownedContext, member))
                                continue;
                            if (removesConfiguration)
                                RecordConfigurationRemoval(scan, ownedContext,
                                    member.Name, facets);
                            else
                                RecordConfiguration(scan, ownedContext, member.Name,
                                    configured: true, facets);
                        }

                        currentOwned = currentOwned.BaseType;
                    }
                }
            }
            else if (!removesConfiguration)
            {
                scan.GlobalDecimalOpaque = true;
            }

            return;
        }
        // A shared-type entity (Entity("Name")) has no CLR members: its
        // metadata iteration configures nothing we track.
        if (target.IsShared)
            return;

        if (target.Type != null)
        {
            if (filtered != null)
            {
                var filteredContext = new PropertyContext
                    { EntityType = target.Type, IsShared = target.IsShared };
                if (removesConfiguration)
                    RecordConfigurationRemoval(scan, filteredContext, filtered, facets);
                else
                    RecordConfiguration(scan, filteredContext, filtered, configured: true, facets);
            }
            else if (unparseableWhere && removesConfiguration)
            {
                // A Where filter we cannot parse (p.Name == "Tax" || ...) selects
                // a subset: removing facets globally would erase unrelated
                // configuration. Record nothing.
            }
            else
            {
                RecordEntityMetadataWrite(scan, target, facets, removesConfiguration);
            }
            return;
        }

        // A model-wide iteration with a name filter (GetEntityTypes() →
        // GetProperties().Where(p => p.Name == "Tax")) scopes to that name on
        // every entity — ambiguous across entities, but not global.
        var modelWhere = FindCallInReceiverChain(write, "Where");
        var modelWideFilter = modelWhere != null
            ? ExtractNameFilter(modelWhere, locals.SemanticModel, cancellationToken)
            : null;
        // An if (p.Name == ...) guard inside the loop filters the same way;
        // an unparseable guard conservatively blocks removals.
        if (TryGetLoopGuardName(invocation, locals, cancellationToken,
                out var modelGuardName, out var modelGuardUnparseable))
        {
            if (modelGuardUnparseable)
            {
                if (removesConfiguration)
                    return;
            }
            else if (modelWideFilter != null && modelWideFilter != modelGuardName)
            {
                return;
            }
            else
            {
                modelWideFilter = modelGuardName;
            }
        }
        if (modelWideFilter != null)
        {
            // The write is replayed onto owned usages discovered after the
            // scan — only those registered before this invocation ran.
            scan.ModelWideMetadataWrites.Add(
                (scan.CurrentPosition, modelWideFilter, facets, removesConfiguration));

            // The iteration touches every entity type already in the model —
            // entities added by later Entity<T>() calls are not covered.
            foreach (var entity in scan.ModelEntities)
            {
                var entityContext = new PropertyContext { EntityType = entity };
                if (removesConfiguration)
                    RecordConfigurationRemoval(scan, entityContext, modelWideFilter, facets);
                else
                    RecordConfiguration(scan, entityContext, modelWideFilter,
                        configured: true, facets);
            }

            return;
        }

        // A Where filter we cannot parse (p.Name.StartsWith("Tax"), ...) selects
        // a subset: treating the removal as unfiltered would erase unrelated
        // configuration. Record nothing — same boundary as the entity branch.
        if (modelWhere != null && removesConfiguration)
            return;

        // An unfiltered model-wide iteration (GetEntityTypes() → GetProperties()
        // → SetPrecision(...)) writes the facet on every decimal property of
        // every entity type currently in the model. Entities mapped by later
        // Entity<T>() calls are not covered.
        scan.ModelWideMetadataWrites.Add(
            (scan.CurrentPosition, null, facets, removesConfiguration));
        foreach (var entity in scan.ModelEntities)
            RecordEntityMetadataWrite(scan, new EntityTarget(entity), facets,
                removesConfiguration);
    }

    /// <summary>
    /// Replays a model-wide metadata write onto an owned usage registered
    /// before the write ran. Facet writes made after the event (tracked in
    /// <see cref="ConfigurationScan.FacetWritePositions"/>) win over it.
    /// </summary>
    private static void ApplyModelWideWrite(
        ConfigurationScan scan,
        PropertyContext context,
        string propertyName,
        string[] facets,
        bool removes,
        int position)
    {
        var key = context.IsOwned
            ? GetOwnedPropertyKey(context.OwnedOwner!, context.OwnedNavigation!, propertyName)
            : GetPropertyKey(context.EntityType!, propertyName);
        // A property recreated after an Ignore starts unmapped: writes that
        // ran before the recreation never saw it.
        if (scan.PropertyResetPositions.TryGetValue(key, out var reset) &&
            position < reset)
            return;

        var applicable = facets.Where(facet =>
                !scan.FacetWritePositions.TryGetValue(key + "|" + facet, out var w) ||
                w <= position)
            .ToArray();
        if (applicable.Length == 0)
            return;

        var savedPosition = scan.CurrentPosition;
        scan.CurrentPosition = position;
        if (removes)
            RecordConfigurationRemoval(scan, context, propertyName, applicable);
        else
            RecordConfiguration(scan, context, propertyName, configured: true, applicable);
        scan.CurrentPosition = savedPosition;
    }

    /// <summary>
    /// An unfiltered GetProperties() iteration over one entity's metadata:
    /// a removal clears the facet on every decimal member (including inherited
    /// ones shared with mapped derived entities); a set configures every
    /// decimal member mapped at that point — a property ignored and
    /// reintroduced later starts unconfigured, so per-member keys are the
    /// only accurate record.
    /// </summary>
    private static void RecordEntityMetadataWrite(
        ConfigurationScan scan,
        EntityTarget target,
        string[] facets,
        bool removesConfiguration)
    {
        var entityPrefix = target.Type!.ToDisplayString() + "|";
        if (removesConfiguration)
        {
            foreach (var facet in facets)
                scan.ConfiguredEntityFacets.Remove(entityPrefix + facet);
            if (!scan.ConfiguredEntityFacets.Any(f =>
                    f.StartsWith(entityPrefix, StringComparison.Ordinal)))
                scan.ConfiguredEntityDecimals.Remove(target.Type);

            // The iteration removes the facet from every decimal property
            // of the entity — including attribute-configured ones whose
            // key was never in ConfiguredProperties. GetMembers()
            // excludes inherited members; walk the chain so inherited
            // properties are covered. RecordConfigurationRemoval
            // propagates each removal to entities sharing the mapped
            // property (Entity<Base>().Metadata clears Derived's view
            // of the shared column too).
            var memberContext = new PropertyContext
                { EntityType = target.Type, IsShared = target.IsShared };
            var currentType = target.Type;
            while (currentType != null &&
                   currentType.SpecialType != SpecialType.System_Object)
            {
                foreach (var member in currentType.GetMembers().OfType<IPropertySymbol>())
                {
                    if (member.IsStatic || !IsDecimal(member.Type) ||
                        !IsMappedAtScanPoint(scan, memberContext, member))
                        continue;

                    if (target.IsShared)
                    {
                        // A shared-type entity has no declaring CLR
                        // type to propagate through; record locally.
                        var sharedKey = GetPropertyKey(target.Type, member.Name);
                        foreach (var facet in facets)
                        {
                            scan.ConfiguredFacets.Remove(sharedKey + "|" + facet);
                            scan.RemovedFacets.Add(sharedKey + "|" + facet);
                        }

                        if (!HasAnyConfiguredFacet(scan, sharedKey))
                            scan.ConfiguredProperties.Remove(sharedKey);
                    }
                    else
                    {
                        RecordConfigurationRemoval(scan, memberContext,
                            member.Name, facets);
                    }
                }

                currentType = currentType.BaseType;
            }
        }
        else
        {
            // The iteration configures every decimal property mapped at this
            // point — not the entity as a whole. A property ignored and
            // reintroduced later (or added after the loop) starts with no
            // configuration, so per-member keys are the only accurate record.
            var memberContext = new PropertyContext
                { EntityType = target.Type, IsShared = target.IsShared };
            var currentType = target.Type;
            while (currentType != null &&
                   currentType.SpecialType != SpecialType.System_Object)
            {
                foreach (var member in currentType.GetMembers().OfType<IPropertySymbol>())
                {
                    if (member.IsStatic || !IsDecimal(member.Type) ||
                        !IsMappedAtScanPoint(scan, memberContext, member))
                        continue;

                    if (target.IsShared)
                    {
                        var sharedKey = GetPropertyKey(target.Type, member.Name);
                        scan.ConfiguredProperties.Add(sharedKey);
                        foreach (var facet in facets)
                        {
                            scan.ConfiguredFacets.Add(sharedKey + "|" + facet);
                            scan.RemovedFacets.Remove(sharedKey + "|" + facet);
                            scan.FacetWritePositions[sharedKey + "|" + facet] =
                                scan.CurrentPosition;
                        }

                        continue;
                    }

                    RecordConfiguration(scan, memberContext, member.Name,
                        configured: true, facets);

                    // EF shares the mapped property across the hierarchy:
                    // configuring it through Base's metadata covers the same
                    // column on every mapped derived entity.
                    var memberDeclaredOn = member.ContainingType;
                    if (memberDeclaredOn == null ||
                        !IsTypeInModel(scan, memberDeclaredOn, scan.ModelEntities))
                        continue;

                    foreach (var candidate in scan.ModelEntities)
                    {
                        if (SymbolEqualityComparer.Default.Equals(
                                candidate, target.Type) ||
                            PathCrossesDetached(scan, candidate, memberDeclaredOn) ||
                            !SymbolEqualityComparer.Default.Equals(
                                FindPropertyDeclaringType(candidate, member.Name),
                                memberDeclaredOn))
                            continue;

                        var candidateContext = new PropertyContext
                            { EntityType = candidate };
                        RecordConfiguration(scan, candidateContext, member.Name,
                            configured: true, facets);
                    }
                }

                currentType = currentType.BaseType;
            }
        }
    }

    /// <summary>
    /// Whether a property is part of the entity's EF metadata at this point in
    /// the scan: GetProperties() enumerates only mapped properties, so a bulk
    /// write must skip members that are ignored, [NotMapped], or
    /// convention-excluded without an explicit re-include.
    /// </summary>
    private static bool IsMappedAtScanPoint(
        ConfigurationScan scan,
        PropertyContext context,
        IPropertySymbol member)
    {
        var key = context.IsOwned
            ? GetOwnedPropertyKey(context.OwnedOwner!, context.OwnedNavigation!, member.Name)
            : GetPropertyKey(context.EntityType!, member.Name);
        if (scan.IgnoredProperties.Contains(key))
            return false;

        var excluded = HasNotMappedAttributeInChain(member) ||
                       IsConventionIgnored(member.Type, scan);
        return !excluded ||
               scan.IncludedProperties.Contains(key) ||
               scan.ConfiguredProperties.Contains(key);
    }

    /// <summary>
    /// The property name in a Where(p => p.Name == "X") / Where(p => "X" == p.Name)
    /// filter; null when the predicate is not a simple name comparison.
    /// </summary>
    private static string? ExtractNameFilter(
        InvocationExpressionSyntax whereCall,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (whereCall.ArgumentList.Arguments.Count != 1 ||
            whereCall.ArgumentList.Arguments[0].Expression is not LambdaExpressionSyntax lambda)
        {
            return null;
        }

        var body = lambda switch
        {
            SimpleLambdaExpressionSyntax simple => simple.Body,
            ParenthesizedLambdaExpressionSyntax parenthesized => parenthesized.Body,
            _ => null
        };

        if (body is not BinaryExpressionSyntax binary ||
            !binary.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.EqualsExpression))
        {
            return null;
        }

        // One side must be a string constant, the other a member access on the
        // lambda parameter (p.Name).
        foreach (var (value, member) in new[] { (binary.Right, binary.Left), (binary.Left, binary.Right) })
        {
            var constant = semanticModel.GetConstantValue(value, cancellationToken);
            if (!constant.HasValue || constant.Value is not string name)
                continue;

            if (member is MemberAccessExpressionSyntax memberAccess &&
                memberAccess.Expression is IdentifierNameSyntax)
            {
                return name;
            }
        }

        return null;
    }

    private static void RecordIgnore(
        InvocationExpressionSyntax invocation,
        CompilationModel compilationModel,
        BuilderLocals locals,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (invocation.Expression is MemberAccessExpressionSyntax memberAccess &&
            memberAccess.Name is GenericNameSyntax generic &&
            generic.Identifier.Text == "Ignore" &&
            generic.TypeArgumentList.Arguments.Count == 1)
        {
            if (!locals.IsModelBuilderReceiver(invocation))
                return;

            var ignored = ResolveTypeSyntax(generic.TypeArgumentList.Arguments[0], compilationModel,
                semanticModel, cancellationToken, locals);
            if (ignored != null)
            {
                scan.IgnoredEntities.Add(ignored);
                ClearEntityConfiguration(scan, ignored);
            }
            return;
        }

        // modelBuilder.Ignore(typeof(Order)) — the Type overload is entity-level too.
        if (invocation.ArgumentList.Arguments.Count == 1 &&
            invocation.ArgumentList.Arguments[0].Expression is TypeOfExpressionSyntax typeOf)
        {
            if (!locals.IsModelBuilderReceiver(invocation))
                return;

            var ignored = ResolveTypeSyntax(typeOf.Type, compilationModel, semanticModel,
                cancellationToken, locals);
            if (ignored != null)
            {
                scan.IgnoredEntities.Add(ignored);
                ClearEntityConfiguration(scan, ignored);
            }
            return;
        }

        // modelBuilder.Ignore("...") is entity-level: an exact CLR-name match ignores
        // that entity; anything else names a shared-type entity we cannot see.
        // EntityTypeBuilder.Ignore("Price") is property-level and falls through —
        // check the immediate receiver's type, not just the chain's provenance.
        if (invocation.ArgumentList.Arguments.Count == 1 &&
            semanticModel.GetConstantValue(invocation.ArgumentList.Arguments[0].Expression,
                cancellationToken) is { HasValue: true, Value: string entityName } &&
            invocation.Expression is MemberAccessExpressionSyntax ignoreAccess &&
            BuilderLocals.IsModelBuilderType(
                semanticModel.GetTypeInfo(ignoreAccess.Expression, cancellationToken).Type) &&
            locals.IsModelBuilderReceiver(invocation))
        {
            var ignored = compilationModel.FindTypeByNameExact(entityName,
                cancellationToken);
            if (ignored != null)
            {
                scan.IgnoredEntities.Add(ignored);
                ClearEntityConfiguration(scan, ignored);
            }
            return;
        }

        // Property-level Ignore on a builder that is not part of this model configures nothing.
        if (!locals.IsBuilderRooted(invocation))
            return;

        var propertyName = ExtractPropertyName(invocation, semanticModel, cancellationToken, locals);
        if (propertyName == null)
            return;

        var context = ResolvePropertyContext(invocation, locals, cancellationToken);
        RecordConfiguration(scan, context, propertyName, configured: false);
        // Ignoring a navigation also drops an earlier explicit OwnsOne/OwnsMany
        // and any JSON mapping recorded for it — a later OwnsOne recreates a
        // relational mapping.
        if (context.EntityType != null)
        {
            var navigationKey = context.EntityType.ToDisplayString() + "|" + propertyName;
            scan.ExplicitOwnedNavigations.Remove(navigationKey);
            scan.JsonOwnedNavigations.Remove(navigationKey);
            // The owned mapping is destroyed: a later OwnsOne recreates it
            // fresh, so its replay history resets.
            scan.OwnedNavigationPositions.Remove(navigationKey);
        }
    }

    /// <summary>
    /// modelBuilder.Ignore&lt;T&gt;() drops the entity type from the model; every
    /// fluent configuration recorded for it dies with the entity. A later
    /// Entity&lt;T&gt;() recreates the type fresh, so stale precision must not
    /// survive the removal.
    /// </summary>
    private static void ClearEntityConfiguration(ConfigurationScan scan, INamedTypeSymbol entity)
    {
        var prefix = entity.ToDisplayString() + "|";

        RemoveKeysWithPrefix(scan.ConfiguredProperties, prefix);
        RemoveKeysWithPrefix(scan.IgnoredProperties, prefix);
        RemoveKeysWithPrefix(scan.IncludedProperties, prefix);
        RemoveKeysWithPrefix(scan.ConfiguredFacets, prefix);
        RemoveKeysWithPrefix(scan.ExplicitOwnedNavigations, prefix);
        RemoveKeysWithPrefix(scan.JsonOwnedNavigations, prefix);
        RemoveKeysWithPrefix(scan.RemovedFacets, prefix);
        RemoveKeysWithPrefix(scan.ConfiguredEntityFacets, prefix);
        RemoveKeysWithPrefix(scan.OwnedNavigationPositions, prefix);
        RemoveKeysWithPrefix(scan.FacetWritePositions, prefix);
        scan.ExplicitEntities.Remove(entity);
        scan.ModelEntities.Remove(entity);
        scan.EntityRegistrationPositions.Remove(entity);
        scan.DetachedEntities.Remove(entity);
        scan.ConfiguredEntityDecimals.Remove(entity);
    }

    private static void RemoveKeysWithPrefix(HashSet<string> keys, string prefix)
    {
        List<string>? stale = null;
        foreach (var key in keys)
        {
            if (key.StartsWith(prefix, StringComparison.Ordinal))
                (stale ??= new List<string>()).Add(key);
        }

        if (stale == null)
            return;

        foreach (var key in stale)
            keys.Remove(key);
    }

    private static void RemoveKeysWithPrefix(Dictionary<string, int> keys, string prefix)
    {
        List<string>? stale = null;
        foreach (var key in keys.Keys)
        {
            if (key.StartsWith(prefix, StringComparison.Ordinal))
                (stale ??= new List<string>()).Add(key);
        }

        if (stale == null)
            return;

        foreach (var key in stale)
            keys.Remove(key);
    }

    private static void RemoveKeysWithSuffix(HashSet<string> keys, string suffix)
    {
        List<string>? stale = null;
        foreach (var key in keys)
        {
            if (key.EndsWith(suffix, StringComparison.Ordinal))
                (stale ??= new List<string>()).Add(key);
        }

        if (stale == null)
            return;

        foreach (var key in stale)
            keys.Remove(key);
    }

    private static void RecordConfiguration(
        ConfigurationScan scan,
        PropertyContext context,
        string propertyName,
        bool configured,
        string[]? facets = null)
    {
        // Configuration on a shared-type (name-only) entity touches no CLR property.
        if (context.IsShared)
            return;

        var target = configured ? scan.ConfiguredProperties : scan.IgnoredProperties;

        if (context.IsOwned)
        {
            var key = GetOwnedPropertyKey(context.OwnedOwner!, context.OwnedNavigation!, propertyName);
            target.Add(key);
            if (configured)
                foreach (var facet in facets ?? new[] { "fluent" })
                {
                    scan.ConfiguredFacets.Add(key + "|" + facet);
                    scan.RemovedFacets.Remove(key + "|" + facet);
                    scan.FacetWritePositions[key + "|" + facet] = scan.CurrentPosition;
                }
            // Ignore discards earlier configuration; a later explicit Property()
            // mapping (RecordIncludedProperty) restores it without the precision.
            else
            {
                scan.ConfiguredProperties.Remove(key);
                scan.IncludedProperties.Remove(key);
                RemoveKeysWithPrefix(scan.ConfiguredFacets, key + "|");
                // Ignoring the property discards its mapping: a recreated
                // Property() starts fresh, so stale removal markers must go.
                RemoveKeysWithPrefix(scan.RemovedFacets, key + "|");
            }
        }
        else if (context.EntityType != null)
        {
            var key = GetPropertyKey(context.EntityType, propertyName);
            target.Add(key);
            if (configured)
                foreach (var facet in facets ?? new[] { "fluent" })
                {
                    scan.ConfiguredFacets.Add(key + "|" + facet);
                    scan.RemovedFacets.Remove(key + "|" + facet);
                    scan.FacetWritePositions[key + "|" + facet] = scan.CurrentPosition;
                }
            else
            {
                scan.ConfiguredProperties.Remove(key);
                scan.IncludedProperties.Remove(key);
                RemoveKeysWithPrefix(scan.ConfiguredFacets, key + "|");
                // Ignoring a navigation discards its owned mapping: descendant
                // configuration (Order|Total|Amount) goes with it.
                RemoveKeysWithPrefix(scan.ConfiguredProperties, key + "|");
                RemoveKeysWithPrefix(scan.IgnoredProperties, key + "|");
                RemoveKeysWithPrefix(scan.IncludedProperties, key + "|");
                RemoveKeysWithPrefix(scan.RemovedFacets, key + "|");
            }
        }
        else
        {
            scan.AmbiguousConfiguredNames.Add(propertyName);
        }
    }

    private enum GlobalConventionTarget
    {
        None,
        Decimal,
        NullableDecimal,
        // Properties<Money>() — a non-decimal CLR type. Only meaningful for
        // scalar facets (conversion/columntype): the convention maps the type
        // as a scalar, suppressing owned-type expansion.
        Other
    }

    private static GlobalConventionTarget GetGlobalConventionTarget(
        InvocationExpressionSyntax invocation,
        BuilderLocals locals,
        CancellationToken cancellationToken,
        out INamedTypeSymbol? conventionType)
    {
        // Descend the receiver chain: configurationBuilder.Properties<decimal>().HavePrecision(...)
        var current = invocation;
        while (true)
        {
            var target = GetPropertiesConventionTarget(current, locals, cancellationToken,
                out conventionType);
            if (target != GlobalConventionTarget.None)
                return target;

            if (current.Expression is MemberAccessExpressionSyntax memberAccess &&
                memberAccess.Expression is InvocationExpressionSyntax inner)
            {
                current = inner;
                continue;
            }

            return GlobalConventionTarget.None;
        }
    }

    private static GlobalConventionTarget GetPropertiesConventionTarget(
        InvocationExpressionSyntax invocation,
        BuilderLocals locals,
        CancellationToken cancellationToken,
        out INamedTypeSymbol? conventionType)
    {
        conventionType = null;
        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
            return GlobalConventionTarget.None;

        TypeSyntax? typeSyntax = null;
        if (memberAccess.Name is GenericNameSyntax generic &&
            generic.Identifier.Text == "Properties" &&
            generic.TypeArgumentList.Arguments.Count == 1)
        {
            typeSyntax = generic.TypeArgumentList.Arguments[0];
        }
        else if (memberAccess.Name.Identifier.Text == "Properties" &&
                 invocation.ArgumentList.Arguments.Count == 1 &&
                 invocation.ArgumentList.Arguments[0].Expression is TypeOfExpressionSyntax typeOf)
        {
            // Properties(typeof(decimal)) — the non-generic overload.
            typeSyntax = typeOf.Type;
        }

        if (typeSyntax == null)
            return GlobalConventionTarget.None;

        // Properties<T>() on a different builder (new ModelBuilder(), a field) does
        // not configure this model.
        if (!locals.IsModelBuilderReceiver(invocation))
            return GlobalConventionTarget.None;

        var type = ResolveTypeSyntax(typeSyntax, null,
            locals.SemanticModel, cancellationToken, locals);
        if (type == null)
            return GlobalConventionTarget.None;

        conventionType = type;

        // Properties<decimal>() and Properties<decimal?>() configure distinct CLR types.
        if (type.SpecialType == SpecialType.System_Decimal)
            return GlobalConventionTarget.Decimal;

        return IsNullableDecimal(type) ? GlobalConventionTarget.NullableDecimal
            : GlobalConventionTarget.Other;
    }

    private static void RecordApplyConfiguration(
        InvocationExpressionSyntax invocation,
        CompilationModel compilationModel,
        BuilderLocals locals,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // Only calls on the model being configured count: ApplyConfiguration on a
        // different ModelBuilder (new ModelBuilder(), a field, another method's
        // builder) does not configure this context.
        if (!locals.IsModelBuilderReceiver(invocation))
            return;

        // The configuration class always comes from the argument's type:
        //   ApplyConfiguration(new OrderConfiguration())
        //   ApplyConfiguration<Order>(new OrderConfiguration())  // generic arg is the ENTITY
        //   ApplyConfiguration<OrderConfiguration>()             // no argument
        if (invocation.ArgumentList.Arguments.Count >= 1)
        {
            var argument = invocation.ArgumentList.Arguments[0].Expression;
            var argumentType = SubstituteTypeParameters(
                ResolveConfigurationArgumentType(argument, invocation, locals,
                    semanticModel, cancellationToken), locals);
            if (argumentType == null || argumentType.TypeKind == TypeKind.Interface)
            {
                // An interface-typed argument hides the concrete configuration,
                // but the interface itself names the entity it configures:
                // mark that entity opaquely configured rather than warn.
                var configInterface = compilationModel.Compilation.GetTypeByMetadataName(
                    "Microsoft.EntityFrameworkCore.IEntityTypeConfiguration`1");
                if (configInterface != null && argumentType != null)
                {
                    foreach (var iface in argumentType.AllInterfaces.Concat(
                                 new[] { argumentType }))
                    {
                        if (!SymbolEqualityComparer.Default.Equals(
                                iface.OriginalDefinition, configInterface) ||
                            iface.TypeArguments.Length != 1 ||
                            iface.TypeArguments[0] is not INamedTypeSymbol entity)
                            continue;

                        scan.IgnoredEntities.Remove(entity);
                        scan.ExplicitEntities.Add(entity);
                        if (scan.ModelEntities.Add(entity))
                            scan.EntityRegistrationPositions[entity] =
                                scan.CurrentPosition;
                        scan.ConfiguredEntityDecimals.Add(entity);
                    }
                }

                // The hidden implementation may configure other entities too;
                // stay conservative.
                scan.AppliesAllConfigurations = true;
                return;
            }

            // ApplyConfiguration<TEntity>(config) selects the entity interface;
            // the non-generic overload applies every interface the config implements.
            INamedTypeSymbol? entityFilter = null;
            if (invocation.Expression is MemberAccessExpressionSyntax applyAccess &&
                applyAccess.Name is GenericNameSyntax applyGeneric &&
                applyGeneric.TypeArgumentList.Arguments.Count == 1)
            {
                entityFilter = ResolveTypeSyntax(applyGeneric.TypeArgumentList.Arguments[0],
                    compilationModel, semanticModel, cancellationToken, locals);
            }
            else if (semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol
                     is IMethodSymbol { IsGenericMethod: true } resolvedApply &&
                     resolvedApply.TypeArguments.Length == 1)
            {
                // ApplyConfiguration(config) with the generic overload inferred:
                // the resolved method's type argument selects the entity interface
                // even when no generic argument is written in source.
                entityFilter = SubstituteTypeParameters(
                    resolvedApply.TypeArguments[0], locals);
            }
            scan.AppliedConfigTypes.Add((argumentType, entityFilter));
            // EF runs Configure at the call site: a later Property() call remaps
            // properties the configuration ignored. Scan inline so ordering holds.
            ApplyConfigurationAtCallSite(argumentType, entityFilter, compilationModel,
                scan, cancellationToken);
            return;
        }

        if (invocation.Expression is MemberAccessExpressionSyntax memberAccess &&
            memberAccess.Name is GenericNameSyntax generic &&
            generic.TypeArgumentList.Arguments.Count == 1)
        {
            var configType = SubstituteTypeParameters(
                ResolveTypeSyntax(generic.TypeArgumentList.Arguments[0], compilationModel,
                    semanticModel, cancellationToken, locals), locals);
            if (configType != null)
            {
                scan.AppliedConfigTypes.Add((configType, null));
                ApplyConfigurationAtCallSite(configType, null, compilationModel,
                    scan, cancellationToken);
            }
            else
            {
                scan.AppliesAllConfigurations = true;
            }

            return;
        }

        // Unresolvable shape: stay conservative.
        scan.AppliesAllConfigurations = true;
    }

    private static void ApplyConfigurationAtCallSite(
        INamedTypeSymbol configType,
        INamedTypeSymbol? entityFilter,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        var configInterface =
            compilationModel.Compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.IEntityTypeConfiguration`1");
        if (configInterface == null)
            return;

        // Record for the deferred pass, then execute at the call site: a repeated
        // ApplyConfiguration runs Configure again (EF re-executes it), so the
        // recursion guard — not the dedup set — gates re-entry.
        scan.ScannedConfigTypes.Add((configType, entityFilter));
        if (!scan.ScanningConfigs.Add((configType, entityFilter)))
            return;

        try
        {
            ScanConfigurationType(configType, configInterface, compilationModel, scan,
                cancellationToken, entityFilter, scan.CurrentPosition);
        }
        finally
        {
            scan.ScanningConfigs.Remove((configType, entityFilter));
        }
    }

    private static void RecordApplyConfigurationsFromAssembly(
        InvocationExpressionSyntax invocation,
        CompilationModel compilationModel,
        BuilderLocals locals,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // Only calls on the model being configured count.
        if (!locals.IsModelBuilderReceiver(invocation))
            return;

        // EF applies the discovered configurations at the call site, so scan them
        // in order: a later Entity<T>().Property(...) remaps what they ignored, and
        // a repeated call re-executes the same configurations.
        var appliedBefore = scan.AppliedConfigTypes.Count;
        var filteredBefore = scan.FilteredAssemblies.Count;
        var callAssemblies = new List<IAssemblySymbol>();

        // Bind arguments by parameter name: named arguments may reorder
        // (predicate: ..., assembly: ...).
        var method = semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol
            as IMethodSymbol;
        ExpressionSyntax? assemblyArgument = null;
        ExpressionSyntax? predicateArgument = null;
        var arguments = invocation.ArgumentList.Arguments;
        for (var i = 0; i < arguments.Count; i++)
        {
            var parameterName = arguments[i].NameColon?.Name.Identifier.Text;
            if (parameterName == null && method != null && i < method.Parameters.Length)
                parameterName = method.Parameters[i].Name;

            if (parameterName == "predicate" || parameterName == "configurationTypeFilter")
                predicateArgument = arguments[i].Expression;
            else if (assemblyArgument == null)
                assemblyArgument = arguments[i].Expression;
        }

        if (assemblyArgument == null && predicateArgument == null)
        {
            scan.AppliedAssemblies.Add(compilationModel.Compilation.Assembly);
            callAssemblies.Add(compilationModel.Compilation.Assembly);
        }
        else if (predicateArgument != null)
        {
            // A predicate filters which configurations apply.
            //   ApplyConfigurationsFromAssembly(asm, t => t == typeof(OtherConfig))
            if (!TryEvaluatePredicate(predicateArgument, assemblyArgument,
                compilationModel, scan, semanticModel, locals, cancellationToken))
            {
                // Unanalyzable predicate: assume everything in the assembly applies.
                if (assemblyArgument != null)
                {
                    AddAssemblyArgument(assemblyArgument, compilationModel, scan, semanticModel,
                        locals, cancellationToken);
                    if (ResolveAssemblyArgument(assemblyArgument, compilationModel,
                            semanticModel, locals, cancellationToken) is { } fallbackAssembly)
                    {
                        callAssemblies.Add(fallbackAssembly);
                    }
                }
            }
        }
        else
        {
            AddAssemblyArgument(assemblyArgument!, compilationModel, scan, semanticModel,
                locals, cancellationToken);
            if (ResolveAssemblyArgument(assemblyArgument!, compilationModel,
                    semanticModel, locals, cancellationToken) is { } resolved)
            {
                callAssemblies.Add(resolved);
            }
        }

        ApplyAssemblyConfigurationsAtCallSite(compilationModel, scan, appliedBefore,
            filteredBefore, callAssemblies, cancellationToken);
    }

    private static void ApplyAssemblyConfigurationsAtCallSite(
        CompilationModel compilationModel,
        ConfigurationScan scan,
        int appliedBefore,
        int filteredBefore,
        List<IAssemblySymbol> callAssemblies,
        CancellationToken cancellationToken)
    {
        var configInterface =
            compilationModel.Compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.IEntityTypeConfiguration`1");
        if (configInterface == null)
            return;

        // Predicate-selected types recorded during this call. EF applies
        // configurations in Type.FullName order, not declaration order.
        var selected = new List<(INamedTypeSymbol Config, INamedTypeSymbol? Entity)>();
        for (var index = appliedBefore; index < scan.AppliedConfigTypes.Count; index++)
            selected.Add(scan.AppliedConfigTypes[index]);

        selected.Sort((a, b) => System.StringComparer.Ordinal.Compare(
            a.Config.ToDisplayString(), b.Config.ToDisplayString()));
        foreach (var (config, entity) in selected)
            ApplyConfigurationAtCallSite(config, entity, compilationModel, scan,
                cancellationToken);

        // Filtered assemblies recorded during this call: everything except the
        // exclusions runs now.
        var callFiltered = new List<(IAssemblySymbol Assembly, List<INamedTypeSymbol> Excluded)>();
        for (var index = filteredBefore; index < scan.FilteredAssemblies.Count; index++)
            callFiltered.Add(scan.FilteredAssemblies[index]);

        if (callAssemblies.Count == 0 && callFiltered.Count == 0)
            return;

        var discovered = new List<INamedTypeSymbol>();
        foreach (var type in compilationModel.GetAllTypes(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var applies = false;
            foreach (var assembly in callAssemblies)
            {
                if (SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, assembly))
                {
                    applies = true;
                    break;
                }
            }

            if (!applies)
            {
                foreach (var (assembly, excluded) in callFiltered)
                {
                    if (SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, assembly) &&
                        !excluded.Contains(type))
                    {
                        applies = true;
                        break;
                    }
                }
            }

            if (applies && IsInstantiableConfiguration(type))
                discovered.Add(type);
        }

        // EF applies discovered configurations in Type.FullName order.
        discovered.Sort((a, b) => System.StringComparer.Ordinal.Compare(
            a.ToDisplayString(), b.ToDisplayString()));
        foreach (var type in discovered)
            ApplyConfigurationAtCallSite(type, null, compilationModel, scan, cancellationToken);
    }

    private static bool TryEvaluatePredicate(
        ExpressionSyntax predicate,
        ExpressionSyntax? assemblyArgument,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        // Understood shapes:
        //   t => t == typeof(A) [|| t == typeof(B)]   — include only the named types
        //   t => t != typeof(A) [&& t != typeof(B)]   — apply the assembly minus exclusions
        // Anything else (IsAssignableFrom, method calls, mixed operators) is unanalyzable.
        var lambda = predicate as LambdaExpressionSyntax;
        var body = lambda?.Body as ExpressionSyntax;
        if (body == null)
            return false;

        var mode = ClassifyPredicate(body);
        var parameter = lambda switch
        {
            SimpleLambdaExpressionSyntax simple => simple.Parameter,
            ParenthesizedLambdaExpressionSyntax parenthesized
                when parenthesized.ParameterList.Parameters.Count == 1 =>
                parenthesized.ParameterList.Parameters[0],
            _ => null
        };
        var parameterSymbol = parameter != null
            ? semanticModel.GetDeclaredSymbol(parameter, cancellationToken)
            : null;
        if (mode == PredicateMode.Include)
        {
            var included = new List<INamedTypeSymbol>();
            if (!TryCollectTypes(body, Microsoft.CodeAnalysis.CSharp.SyntaxKind.EqualsExpression,
                    Microsoft.CodeAnalysis.CSharp.SyntaxKind.LogicalOrExpression, included,
                    compilationModel, semanticModel, parameterSymbol, cancellationToken))
                return false;
            // Predicate-selected types still go through assembly discovery: they must
            // belong to the scanned assembly and be instantiable.
            var assembly = assemblyArgument != null
                ? ResolveAssemblyArgument(assemblyArgument, compilationModel,
                    semanticModel, locals, cancellationToken)
                : compilationModel.Compilation.Assembly;
            foreach (var type in included)
            {
                if (assembly != null &&
                    !SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, assembly))
                    continue;

                if (!IsInstantiableConfiguration(type))
                    continue;

                scan.AppliedConfigTypes.Add((type, null));
            }

            return true;
        }

        if (mode == PredicateMode.Exclude)
        {
            var excluded = new List<INamedTypeSymbol>();
            if (!TryCollectTypes(body, Microsoft.CodeAnalysis.CSharp.SyntaxKind.NotEqualsExpression,
                    Microsoft.CodeAnalysis.CSharp.SyntaxKind.LogicalAndExpression, excluded,
                    compilationModel, semanticModel, parameterSymbol, cancellationToken))
                return false;

            // Exclusions are scoped to this invocation: another call may apply the
            // same assembly without them.
            var assembly = assemblyArgument != null
                ? ResolveAssemblyArgument(assemblyArgument, compilationModel,
                    semanticModel, locals, cancellationToken)
                : compilationModel.Compilation.Assembly;
            if (assembly == null)
                return false;

            scan.FilteredAssemblies.Add((assembly, excluded));
            return true;
        }

        return false;
    }

    private enum PredicateMode
    {
        Unknown,
        Include,
        Exclude
    }

    private static PredicateMode ClassifyPredicate(ExpressionSyntax expression)
    {
        switch (expression)
        {
            case BinaryExpressionSyntax binary
                when binary.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.EqualsExpression):
                return PredicateMode.Include;
            case BinaryExpressionSyntax binary
                when binary.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.NotEqualsExpression):
                return PredicateMode.Exclude;
            case BinaryExpressionSyntax binary
                when binary.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.LogicalOrExpression):
                return ClassifyPredicate(binary.Left) == PredicateMode.Include &&
                       ClassifyPredicate(binary.Right) == PredicateMode.Include
                    ? PredicateMode.Include
                    : PredicateMode.Unknown;
            case BinaryExpressionSyntax binary
                when binary.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.LogicalAndExpression):
                return ClassifyPredicate(binary.Left) == PredicateMode.Exclude &&
                       ClassifyPredicate(binary.Right) == PredicateMode.Exclude
                    ? PredicateMode.Exclude
                    : PredicateMode.Unknown;
            case ParenthesizedExpressionSyntax parenthesized:
                return ClassifyPredicate(parenthesized.Expression);
            default:
                return PredicateMode.Unknown;
        }
    }

    private static bool TryCollectTypes(
        ExpressionSyntax expression,
        Microsoft.CodeAnalysis.CSharp.SyntaxKind comparisonKind,
        Microsoft.CodeAnalysis.CSharp.SyntaxKind joinKind,
        List<INamedTypeSymbol> collected,
        CompilationModel compilationModel,
        SemanticModel semanticModel,
        ISymbol? lambdaParameter,
        CancellationToken cancellationToken)
    {
        switch (expression)
        {
            // t == typeof(X) / t != typeof(X) (either operand order). The other
            // operand must be the lambda parameter itself: t.BaseType == typeof(X)
            // selects subclasses, not X.
            case BinaryExpressionSyntax binary when binary.IsKind(comparisonKind):
                var operand = binary.Left is TypeOfExpressionSyntax leftTypeOf ? leftTypeOf
                    : binary.Right as TypeOfExpressionSyntax;
                var candidate = binary.Left is TypeOfExpressionSyntax ? binary.Right
                    : binary.Left;
                if (operand == null ||
                    candidate is not IdentifierNameSyntax candidateName ||
                    lambdaParameter == null ||
                    !SymbolEqualityComparer.Default.Equals(
                        semanticModel.GetSymbolInfo(candidateName, cancellationToken).Symbol,
                        lambdaParameter))
                    return false;

                var type = ResolveTypeSyntax(operand.Type, compilationModel, semanticModel, cancellationToken);
                if (type == null)
                    return false;

                collected.Add(type);
                return true;

            case BinaryExpressionSyntax binary when binary.IsKind(joinKind):
                return TryCollectTypes(binary.Left, comparisonKind, joinKind, collected,
                           compilationModel, semanticModel, lambdaParameter, cancellationToken) &&
                       TryCollectTypes(binary.Right, comparisonKind, joinKind, collected,
                           compilationModel, semanticModel, lambdaParameter, cancellationToken);

            case ParenthesizedExpressionSyntax parenthesized:
                return TryCollectTypes(parenthesized.Expression, comparisonKind, joinKind,
                    collected, compilationModel, semanticModel, lambdaParameter, cancellationToken);

            default:
                return false;
        }
    }

    private static INamedTypeSymbol? ResolveConfigurationArgumentType(
        ExpressionSyntax argument,
        InvocationExpressionSyntax invocation,
        BuilderLocals locals,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var type = semanticModel.GetTypeInfo(argument, cancellationToken).Type as INamedTypeSymbol;

        // A local or member typed as an interface or base class
        // (IEntityTypeConfiguration<Order> config = new OrderConfig()) hides the
        // concrete implementation; resolve the initializer that produced it.
        if (argument is IdentifierNameSyntax identifier &&
            semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol is { } member)
        {
            ExpressionSyntax? initializer = null;
            if (member is ILocalSymbol local)
            {
                initializer = locals.FindReachingWrite(local, invocation.SpanStart);
            }
            else if (member is IFieldSymbol or IPropertySymbol)
            {
                // A field or property reassigned before the call
                // (_config = new OtherConfig(); ApplyConfiguration(_config))
                // resolves to the reaching write, not the declaration
                // initializer.
                initializer = locals.FindReachingWrite(member, invocation.SpanStart);
                if (initializer == null)
                {
                    var syntax = member.DeclaringSyntaxReferences.Length > 0
                        ? member.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken)
                        : null;
                    initializer = syntax switch
                    {
                        VariableDeclaratorSyntax declarator => declarator.Initializer?.Value,
                        PropertyDeclarationSyntax property => property.Initializer?.Value,
                        _ => null
                    };
                }
            }

            if (initializer != null &&
                locals.CompilationModel.Compilation.SyntaxTrees.Contains(initializer.SyntaxTree))
            {
                // The initializer may live in another partial-class file; its
                // own tree's semantic model resolves it.
                var initializerModel = initializer.SyntaxTree == semanticModel.SyntaxTree
                    ? semanticModel
                    : locals.CompilationModel.Compilation.GetSemanticModel(initializer.SyntaxTree);
                var concrete = initializerModel.GetTypeInfo(initializer, cancellationToken).Type
                    as INamedTypeSymbol;
                if (concrete != null && concrete.TypeKind == TypeKind.Class)
                    return concrete;
            }
        }

        return type is { TypeKind: TypeKind.Class or TypeKind.Interface } && type.TypeKind != TypeKind.Error
            ? type
            : null;
    }

    private static void AddAssemblyArgument(
        ExpressionSyntax expression,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        var assembly = ResolveAssemblyArgument(expression, compilationModel, semanticModel,
            locals, cancellationToken);
        if (assembly != null)
            scan.AppliedAssemblies.Add(assembly);
    }

    private static IAssemblySymbol? ResolveAssemblyArgument(
        ExpressionSyntax expression,
        CompilationModel compilationModel,
        SemanticModel semanticModel,
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        // var asm = typeof(SomeType).Assembly; ApplyConfigurationsFromAssembly(asm)
        // — chase identifier locals to their reaching writes first.
        var current = expression;
        var guard = 0;
        while (current is IdentifierNameSyntax identifier && guard++ < 8)
        {
            if (semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol
                    is not ILocalSymbol local ||
                locals.FindReachingWrite(local, current.SpanStart) is not { } write ||
                ReferenceEquals(write, current))
                break;

            current = write;
        }

        // typeof(SomeType).Assembly — unwrap the member access to the typeof operand.
        if (current is MemberAccessExpressionSyntax memberAccess &&
            memberAccess.Name.Identifier.Text == "Assembly" &&
            memberAccess.Expression is TypeOfExpressionSyntax typeOf &&
            ResolveTypeSyntax(typeOf.Type, compilationModel, semanticModel, cancellationToken) is
                { ContainingAssembly: { } assembly })
        {
            return assembly;
        }

        // A bare typeof(SomeType) is not an assembly; anything else (variables,
        // Assembly.GetExecutingAssembly(), ...) resolves to the current assembly.
        return current is TypeOfExpressionSyntax ? null : compilationModel.Compilation.Assembly;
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
                case ParenthesizedExpressionSyntax parenthesized:
                    current = parenthesized.Expression;
                    continue;
                // ((EntityTypeBuilder)b.Entity<Order>()).Property(...) — a
                // reference cast preserves the receiver chain.
                case CastExpressionSyntax cast:
                    current = cast.Expression;
                    continue;
                case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppression:
                    current = suppression.Operand;
                    continue;
                default:
                    return null;
            }
        }
    }

    private static string? ExtractPropertyName(
        InvocationExpressionSyntax propertyCall,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        BuilderLocals? locals = null)
    {
        var arguments = propertyCall.ArgumentList.Arguments;
        if (arguments.Count == 0)
            return null;

        // The name argument is positional in most overloads, but
        // Property(typeof(decimal), "Price") puts the CLR type first and
        // Property(name: "Price") names it explicitly.
        ExpressionSyntax? argument = null;
        foreach (var candidate in arguments)
        {
            if (candidate.NameColon?.Name.Identifier.Text is "name" or "propertyName" or "propertyExpression")
            {
                argument = candidate.Expression;
                break;
            }
        }

        if (argument == null)
        {
            foreach (var candidate in arguments)
            {
                if (candidate.NameColon != null)
                    continue;
                if (candidate.Expression is TypeOfExpressionSyntax)
                    continue;

                argument = candidate.Expression;
                break;
            }
        }

        if (argument == null)
            return null;

        // builder.Property("Price") / builder.Ignore("Price")
        if (argument is LiteralExpressionSyntax literal)
            return literal.Token.ValueText;

        // Compile-time constants: const string name = nameof(Order.Price),
        // builder.Property(name), builder.Property(Names.Price), nameof(...) inline.
        var constant = semanticModel.GetConstantValue(argument, cancellationToken);
        if (constant.HasValue && constant.Value is string constantName)
            return constantName;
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

        // A stored selector (Expression<Func<Order, decimal>> price = o => o.Price;
        // Property(price)) or a string local (var name = nameof(Order.Price);
        // Property(name)) resolves through the local's reaching write.
        if (locals != null &&
            argument is IdentifierNameSyntax selectorIdentifier &&
            semanticModel.GetSymbolInfo(selectorIdentifier, cancellationToken).Symbol
                is ILocalSymbol selectorLocal &&
            locals.FindReachingWrite(selectorLocal, propertyCall.SpanStart) is { } storedWrite)
        {
            // var name = nameof(Order.Price) — a non-const local still carries a
            // compile-time string.
            var storedConstant = semanticModel.GetConstantValue(storedWrite, cancellationToken);
            if (storedConstant.HasValue && storedConstant.Value is string storedName)
                return storedName;

            var storedBody = storedWrite switch
            {
                SimpleLambdaExpressionSyntax simple => simple.Body,
                ParenthesizedLambdaExpressionSyntax parenthesized => parenthesized.Body,
                _ => null
            };

            return storedBody is ExpressionSyntax storedExpression
                ? ExtractLastMemberName(storedExpression)
                : null;
        }

        // A helper parameter carries the caller's argument:
        // ConfigureMoney(b.Entity<Order>(), nameof(Order.Price)) binds the
        // name to the helper's propertyName parameter.
        if (locals?.ParameterArguments != null &&
            argument is IdentifierNameSyntax parameterIdentifier &&
            semanticModel.GetSymbolInfo(parameterIdentifier, cancellationToken).Symbol
                is IParameterSymbol nameParameter &&
            locals.ParameterArguments.TryGetValue(nameParameter, out var boundName))
        {
            // The bound expression may itself be a parameter of the caller's
            // scope — a helper forwarding its name argument to another helper.
            // Follow the enclosing-locals chain until the expression is not a
            // bound parameter; the visited set stops recursive helpers.
            var boundExpression = boundName;
            var boundLocals = locals.EnclosingLocals;
            var visited = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            while (boundExpression is IdentifierNameSyntax chainedIdentifier &&
                   boundLocals?.ParameterArguments != null)
            {
                var chainedModel = boundExpression.SyntaxTree == semanticModel.SyntaxTree
                    ? semanticModel
                    : locals.CompilationModel.Compilation.GetSemanticModel(
                        boundExpression.SyntaxTree);
                if (chainedModel.GetSymbolInfo(chainedIdentifier, cancellationToken).Symbol
                        is not IParameterSymbol chainedParameter ||
                    !visited.Add(chainedParameter) ||
                    !boundLocals.ParameterArguments.TryGetValue(chainedParameter,
                        out var next))
                    break;

                boundExpression = next;
                boundLocals = boundLocals.EnclosingLocals;
            }

            // The bound expression lives in the caller's tree — resolve it
            // against that tree's semantic model.
            var callerModel = boundExpression.SyntaxTree == semanticModel.SyntaxTree
                ? semanticModel
                : locals.CompilationModel.Compilation.GetSemanticModel(boundExpression.SyntaxTree);
            var boundConstant = callerModel.GetConstantValue(boundExpression, cancellationToken);
            if (boundConstant.HasValue && boundConstant.Value is string boundName2)
                return boundName2;

            var boundBody = boundExpression switch
            {
                SimpleLambdaExpressionSyntax simple => simple.Body,
                ParenthesizedLambdaExpressionSyntax parenthesized => parenthesized.Body,
                _ => (CSharpSyntaxNode?)null
            };

            if (boundBody is ExpressionSyntax boundMember)
                return ExtractLastMemberName(boundMember);
        }


        return null;
    }



    /// <summary>
    /// The navigation name of an OwnsOne/OwnsMany call. Named arguments bind by
    /// parameter (OwnsOne(navigationName: "Total", ownedType: typeof(Money))),
    /// so a resolved method symbol wins over source order; otherwise the last
    /// non-callback argument is the navigation.
    /// </summary>
    private static string? ExtractNavigationName(
        InvocationExpressionSyntax ownsCall,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var arguments = ownsCall.ArgumentList.Arguments;
        if (arguments.Count == 0)
            return null;

        if (semanticModel.GetSymbolInfo(ownsCall, cancellationToken).Symbol
                is IMethodSymbol ownsMethod)
        {
            for (var i = 0; i < arguments.Count && i < ownsMethod.Parameters.Length; i++)
            {
                var parameter = ownsMethod.Parameters[i];
                if (parameter.Name is not ("navigationName" or "navigationExpression"
                        or "navigation"))
                    continue;

                var bound = arguments[i].NameColon is not { } nameColon ||
                    nameColon.Name.Identifier.Text == parameter.Name
                    ? arguments[i].Expression
                    : arguments.FirstOrDefault(a =>
                        a.NameColon?.Name.Identifier.Text == parameter.Name)?.Expression;
                if (bound != null)
                    return ExtractNavigationNameExpression(bound, semanticModel,
                        cancellationToken);
            }
        }

        var navigation = arguments[arguments.Count - 1].Expression;
        if (arguments.Count >= 2 &&
            semanticModel.GetTypeInfo(navigation, cancellationToken).ConvertedType
                is INamedTypeSymbol { TypeKind: TypeKind.Delegate })
        {
            navigation = arguments[arguments.Count - 2].Expression;
        }

        return ExtractNavigationNameExpression(navigation, semanticModel,
            cancellationToken);
    }

    private static string? ExtractNavigationNameExpression(
        ExpressionSyntax navigation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (navigation is LiteralExpressionSyntax literal)
            return literal.Token.ValueText;

        var constant = semanticModel.GetConstantValue(navigation, cancellationToken);
        if (constant.HasValue && constant.Value is string constantName)
            return constantName;

        if (navigation is LambdaExpressionSyntax lambda)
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

    /// <summary>
    /// Whether an OwnsOne/OwnsMany call is the callback overload — its last
    /// argument converts to a delegate type (lambda or method group).
    /// </summary>
    private static bool IsCallbackOverload(
        InvocationExpressionSyntax ownsCall,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var arguments = ownsCall.ArgumentList.Arguments;
        if (arguments.Count < 2)
            return false;

        // Named arguments reorder the parameter list: any delegate-typed
        // argument marks the callback overload, not just the last one.
        foreach (var argument in arguments)
        {
            if (semanticModel.GetTypeInfo(argument.Expression, cancellationToken)
                    .ConvertedType is INamedTypeSymbol { TypeKind: TypeKind.Delegate })
                return true;
        }

        return false;
    }

    private static string? ExtractLastMemberName(ExpressionSyntax expression)
    {
        while (true)
        {
            switch (expression)
            {
                case MemberAccessExpressionSyntax memberAccess:
                    // ValueText strips the @ escape: o.@default is the property "default".
                    return memberAccess.Name.Identifier.ValueText;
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

    private sealed class PropertyContext
    {
        public INamedTypeSymbol? EntityType;
        public INamedTypeSymbol? OwnedOwner;
        public string? OwnedNavigation;
        public bool IsShared;
        public GlobalConventionTarget ConventionTarget;
        public bool IsOwned => OwnedOwner != null && OwnedNavigation != null;
    }

    private enum LocalKind
    {
        NotTracked,
        Unknown,
        Entity,
        Owned,
        Property,
        Convention,
        ModelBuilder
    }

    private sealed class LocalResolution
    {
        public static readonly LocalResolution NotTracked = new() { Kind = LocalKind.NotTracked };
        public static readonly LocalResolution Unknown = new() { Kind = LocalKind.Unknown };

        public LocalKind Kind;
        public INamedTypeSymbol? EntityType;
        public INamedTypeSymbol? OwnedOwner;
        public string? OwnedNavigation;
        public PropertyContext Context = new();
        public string? PropertyName;
        public GlobalConventionTarget ConventionTarget;
        public bool IsShared;
    }

    /// Position-aware resolution of builder locals. A reassigned local resolves to the
    /// write that reaches each use site, so configuration recorded before a
    /// reassignment keeps its original target.
    /// </summary>
    private sealed class BuilderLocals
    {
        private readonly SyntaxNode _scope;
        private readonly CompilationModel _compilationModel;
        private readonly ConfigurationScan _scan;
        private readonly List<(ISymbol Symbol, int Position, ExpressionSyntax Right, int ResolutionPosition)> _assignments = new();
        private readonly HashSet<SyntaxNode> _executedLambdas = new();
        private readonly HashSet<ISymbol> _executedLocalFunctions = new(SymbolEqualityComparer.Default);
        public BuilderLocals(
            SyntaxNode scope,
            CompilationModel compilationModel,
            PropertyContext? defaultContext,
            ConfigurationScan scan,
            SemanticModel semanticModel,
            CancellationToken cancellationToken,
            IReadOnlyDictionary<ISymbol, PropertyContext>? parameterEntities = null,
            HashSet<ISymbol>? unrootedParameters = null,
            INamedTypeSymbol? dispatchType = null,
            BuilderLocals? enclosingLocals = null,
            int enclosingCallSite = -1,
            IReadOnlyDictionary<ITypeParameterSymbol, ITypeSymbol>? typeSubstitutions = null,
            IReadOnlyDictionary<ISymbol, ExpressionSyntax>? parameterArguments = null)
        {
            _scope = scope;
            _compilationModel = compilationModel;
            DefaultContext = defaultContext ?? new PropertyContext();
            ParameterEntities = parameterEntities;
            UnrootedParameters = unrootedParameters;
            DispatchType = dispatchType;
            EnclosingLocals = enclosingLocals;
            EnclosingCallSite = enclosingCallSite;
            TypeSubstitutions = typeSubstitutions;
            _scan = scan;
            ParameterArguments = parameterArguments;
            SemanticModel = semanticModel;
            CancellationToken = cancellationToken;

            CollectExecutedBodies(cancellationToken);
            CollectAssignments(cancellationToken);
        }

        /// <summary>
        /// The concrete type virtual helpers dispatch on — the DbContext being
        /// analyzed for OnModelCreating bodies, the configuration class otherwise.
        /// </summary>
        public INamedTypeSymbol? DispatchType { get; }

        /// <summary>
        /// Type-argument substitutions carried into a generic helper body:
        /// Configure&lt;Order&gt;(b) maps the helper's T to Order.
        /// </summary>
        public IReadOnlyDictionary<ITypeParameterSymbol, ITypeSymbol>? TypeSubstitutions { get; }

        public SemanticModel SemanticModel { get; }

        /// <summary>
        /// The context a bare builder parameter falls back to: the configured entity
        /// in IEntityTypeConfiguration&lt;T&gt;.Configure, or the callback's target.
        /// </summary>
        public PropertyContext DefaultContext { get; }

        /// <summary>
        /// Per-parameter entity contexts for helper methods that receive multiple
        /// entity builders (Configure(order, invoice)).
        /// </summary>
        public IReadOnlyDictionary<ISymbol, PropertyContext>? ParameterEntities { get; }

        /// <summary>
        /// Helper parameters bound to builder arguments that are not part of this
        /// model (Configure(modelBuilder, new ModelBuilder())).
        /// </summary>
        public HashSet<ISymbol>? UnrootedParameters { get; }

        /// <summary>
        /// The enclosing scope's locals when this scope is a local function that
        /// captures outer builder locals; writes there reach the call site.
        /// </summary>
        public BuilderLocals? EnclosingLocals { get; }

        /// <summary>
        /// The position of the local-function invocation in the enclosing scope;
        /// enclosing writes before it reach this scope's uses.
        /// </summary>
        public int EnclosingCallSite { get; }

        /// <summary>
        /// Factory-call argument expressions bound to the factory's parameters;
        /// evaluated for rootedness in the enclosing (caller) scope.
        /// </summary>
        public IReadOnlyDictionary<ISymbol, ExpressionSyntax>? ParameterArguments { get; }

        public CancellationToken CancellationToken { get; }

        public CompilationModel CompilationModel => _compilationModel;

        public ConfigurationScan Scan => _scan;

        private void CollectAssignments(CancellationToken cancellationToken)
        {
            foreach (var assignment in _scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Writes inside bodies that never run cannot reach any use site.
                if (!IsExecuted(assignment))
                    continue;

                if (assignment.Left is not IdentifierNameSyntax identifier ||
                    SemanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol
                        is not { } symbol)
                    continue;

                // A local function's writes execute at its call sites, not at the
                // declaration: SelectTax() reassigning a captured local reaches
                // uses after the invocation.
                var localFunction = assignment.Ancestors()
                    .OfType<LocalFunctionStatementSyntax>().FirstOrDefault();
                if (localFunction != null &&
                    SemanticModel.GetDeclaredSymbol(localFunction, cancellationToken)
                        is { } functionSymbol)
                {
                    var callSites = _scope.DescendantNodes()
                        .OfType<InvocationExpressionSyntax>()
                        .Where(call => SymbolEqualityComparer.Default.Equals(
                            SemanticModel.GetSymbolInfo(call, cancellationToken).Symbol,
                            functionSymbol))
                        .Select(call => call.SpanStart)
                        .ToList();
                    foreach (var callSite in callSites)
                        _assignments.Add((symbol, callSite, assignment.Right, callSite));

                    continue;
                }

                _assignments.Add((symbol, assignment.Right.SpanStart, assignment.Right,
                    assignment.Right.SpanStart));
            }
        }

        private void CollectExecutedBodies(CancellationToken cancellationToken)
        {
            // Only bodies that provably never run are excluded. Lambdas passed to
            // unknown methods (list.ForEach, Task.Run, ...) may execute, so the only
            // dead lambda is one stored in a local that is never referenced.
            var referencedLocals = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            foreach (var identifier in _scope.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (identifier.Parent is VariableDeclaratorSyntax)
                    continue;

                if (SemanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol is ILocalSymbol local)
                    referencedLocals.Add(local);
            }

            foreach (var declarator in _scope.DescendantNodes().OfType<VariableDeclaratorSyntax>())
            {
                if (declarator.Initializer?.Value is AnonymousFunctionExpressionSyntax lambda &&
                    SemanticModel.GetDeclaredSymbol(declarator, cancellationToken) is { } local &&
                    referencedLocals.Contains(local))
                {
                    // A lambda passed to Entity/OwnsOne/OwnsMany runs inside that
                    // call: it is scanned at the call site, not at declaration.
                    if (FindLambdaUse(local) is { } use &&
                        use.Parent is ArgumentSyntax { Parent: ArgumentListSyntax
                        { Parent: InvocationExpressionSyntax useCall } } &&
                        useCall.Expression is MemberAccessExpressionSyntax useAccess &&
                        useAccess.Name.Identifier.Text is "Entity" or "OwnsOne" or "OwnsMany")
                        continue;

                    // A directly invoked delegate (configure()) runs at the
                    // invocation site — FollowHelperCall scans it there with
                    // the arguments bound; scanning at declaration too would
                    // see pre-invocation local state.
                    if (IsDirectlyInvoked(local))
                        continue;

                    _executedLambdas.Add(lambda);
                }
            }

            // Every lambda or anonymous method that is not a local initializer is
            // conservatively live: EF callbacks, immediately invoked lambdas, and
            // delegates handed to arbitrary methods.
            foreach (var lambda in _scope.DescendantNodes()
                         .Where(n => n is LambdaExpressionSyntax or AnonymousMethodExpressionSyntax))
            {
                if (lambda.Parent is not EqualsValueClauseSyntax)
                    _executedLambdas.Add(lambda);
            }

            // Local functions execute only when invoked — and only when the invoking
            // call site itself executes. Iterate to a fixpoint so a function called
            // solely from a dead body stays dead.
            var changed = true;
            while (changed)
            {
                changed = false;
                foreach (var invocation in _scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    if (invocation.Expression is IdentifierNameSyntax identifier &&
                        SemanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol is
                            IMethodSymbol method &&
                        method.MethodKind == MethodKind.LocalFunction &&
                        !_executedLocalFunctions.Contains(method) &&
                        IsExecuted(invocation))
                    {
                        _executedLocalFunctions.Add(method);
                        changed = true;
                    }
                }
            }
        }

        /// <summary>
        /// Whether the delegate local is invoked directly (configure()) — its
        /// body runs at the call site, not at declaration.
        /// </summary>
        private bool IsDirectlyInvoked(ISymbol heldLocal)
        {
            foreach (var identifier in _scope.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (identifier.Parent is not InvocationExpressionSyntax)
                    continue;

                if (SymbolEqualityComparer.Default.Equals(
                        SemanticModel.GetSymbolInfo(identifier, CancellationToken).Symbol,
                        heldLocal))
                    return true;
            }

            return false;
        }


        /// <summary>
        /// Whether the node sits in a body that runs during model building. Every
        /// enclosing lambda must be live and every enclosing local function invoked.
        /// </summary>
        public bool IsExecuted(SyntaxNode node)
        {
            var child = node;
            var current = node.Parent;
            while (current != null && current != _scope)
            {
                if (current is LambdaExpressionSyntax or AnonymousMethodExpressionSyntax &&
                    !_executedLambdas.Contains(current))
                    return false;
                if (current is LocalFunctionStatementSyntax localFunction)
                {
                    var symbol = SemanticModel.GetDeclaredSymbol(localFunction, CancellationToken);
                    if (symbol == null || !_executedLocalFunctions.Contains(symbol))
                        return false;
                }

                // Provably dead branches (if (false), false && ..., the unused arm
                // of a constant conditional) never configure anything.
                if (IsDeadBranch(current, child))
                    return false;

                child = current;
                current = current.Parent;
            }

            return true;
        }

        private bool IsDeadBranch(SyntaxNode parent, SyntaxNode child)
        {
            switch (parent)
            {
                case IfStatementSyntax ifStatement:
                    var condition = SemanticModel.GetConstantValue(ifStatement.Condition,
                        CancellationToken);
                    if (!condition.HasValue || condition.Value is not bool runs)
                        return false;
                    return runs
                        ? ifStatement.Else != null &&
                          ifStatement.Else.Statement.Span.Contains(child.Span)
                        : ifStatement.Statement.Span.Contains(child.Span);

                case WhileStatementSyntax whileStatement:
                    return SemanticModel.GetConstantValue(whileStatement.Condition,
                            CancellationToken) is { HasValue: true, Value: false } &&
                           whileStatement.Statement.Span.Contains(child.Span);

                case ForStatementSyntax forStatement:
                    return forStatement.Condition != null &&
                           SemanticModel.GetConstantValue(forStatement.Condition,
                               CancellationToken) is { HasValue: true, Value: false } &&
                           forStatement.Statement.Span.Contains(child.Span);

                case ConditionalExpressionSyntax conditional:
                    var branch = SemanticModel.GetConstantValue(conditional.Condition,
                        CancellationToken);
                    if (!branch.HasValue || branch.Value is not bool whenTrue)
                        return false;
                    return whenTrue
                        ? conditional.WhenFalse.Span.Contains(child.Span)
                        : conditional.WhenTrue.Span.Contains(child.Span);

                case BinaryExpressionSyntax binary
                    when binary.IsKind(SyntaxKind.LogicalAndExpression):
                    return SemanticModel.GetConstantValue(binary.Left, CancellationToken) is
                            { HasValue: true, Value: false } &&
                           binary.Right.Span.Contains(child.Span);

                case BinaryExpressionSyntax binary
                    when binary.IsKind(SyntaxKind.LogicalOrExpression):
                    return SemanticModel.GetConstantValue(binary.Left, CancellationToken) is
                            { HasValue: true, Value: true } &&
                           binary.Right.Span.Contains(child.Span);

                default:
                    return false;
            }
        }
        public ExpressionSyntax? FindReachingWrite(ISymbol local, int position)
        {
            return FindReachingWriteEx(local, position).Write;
        }

        /// <summary>
        /// The reaching write plus the position its right-hand side should be
        /// resolved against. A write hoisted to a call site resolves its RHS
        /// against the pre-call state, so a self-assignment (p = p.IsRequired())
        /// cannot select itself.
        /// </summary>
        public (ExpressionSyntax? Write, int ResolutionPosition) FindReachingWriteEx(
            ISymbol local, int position)
        {
            ExpressionSyntax? best = null;
            var bestPosition = -1;
            var bestResolution = -1;
            foreach (var syntaxRef in local.DeclaringSyntaxReferences)
            {
                var declared = syntaxRef.GetSyntax(CancellationToken);

                // foreach (var p in modelBuilder.Model.GetEntityTypes()) — the loop
                // variable's reaching write is the iterated expression.
                if (declared is ForEachStatementSyntax forEach &&
                    forEach.Expression.SpanStart < position &&
                    IsExecuted(forEach))
                {
                    best = forEach.Expression;
                    bestPosition = forEach.Expression.SpanStart;
                    bestResolution = bestPosition;
                }

                if (declared is VariableDeclaratorSyntax declarator &&
                    declarator.Initializer?.Value is { } initializer &&
                    initializer.SpanStart < position &&
                    IsExecuted(declarator))
                {
                    best = initializer;
                    bestPosition = initializer.SpanStart;
                    bestResolution = bestPosition;
                }
            }

            foreach (var (symbol, writePosition, right, resolutionPosition) in _assignments)
            {
                if (writePosition >= position || writePosition <= bestPosition)
                    continue;

                if (SymbolEqualityComparer.Default.Equals(symbol, local))
                {
                    best = right;
                    bestPosition = writePosition;
                    bestResolution = resolutionPosition;
                }
            }

            // A local function captures enclosing locals: writes in the enclosing
            // scope before the invocation site reach uses inside the function.
            // When the queried position is itself in the enclosing scope (a
            // self-assignment RHS like p = p.IsRequired()), bound the lookup by
            // that position — otherwise the same assignment resolves forever.
            if (EnclosingLocals != null && EnclosingCallSite >= 0 &&
                !_scope.Span.Contains(local.DeclaringSyntaxReferences
                    .Select(r => r.Span).DefaultIfEmpty().Min()))
            {
                var bound = _scope.Span.Contains(position) ? EnclosingCallSite : position;
                var enclosingWrite = EnclosingLocals.FindReachingWrite(local, bound);
                if (enclosingWrite != null && enclosingWrite.SpanStart > bestPosition)
                {
                    best = enclosingWrite;
                    bestResolution = bound;
                }
            }

            return (best, bestResolution);
        }

        /// <summary>
        /// Whether the invocation's receiver chain is rooted at the model builder
        /// being configured (not merely any EF builder).
        /// </summary>
        public bool IsModelBuilderReceiver(InvocationExpressionSyntax invocation)
        {
            var root = ExtractRootIdentifier(invocation);
            if (root == null)
                return false;

            var symbol = SemanticModel.GetSymbolInfo(root, CancellationToken).Symbol;
            return IsRooted(symbol, invocation.SpanStart, modelBuilderOnly: true,
                new HashSet<ISymbol>(SymbolEqualityComparer.Default), root);
        }

        /// <summary>
        /// Whether the invocation's receiver chain is rooted at any EF builder of
        /// the model being configured (entity builders, owned builders, the model
        /// builder itself).
        /// </summary>
        public bool IsBuilderRooted(InvocationExpressionSyntax invocation)
        {
            var root = ExtractRootIdentifier(invocation);
            if (root == null)
                return false;

            var symbol = SemanticModel.GetSymbolInfo(root, CancellationToken).Symbol;
            return IsRooted(symbol, invocation.SpanStart, modelBuilderOnly: false,
                new HashSet<ISymbol>(SymbolEqualityComparer.Default), root);
        }

        /// <summary>
        /// Same as <see cref="IsBuilderRooted"/> for an arbitrary expression (e.g. a
        /// helper-call argument).
        /// </summary>
        public bool IsBuilderRootedExpression(ExpressionSyntax expression)
        {
            var root = ExtractRootIdentifier(expression);
            if (root == null)
                return false;

            var symbol = SemanticModel.GetSymbolInfo(root, CancellationToken).Symbol;
            return IsRooted(symbol, expression.SpanStart, modelBuilderOnly: false,
                new HashSet<ISymbol>(SymbolEqualityComparer.Default), root);
        }

        private bool IsRooted(
            ISymbol? symbol,
            int position,
            bool modelBuilderOnly,
            HashSet<ISymbol> visiting,
            SyntaxNode? rootNode = null)
        {
            switch (symbol)
            {
                case IParameterSymbol parameter:
                    // A reassigned parameter (b = new ModelBuilder()) no longer
                    // holds the model's builder; resolve its reaching write
                    // before trusting the bound context or the lambda supply.
                    if (FindReachingWriteEx(parameter, position) is
                        { Write: { } parameterWrite } parameterReaching)
                    {
                        visiting.Add(parameter);
                        return IsWriteRooted(parameterWrite, modelBuilderOnly, visiting,
                            parameterReaching.ResolutionPosition);
                    }

                    // A factory parameter bound to a call-site argument: the
                    // argument's rootedness in the caller's scope decides.
                    if (ParameterArguments?.TryGetValue(parameter, out var boundArgument) == true)
                        return IsArgumentRooted(boundArgument, modelBuilderOnly, visiting);


                    // A parameter bound by the supplying call site (a stored
                    // callback lambda scanned at Entity<T>(cb)) is rooted by
                    // construction — the call's rootedness was already checked.
                    if (ParameterEntities?.ContainsKey(parameter) == true)
                        return true;

                    // A lambda parameter is rooted only when the call that supplies
                    // it is itself rooted — new ModelBuilder().Entity<Order>(b => ...)
                    // gives b a builder of an unrelated model.
                    if (parameter.DeclaringSyntaxReferences.Length > 0 &&
                        parameter.DeclaringSyntaxReferences[0]
                            .GetSyntax(CancellationToken) is ParameterSyntax parameterSyntax &&
                        EnclosingLambda(parameterSyntax) is { } parameterLambda)
                    {
                        return visiting.Add(parameter) &&
                               IsLambdaParameterRooted(parameterLambda, modelBuilderOnly, visiting);
                    }

                    // A helper parameter bound to an unrooted builder argument
                    // (Configure(modelBuilder, new ModelBuilder())) is not part of
                    // this model regardless of its type.
                    if (UnrootedParameters?.Contains(parameter) == true)
                        return false;

                    return modelBuilderOnly
                        ? IsModelBuilderType(parameter.Type)
                        : IsEfBuilderType(parameter.Type);
                case ILocalSymbol local when visiting.Add(local):
                    var localReaching = FindReachingWriteEx(local, position);
                    if (localReaching.Write != null)
                        return IsWriteRooted(localReaching.Write, modelBuilderOnly, visiting,
                            localReaching.ResolutionPosition);

                    return false;
                case IMethodSymbol factory when visiting.Add(factory):
                    // A factory returning an EF builder (GetOrderBuilder(b))
                    // carries the provenance of its return expression.
                    return IsFactoryReturnRooted(factory, rootNode,
                        modelBuilderOnly, visiting);
                case INamedTypeSymbol:
                    // Builders.GetOrder(b): the walk reached the qualifier type —
                    // the invocation's member name is the factory method.
                    if (rootNode?.Parent is MemberAccessExpressionSyntax
                        { Parent: InvocationExpressionSyntax } qualifiedAccess &&
                        SemanticModel.GetSymbolInfo(qualifiedAccess.Name, CancellationToken)
                            .Symbol is IMethodSymbol qualifiedFactory &&
                        visiting.Add(qualifiedFactory))
                    {
                        return IsFactoryReturnRooted(qualifiedFactory, qualifiedAccess.Name,
                            modelBuilderOnly, visiting);
                    }

                    return false;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Whether a source-visible factory's return value is rooted: each
        /// return expression is analyzed in the callee's scope with the
        /// invocation's arguments substituted for the factory's parameters.
        /// An unresolvable return is treated as rooted — the factory may hand
        /// back the caller's builder through a shape we cannot trace.
        /// </summary>
        private bool IsFactoryReturnRooted(
            IMethodSymbol factory,
            SyntaxNode? rootNode,
            bool modelBuilderOnly,
            HashSet<ISymbol> visiting)
        {
            var returnType = factory.ReturnType as INamedTypeSymbol;
            if (returnType == null ||
                (modelBuilderOnly ? !IsModelBuilderType(returnType)
                                  : !IsEfBuilderType(returnType)))
            {
                return false;
            }

            // The call site supplies the factory's arguments; without it the
            // parameters cannot be bound. Qualified calls (this.GetOrder(b),
            // Builders.GetOrder(b)) reach here with the member NAME as the root.
            var callSite = rootNode?.Parent as InvocationExpressionSyntax ??
                (rootNode?.Parent as MemberAccessExpressionSyntax)?.Parent
                    as InvocationExpressionSyntax;
            if (callSite == null)
                return false;

            var parameters = factory.Parameters;
            var callArguments = callSite.ArgumentList.Arguments;

            foreach (var syntaxRef in factory.DeclaringSyntaxReferences)
            {
                var declaration = syntaxRef.GetSyntax(CancellationToken);
                // A factory declared in a referenced compilation has a syntax
                // tree this compilation cannot bind.
                if (!_compilationModel.Compilation.SyntaxTrees.Contains(
                        declaration.SyntaxTree))
                    continue;

                var calleeModel = declaration.SyntaxTree == SemanticModel.SyntaxTree
                    ? SemanticModel
                    : _compilationModel.Compilation.GetSemanticModel(declaration.SyntaxTree);

                // Only returns belonging to the factory itself — a nested
                // lambda or local function returns from its own body.
                var returns = declaration.DescendantNodes()
                    .OfType<ReturnStatementSyntax>()
                    .Where(r => r.Expression != null &&
                                ReferenceEquals(r.Ancestors().FirstOrDefault(a =>
                                    a is BaseMethodDeclarationSyntax or
                                        LocalFunctionStatementSyntax or
                                        AnonymousFunctionExpressionSyntax),
                                    declaration))
                    .Select(r => r.Expression!)
                    .Concat(declaration is MethodDeclarationSyntax
                        { ExpressionBody.Expression: { } body }
                        ? new[] { body }
                        : System.Array.Empty<ExpressionSyntax>())
                    .ToList();

                if (returns.Count == 0)
                    continue;

                // Bind each factory parameter to its call-site argument; the
                // argument's rootedness is evaluated in THIS scope (the
                // caller's) when the parameter's provenance is queried.
                var bindings = new Dictionary<ISymbol, ExpressionSyntax>(
                    SymbolEqualityComparer.Default);
                for (var i = 0; i < parameters.Length; i++)
                {
                    var named = callArguments.FirstOrDefault(a =>
                        a.NameColon?.Name.Identifier.Text == parameters[i].Name);
                    var argument = named?.Expression ??
                        (i < callArguments.Count && callArguments[i].NameColon == null
                            ? callArguments[i].Expression
                            : null);
                    if (argument != null)
                        bindings[parameters[i]] = argument;
                }

                var calleeLocals = new BuilderLocals(declaration, _compilationModel,
                    DefaultContext, _scan, calleeModel, CancellationToken,
                    dispatchType: DispatchType, enclosingLocals: this,
                    enclosingCallSite: callSite.SpanStart,
                    parameterArguments: bindings);

                foreach (var returnExpression in returns)
                {
                    // A factory that constructs a fresh builder returns a
                    // builder of an unrelated model — provably unrooted.
                    if (returnExpression is ObjectCreationExpressionSyntax or
                        ImplicitObjectCreationExpressionSyntax)
                        continue;

                    if (calleeLocals.IsWriteRooted(returnExpression, modelBuilderOnly,
                            visiting, returnExpression.SpanStart))
                        return true;

                    // An unresolvable return may hand back the caller's
                    // builder through a shape we cannot trace — treat it as
                    // rooted rather than warn.
                    if (ExtractRootIdentifier(returnExpression) == null)
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a factory-call argument is rooted, evaluated in the caller's
        /// scope (the enclosing locals when this scope is a factory body).
        /// </summary>
        private bool IsArgumentRooted(
            ExpressionSyntax argument,
            bool modelBuilderOnly,
            HashSet<ISymbol> visiting)
        {
            var evaluator = EnclosingLocals ?? this;
            var root = ExtractRootIdentifier(argument);
            if (root == null)
                return false;

            var symbol = evaluator.SemanticModel.GetSymbolInfo(root, evaluator.CancellationToken)
                .Symbol;
            // Resolve the argument against the state BEFORE the enclosing
            // assignment: in modelBuilder = Identity(modelBuilder) the
            // assignment is recorded at the RHS start, so resolving at the
            // argument's own position sees the assignment being evaluated as
            // already-reaching and re-enters the same factory forever.
            var position = argument.SpanStart - 1;
            foreach (var ancestor in argument.Ancestors())
            {
                if (ancestor is AssignmentExpressionSyntax enclosing &&
                    enclosing.Right.Span.Contains(argument.Span))
                {
                    position = enclosing.Right.SpanStart;
                    break;
                }

                if (ancestor is StatementSyntax or MemberDeclarationSyntax)
                    break;
            }

            return evaluator.IsRooted(symbol, position, modelBuilderOnly,
                visiting, root);
        }


        private bool IsWriteRooted(
            ExpressionSyntax write,
            bool modelBuilderOnly,
            HashSet<ISymbol> visiting,
            int resolutionPosition = -1)
        {
            // Transparent wrappers carry no provenance: (b.Entity<Order>()) and
            // b.Entity<Order>()! resolve to the same write.
            while (true)
            {
                if (write is ParenthesizedExpressionSyntax parenthesized)
                {
                    write = parenthesized.Expression;
                    continue;
                }

                if (write is PostfixUnaryExpressionSyntax
                    { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppression)
                {
                    write = suppression.Operand;
                    continue;
                }

                // (PropertyBuilder)b.Entity<Order>().Property(...) — a reference
                // cast preserves the write's provenance.
                if (write is CastExpressionSyntax cast)
                {
                    write = cast.Expression;
                    continue;
                }

                break;
            }

            if (write is IdentifierNameSyntax identifier)
            {
                // Resolve the aliased symbol at the CAPTURE position, not the
                // use site: a reassignment between capture and use must not
                // retarget the builder this local already holds.
                var target = SemanticModel.GetSymbolInfo(identifier, CancellationToken).Symbol;
                // Self-assignment (p = p.IsRequired()): the RHS reference is not a
                // cycle — resolve the earlier reaching write. Methods keep their
                // guard so recursive factories cannot re-enter.
                if (target is ILocalSymbol or IParameterSymbol &&
                    visiting.Contains(target))
                    visiting.Remove(target);

                return IsRooted(target,
                    resolutionPosition >= 0 ? resolutionPosition : write.SpanStart,
                    modelBuilderOnly, visiting);
            }

            if (write is MemberAccessExpressionSyntax metadataWrite &&
                metadataWrite.Name.Identifier.Text == "Metadata")
            {
                // var p = builder.Property(o => o.Price).Metadata — the alias holds
                // the property's metadata; provenance follows the builder chain.
                write = metadataWrite.Expression;
            }

            if (write is InvocationExpressionSyntax call)
            {
                // For the model-builder check, only fluent calls that return
                // the same ModelBuilder preserve provenance
                // (modelBuilder.HasDefaultSchema("sales")).
                if (modelBuilderOnly &&
                    !IsModelBuilderType(
                        SemanticModel.GetTypeInfo(call, CancellationToken).Type))
                {
                    return false;
                }

                var callRoot = ExtractRootIdentifier(call);
                if (callRoot != null)
                {
                    var rootSymbol = SemanticModel.GetSymbolInfo(callRoot, CancellationToken).Symbol;
                    // Self-assignment (p = p.IsRequired()): resolve the earlier
                    // reaching write, not a cycle. Methods keep their guard —
                    // a recursive factory must not re-enter IsFactoryReturnRooted.
                    if (rootSymbol is ILocalSymbol or IParameterSymbol &&
                        visiting.Contains(rootSymbol))
                        visiting.Remove(rootSymbol);

                    return IsRooted(rootSymbol,
                        resolutionPosition >= 0 ? resolutionPosition : write.SpanStart,
                        modelBuilderOnly, visiting, callRoot);
                }
            }

            return false;
        }

        private bool IsLambdaParameterRooted(
            AnonymousFunctionExpressionSyntax lambda,
            bool modelBuilderOnly,
            HashSet<ISymbol> visiting)
        {
            // The lambda may be passed inline (Entity<Order>(b => ...)) or stored in
            // a local that is later passed (var cb = b => ...; Entity<Order>(cb)).
            ExpressionSyntax? supplied = lambda;
            while (supplied?.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator })
            {
                if (SemanticModel.GetDeclaredSymbol(declarator, CancellationToken) is not { } heldLocal)
                    return false;

                supplied = FindLambdaUse(heldLocal);
            }

            if (supplied?.Parent is not ArgumentSyntax argument ||
                argument.Parent is not ArgumentListSyntax argumentList ||
                argumentList.Parent is not InvocationExpressionSyntax call)
            {
                return false;
            }

            var root = ExtractRootIdentifier(call);
            if (root == null)
                return false;

            var symbol = SemanticModel.GetSymbolInfo(root, CancellationToken).Symbol;
            return IsRooted(symbol, call.SpanStart, modelBuilderOnly, visiting);
        }

        internal ExpressionSyntax? FindLambdaUse(ISymbol heldLocal)
        {
            foreach (var identifier in _scope.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (identifier.Parent is not ArgumentSyntax)
                    continue;

                if (SymbolEqualityComparer.Default.Equals(
                        SemanticModel.GetSymbolInfo(identifier, CancellationToken).Symbol, heldLocal))
                    return identifier;
            }

            return null;
        }

        private static AnonymousFunctionExpressionSyntax? EnclosingLambda(ParameterSyntax parameter)
        {
            return parameter.Parent switch
            {
                // b => ... — the parameter's parent is the lambda itself.
                LambdaExpressionSyntax simple => simple,
                // (b) => ... — the parameter sits in the lambda's parameter list.
                ParameterListSyntax { Parent: LambdaExpressionSyntax parenthesized } => parenthesized,
                // delegate (b) { ... } — anonymous methods bind the same way.
                ParameterListSyntax { Parent: AnonymousMethodExpressionSyntax anonymous } => anonymous,
                _ => null
            };
        }
        private static bool IsEfCoreNamespace(INamespaceSymbol? ns)
        {
            var name = ns?.ToString();
            return name == "Microsoft.EntityFrameworkCore" ||
                   (name != null && name.StartsWith("Microsoft.EntityFrameworkCore.",
                       System.StringComparison.Ordinal));
        }

        internal static bool IsModelBuilderType(ITypeSymbol? type)
        {
            var current = type as INamedTypeSymbol;
            while (current != null)
            {
                if (current.Name is "ModelBuilder" or "ModelConfigurationBuilder" &&
                    IsEfCoreNamespace(current.ContainingNamespace))
                    return true;

                current = current.BaseType;
            }

            return false;
        }

        private static bool IsEfBuilderType(ITypeSymbol? type)
        {
            var current = type as INamedTypeSymbol;
            while (current != null)
            {
                // EF Core builders live in Microsoft.EntityFrameworkCore and
                // Microsoft.EntityFrameworkCore.Metadata.Builders.
                if (current.Name.EndsWith("Builder", System.StringComparison.Ordinal) &&
                    IsEfCoreNamespace(current.ContainingNamespace))
                    return true;

                current = current.BaseType;
            }

            return false;
        }

        /// <summary>
        /// Resolves a local to the builder it holds at <paramref name="position"/>.
        /// </summary>
        public LocalResolution ResolveLocal(ISymbol symbol, int position)
        {
            return ResolveLocal(symbol, position, new HashSet<ISymbol>(SymbolEqualityComparer.Default));
        }


        private LocalResolution ResolveLocal(ISymbol symbol, int position, HashSet<ISymbol> visiting)
        {
            if (symbol is not ILocalSymbol local || !visiting.Add(local))
                return LocalResolution.NotTracked;

            var (write, resolutionPosition) = FindReachingWriteEx(local, position);
            if (write == null)
                return LocalResolution.NotTracked;

            // Transparent wrappers carry no target: (b.Entity<Order>().Property(...))
            // and ...! resolve to the same write.
            while (true)
            {
                if (write is ParenthesizedExpressionSyntax parenthesized)
                {
                    write = parenthesized.Expression;
                    continue;
                }

                if (write is PostfixUnaryExpressionSyntax
                    { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppression)
                {
                    write = suppression.Operand;
                    continue;
                }

                // var p = (PropertyBuilder)b.Entity<Order>().Property(...) — a
                // reference cast preserves the write's target.
                if (write is CastExpressionSyntax cast)
                {
                    write = cast.Expression;
                    continue;
                }

                break;
            }

            // var other = someLocal — follow the chain.
            if (write is IdentifierNameSyntax identifier)
            {
                var target = SemanticModel.GetSymbolInfo(identifier, CancellationToken).Symbol;
                if (target is ILocalSymbol)
                    return ResolveLocal(target, resolutionPosition, visiting);

                // var target = order — a helper parameter bound to an entity
                // builder keeps its context through the alias.
                if (target is IParameterSymbol parameter &&
                    ParameterEntities != null &&
                    ParameterEntities.TryGetValue(parameter, out var bound))
                {
                    if (bound.IsOwned)
                    {
                        return new LocalResolution
                        {
                            Kind = LocalKind.Owned,
                            OwnedOwner = bound.OwnedOwner,
                            OwnedNavigation = bound.OwnedNavigation,
                            IsShared = bound.IsShared
                        };
                    }

                    if (bound.ConventionTarget != GlobalConventionTarget.None)
                    {
                        return new LocalResolution
                        {
                            Kind = LocalKind.Convention,
                            ConventionTarget = bound.ConventionTarget
                        };
                    }

                    return new LocalResolution
                    {
                        Kind = LocalKind.Entity,
                        EntityType = bound.EntityType,
                        IsShared = bound.IsShared
                    };
                }

                return LocalResolution.NotTracked;
            }

            // var p = builder.Property(o => o.Price).Metadata — the alias holds the
            // property's metadata; resolve through the builder chain.
            if (write is MemberAccessExpressionSyntax metadataAlias &&
                metadataAlias.Name.Identifier.Text == "Metadata")
            {
                write = metadataAlias.Expression;
            }

            if (write is not InvocationExpressionSyntax initializer)
                return LocalResolution.NotTracked;

            // var decimals = cb.Properties<decimal>() — a convention builder local.
            var propertiesCall = FindCallInReceiverChain(initializer, "Properties");
            if (propertiesCall != null)
            {
                var target = GetPropertiesConventionTarget(propertiesCall, this, CancellationToken,
                    out _);
                return target == GlobalConventionTarget.None
                    ? LocalResolution.Unknown
                    : new LocalResolution
                    {
                        Kind = LocalKind.Convention,
                        ConventionTarget = target
                    };
            }

            var propertyCall = FindCallInReceiverChain(initializer, "Property") ??
                               FindCallInReceiverChain(initializer, "FindProperty");
            if (propertyCall != null)
            {
                var propertyName = ExtractPropertyName(propertyCall, SemanticModel, CancellationToken, this);
                if (propertyName == null)
                    return LocalResolution.Unknown;

                var context = ResolvePropertyContext(propertyCall, this, CancellationToken);
                return new LocalResolution
                {
                    Kind = LocalKind.Property,
                    Context = context,
                    PropertyName = propertyName
                };
            }

            var ownsCall = FindCallInReceiverChain(initializer, "OwnsOne")
                ?? FindCallInReceiverChain(initializer, "OwnsMany");
            if (ownsCall != null)
            {
                // The callback overload returns the owner's entity builder, not an
                // owned-navigation builder.
                var owner = ResolveOwnerEntity(ownsCall, this, CancellationToken);
                if (IsCallbackOverload(ownsCall, SemanticModel, CancellationToken))
                {
                    return new LocalResolution
                    {
                        Kind = LocalKind.Entity,
                        EntityType = owner.Type,
                        IsShared = owner.IsShared
                    };
                }

                return new LocalResolution
                {
                    Kind = LocalKind.Owned,
                    OwnedOwner = owner.Type,
                    OwnedNavigation = ExtractNavigationName(ownsCall, SemanticModel, CancellationToken),
                    IsShared = owner.IsShared
                };
            }

            // var order = GetOrder(b) — a factory returning an entity builder
            // carries the returned builder's target.
            if (ExtractRootIdentifier(initializer) is { } factoryRoot &&
                SemanticModel.GetSymbolInfo(factoryRoot, CancellationToken).Symbol
                    is IMethodSymbol localFactory &&
                ResolveFactoryReturnContext(localFactory, initializer, this,
                    CancellationToken) is { } factoryContext)
            {
                if (factoryContext.IsOwned)
                {
                    return new LocalResolution
                    {
                        Kind = LocalKind.Owned,
                        OwnedOwner = factoryContext.OwnedOwner,
                        OwnedNavigation = factoryContext.OwnedNavigation,
                        IsShared = factoryContext.IsShared
                    };
                }

                if (factoryContext.EntityType != null)
                {
                    return new LocalResolution
                    {
                        Kind = LocalKind.Entity,
                        EntityType = factoryContext.EntityType,
                        IsShared = factoryContext.IsShared
                    };
                }
            }


            var entityCall = FindCallInReceiverChain(initializer, "Entity");
            if (entityCall != null)
            {
                // Entity<T>(Action<EntityTypeBuilder<T>>) returns the same
                // ModelBuilder, not an entity builder: the local aliases the
                // model builder, so calls through it target whatever entity
                // each chained call names.
                if (IsModelBuilderType(
                        SemanticModel.GetTypeInfo(initializer, CancellationToken).Type))
                {
                    return new LocalResolution { Kind = LocalKind.ModelBuilder };
                }

                var target = ResolveEntityTypeArgument(entityCall, _compilationModel,
                    SemanticModel, CancellationToken, this);
                return new LocalResolution
                {
                    Kind = LocalKind.Entity,
                    EntityType = target.Type,
                    IsShared = target.IsShared
                };
            }

            // var q = p.IsRequired() — a fluent call that returns the same builder
            // preserves the receiver's tracked target.
            if (initializer.Expression is MemberAccessExpressionSyntax fluentAccess &&
                fluentAccess.Expression is IdentifierNameSyntax fluentRoot &&
                IsBuilderPreservingFluent(initializer, fluentAccess.Name.Identifier.Text))
            {
                var target = SemanticModel.GetSymbolInfo(fluentRoot, CancellationToken).Symbol;
                if (target is ILocalSymbol)
                {
                    // Self-assignment (p = p.IsRequired()): resolve the earlier
                    // reaching write, not a cycle.
                    visiting.Remove(target);
                    return ResolveLocal(target,
                        resolutionPosition >= 0 ? resolutionPosition : fluentRoot.SpanStart,
                        visiting);
                }
            }

            return LocalResolution.NotTracked;
        }

        /// <summary>
        /// Whether a call returns an EF builder without changing the tracked target:
        /// fluent methods like IsRequired/HasMaxLength return the receiver's builder.
        /// </summary>
        private bool IsBuilderPreservingFluent(InvocationExpressionSyntax invocation, string methodName)
        {
            // Target-changing calls are handled before this point.
            if (methodName is "Property" or "OwnsOne" or "OwnsMany" or "Entity" or "Properties" or "Ignore")
                return false;

            var returnType = SemanticModel.GetTypeInfo(invocation, CancellationToken).Type;
            return IsEfBuilderType(returnType);
        }
    }

    private static PropertyContext? ToPropertyContext(LocalResolution resolution)
    {
        return resolution.Kind switch
        {
            LocalKind.Entity => new PropertyContext
            {
                EntityType = resolution.EntityType,
                IsShared = resolution.IsShared
            },
            LocalKind.Owned => new PropertyContext
            {
                OwnedOwner = resolution.OwnedOwner,
                OwnedNavigation = resolution.OwnedNavigation,
                IsShared = resolution.IsShared
            },
            LocalKind.Property => resolution.Context,
            LocalKind.Unknown => new PropertyContext(),
            _ => null
        };
    }

    private static PropertyContext ResolvePropertyContext(
        InvocationExpressionSyntax propertyCall,
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        // Target-changing calls in the receiver chain win over the root local:
        // order.OwnsOne(o => o.Total).Property(m => m.Amount) configures the owned
        // Money.Amount even though the chain is rooted at an Order builder.
        var chainOwns = FindCallInReceiverChain(propertyCall, "OwnsOne")
            ?? FindCallInReceiverChain(propertyCall, "OwnsMany");
        if (chainOwns != null)
            return ResolveOwnedContext(chainOwns, propertyCall, locals, cancellationToken);

        // A known builder local or mapped helper parameter wins over enclosing
        // callbacks: inside OwnsOne(o => o.Total, b => order.Property(...)...) the
        // call on the captured `order` local still configures the owner entity.
        var root = ExtractRootIdentifier(propertyCall);
        if (root != null &&
            locals.SemanticModel.GetSymbolInfo(root, cancellationToken).Symbol is { } rootSymbol)
        {
            if (rootSymbol is IParameterSymbol parameter)
            {
                // A reassigned parameter (order = invoice) resolves through its
                // reaching write before the original argument binding.
                if (locals.FindReachingWrite(parameter, propertyCall.SpanStart) is
                    { } parameterWrite)
                {
                    var writeRoot = ExtractRootIdentifier(parameterWrite);
                    if (writeRoot != null &&
                        locals.SemanticModel.GetSymbolInfo(writeRoot, cancellationToken)
                            .Symbol is { } writeSymbol &&
                        !SymbolEqualityComparer.Default.Equals(writeSymbol, parameter))
                    {
                        if (writeSymbol is IParameterSymbol writeParameter &&
                            locals.ParameterEntities?.TryGetValue(writeParameter,
                                out var writeTarget) == true)
                        {
                            return writeTarget;
                        }

                        var writeResolution = locals.ResolveLocal(writeSymbol,
                            parameterWrite.SpanStart);
                        var writeContext = ToPropertyContext(writeResolution);
                        if (writeContext != null)
                            return writeContext;
                    }

                    return new PropertyContext();
                }

                if (locals.ParameterEntities?.TryGetValue(parameter,
                        out var parameterTarget) == true)
                {
                    return parameterTarget;
                }
            }

            // A lambda parameter resolves to the context of the call that supplies
            // it: inside Entity<Order>(order => order.OwnsOne(o => o.A,
            // owned => order.Property(...))) the captured `order` parameter still
            // configures Order, not the owned type.
            if (rootSymbol is IParameterSymbol lambdaParameter &&
                ResolveLambdaParameterContext(lambdaParameter, locals, cancellationToken)
                    is { } lambdaContext)
            {
                return lambdaContext;
            }

            // A factory returning an entity builder (GetOrder(b) =>
            // b.Entity<Order>()) carries the returned builder's target.
            if (rootSymbol is IMethodSymbol factory &&
                ResolveFactoryReturnContext(factory, propertyCall, locals,
                    cancellationToken) is { } factoryContext)
            {
                return factoryContext;
            }

            // Builders.GetOrder(b).Property(...): the walk reached the qualifier
            // type — the invocation's member name is the factory method.
            if (rootSymbol is INamedTypeSymbol &&
                root.Parent is MemberAccessExpressionSyntax
                { Parent: InvocationExpressionSyntax } qualifiedAccess &&
                locals.SemanticModel.GetSymbolInfo(qualifiedAccess.Name, cancellationToken)
                    .Symbol is IMethodSymbol qualifiedFactory &&
                ResolveFactoryReturnContext(qualifiedFactory, propertyCall, locals,
                    cancellationToken) is { } qualifiedContext)
            {
                return qualifiedContext;
            }

            var resolution = locals.ResolveLocal(rootSymbol!, propertyCall.SpanStart);
            var resolved = ToPropertyContext(resolution);
            if (resolved != null)
                return resolved;
        }

        // modelBuilder.Entity<T>().Property(...) chains name the entity directly.
        // The receiver chain wins over an enclosing OwnsOne lambda: inside
        // OwnsOne(o => o.Total, b => modelBuilder.Entity<Invoice>().Property(...))
        // the explicit Entity call still configures Invoice.
        var entityCall = FindCallInReceiverChain(propertyCall, "Entity");
        if (entityCall != null)
        {
            var target = ResolveEntityTypeArgument(entityCall, locals.CompilationModel,
                locals.SemanticModel, cancellationToken, locals);
            return new PropertyContext { EntityType = target.Type, IsShared = target.IsShared };
        }

        // modelBuilder.Model.FindEntityType(typeof(Order)).FindProperty("Price")
        // scopes metadata setters to that entity.
        var findEntityCall = FindCallInReceiverChain(propertyCall, "FindEntityType");
        if (findEntityCall != null)
        {
            var target = ResolveEntityTypeArgument(findEntityCall, locals.CompilationModel,
                locals.SemanticModel, cancellationToken, locals);
            return new PropertyContext { EntityType = target.Type, IsShared = target.IsShared };
        }

        // Inside an OwnsOne/OwnsMany configuration lambda the builder targets the owned type.
        var enclosingOwns = FindEnclosingOwnsCall(propertyCall);
        if (enclosingOwns != null)
            return ResolveOwnedContext(enclosingOwns, propertyCall, locals, cancellationToken);

        // modelBuilder.Entity<T>(b => b.Property(...)): the callback parameter targets T.
        var enclosingEntityCall = FindEnclosingEntityCall(propertyCall);
        if (enclosingEntityCall != null)
        {
            var target = ResolveEntityTypeArgument(enclosingEntityCall, locals.CompilationModel,
                locals.SemanticModel, cancellationToken, locals);
            return new PropertyContext { EntityType = target.Type, IsShared = target.IsShared };
        }

        // Inside IEntityTypeConfiguration<T>.Configure the builder targets T; inside
        // a helper or callback it targets whatever context the caller supplied.
        return locals.DefaultContext;
    }

    /// <summary>
    /// The context a lambda parameter's builder targets, derived from the call
    /// that supplies the lambda: Entity&lt;T&gt;(b => ...) binds T, and
    /// OwnsOne(nav, b => ...) binds the owned navigation.
    /// </summary>
    private static PropertyContext? ResolveLambdaParameterContext(
        IParameterSymbol parameter,
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        if (parameter.DeclaringSyntaxReferences.Length == 0 ||
            parameter.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken)
                is not ParameterSyntax parameterSyntax ||
            parameterSyntax.Parent is not { } parameterParent)
        {
            return null;
        }

        // b => ... binds directly; (b) => ... and delegate (b) { ... } bind
        // through the parameter list.
        var lambda = parameterParent as AnonymousFunctionExpressionSyntax
            ?? (parameterParent as ParameterListSyntax)?.Parent as AnonymousFunctionExpressionSyntax;

        // The lambda may be stored in a local first: var cb = b => ...;
        // Entity<Order>(cb). Follow the local to the call that supplies it.
        ExpressionSyntax? supplied = lambda;
        while (supplied?.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator })
        {
            if (locals.SemanticModel.GetDeclaredSymbol(declarator, cancellationToken) is not { } heldLocal)
                return null;

            supplied = locals.FindLambdaUse(heldLocal);
        }

        if (supplied?.Parent is not ArgumentSyntax argument ||
            argument.Parent is not ArgumentListSyntax argumentList ||
            argumentList.Parent is not InvocationExpressionSyntax call ||
            call.Expression is not MemberAccessExpressionSyntax memberAccess)
        {
            return null;
        }

        switch (memberAccess.Name.Identifier.Text)
        {
            case "Entity":
                var target = ResolveEntityTypeArgument(call, locals.CompilationModel,
                    locals.SemanticModel, cancellationToken, locals);
                return new PropertyContext { EntityType = target.Type, IsShared = target.IsShared };
            case "OwnsOne":
            case "OwnsMany":
                // A nested OwnsOne inside another OwnsOne lambda targets the
                // intermediate owned type, which we cannot resolve syntactically.
                // Check the supplying call, not the lambda: the lambda's own
                // enclosing OwnsOne IS the supplying call.
                if (FindEnclosingOwnsCall(call) != null)
                    return new PropertyContext();

                var owner = ResolveOwnerEntity(call, locals, cancellationToken);
                var navigation = ExtractNavigationName(call, locals.SemanticModel, cancellationToken);
                return new PropertyContext
                {
                    OwnedOwner = owner.Type,
                    OwnedNavigation = navigation,
                    IsShared = owner.IsShared
                };
            default:
                return null;
        }
    }

    /// <summary>
    /// The context a builder argument carries into a helper call: an owned-
    /// navigation builder parameter resolves to its owned context, an entity-
    /// builder lambda parameter to its entity, a tracked local to its write.
    /// </summary>
    private static PropertyContext? ResolveArgumentBuilderContext(
        ExpressionSyntax expression,
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        // An inline builder expression (ConfigureMoney(b.Entity<Order>()
        //     .OwnsOne(o => o.Total))) carries its own context before the root.
        if (expression is InvocationExpressionSyntax call)
        {
            var ownsCall = FindCallInReceiverChain(call, "OwnsOne")
                ?? FindCallInReceiverChain(call, "OwnsMany");
            if (ownsCall != null)
                return ResolveOwnedContext(ownsCall, ownsCall, locals, cancellationToken);

            var entityCall = FindCallInReceiverChain(call, "Entity");
            if (entityCall != null)
            {
                var target = ResolveEntityTypeArgument(entityCall, locals.CompilationModel,
                    locals.SemanticModel, cancellationToken);
                return new PropertyContext { EntityType = target.Type, IsShared = target.IsShared };
            }
        }

        var root = ExtractRootIdentifier(expression);
        if (root == null)
            return null;

        var symbol = locals.SemanticModel.GetSymbolInfo(root, cancellationToken).Symbol;
        if (symbol is IParameterSymbol parameter)
            return ResolveLambdaParameterContext(parameter, locals, cancellationToken);

        // A local holding an owned-navigation builder (var total = Entity<Order>()
        //     .OwnsOne(o => o.Total); ConfigureMoney(total)) carries its owned
        // context into the helper.
        if (symbol is ILocalSymbol local &&
            locals.ResolveLocal(local, expression.SpanStart) is { } resolution)
        {
            if (resolution.Kind == LocalKind.Owned)
            {
                return new PropertyContext
                {
                    OwnedOwner = resolution.OwnedOwner,
                    OwnedNavigation = resolution.OwnedNavigation,
                    IsShared = resolution.IsShared
                };
            }

            if (resolution.Kind == LocalKind.Entity && resolution.EntityType != null)
                return new PropertyContext { EntityType = resolution.EntityType, IsShared = resolution.IsShared };
        }

        return null;
    }

    private static PropertyContext ResolveOwnedContext(
        InvocationExpressionSyntax ownsCall,
        InvocationExpressionSyntax propertyCall,
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        // The callback overloads return the OWNER's builder:
        //   Entity<Order>().OwnsOne(o => o.Total, b => { }).Property(o => o.Price)
        // configures Order.Price, not an owned property. Inside the callback the
        // parameter still targets the owned type.
        if (IsCallbackOverload(ownsCall, locals.SemanticModel, cancellationToken) &&
            FindEnclosingOwnsCall(propertyCall) == null)
        {
            var callbackOwner = ResolveOwnerEntity(ownsCall, locals, cancellationToken);
            return new PropertyContext
            {
                EntityType = callbackOwner.Type,
                IsShared = callbackOwner.IsShared
            };
        }

        var navigation = ExtractNavigationName(ownsCall, locals.SemanticModel, cancellationToken);

        // A nested fluent chain (OwnsOne(o => o.A).OwnsOne(a => a.B)) targets the
        // intermediate owned type, which we cannot resolve syntactically.
        // Recording the root owner would mis-key the configuration; stay
        // ambiguous instead.
        if (ownsCall.Expression is MemberAccessExpressionSyntax
            { Expression: InvocationExpressionSyntax innerCall } &&
            innerCall.Expression is MemberAccessExpressionSyntax innerAccess &&
            innerAccess.Name.Identifier.Text is "OwnsOne" or "OwnsMany")
            return new PropertyContext();

        // A nested OwnsOne inside another OwnsOne lambda targets the intermediate
        // owned type, which we cannot resolve syntactically. Recording the root
        // owner would mis-key the configuration; stay ambiguous instead.
        if (FindEnclosingOwnsCall(ownsCall) != null)
            return new PropertyContext();

        var owner = ResolveOwnerEntity(ownsCall, locals, cancellationToken);
        if (navigation != null && owner.Type != null)
        {
            return new PropertyContext
            {
                OwnedOwner = owner.Type,
                OwnedNavigation = navigation,
                IsShared = owner.IsShared
            };
        }

        return new PropertyContext();
    }

    /// <summary>
    /// The entity context a source-visible factory's return value targets:
    /// GetOrder(b) =&gt; b.Entity&lt;Order&gt;() returns an Order builder, so
    /// GetOrder(b).Property(...) configures Order. Returns null when no return
    /// expression resolves to a named target.
    /// </summary>
    private static PropertyContext? ResolveFactoryReturnContext(
        IMethodSymbol factory,
        InvocationExpressionSyntax callSite,
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        var callArguments = callSite.ArgumentList?.Arguments;
        var parameters = factory.Parameters;

        // A generic factory (GetBuilder<T>(b) returning b.Entity<T>()) resolves
        // its type parameters through the constructed call's type arguments.
        Dictionary<ITypeParameterSymbol, ITypeSymbol>? typeSubstitutions = null;
        if (factory is { IsGenericMethod: true } &&
            factory.TypeParameters.Length == factory.TypeArguments.Length)
        {
            typeSubstitutions = new Dictionary<ITypeParameterSymbol, ITypeSymbol>(
                SymbolEqualityComparer.Default);
            for (var i = 0; i < factory.TypeParameters.Length; i++)
            {
                var typeArgument = factory.TypeArguments[i];
                var hops = 0;
                while (typeArgument is ITypeParameterSymbol parameter &&
                       locals.TypeSubstitutions != null &&
                       locals.TypeSubstitutions.TryGetValue(
                           parameter.OriginalDefinition, out var outer) &&
                       hops++ < 8)
                {
                    typeArgument = outer;
                }

                typeSubstitutions[factory.TypeParameters[i]] = typeArgument;
            }
        }

        // Bind each factory parameter to its call-site argument so a returned
        // b.Entity<T>() sees the caller's builder argument.
        Dictionary<ISymbol, ExpressionSyntax>? bindings = null;
        if (callArguments != null)
        {
            bindings = new Dictionary<ISymbol, ExpressionSyntax>(
                SymbolEqualityComparer.Default);
            for (var i = 0; i < parameters.Length; i++)
            {
                var named = callArguments.Value.FirstOrDefault(a =>
                    a.NameColon?.Name.Identifier.Text == parameters[i].Name);
                var argument = named?.Expression ??
                    (i < callArguments.Value.Count &&
                     callArguments.Value[i].NameColon == null
                        ? callArguments.Value[i].Expression
                        : null);
                if (argument != null)
                    bindings[parameters[i]] = argument;
            }
        }

        foreach (var syntaxRef in factory.DeclaringSyntaxReferences)
        {
            var declaration = syntaxRef.GetSyntax(cancellationToken);
            if (!locals.CompilationModel.Compilation.SyntaxTrees.Contains(
                    declaration.SyntaxTree))
                continue;

            var calleeModel = declaration.SyntaxTree == locals.SemanticModel.SyntaxTree
                ? locals.SemanticModel
                : locals.CompilationModel.Compilation.GetSemanticModel(declaration.SyntaxTree);

            var calleeLocals = new BuilderLocals(declaration, locals.CompilationModel,
                locals.DefaultContext, locals.Scan, calleeModel, cancellationToken,
                dispatchType: locals.DispatchType, enclosingLocals: locals,
                enclosingCallSite: callSite.SpanStart,
                typeSubstitutions: typeSubstitutions,
                parameterArguments: bindings);

            var returns = declaration.DescendantNodes()
                .OfType<ReturnStatementSyntax>()
                .Where(r => r.Expression != null &&
                            ReferenceEquals(r.Ancestors().FirstOrDefault(a =>
                                a is BaseMethodDeclarationSyntax or
                                    LocalFunctionStatementSyntax or
                                    AnonymousFunctionExpressionSyntax),
                                declaration))
                .Select(r => r.Expression!)
                .Concat(declaration is MethodDeclarationSyntax
                    { ExpressionBody.Expression: { } body }
                    ? new[] { body }
                    : System.Array.Empty<ExpressionSyntax>());

            foreach (var returnExpression in returns)
            {
                if (returnExpression is not InvocationExpressionSyntax returnedCall)
                    continue;

                var ownsCall = FindCallInReceiverChain(returnedCall, "OwnsOne")
                    ?? FindCallInReceiverChain(returnedCall, "OwnsMany");
                if (ownsCall != null)
                {
                    var navigation = ExtractNavigationName(ownsCall, calleeModel,
                        cancellationToken);
                    var ownerCall = FindCallInReceiverChain(ownsCall, "Entity");
                    if (navigation != null && ownerCall != null)
                    {
                        var owner = ResolveEntityTypeArgument(ownerCall,
                            locals.CompilationModel, calleeModel, cancellationToken,
                            calleeLocals);
                        if (owner.Type != null)
                        {
                            return new PropertyContext
                            {
                                OwnedOwner = owner.Type,
                                OwnedNavigation = navigation,
                                IsShared = owner.IsShared
                            };
                        }
                    }

                    continue;
                }

                var entityCall = FindCallInReceiverChain(returnedCall, "Entity") ??
                                 FindCallInReceiverChain(returnedCall, "FindEntityType");
                if (entityCall != null)
                {
                    var target = ResolveEntityTypeArgument(entityCall,
                        locals.CompilationModel, calleeModel, cancellationToken,
                        calleeLocals);
                    if (target.Type != null)
                    {
                        return new PropertyContext
                        {
                            EntityType = target.Type,
                            IsShared = target.IsShared
                        };
                    }
                }
            }
        }

        return null;
    }

    private static InvocationExpressionSyntax? FindEnclosingEntityCall(SyntaxNode node)
    {
        var current = node.Parent;
        while (current != null)
        {
            if (current is LambdaExpressionSyntax lambda &&
                lambda.Parent is ArgumentSyntax argument &&
                argument.Parent is ArgumentListSyntax argumentList &&
                argumentList.Parent is InvocationExpressionSyntax entityCall &&
                entityCall.Expression is MemberAccessExpressionSyntax entityAccess &&
                entityAccess.Name.Identifier.Text == "Entity")
            {
                return entityCall;
            }

            current = current.Parent;
        }

        return null;
    }

    private static EntityTarget ResolveOwnerEntity(
        InvocationExpressionSyntax ownsCall,
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        var entityCall = FindCallInReceiverChain(ownsCall, "Entity");
        if (entityCall != null)
            return ResolveEntityTypeArgument(entityCall, locals.CompilationModel,
                locals.SemanticModel, cancellationToken, locals);

        var root = ExtractRootIdentifier(ownsCall);
        if (root != null &&
            locals.SemanticModel.GetSymbolInfo(root, cancellationToken).Symbol is { } rootSymbol)
        {
            if (rootSymbol is IParameterSymbol parameter &&
                locals.ParameterEntities?.TryGetValue(parameter, out var parameterTarget) == true)
            {
                // An owned-builder parameter owns nested navigations we cannot
                // name; stay ambiguous rather than misattributing to its owner.
                return parameterTarget.IsOwned
                    ? new EntityTarget(null)
                    : new EntityTarget(parameterTarget.EntityType, parameterTarget.IsShared);
            }

            var resolution = locals.ResolveLocal(rootSymbol, ownsCall.SpanStart);
            if (resolution.Kind == LocalKind.Entity)
                return new EntityTarget(resolution.EntityType, resolution.IsShared);
        }

        // modelBuilder.Entity<Order>(b => b.OwnsOne(o => o.Total)): the callback
        // parameter's owner is the enclosing Entity<Order> call.
        var enclosingEntityCall = FindEnclosingEntityCall(ownsCall);
        if (enclosingEntityCall != null)
            return ResolveEntityTypeArgument(enclosingEntityCall, locals.CompilationModel,
                locals.SemanticModel, cancellationToken, locals);

        return new EntityTarget(locals.DefaultContext.EntityType, locals.DefaultContext.IsShared);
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
        BuilderLocals locals,
        CancellationToken cancellationToken)
    {
        if (ownsCall.Expression is not MemberAccessExpressionSyntax memberAccess)
            return null;

        // OwnsOne<T>() / OwnsMany<T>() generic overloads name the owned type directly.
        if (memberAccess.Name is GenericNameSyntax generic &&
            generic.TypeArgumentList.Arguments.Count == 1)
        {
            return ResolveTypeSyntax(generic.TypeArgumentList.Arguments[0], locals.CompilationModel,
                locals.SemanticModel, cancellationToken);
        }

        // OwnsOne(typeof(Money), "Total"): the owned type binds to the
        // ownedType parameter — named arguments may reorder it.
        if (locals.SemanticModel.GetSymbolInfo(ownsCall, cancellationToken).Symbol
                is IMethodSymbol ownsMethod)
        {
            var ownsArguments = ownsCall.ArgumentList.Arguments;
            for (var i = 0; i < ownsArguments.Count && i < ownsMethod.Parameters.Length; i++)
            {
                if (ownsMethod.Parameters[i].Name != "ownedType")
                    continue;

                var bound = ownsArguments[i].NameColon is not { } nameColon ||
                    nameColon.Name.Identifier.Text == "ownedType"
                    ? ownsArguments[i].Expression
                    : ownsArguments.FirstOrDefault(a =>
                        a.NameColon?.Name.Identifier.Text == "ownedType")?.Expression;
                if (bound is TypeOfExpressionSyntax boundTypeOf)
                    return ResolveTypeSyntax(boundTypeOf.Type, locals.CompilationModel,
                        locals.SemanticModel, cancellationToken);
            }
        }

        // Unresolved overload: the first typeof argument is the owned type.
        if (ownsCall.ArgumentList.Arguments.Count >= 1 &&
            ownsCall.ArgumentList.Arguments[0].Expression is TypeOfExpressionSyntax typeOf)
        {
            return ResolveTypeSyntax(typeOf.Type, locals.CompilationModel,
                locals.SemanticModel, cancellationToken);
        }

        // OwnsOne(e => e.Address): resolve the navigation property's type on the owning entity.
        var navName = ExtractNavigationName(ownsCall, locals.SemanticModel, cancellationToken);
        if (navName == null)
            return null;

        // order.OwnsOne(o => o.Total) where order is an entity-builder local.
        var ownerType = ResolveOwnerEntity(ownsCall, locals, cancellationToken);

        if (ownerType.Type == null)
            return null;

        var navProperty = FindProperty(ownerType.Type, navName);
        if (navProperty?.Type is not INamedTypeSymbol navType)
            return null;

        // OwnsMany navigations are collections; the owned type is the element type.
        return ResolveOwnedElementType(navType);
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

    /// <summary>
    /// The result of resolving an Entity(...) call: a CLR type, a shared-type
    /// (name-only) entity, or nothing resolvable.
    /// </summary>
    private readonly struct EntityTarget
    {
        public EntityTarget(INamedTypeSymbol? type, bool isShared = false)
        {
            Type = type;
            IsShared = isShared;
        }

        public INamedTypeSymbol? Type { get; }

        public bool IsShared { get; }
    }

    private static EntityTarget ResolveEntityTypeArgument(
        InvocationExpressionSyntax entityCall,
        CompilationModel compilationModel,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        BuilderLocals? locals = null)
    {
        if (entityCall.Expression is MemberAccessExpressionSyntax memberAccess)
        {
            // modelBuilder.Entity<Order>()
            if (memberAccess.Name is GenericNameSyntax generic &&
                generic.TypeArgumentList.Arguments.Count == 1)
            {
                return new EntityTarget(ResolveTypeSyntax(generic.TypeArgumentList.Arguments[0],
                    compilationModel, semanticModel, cancellationToken, locals));
            }

            if (entityCall.ArgumentList.Arguments.Count > 0)
            {
                var argument = entityCall.ArgumentList.Arguments[0].Expression;

                // modelBuilder.Entity(typeof(Order))
                if (argument is TypeOfExpressionSyntax typeOf)
                {
                    return new EntityTarget(ResolveTypeSyntax(typeOf.Type, compilationModel,
                        semanticModel, cancellationToken, locals));
                }

                // modelBuilder.Entity("Namespace.Order"): EF binds a string name
                // to a CLR type only when that entity is ALREADY in the model —
                // otherwise it creates a shared-type (property-bag) entity whose
                // configuration touches no CLR property.
                if (semanticModel.GetConstantValue(argument, cancellationToken) is
                    { HasValue: true, Value: string entityName })
                {
                    var exact = compilationModel.FindTypeByNameExact(entityName,
                        cancellationToken);
                    var mapped = exact != null && locals != null &&
                        (locals.Scan.ModelEntities.Contains(exact) ||
                         locals.Scan.ExplicitEntities.Contains(exact))
                        ? exact
                        : null;
                    return new EntityTarget(mapped, isShared: mapped == null);
                }
            }
        }

        return new EntityTarget(null);
    }

    private static INamedTypeSymbol? ResolveTypeSyntax(
        TypeSyntax typeSyntax,
        CompilationModel? compilationModel,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        BuilderLocals? locals = null)
    {
        // Semantic resolution handles same-named types in different namespaces and
        // spellings like System.Decimal / decimal? / Nullable<decimal>.
        var resolved = semanticModel.GetTypeInfo(typeSyntax, cancellationToken).Type;

        // A generic helper's type parameter (b.Entity<T>()) resolves through the
        // constructed call's substitution (Configure<Order>(b) → T = Order).
        if (resolved is ITypeParameterSymbol typeParameter &&
            locals?.TypeSubstitutions != null &&
            locals.TypeSubstitutions.TryGetValue(typeParameter.OriginalDefinition,
                out var substituted))
        {
            resolved = substituted;
        }

        var type = resolved as INamedTypeSymbol;
        if (type != null && type.TypeKind != TypeKind.Error)
            // A constructed generic (Ledger<T>) resolves its arguments through
            // the helper's substitutions too.
            return SubstituteTypeParameters(type, locals) ?? type;

        return compilationModel?.FindTypeByName(typeSyntax.ToString(), cancellationToken);
    }

    /// <summary>
    /// Substitutes a helper's type parameters inside a resolved type:
    /// PriceConfiguration&lt;T&gt; scanned through Configure&lt;Order&gt;(b) binds
    /// as PriceConfiguration&lt;Order&gt;. Bare type parameters resolve via
    /// <see cref="BuilderLocals.TypeSubstitutions"/>; constructed generics are
    /// rebuilt argument-by-argument.
    /// </summary>
    private static INamedTypeSymbol? SubstituteTypeParameters(
        ITypeSymbol? type,
        BuilderLocals? locals)
    {
        if (type == null)
            return null;

        if (type is ITypeParameterSymbol parameter)
        {
            return locals?.TypeSubstitutions != null &&
                   locals.TypeSubstitutions.TryGetValue(parameter.OriginalDefinition,
                       out var substituted)
                ? substituted as INamedTypeSymbol
                : null;
        }
        if (type is not INamedTypeSymbol named ||
            !named.IsGenericType || named.TypeArguments.Length == 0)
            return type as INamedTypeSymbol;

        var substitutedArguments = new ITypeSymbol[named.TypeArguments.Length];
        var changed = false;
        for (var i = 0; i < named.TypeArguments.Length; i++)
        {
            var argument = named.TypeArguments[i];
            var replaced = SubstituteTypeParameters(argument, locals);
            if (replaced != null && !SymbolEqualityComparer.Default.Equals(replaced, argument))
            {
                substitutedArguments[i] = replaced;
                changed = true;
            }
            else
            {
                substitutedArguments[i] = argument;
            }
        }

        return changed ? named.ConstructedFrom.Construct(substitutedArguments) : named;
    }


    private static SimpleNameSyntax? ExtractRootIdentifier(ExpressionSyntax expression)
    {
        var current = expression;
        while (true)
        {
            switch (current)
            {
                case MemberAccessExpressionSyntax memberAccess:
                    // this.GetOrder(b) / base.GetOrder(b): the qualifier is a
                    // fixed receiver — the member name is the root.
                    if (memberAccess.Expression is ThisExpressionSyntax or
                        BaseExpressionSyntax)
                        return memberAccess.Name;

                    current = memberAccess.Expression;
                    continue;
                case MemberBindingExpressionSyntax memberBinding:
                    // ?.Foo(...) — the receiver is the enclosing conditional's
                    // left side; the binding's direct parent is the invocation.
                    if (memberBinding.Ancestors()
                            .OfType<ConditionalAccessExpressionSyntax>()
                            .FirstOrDefault() is { } bindingConditional)
                    {
                        current = bindingConditional.Expression;
                        continue;
                    }

                    return null;
                case ConditionalAccessExpressionSyntax conditionalAccess:
                    current = conditionalAccess.Expression;
                    continue;
                case InvocationExpressionSyntax invocation:
                    current = invocation.Expression;
                    continue;
                case ParenthesizedExpressionSyntax parenthesized:
                    current = parenthesized.Expression;
                    continue;
                // ((EntityTypeBuilder)b.Entity<Order>()) — a reference cast
                // preserves the builder's provenance.
                case CastExpressionSyntax cast:
                    current = cast.Expression;
                    continue;
                case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppression:
                    current = suppression.Operand;
                    continue;
                case IdentifierNameSyntax identifier:
                    return identifier;
                case GenericNameSyntax generic:
                    // GetBuilder<Order>(b) — the generic method name is the root.
                    return generic;
                default:
                    return null;
            }
        }
    }
}
