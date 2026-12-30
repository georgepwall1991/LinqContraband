using System.Threading;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Analyzers.LC007_NPlusOneLooper;

internal static partial class NPlusOneLooperAnalysis
{
    internal static IMethodSymbol? ConcreteImplementation(IInvocationOperation call, CancellationToken token)
    {
        if (call.TargetMethod.ContainingType?.TypeKind != TypeKind.Interface ||
            call.Instance is not ILocalReferenceOperation local ||
            !TryGetSingleAssignedLocalValue(local.Local, call, token, out var value) ||
            value.UnwrapConversions() is not IObjectCreationOperation { Type: INamedTypeSymbol type })
            return null;

        return type.FindImplementationForInterfaceMember(call.TargetMethod) as IMethodSymbol;
    }

    private static bool TryMatchIndirectExecution(
        IInvocationOperation call, CancellationToken token, out NPlusOneLoopMatch match)
    {
        match = null!;
        var method = call.TargetMethod;
        if (method.Name is "ExecuteSql" or "ExecuteSqlAsync" or "ExecuteSqlRaw" or "ExecuteSqlRawAsync"
                or "ExecuteSqlInterpolated" or "ExecuteSqlInterpolatedAsync" &&
            method.ContainingType.ToDisplayString() == "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions")
        {
            match = new NPlusOneLoopMatch(NPlusOneLooperDiagnosticProperties.EfSetBasedExecutor, method.Name, "", false);
            return true;
        }

        if (method.MethodKind != MethodKind.DelegateInvoke || call.SemanticModel == null)
            return false;

        IOperation? value = null;
        if (call.Instance is ILocalReferenceOperation local)
            TryGetSingleAssignedLocalValue(local.Local, call, token, out value);
        else if (call.Instance is IFieldReferenceOperation { Field: { IsReadOnly: true } field } &&
                 field.DeclaringSyntaxReferences.Length == 1 &&
                 field.DeclaringSyntaxReferences[0].GetSyntax(token) is VariableDeclaratorSyntax { Initializer.Value: { } init } &&
                 call.SemanticModel.Compilation.TryGetOwnedSemanticModel(init.SyntaxTree, out var model) &&
                 !ConstructorCanReplace(field, model.Compilation, token))
            value = model.GetOperation(init, token);

        // A compiled sequence can still be deferred. Require a scalar terminal in the query body.
        if (value is IInvocationOperation { TargetMethod.Name: "CompileQuery" or "CompileAsyncQuery" } factory &&
            factory.TargetMethod.ContainingType.ToDisplayString() == "Microsoft.EntityFrameworkCore.EF" &&
            factory.Arguments.Length == 1)
            value = factory.Arguments[0].Value.UnwrapConversions();

        if (value is IDelegateCreationOperation creation)
            value = creation.Target;
        return value is IAnonymousFunctionOperation lambda && TryGetLambdaExecution(lambda, token, out match);
    }

