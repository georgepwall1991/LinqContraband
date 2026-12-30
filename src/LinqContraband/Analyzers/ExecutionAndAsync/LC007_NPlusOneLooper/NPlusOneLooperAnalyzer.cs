using System.Collections.Immutable;
using LinqContraband.Catalog;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC007_NPlusOneLooper;

/// <summary>
/// Analyzes database execution inside loops, causing N+1 query problems. Diagnostic ID: LC007
/// </summary>
/// <remarks>
/// <para><b>Why this matters:</b> Executing database work once per loop iteration multiplies latency, load, and query cost.
/// This includes direct lookups, explicit loading, query materialization, and EF set-based executors when they run inside
/// a loop body. The rule intentionally prefers proof over guesswork: it reports only when EF-backed execution and
/// per-iteration execution are both provable.</para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class NPlusOneLooperAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "LC007";
    private const string Category = "Performance";
    private const string HelpLinkUri = RuleCatalog.DocumentationSiteUri + "LC007_NPlusOneLooper.html";

    private static readonly LocalizableString Title = "N+1 Problem: Database execution inside loop";

    private static readonly LocalizableString MessageFormat =
        "Executing '{0}' inside a loop causes N+1 database operations. Fetch data in bulk or eager load before the loop.";

    private static readonly LocalizableString Description =
        "Running EF Core database execution inside a loop causes one database operation per iteration. This includes Find/FindAsync, explicit loading, query materializers, aggregates, and EF set-based executors when the query source is provably EF-backed.";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        Title,
        MessageFormat,
        Category,
        DiagnosticSeverity.Warning,
        true,
        Description,
        helpLinkUri: HelpLinkUri);

    private static readonly LocalizableString HelperCallMessageFormat =
        "'{0}' runs '{1}' on every iteration of the loop, causing N+1 database operations. Fetch data in bulk or eager load before the loop.";

    /// <summary>
    /// LC007 reported on a loop's call to a helper method that runs the query. The host accepts any diagnostic whose
    /// ID a supported descriptor declares, so this variant message shares LC007's ID and stays out of
    /// <see cref="SupportedDiagnostics"/>: tests and tools keep resolving LC007 to a single descriptor.
    /// </summary>
    public static readonly DiagnosticDescriptor HelperCallRule = new(
        DiagnosticId,
        Title,
        HelperCallMessageFormat,
        Category,
        DiagnosticSeverity.Warning,
        true,
        Description,
        helpLinkUri: HelpLinkUri);

    private static readonly LocalizableString PerElementLambdaMessageFormat =
        "Executing '{0}' inside the lambda passed to '{1}' runs it once per element, causing N+1 database operations. Fetch data in bulk or eager load before iterating.";

    /// <summary>
    /// LC007 reported on a database execution inside a lambda that an in-memory operator runs once per element
    /// (<c>ids.Select(id => db.Users.Find(id))</c>). Like <see cref="HelperCallRule"/>, it shares LC007's ID and
    /// stays out of <see cref="SupportedDiagnostics"/>.
    /// </summary>
    public static readonly DiagnosticDescriptor PerElementLambdaRule = new(
        DiagnosticId,
        Title,
        PerElementLambdaMessageFormat,
        Category,
        DiagnosticSeverity.Warning,
        true,
        Description,
        helpLinkUri: HelpLinkUri);

    private static readonly LocalizableString PerElementLambdaHelperCallMessageFormat =
        "'{0}' runs '{1}' for every element '{2}' processes, causing N+1 database operations. Fetch data in bulk or eager load before iterating.";

    /// <summary>
    /// <see cref="HelperCallRule"/> for a helper called from a per-element lambda, or passed to the operator as a
    /// method group (<c>ids.Select(id => Load(id))</c>, <c>ids.Select(Load)</c>). It shares LC007's ID and stays out of <see cref="SupportedDiagnostics"/>.
    /// </summary>
    public static readonly DiagnosticDescriptor PerElementLambdaHelperCallRule = new(
        DiagnosticId,
        Title,
        PerElementLambdaHelperCallMessageFormat,
        Category,
        DiagnosticSeverity.Warning,
        true,
        Description,
        helpLinkUri: HelpLinkUri);

    private static readonly ImmutableArray<DiagnosticDescriptor> Descriptors = ImmutableArray.Create(Rule);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => Descriptors;

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(compilationContext =>
        {
            var helperCache = NPlusOneLooperHelperCache.For(compilationContext.Compilation);
            compilationContext.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, helperCache),
                OperationKind.Invocation);
            compilationContext.RegisterOperationAction(
                operationContext => AnalyzeMethodReference(operationContext, helperCache),
                OperationKind.MethodReference);
        });
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context, NPlusOneLooperHelperCache helperCache)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var match = NPlusOneLooperAnalysis.AnalyzeInvocation(invocation, context.CancellationToken);
        if (match == null)
        {
            ReportHelperCall(context, invocation, helperCache);
            return;
        }

        var properties = ImmutableDictionary.CreateBuilder<string, string?>();
        properties[NPlusOneLooperDiagnosticProperties.PatternKind] = match.PatternKind;
        properties[NPlusOneLooperDiagnosticProperties.MethodName] = match.MethodName;
        properties[NPlusOneLooperDiagnosticProperties.LoopKind] = match.LoopKind;
        properties[NPlusOneLooperDiagnosticProperties.FixerEligible] = match.FixerEligible ? "true" : "false";

        context.ReportDiagnostic(
            match.OperatorName == null
                ? Diagnostic.Create(Rule, invocation.Syntax.GetLocation(), properties.ToImmutable(), match.MethodName)
                : Diagnostic.Create(
                    PerElementLambdaRule,
                    invocation.Syntax.GetLocation(),
                    properties.ToImmutable(),
                    match.MethodName,
                    match.OperatorName));
    }
}
