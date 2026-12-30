using System.Collections.Immutable;
using LinqContraband.Catalog;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC005_MultipleOrderBy;

/// <summary>
/// Analyzes consecutive OrderBy or OrderByDescending calls that reset previous sorting. Diagnostic ID: LC005
/// </summary>
/// <remarks>
/// <para><b>Why this matters:</b> Calling OrderBy or OrderByDescending multiple times in a chain completely replaces
/// the previous sort order rather than adding a secondary sort. This is almost always a bug where the developer intended
/// to create a multi-level sort (e.g., by LastName then FirstName). Use ThenBy or ThenByDescending after the first OrderBy
/// to create proper multi-level sorting that preserves the original sort while adding sub-sorting for ties.</para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class MultipleOrderByAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "LC005";
    private const string Category = "Performance";
    private static readonly LocalizableString Title = "Multiple OrderBy calls";

    private static readonly LocalizableString MessageFormat =
        "Calling '{0}' after an existing sort resets the order";

    private static readonly LocalizableString Description =
        "Consecutive OrderBy calls reset the sorting. Use ThenBy to chain sorts.";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        Title,
        MessageFormat,
        Category,
        DiagnosticSeverity.Warning,
        true,
        Description,
        helpLinkUri: RuleCatalog.DocumentationSiteUri + "LC005_MultipleOrderBy.html");

    private static readonly ImmutableArray<DiagnosticDescriptor> Descriptors = ImmutableArray.Create(Rule);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => Descriptors;

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;

        if (!IsOrderBy(method)) return;

        var receiver = invocation.GetInvocationReceiver();

        if (TryGetPreviousSortInvocation(receiver, invocation, context.Operation.SemanticModel, out var previousInvocation))
        {
            var previousMethod = previousInvocation.TargetMethod;
            if (IsSortMethod(previousMethod))
            {
                // Fluent syntax (`a.OrderBy(...).OrderBy(...)`) carries an InvocationExpressionSyntax;
                // point the diagnostic at the offending method name. Query-comprehension syntax
                // (`orderby x orderby y`) lowers to the same OrderBy(...).OrderBy(...) operations but
                // their syntax node is an OrderingSyntax, not an invocation — casting it crashes the
                // analyzer (AD0001), so fall back to the operation's own location and still report the reset.
                var location = invocation.Syntax is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax memberAccess }
                    ? memberAccess.Name.GetLocation()
                    : invocation.Syntax.GetLocation();
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, method.Name));
            }
        }
    }

    private bool TryGetPreviousSortInvocation(
        IOperation? receiver,
        IInvocationOperation currentInvocation,
        SemanticModel? semanticModel,
        out IInvocationOperation previousInvocation)
    {
        if (receiver is IInvocationOperation directInvocation)
        {
            // Only extend the walk for EF queries. In-memory OrderBy is stable,
            // so an earlier key may still break ties there.
            if (!IsSortMethod(directInvocation.TargetMethod) && IsQueryableSort(currentInvocation))
            {
                var cursor = directInvocation;
                while (PreservesOrder(cursor.TargetMethod) &&
                       cursor.GetInvocationReceiver() is IInvocationOperation prior)
                {
                    if (IsQueryableSort(prior) && HasDbSetRoot(prior))
                    {
                        previousInvocation = prior;
                        return true;
                    }
                    cursor = prior;
                }
            }
            previousInvocation = directInvocation;
            return true;
        }

        if (receiver is ILocalReferenceOperation localReference &&
            semanticModel != null &&
            TryGetSingleAssignmentLocalInitializer(localReference, currentInvocation, semanticModel, out var initializer) &&
            initializer?.UnwrapConversions() is IInvocationOperation initializerInvocation)
        {
            previousInvocation = initializerInvocation;
            return true;
        }

        previousInvocation = null!;
        return false;
    }

    private static bool IsQueryableSort(IInvocationOperation call) =>
        call.TargetMethod.Name is "OrderBy" or "OrderByDescending" or "ThenBy" or "ThenByDescending" &&
        call.TargetMethod.ContainingType.ToDisplayString() == "System.Linq.Queryable";

    private static bool PreservesOrder(IMethodSymbol method) => method.ContainingType.ToDisplayString() switch
    {
        "System.Linq.Queryable" => method.Name is "Where" or "Select" or "AsQueryable" or "Reverse",
        "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions" =>
            method.Name is "AsNoTracking" or "AsTracking" or "AsNoTrackingWithIdentityResolution" or "TagWith" or "TagWithCallSite",
        _ => false
    };

    private static bool HasDbSetRoot(IInvocationOperation sort)
    {
        var source = sort.GetInvocationReceiver();
        while (source is IInvocationOperation call && !source.Type.IsDbSet() &&
               (PreservesOrder(call.TargetMethod) || IsQueryableSort(call)))
            source = call.GetInvocationReceiver();
        return source?.Type.IsDbSet() == true;
    }

    private bool IsOrderBy(IMethodSymbol method)
    {
        return (method.Name == "OrderBy" || method.Name == "OrderByDescending") &&
               (method.ContainingType.Name == "Enumerable" || method.ContainingType.Name == "Queryable") &&
               method.ContainingNamespace?.ToString() == "System.Linq";
    }

    private bool IsSortMethod(IMethodSymbol method)
    {
        return (method.Name == "OrderBy" || method.Name == "OrderByDescending" ||
                method.Name == "ThenBy" || method.Name == "ThenByDescending") &&
               (method.ContainingType.Name == "Enumerable" || method.ContainingType.Name == "Queryable") &&
               method.ContainingNamespace?.ToString() == "System.Linq";
    }
}
