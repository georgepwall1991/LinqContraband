using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using LinqContraband.Catalog;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC039_NestedSaveChanges;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class NestedSaveChangesAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "LC039";
    private const string Category = "Reliability";

    private static readonly LocalizableString Title = "Avoid repeated SaveChanges on the same context";

    private static readonly LocalizableString MessageFormat =
        "Context '{0}' calls '{1}' multiple times in the same method. Consider batching changes into a single save.";

    private static readonly LocalizableString Description =
        "Reports when the same provable DbContext is saved more than once inside one executable root, unless a transaction boundary separates the calls.";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        Title,
        MessageFormat,
        Category,
        DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        Description,
        helpLinkUri: RuleCatalog.DocumentationSiteUri + "LC039_NestedSaveChanges.html",
        customTags: new[] { WellKnownDiagnosticTags.CompilationEnd });

    private static readonly ImmutableHashSet<string> SaveMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "SaveChanges",
        "SaveChangesAsync");

    private static readonly ImmutableHashSet<string> TransactionBoundaryMethodNames = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "BeginTransaction",
        "BeginTransactionAsync",
        "Commit",
        "CommitAsync",
        "Rollback",
        "RollbackAsync",
        "CreateSavepoint",
        "CreateSavepointAsync",
        "ReleaseSavepoint",
        "ReleaseSavepointAsync",
        "RollbackToSavepoint",
        "RollbackToSavepointAsync");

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
        private readonly ConcurrentBag<InvocationRecord> _records = new();

        public void AnalyzeInvocation(OperationAnalysisContext context)
        {
            var invocation = (IInvocationOperation)context.Operation;
            var isSaveMethod = SaveMethodNames.Contains(invocation.TargetMethod.Name);
            var isTransactionBoundary = IsTransactionBoundaryInvocation(invocation);
            if (!isSaveMethod && !isTransactionBoundary)
            {
                return;
            }

            var root = invocation.FindOwningExecutableRoot();
            if (root == null)
                return;

            if (!isSaveMethod)
            {
                _records.Add(new InvocationRecord(root, invocation.Syntax, invocation.Syntax.GetLocation(), invocation.Syntax.SpanStart, null, true, invocation.TargetMethod.Name));
                return;
            }

            if (!invocation.TargetMethod.ContainingType.IsDbContext())
                return;

            if (!TryGetContextSymbol(invocation.Instance?.UnwrapConversions(), out var contextSymbol))
                return;

            _records.Add(new InvocationRecord(root, invocation.Syntax, invocation.Syntax.GetLocation(), invocation.Syntax.SpanStart, contextSymbol, false, invocation.TargetMethod.Name));
        }
    }

    private sealed class InvocationRecord
    {
        public InvocationRecord(IOperation root, SyntaxNode syntax, Location location, int position, ISymbol? contextSymbol, bool isBoundary, string methodName)
        {
            Root = root;
            Syntax = syntax;
            Location = location;
            Position = position;
            ContextSymbol = contextSymbol;
            IsBoundary = isBoundary;
            MethodName = methodName;
        }

        public IOperation Root { get; }
        public SyntaxNode Syntax { get; }
        public Location Location { get; }
        public int Position { get; }
        public ISymbol? ContextSymbol { get; }
        public bool IsBoundary { get; }
        public string MethodName { get; }
    }

    private sealed class OperationRootComparer : IEqualityComparer<IOperation>
    {
        public static readonly OperationRootComparer Instance = new();

        public bool Equals(IOperation? x, IOperation? y) => ReferenceEquals(x, y);
        public int GetHashCode(IOperation obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
    }
}
