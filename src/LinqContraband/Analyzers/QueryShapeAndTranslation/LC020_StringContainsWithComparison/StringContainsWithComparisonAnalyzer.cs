using System.Collections.Immutable;
using System.Linq;
using LinqContraband.Catalog;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC020_StringContainsWithComparison;

/// <summary>
/// Analyzes usage of string comparison overloads (Contains, StartsWith, EndsWith) in LINQ queries that might not be translatable to SQL. Diagnostic ID: LC020
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class StringContainsWithComparisonAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "LC020";
    private const string Category = "Performance";
    private static readonly LocalizableString Title = "Avoid untranslatable string comparison overloads";

    private static readonly LocalizableString MessageFormat =
        "The method '{0}' with a StringComparison argument is used in a LINQ query. This often cannot be translated to SQL and may cause client-side evaluation.";

    private static readonly LocalizableString Description =
        "Using StringComparison overloads in LINQ to Entities queries often leads to translation failures or client-side evaluation. Use the simple overload instead.";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId, Title, MessageFormat, Category, DiagnosticSeverity.Warning, true, Description, helpLinkUri: RuleCatalog.DocumentationSiteUri + "LC020_StringContainsWithComparison.html");

    private static readonly ImmutableHashSet<string> TargetMethods = ImmutableHashSet.Create(
        "Contains", "StartsWith", "EndsWith"
    );

    private static readonly ImmutableArray<DiagnosticDescriptor> Descriptors = ImmutableArray.Create(Rule);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => Descriptors;

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;

        if (method.ContainingType.SpecialType != SpecialType.System_String) return;
        if (!TargetMethods.Contains(method.Name)) return;

        var hasStringComparison = invocation.Arguments.Any(IsStringComparisonArgument);

        if (!hasStringComparison) return;

        var lambdaParameters = GetQueryableExpressionLambdaParameters(invocation);

        // The query column can reach the comparison through the receiver (u.Name.Contains("x", cmp))
        // or through an argument ("admin".Contains(u.Name, cmp)). Either column-derived operand
        // defeats SQL translation of the StringComparison overload (EF throws at runtime), so both
        // must be considered — passing the whole invocation reuses the IInvocationOperation arm of
        // ReceiverDependsOnParameter, which walks the instance and every argument.
        if (lambdaParameters.Any(parameter => ReceiverDependsOnParameter(invocation, parameter)))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation(), method.Name));
        }
    }

    private static bool IsStringComparisonArgument(IArgumentOperation argument)
    {
        var parameterType = argument.Parameter?.Type;
        var valueType = argument.Value.Type;

        return IsStringComparison(parameterType) || IsStringComparison(valueType);
    }

    private static bool IsStringComparison(ITypeSymbol? type)
    {
        return type?.Name == nameof(System.StringComparison) &&
               type.ContainingNamespace?.ToString() == "System";
    }

    private static bool ReceiverDependsOnParameter(IOperation? operation, IParameterSymbol parameter)
    {
        if (operation is null) return false;

        operation = operation.UnwrapConversions();

        return operation switch
        {
            IParameterReferenceOperation parameterReference =>
                SymbolEqualityComparer.Default.Equals(parameterReference.Parameter, parameter),
            IPropertyReferenceOperation propertyReference =>
                ReceiverDependsOnParameter(propertyReference.Instance, parameter) ||
                propertyReference.Arguments.Any(argument => ReceiverDependsOnParameter(argument.Value, parameter)),
            IFieldReferenceOperation fieldReference =>
                ReceiverDependsOnParameter(fieldReference.Instance, parameter),
            IInvocationOperation invocation =>
                ReceiverDependsOnParameter(invocation.Instance, parameter) ||
                invocation.Arguments.Any(argument => ReceiverDependsOnParameter(argument.Value, parameter)),
            IBinaryOperation binary =>
                ReceiverDependsOnParameter(binary.LeftOperand, parameter) ||
                ReceiverDependsOnParameter(binary.RightOperand, parameter),
            ICoalesceOperation coalesce =>
                ReceiverDependsOnParameter(coalesce.Value, parameter) ||
                ReceiverDependsOnParameter(coalesce.WhenNull, parameter),
            IConditionalAccessOperation conditionalAccess =>
                ReceiverDependsOnParameter(conditionalAccess.Operation, parameter) ||
                ReceiverDependsOnParameter(conditionalAccess.WhenNotNull, parameter),
            IConditionalAccessInstanceOperation when operation.Parent?.Parent is IConditionalAccessOperation conditionalAccess =>
                ReceiverDependsOnParameter(conditionalAccess.Operation, parameter),
            _ => false
        };
    }
}
