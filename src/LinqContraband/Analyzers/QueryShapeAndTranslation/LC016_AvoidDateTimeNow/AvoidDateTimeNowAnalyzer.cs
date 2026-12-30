using System.Collections.Generic;
using System.Collections.Immutable;
using LinqContraband.Catalog;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC016_AvoidDateTimeNow;

/// <summary>
/// Analyzes LINQ queries for use of DateTime.Now or DateTime.UtcNow that can hinder query plan caching and testing. Diagnostic ID: LC016
/// </summary>
/// <remarks>
/// <para><b>Why this matters:</b> Using DateTime.Now or DateTime.UtcNow directly in LINQ queries introduces a constantly
/// changing constant value, which can prevent database execution plan caching and reduce query performance. Additionally,
/// it makes unit testing difficult as the system clock cannot be easily controlled. Store the current date/time in a local
/// variable before the query to enable better caching and testability.</para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class AvoidDateTimeNowAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "LC016";
    private const string Category = "Performance";

    private static readonly LocalizableString Title = "Avoid DateTime.Now/UtcNow in LINQ queries";

    private static readonly LocalizableString MessageFormat =
        "Using '{0}' in a LINQ query prevents query caching and makes testing difficult. Pass the date as a variable.";

    private static readonly LocalizableString Description =
        "Using DateTime.Now or DateTime.UtcNow inside a LINQ query can prevent the database execution plan from being cached efficiently (as the constant value changes) and makes unit testing the query logic impossible without mocking the system clock. Store the value in a local variable before the query.";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        Title,
        MessageFormat,
        Category,
        DiagnosticSeverity.Warning,
        true,
        Description,
        helpLinkUri: RuleCatalog.DocumentationSiteUri + "LC016_AvoidDateTimeNow.html");

    private static readonly HashSet<string> TargetLinqMethods = new()
    {
        "Where",
        "OrderBy", "OrderByDescending",
        "ThenBy", "ThenByDescending",
        "Count", "LongCount",
        "Any", "All",
        "First", "FirstOrDefault",
        "Single", "SingleOrDefault",
        "Last", "LastOrDefault",
        "SkipWhile", "TakeWhile",
        "Select", "SelectMany", // Sometimes used in projection/filtering
        "Join", "GroupJoin"
    };

    private static readonly ImmutableArray<DiagnosticDescriptor> Descriptors = ImmutableArray.Create(Rule);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => Descriptors;

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(AnalyzePropertyReference, OperationKind.PropertyReference);
    }

    private void AnalyzePropertyReference(OperationAnalysisContext context)
    {
        var operation = (IPropertyReferenceOperation)context.Operation;
        var property = operation.Property;

        // Check for DateTime.Now, DateTime.UtcNow, DateTimeOffset.Now, DateTimeOffset.UtcNow
        if (property.Name is not ("Now" or "UtcNow")) return;

        var containingType = property.ContainingType;
        var isDateTime = containingType.SpecialType == SpecialType.System_DateTime;
        var isDateTimeOffset = !isDateTime && containingType.Name == "DateTimeOffset" &&
                               containingType.ContainingNamespace.IsSystemRoot();

        if (!isDateTime && !isDateTimeOffset) return;

        // Check if inside IQueryable lambda
        var queryLambda = FindQueryableLambda(operation);
        if (queryLambda == null) return;

        if (HasEarlierIdenticalClockReference(queryLambda, operation)) return;

        context.ReportDiagnostic(Diagnostic.Create(Rule, operation.Syntax.GetLocation(),
            $"{containingType.Name}.{property.Name}"));
    }

    private static bool IsClockPropertyReference(IPropertyReferenceOperation operation)
    {
        var property = operation.Property;
        if (property.Name is not ("Now" or "UtcNow")) return false;

        var containingType = property.ContainingType;
        var isDateTime = containingType.SpecialType == SpecialType.System_DateTime;
        var isDateTimeOffset = !isDateTime && containingType.Name == "DateTimeOffset" &&
                               containingType.ContainingNamespace.IsSystemRoot();

        return isDateTime || isDateTimeOffset;
    }

    private static bool HasEarlierIdenticalClockReference(
        IAnonymousFunctionOperation lambda,
        IPropertyReferenceOperation current)
    {
        var currentStart = current.Syntax.SpanStart;
        foreach (var candidate in EnumerateOperations(lambda))
        {
            if (candidate is not IPropertyReferenceOperation propertyReference ||
                ReferenceEquals(propertyReference, current) ||
                propertyReference.Syntax.SpanStart >= currentStart ||
                !IsClockPropertyReference(propertyReference))
            {
                continue;
            }

            if (SymbolEqualityComparer.Default.Equals(propertyReference.Property, current.Property))
                return true;
        }

        return false;
    }
}
