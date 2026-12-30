using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC045_MissingInclude;

public sealed partial class MissingIncludeAnalyzer
{
    // A single virtual navigation on one proxy costs a bounded extra read.
    // Keep the missing-data diagnostic for ordinary contexts and nonvirtual properties.
    private static bool IsSingleProxyRead(NavigationAccess access, INamedTypeSymbol entity)
    {
        if (access.Path.IndexOf('.') >= 0 ||
            entity.GetMembers(access.Path) is not { Length: 1 } members ||
            members[0] is not IPropertySymbol { IsVirtual: true, IsSealed: false })
            return false;

        foreach (var node in access.Syntax.Ancestors())
        {
            if (node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or
                CommonForEachStatementSyntax or ForStatementSyntax or WhileStatementSyntax or DoStatementSyntax)
                return false;
        }
        return true;
    }

    private static bool HasDirectProxySetup(INamedTypeSymbol type, MissingIncludeAnalysisContext context)
    {
        foreach (var symbol in type.GetMembers("OnConfiguring"))
        {
            if (symbol is not IMethodSymbol { IsOverride: true, Parameters.Length: 1 } method ||
                method.DeclaringSyntaxReferences.Length != 1 ||
                method.DeclaringSyntaxReferences[0].GetSyntax(context.CancellationToken)
                    is not MethodDeclarationSyntax { Body.Statements: { Count: > 0 } statements } ||
                statements[statements.Count - 1] is not ExpressionStatementSyntax last ||
                last.Expression is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } ||
                member.Name.Identifier.ValueText != "UseLazyLoadingProxies")
                continue;

            return context.Compilation.TryGetOwnedSemanticModel(last.SyntaxTree, out var model) &&
                model.GetOperation(last.Expression, context.CancellationToken) is IInvocationOperation
                {
                    TargetMethod.ContainingType.Name: "ProxiesExtensions",
                    Arguments.Length: 2
                } call &&
                TryGetTopLevelConfigurationExecution(call, model, out var unconditional) && unconditional &&
                call.Arguments[0].Value is IParameterReferenceOperation builder &&
                call.Arguments[1].Value.ConstantValue is { HasValue: true, Value: true } &&
                call.TargetMethod.ContainingNamespace.IsEfCoreRoot() &&
                SymbolEqualityComparer.Default.Equals(builder.Parameter, method.Parameters[0]);
        }
        return false;
    }
}