    private static bool ConstructorCanReplace(IFieldSymbol field, Compilation compilation, CancellationToken token)
    {
        var constructors = field.IsStatic ? field.ContainingType.StaticConstructors : field.ContainingType.InstanceConstructors;
        foreach (var constructor in constructors)
        foreach (var reference in constructor.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(token) is not ConstructorDeclarationSyntax syntax)
                continue;

            foreach (var node in syntax.DescendantNodes())
            {
                if (node is not IdentifierNameSyntax name || name.Identifier.ValueText != field.Name)
                    continue;
                if (name.FirstAncestorOrSelf<AssignmentExpressionSyntax>() is not { } assignment ||
                    !assignment.Left.Span.Contains(name.Span))
                {
                    if (name.FirstAncestorOrSelf<ArgumentSyntax>() is not { RefKindKeyword.ValueText: "ref" or "out" })
                        continue;
                }
                if (!compilation.TryGetOwnedSemanticModel(syntax.SyntaxTree, out var model))
                    return true;
                if (model.GetSymbolInfo(name, token).Symbol is IFieldSymbol candidate &&
                    SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, field.OriginalDefinition))
                    return true;
            }
        }

        return false;
    }

    private static bool TryGetLambdaExecution(
        IAnonymousFunctionOperation lambda, CancellationToken token, out NPlusOneLoopMatch match)
    {
        foreach (var op in DescendantsInSameBody(lambda.Body))
        {
            token.ThrowIfCancellationRequested();
            // Following another delegate here could recurse through mutually captured locals.
            if (op is IInvocationOperation invocation && invocation.TargetMethod.MethodKind != MethodKind.DelegateInvoke &&
                TryMatchDatabaseExecution(invocation, token, out var execution))
            {
                match = new NPlusOneLoopMatch(execution.PatternKind, execution.MethodName, "", false);
                return true;
            }
        }

        match = null!;
        return false;
    }

    // Bind the argument to the exact parameter the callee consumes inside its loop.
    // The result belongs to this call site only. Other callers may supply in-memory data.
    private static NPlusOneHelperCallMatch? AnalyzeIteratorArguments(
        IInvocationOperation call, NPlusOneLooperHelperCache cache, CancellationToken token)
    {
        var method = call.TargetMethod.OriginalDefinition;
        if (call.Arguments.Length < 2 || call.IsVirtual || method.DeclaringSyntaxReferences.Length == 0)
            return null;

        foreach (var argument in call.Arguments)
        {
            if (argument.Parameter is not { } parameter || parameter.Ordinal >= method.Parameters.Length)
                continue;

            var value = argument.Value.UnwrapConversions();
            var lambda = (value as IDelegateCreationOperation)?.Target as IAnonymousFunctionOperation;
            if (lambda == null && (!parameter.Type.IsIQueryable() || !IsProvenEfQuerySource(value, token)))
                continue;

            if (IsInsideExpressionTree(call) || !TryGetHelperBody(method, cache, token, out var body))
                continue;

            var source = method.Parameters[parameter.Ordinal];
            foreach (var operation in DescendantsInSameBody(body))
            {
                token.ThrowIfCancellationRequested();
                if (operation is not IInvocationOperation inner ||
                    inner.GetInvocationReceiver()?.UnwrapConversions() is not IParameterReferenceOperation receiver ||
                    !SymbolEqualityComparer.Default.Equals(receiver.Parameter, source) ||
                    FindPerIterationLoop(inner, token) is not IForEachLoopOperation loop ||
                    loop.Collection.UnwrapConversions() is not IParameterReferenceOperation sequence)
                    continue;

                foreach (var input in call.Arguments)
                {
                    if (input.Parameter?.Ordinal != sequence.Parameter.Ordinal ||
                        input.Value.UnwrapConversions().IsSequenceFixedInSource(token))
                        continue;

                    if (ReplacesInput(body, source, sequence.Parameter, token))
                        break;

                    if (lambda != null && inner.TargetMethod.MethodKind == MethodKind.DelegateInvoke &&
                        TryGetLambdaExecution(lambda, token, out var execution))
                        return new NPlusOneHelperCallMatch(method.Name, execution.MethodName, loop.GetLoopKind());

                    if (lambda == null && ImmediateQueryExecutionMethods.Contains(inner.TargetMethod.Name) &&
                        IsLinqOrEfCoreMethod(inner.TargetMethod))
                        return new NPlusOneHelperCallMatch(method.Name, inner.TargetMethod.Name, loop.GetLoopKind());
                }
            }
        }
        return null;
    }

    // A callee can replace either the database work or the collection it iterates.
    // Inspect writes only after proving the matching loop and parameter binding.
    private static bool ReplacesInput(
        IOperation body, IParameterSymbol work, IParameterSymbol items, CancellationToken token)
    {
        foreach (var op in body.Descendants())
        {
            token.ThrowIfCancellationRequested();
            if (op is not IParameterReferenceOperation reference ||
                (!SymbolEqualityComparer.Default.Equals(reference.Parameter, work) &&
                 !SymbolEqualityComparer.Default.Equals(reference.Parameter, items)))
                continue;

            IOperation target = reference;
            while (target.Parent is ITupleOperation tuple)
                target = tuple;
            if (target.Parent is IAssignmentOperation assignment && assignment.Target == target ||
                target.Parent is IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out } ||
                target.Syntax.Parent is RefExpressionSyntax)
                return true;
        }
        return false;
    }
}
