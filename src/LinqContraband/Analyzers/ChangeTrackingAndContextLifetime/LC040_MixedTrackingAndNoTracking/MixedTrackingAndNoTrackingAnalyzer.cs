using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using LinqContraband.Catalog;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC040_MixedTrackingAndNoTracking;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class MixedTrackingAndNoTrackingAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "LC040";
    private const string Category = "Reliability";

    private static readonly LocalizableString Title = "Avoid mixing tracking modes on the same context";

    private static readonly LocalizableString MessageFormat =
        "Context '{0}' uses both tracked and no-tracking materialization in the same method. Pick one mode for this scope.";

    private static readonly LocalizableString Description =
        "Reports when the same provable DbContext materializes entities with and without tracking inside one executable root.";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        Title,
        MessageFormat,
        Category,
        DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        Description,
        helpLinkUri: RuleCatalog.DocumentationSiteUri + "LC040_MixedTrackingAndNoTracking.html",
        customTags: new[] { WellKnownDiagnosticTags.CompilationEnd });

    private static readonly ImmutableHashSet<string> MaterializerNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ToList",
        "ToListAsync",
        "ToArray",
        "ToArrayAsync",
        "First",
        "FirstAsync",
        "FirstOrDefault",
        "FirstOrDefaultAsync",
        "Single",
        "SingleAsync",
        "SingleOrDefault",
        "SingleOrDefaultAsync",
        "Last",
        "LastAsync",
        "LastOrDefault",
        "LastOrDefaultAsync",
        "ToDictionary",
        "ToDictionaryAsync",
        "ToHashSet",
        "ToHashSetAsync",
        "AsEnumerable");

    private static readonly ImmutableArray<DiagnosticDescriptor> Descriptors = ImmutableArray.Create(Rule);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => Descriptors;

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(InitializeCompilation);
    }

    private static void InitializeCompilation(CompilationStartAnalysisContext context)
    {
        var state = new AnalysisState();
        context.RegisterOperationAction(state.AnalyzeInvocation, OperationKind.Invocation);
        context.RegisterCompilationEndAction(state.ReportDiagnostics);
    }

    private sealed partial class AnalysisState
    {
        private readonly ConcurrentBag<MaterializationRecord> _records = new();

        public void AnalyzeInvocation(OperationAnalysisContext context)
        {
            var invocation = (IInvocationOperation)context.Operation;
            if (!MaterializerNames.Contains(invocation.TargetMethod.Name))
                return;

            if (!invocation.TargetMethod.Name.IsMaterializerMethod())
                return;

            var root = invocation.FindOwningExecutableRoot();
            if (root == null)
                return;

            if (!TryGetTrackingMode(invocation, root, out var trackingMode))
                return;

            if (!TryGetContextSymbol(invocation, root, out var contextSymbol, out var rootEntityType))
                return;

            // Tracking only applies to entities. A query reshaped by a helper, such as AutoMapper's
            // ProjectTo<Dto>() or a method that selects IDs, materializes something else.
            if (!MaterializesRootEntity(invocation, rootEntityType))
                return;

            _records.Add(new MaterializationRecord(root, invocation.Syntax, invocation.Syntax.GetLocation(), invocation.Syntax.SpanStart, contextSymbol, rootEntityType, trackingMode));
        }

    }

    private static bool MaterializesRootEntity(IInvocationOperation invocation, ITypeSymbol? rootEntityType)
    {
        if (rootEntityType == null)
            return true;

        var source = invocation.GetInvocationReceiver()?.UnwrapConversions();
        if (source?.Type == null || !IncludePathParser.TryGetCollectionElementType(source.Type, out var elementType))
            return true;

        return SymbolEqualityComparer.Default.Equals(elementType, rootEntityType);
    }

    private sealed class MaterializationRecord
    {
        public MaterializationRecord(IOperation root, SyntaxNode syntax, Location location, int position, ISymbol? contextSymbol, ITypeSymbol? entityType, TrackingMode mode)
        {
            Root = root;
            Syntax = syntax;
            Location = location;
            Position = position;
            ContextSymbol = contextSymbol;
            EntityType = entityType;
            Mode = mode;
        }

        public IOperation Root { get; }
        public SyntaxNode Syntax { get; }
        public Location Location { get; }
        public int Position { get; }
        public ISymbol? ContextSymbol { get; }

        // The entity type of the DbSet the query starts from.
        public ITypeSymbol? EntityType { get; }
        public TrackingMode Mode { get; }
    }

    private enum TrackingMode
    {
        Tracked,
        NoTracking
    }

    private sealed class OperationRootComparer : IEqualityComparer<IOperation>
    {
        public static readonly OperationRootComparer Instance = new();

        public bool Equals(IOperation? x, IOperation? y) => ReferenceEquals(x, y);

        public int GetHashCode(IOperation obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
    }
}
