using System.Collections.Immutable;
using LinqContraband.Catalog;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC045_MissingInclude;

/// <summary>
/// Detects navigation properties accessed on materialized entities that the query never
/// eagerly loaded with Include. Diagnostic ID: LC045
/// </summary>
/// <remarks>
/// <para><b>Why this matters:</b> When a DbSet-rooted query is materialized (ToList, First, …)
/// and a navigation property of the result is then read without a matching Include, one of two
/// failure modes can ship: lazy-loading proxies can produce a read-side N+1; without another loading
/// mechanism or relationship fix-up, the navigation can remain null or empty. Both are invisible at
/// compile time and may surface only as production slowness or missing data.</para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class MissingIncludeAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "LC045";
    internal const string NavigationPathProperty = "NavigationPath";
    private const string Category = "Reliability";

    private static readonly LocalizableString Title =
        "Missing Include: navigation accessed on materialized entity";

    private static readonly LocalizableString MessageFormat =
        "Navigation '{0}' on '{1}' is accessed after the query is materialized, but the query never Includes it. "
        + "Without another loading mechanism it can be null/empty (or trigger N+1 lazy loading). Add .Include() or project the data you need.";

    private static readonly LocalizableString Description =
        "Reading a navigation property that the query did not eagerly load can produce null/empty data "
        + "when no other loading mechanism applies, or an N+1 query per access with lazy-loading proxies. "
        + "Add .Include()/.ThenInclude() for the navigation, or project exactly the data you need with Select().";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        Title,
        MessageFormat,
        Category,
        DiagnosticSeverity.Warning,
        true,
        Description,
        helpLinkUri: RuleCatalog.DocumentationSiteUri + "LC045_MissingInclude.html"
    );

    private static readonly ImmutableArray<DiagnosticDescriptor> Descriptors = ImmutableArray.Create(Rule);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => Descriptors;

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(compilationContext =>
        {
            // The DbSet entity-type set is a per-context-type fact; cache it for the
            // compilation instead of re-walking the context's members per materializer.
            var entityTypeCache = new System.Collections.Concurrent.ConcurrentDictionary<
                INamedTypeSymbol,
                System.Collections.Generic.HashSet<INamedTypeSymbol>
            >(SymbolEqualityComparer.Default);
            var autoIncludeCache = new System.Collections.Concurrent.ConcurrentDictionary<
                INamedTypeSymbol,
                System.Collections.Generic.Dictionary<
                    INamedTypeSymbol,
                    System.Collections.Generic.HashSet<string>
                >
            >(SymbolEqualityComparer.Default);
            var flowCache = new MissingIncludeFlowCache();
            // Registered per operation block, not per operation: LC045 reports on the
            // navigation access, which lies outside the span of the invocation or loop that
            // triggers analysis. An operation-scoped action would make Roslyn classify the
            // report as a non-local (compilation-level) diagnostic, which suppresses live
            // IDE analysis and makes the code fix unreliable.
            compilationContext.RegisterOperationBlockAction(blockContext =>
            {
                foreach (var block in blockContext.OperationBlocks)
                {
                    foreach (var operation in block.DescendantsAndSelf())
                    {
                        if (operation is not (IInvocationOperation or ILoopOperation))
                        {
                            continue;
                        }

                        var operationContext = new MissingIncludeAnalysisContext(
                            operation,
                            blockContext.Compilation,
                            blockContext.ReportDiagnostic,
                            blockContext.CancellationToken
                        );

                        if (operation is IInvocationOperation)
                        {
                            AnalyzeInvocation(
                                operationContext,
                                entityTypeCache,
                                autoIncludeCache,
                                flowCache
                            );
                        }
                        else
                        {
                            AnalyzeForEach(
                                operationContext,
                                entityTypeCache,
                                autoIncludeCache,
                                flowCache
                            );
                        }
                    }
                }
            });
        });
    }

    private static void AnalyzeInvocation(
        MissingIncludeAnalysisContext context,
        System.Collections.Concurrent.ConcurrentDictionary<
            INamedTypeSymbol,
            System.Collections.Generic.HashSet<INamedTypeSymbol>
        > entityTypeCache,
        System.Collections.Concurrent.ConcurrentDictionary<
            INamedTypeSymbol,
            System.Collections.Generic.Dictionary<
                INamedTypeSymbol,
                System.Collections.Generic.HashSet<string>
            >
        > autoIncludeCache,
        MissingIncludeFlowCache flowCache
    )
    {
        var invocation = (IInvocationOperation)context.Operation;

        if (!IsEntityMaterializer(invocation, out var returnsCollection))
            return;

        var querySource = GetQuerySource(invocation)?.UnwrapConversions();
        if (
            querySource == null
            || !TryAnalyzeQueryChain(querySource, context.CancellationToken, out var query)
        )
            return;

        var entityTypes = EnsureRootEntityType(
            entityTypeCache.GetOrAdd(
                query.ContextType,
                static contextType => CollectDbSetEntityTypes(contextType)
            ),
            query.EntityType
        );

        var accesses = CollectNavigationAccesses(
            invocation,
            returnsCollection,
            query.EntityType,
            entityTypes,
            flowCache,
            context.CancellationToken
        );
        if (accesses == null || accesses.Count == 0)
            return;

        if (!returnsCollection && !query.IsNoTracking && invocation.FindEnclosingLoop() == null &&
            invocation.FindOwningExecutableRoot() is IMethodBodyOperation &&
            HasDirectProxySetup(query.ContextType, context))
        {
            accesses.RemoveAll(access => IsSingleProxyRead(access, query.EntityType));
            if (accesses.Count == 0)
                return;
        }

        AddModelAutoIncludePrefixes(
            query,
            autoIncludeCache,
            context.Compilation,
            context.CancellationToken
        );
        AddPreloadedReferencePrefixes(query, invocation, entityTypes);
        ReportMissingIncludeDiagnostics(context, query.QuerySource, query, accesses);
    }

    private static System.Collections.Generic.HashSet<INamedTypeSymbol> EnsureRootEntityType(
        System.Collections.Generic.HashSet<INamedTypeSymbol> entityTypes,
        INamedTypeSymbol rootEntityType
    )
    {
        if (entityTypes.Contains(rootEntityType))
            return entityTypes;

        var expandedEntityTypes = new System.Collections.Generic.HashSet<INamedTypeSymbol>(
            entityTypes,
            SymbolEqualityComparer.Default
        );
        expandedEntityTypes.Add(rootEntityType);
        return expandedEntityTypes;
    }
}
