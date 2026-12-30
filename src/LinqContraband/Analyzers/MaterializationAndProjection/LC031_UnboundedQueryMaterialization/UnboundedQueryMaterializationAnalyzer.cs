using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LinqContraband.Catalog;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC031_UnboundedQueryMaterialization;

/// <summary>
/// Detects collection materializer calls (ToList, ToArray, etc.) on IQueryable chains originating from DbSet
/// without any bounding method (Take, First, Single, etc.), which risks loading unbounded data. Diagnostic ID: LC031
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class UnboundedQueryMaterializationAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "LC031";
    private const string Category = "Performance";
    private static readonly LocalizableString Title = "Unbounded Query Materialization";

    private static readonly LocalizableString MessageFormat =
        "Query materializes from '{0}' without Take, First, or similar bounding. Consider adding Take(n) to prevent loading unbounded data.";

    private static readonly LocalizableString Description =
        "Materializing an IQueryable from a DbSet without Take, First, Single, or similar bounding risks loading unbounded data into memory.";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        Title,
        MessageFormat,
        Category,
        DiagnosticSeverity.Info,
        true,
        Description,
        helpLinkUri: RuleCatalog.DocumentationSiteUri + "LC031_UnboundedQueryMaterialization.html");

    private static readonly ImmutableArray<DiagnosticDescriptor> Descriptors = ImmutableArray.Create(Rule);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => Descriptors;

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private static bool IsCollectionMaterializer(string methodName)
    {
        return methodName is
            "ToList" or "ToListAsync" or
            "ToArray" or "ToArrayAsync" or
            "ToDictionary" or "ToDictionaryAsync" or
            "ToHashSet" or "ToHashSetAsync" or
            "ToLookup";
    }

    private static bool IsBoundingMethod(string methodName)
    {
        return methodName is
            "Take" or "TakeWhile" or
            "First" or "FirstOrDefault" or "FirstAsync" or "FirstOrDefaultAsync" or
            "Single" or "SingleOrDefault" or "SingleAsync" or "SingleOrDefaultAsync" or
            "Last" or "LastOrDefault" or "LastAsync" or "LastOrDefaultAsync" or
            "Find" or "FindAsync";
    }

    private static bool IsAggregateMethod(string methodName)
    {
        return methodName is
            "Count" or "LongCount" or "CountAsync" or "LongCountAsync" or
            "Any" or "All" or "AnyAsync" or "AllAsync" or
            "Sum" or "Average" or "Min" or "Max" or
            "SumAsync" or "AverageAsync" or "MinAsync" or "MaxAsync" or
            "ExecuteDelete" or "ExecuteDeleteAsync" or
            "ExecuteUpdate" or "ExecuteUpdateAsync";
    }

    private static bool IsInsideExpressionTree(IOperation operation)
    {
        for (var current = operation.Parent; current != null; current = current.Parent)
        {
            if (current is not IAnonymousFunctionOperation)
                continue;

            if (current.Parent is { Type: INamedTypeSymbol { Name: "Expression", TypeArguments.Length: 1 } converted } conversion &&
                converted.ContainingNamespace?.ToDisplayString() == "System.Linq.Expressions" &&
                IsQueryOperatorArgument(conversion))
            {
                return true;
            }
        }

        return false;
    }

    // Only an expression tree handed to a query operator is translated; one held in a local or passed elsewhere (a
    // model-building API such as HasConversion included) can be compiled and run in memory.
    private static bool IsQueryOperatorArgument(IOperation conversion)
    {
        if (conversion.Parent is not IArgumentOperation { Parent: IInvocationOperation { TargetMethod: var method } queryOperator })
            return false;

        var containingType = method.ContainingType;
        if (containingType == null)
            return false;

        var ns = containingType.ContainingNamespace?.ToDisplayString();
        var isQueryOperator = ns == "System.Linq" && containingType.Name == "Queryable" ||
                              ns == "Microsoft.EntityFrameworkCore" &&
                              containingType.Name is "EntityFrameworkQueryableExtensions" or "RelationalQueryableExtensions";

        // AsQueryable() over an in-memory sequence compiles the lambda and runs it locally, so the operator's own
        // source has to reach a DbSet.
        return isQueryOperator && IsEfBackedQuery(queryOperator);
    }

    private static bool IsEfBackedQuery(IInvocationOperation queryOperator)
    {
        var executableRoot = queryOperator.FindOwningExecutableRoot();
        var visitedLocals = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var current = queryOperator.GetInvocationReceiver();

        while (current != null)
        {
            current = current.UnwrapConversions();

            switch (current)
            {
                case ITranslatedQueryOperation translatedQuery:
                    current = translatedQuery.Operation;
                    continue;

                case IInvocationOperation invocation:
                    if (IsDbContextSetInvocation(invocation))
                        return true;
                    // A materializer or AsEnumerable() hands the rows to LINQ to Objects; a later AsQueryable() runs
                    // in memory.
                    if (!IsLinqOrEfCoreOperator(invocation.TargetMethod) ||
                        invocation.IsQueryExecutingMaterializer() ||
                        invocation.TargetMethod.Name == "AsEnumerable")
                    {
                        return false;
                    }
                    current = invocation.GetInvocationReceiver();
                    continue;

                case ILocalReferenceOperation localReference:
                    if (executableRoot == null ||
                        !visitedLocals.Add(localReference.Local) ||
                        !TryResolveSingleAssignedValue(
                            executableRoot,
                            localReference.Local,
                            queryOperator.Syntax.SpanStart,
                            out var localValue))
                    {
                        return false;
                    }

                    current = localValue;
                    continue;

                default:
                    return current.Type.IsDbSet();
            }
        }

        return false;
    }

    private void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;

        if (!IsCollectionMaterializer(method.Name)) return;

        // Inside an expression tree the call is part of the query EF Core translates; only the outer terminal runs it.
        if (IsInsideExpressionTree(invocation)) return;

        var querySource = ResolveQuerySource(invocation);
        if (querySource.FoundDbSet && !querySource.FoundBounding)
        {
            context.ReportDiagnostic(
                Diagnostic.Create(Rule, invocation.Syntax.GetLocation(), querySource.DbSetName ?? "DbSet"));
        }
    }
}
