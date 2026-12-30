using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Extensions;

/// <summary>
/// How much an <see cref="InMemoryQueryProvenance"/> walk has to prove.
/// </summary>
internal enum InMemoryQueryProof
{
    /// <summary>
    /// The query runs on LINQ to Objects. Used to stay quiet (LC008), so it also accepts an interface-typed
    /// sequence whose element type no <c>DbContext</c> maps, and walks through any library query operator.
    /// </summary>
    InMemory,

    /// <summary>
    /// The query is an <c>EnumerableQuery&lt;T&gt;</c>, which does not implement <c>IAsyncEnumerable&lt;T&gt;</c>, so
    /// EF Core's async operators throw on it. Used to report (LC060), so it only walks through
    /// <c>System.Linq.Queryable</c> operators and EF Core's non-executing query operators (which hand back a
    /// non-EF source unchanged), and only accepts an <c>AsQueryable()</c> source that is a concrete collection
    /// that cannot be enumerated asynchronously, or the result of a LINQ to Objects operator.
    /// </summary>
    AsyncIncapable
}

/// <summary>
/// Proves that a query runs on LINQ to Objects, so a sync terminal on it does no I/O and an async
/// EF Core operator on it throws ("The source IQueryable doesn't implement IAsyncEnumerable").
/// Beyond the shared <see cref="InMemoryQueryableProvenance"/> walk it follows a local through
/// every write in its method (each must be in-memory-rooted or composed from the same local)
/// and follows calls to non-overridable source helpers whose returned query is composed only
/// from one <c>IQueryable</c> parameter, continuing with that call's argument. Anything else
/// (a parameter, field, property, <c>DbSet</c>, or a helper whose body it cannot see) is not proven.
/// </summary>
internal sealed class InMemoryQueryProvenance
{
    private const int MaxDepth = 32;
    private const int NotPassThrough = -2;
    private const int NoParameterNeeded = -1;

    private readonly Compilation compilation;
    private readonly InMemoryQueryProof proof;
    private readonly ConcurrentDictionary<IMethodSymbol, int> helperSummaries =
        new(SymbolEqualityComparer.Default);

    public InMemoryQueryProvenance(Compilation compilation, InMemoryQueryProof proof = InMemoryQueryProof.InMemory)
    {
        this.compilation = compilation;
        this.proof = proof;
    }

    public bool IsProvablyInMemory(IOperation? operation)
    {
        return Walk(operation, null, new HashSet<ISymbol>(SymbolEqualityComparer.Default), new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default), 0);
    }

    /// <param name="passThroughParameter">Inside a helper body: the parameter whose incoming value counts as proven.</param>
    /// <param name="inProgress">Locals and parameters whose writes are being checked; a read of one is the induction step.</param>
    private bool Walk(
        IOperation? operation,
        IParameterSymbol? passThroughParameter,
        HashSet<ISymbol> inProgress,
        HashSet<IMethodSymbol> helpersInProgress,
        int depth)
    {
        var current = operation;
        for (; current != null && depth < MaxDepth; depth++)
        {
            current = current.UnwrapConversions();
            while (current is ITranslatedQueryOperation query)
                current = query.Operation.UnwrapConversions();

            switch (current)
            {
                case IInvocationOperation invocation:
                {
                    var method = invocation.TargetMethod;
                    var receiver = invocation.GetInvocationReceiver();

                    if (IsQueryableAsQueryable(method))
                    {
                        if (receiver?.Type.IsIQueryable() == true)
                        {
                            current = receiver;
                            continue;
                        }

                        if (proof == InMemoryQueryProof.AsyncIncapable)
                            return IsAsyncIncapableSequence(receiver);

                        return InMemoryQueryableProvenance.IsInMemorySequenceSource(receiver, IsNonEntitySequence);
                    }

                    if (!invocation.Type.IsIQueryable())
                        return false;

                    if (IsOwnedSourceMethod(method))
                        return WalkHelperCall(invocation, passThroughParameter, inProgress, helpersInProgress, depth);

                    // Library query operators (Queryable.Where, EF's AsNoTracking, ...) keep the provider of their source.
                    if (receiver?.Type.IsIQueryable() == true &&
                        (proof == InMemoryQueryProof.AsyncIncapable
                            ? IsProviderPreservingOperator(method)
                            : method.IsExtensionMethod))
                    {
                        current = receiver;
                        continue;
                    }

                    // A helper whose body is not visible (a referenced project or package) is not trusted: it can
                    // return static or injected query state whatever it is handed.
                    return false;
                }

                case IObjectCreationOperation creation:
                    return creation.Type is INamedTypeSymbol { Name: "EnumerableQuery", Arity: 1 } created &&
                           created.ContainingNamespace?.ToDisplayString() == "System.Linq";

                case IConditionalOperation conditional when conditional.WhenFalse != null:
                    return Walk(conditional.WhenTrue, passThroughParameter, inProgress, helpersInProgress, depth + 1) &&
                           Walk(conditional.WhenFalse, passThroughParameter, inProgress, helpersInProgress, depth + 1);

                case ILocalReferenceOperation localReference:
                    return WalkWrites(localReference.Local, localReference, passThroughParameter, inProgress, helpersInProgress, depth);

                case IParameterReferenceOperation parameterReference:
                {
                    if (passThroughParameter == null ||
                        !SymbolEqualityComparer.Default.Equals(parameterReference.Parameter, passThroughParameter) ||
                        passThroughParameter.RefKind is RefKind.Ref or RefKind.Out)
                        return false;

                    return WalkWrites(parameterReference.Parameter, parameterReference, passThroughParameter, inProgress, helpersInProgress, depth);
                }

                default:
                    return false;
            }
        }

        return false;
    }

    /// <summary>
    /// A local (or the pass-through parameter) is proven when every write to it anywhere in its
    /// method is proven, treating reads of itself as proven (<c>q = q.Where(...)</c>). A parameter
    /// also carries its incoming argument, which the caller checks.
    /// </summary>
    private bool WalkWrites(
        ISymbol variable,
        IOperation reference,
        IParameterSymbol? passThroughParameter,
        HashSet<ISymbol> inProgress,
        HashSet<IMethodSymbol> helpersInProgress,
        int depth)
    {
        if (inProgress.Contains(variable))
            return true;

        if (variable is ILocalSymbol { RefKind: not RefKind.None })
            return false;

        var root = reference;
        while (root.Parent != null)
            root = root.Parent;

        var writes = new List<IOperation>();
        foreach (var descendant in root.DescendantsAndSelf())
        {
            switch (descendant)
            {
                case IVariableDeclaratorOperation declarator
                    when SymbolEqualityComparer.Default.Equals(declarator.Symbol, variable):
                    if (declarator.Initializer != null)
                        writes.Add(declarator.Initializer.Value);
                    break;

                case ILocalReferenceOperation local
                    when SymbolEqualityComparer.Default.Equals(local.Local, variable):
                    if (!IsPlainReadOrSimpleWrite(local, writes))
                        return false;
                    break;

                case IParameterReferenceOperation parameter
                    when SymbolEqualityComparer.Default.Equals(parameter.Parameter, variable):
                    if (!IsPlainReadOrSimpleWrite(parameter, writes))
                        return false;
                    break;
            }
        }

        // A local with no write we can see (foreach, pattern or out variable) is not followed.
        if (variable is ILocalSymbol && writes.Count == 0)
            return false;

        inProgress.Add(variable);
        try
        {
            foreach (var write in writes)
            {
                if (!Walk(write, passThroughParameter, inProgress, helpersInProgress, depth + 1))
                    return false;
            }
        }
        finally
        {
            inProgress.Remove(variable);
        }

        return true;
    }

    /// <summary>
    /// A read, or the target of a simple assignment (whose value joins <paramref name="writes"/>).
    /// Any other write (ref/out argument, <c>??=</c>, deconstruction, ref alias) is not followed.
    /// </summary>
    private static bool IsPlainReadOrSimpleWrite(IOperation reference, List<IOperation> writes)
    {
        if (reference is ILocalReferenceOperation { IsDeclaration: true })
            return false;

        var parent = reference.Parent;
        switch (parent)
        {
            case ISimpleAssignmentOperation assignment when assignment.Target == reference:
                if (assignment.IsRef) return false;
                writes.Add(assignment.Value);
                return true;
            case IAssignmentOperation assignment when assignment.Target == reference:
                return false;
            case ICoalesceAssignmentOperation coalesce when coalesce.Target == reference:
                return false;
            case IArgumentOperation argument:
                return argument.Parameter?.RefKind is null or RefKind.None or RefKind.In;
            case ITupleOperation:
            case IDeconstructionAssignmentOperation:
                return false;
            case IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol.RefKind: not RefKind.None } }:
                return false;
            default:
                return true;
        }
    }

    private bool WalkHelperCall(
        IInvocationOperation invocation,
        IParameterSymbol? passThroughParameter,
        HashSet<ISymbol> inProgress,
        HashSet<IMethodSymbol> helpersInProgress,
        int depth)
    {
        var method = invocation.TargetMethod.OriginalDefinition;
        if (!helpersInProgress.Add(method))
            return false;

        try
        {
            var ordinal = GetHelperSummary(method, helpersInProgress);
            if (ordinal == NotPassThrough)
                return false;

            if (ordinal == NoParameterNeeded)
                return true;

            var argument = invocation.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == ordinal);
            return argument != null &&
                   argument.ArgumentKind == ArgumentKind.Explicit &&
                   Walk(argument.Value, passThroughParameter, inProgress, helpersInProgress, depth + 1);
        }
        finally
        {
            helpersInProgress.Remove(method);
        }
    }

    /// <summary>
    /// Which parameter a helper's returned query is composed from: its ordinal,
    /// <see cref="NoParameterNeeded"/> when every return is in-memory by itself, or
    /// <see cref="NotPassThrough"/>.
    /// </summary>
    private int GetHelperSummary(IMethodSymbol method, HashSet<IMethodSymbol> helpersInProgress)
    {
        if (helperSummaries.TryGetValue(method, out var cached))
            return cached;

        var summary = ComputeHelperSummary(method, helpersInProgress);

        // A summary computed while another helper was on the stack may have been cut short by
        // the recursion guard; only cache top-level results.
        if (helpersInProgress.Count == 1)
            helperSummaries.TryAdd(method, summary);

        return summary;
    }

    private int ComputeHelperSummary(IMethodSymbol method, HashSet<IMethodSymbol> helpersInProgress)
    {
        if (method.IsVirtual || method.IsAbstract || method.IsOverride || method.IsAsync ||
            method.IsExtern || method.MethodKind != MethodKind.Ordinary)
            return NotPassThrough;

        var body = GetBodyOperation(method);
        if (body == null)
            return NotPassThrough;

        var returns = body.Descendants()
            .OfType<IReturnOperation>()
            .Where(r => r.Kind == OperationKind.Return && BelongsToBody(r, body))
            .ToList();

        if (returns.Count == 0 || returns.Any(r => r.ReturnedValue == null))
            return NotPassThrough;

        // The helper body starts its own walk at depth 0 so the cached summary does not depend on
        // how deep the caller's chain was; the in-progress sets guarantee termination.
        if (ReturnsProven(returns, null, helpersInProgress))
            return NoParameterNeeded;

        foreach (var parameter in method.Parameters)
        {
            if (!parameter.Type.IsIQueryable() || parameter.RefKind is RefKind.Ref or RefKind.Out)
                continue;

            if (ReturnsProven(returns, parameter, helpersInProgress))
                return parameter.Ordinal;
        }

        return NotPassThrough;
    }

    private bool ReturnsProven(
        List<IReturnOperation> returns,
        IParameterSymbol? parameter,
        HashSet<IMethodSymbol> helpersInProgress)
    {
        var inProgress = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        return returns.All(r => Walk(r.ReturnedValue, parameter, inProgress, helpersInProgress, 0));
    }

    private static bool BelongsToBody(IOperation operation, IOperation body)
    {
        for (var current = operation.Parent; current != null && current != body; current = current.Parent)
        {
            if (current is IAnonymousFunctionOperation or ILocalFunctionOperation)
                return false;
        }

        return true;
    }

    private IOperation? GetBodyOperation(IMethodSymbol method)
    {
        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not MethodDeclarationSyntax declaration ||
                (declaration.Body == null && declaration.ExpressionBody == null))
                continue;

            if (!compilation.TryGetOwnedSemanticModel(declaration.SyntaxTree, out var model))
                return null;

            return model.GetOperation(declaration);
        }

        return null;
    }

    /// <summary>
    /// Declared in this compilation. A helper from a referenced project has syntax references when the
    /// IDE loads that project as a compilation reference, but it is metadata in a command-line build, so
    /// both are treated as library helpers.
    /// </summary>
    private bool IsOwnedSourceMethod(IMethodSymbol method)
    {
        return method.OriginalDefinition.DeclaringSyntaxReferences.Any(r => compilation.ContainsSyntaxTree(r.SyntaxTree));
    }

    /// <summary>
    /// <c>Queryable</c> operators build the next query through the source's provider, and EF Core's non-executing
    /// operators (<c>AsNoTracking</c>, <c>Include</c>, <c>TagWith</c>, ...) return a source that is not an EF Core
    /// query unchanged, so an <c>EnumerableQuery&lt;T&gt;</c> stays one.
    /// </summary>
    private static bool IsProviderPreservingOperator(IMethodSymbol method)
    {
        var original = method.ReducedFrom ?? method;
        if (!original.IsStatic || !original.IsExtensionMethod || original.ContainingType == null)
            return false;

        var containingNamespace = original.ContainingType.ContainingNamespace?.ToDisplayString();
        return original.ContainingType.Name switch
        {
            "Queryable" => containingNamespace == "System.Linq",
            "EntityFrameworkQueryableExtensions" => containingNamespace == "Microsoft.EntityFrameworkCore",
            _ => false
        };
    }

    /// <summary>
    /// A source that <c>Queryable.AsQueryable()</c> wraps in an <c>EnumerableQuery&lt;T&gt;</c>: an array or a class
    /// or struct that is neither queryable nor asynchronously enumerable, the result of a LINQ to Objects operator,
    /// which is never queryable, or an interface-typed local whose every write is one of those
    /// (<c>IList&lt;T&gt; items = new List&lt;T&gt;()</c>). <c>AsEnumerable()</c>, <c>Cast()</c> and <c>OfType()</c>
    /// are not trusted because they can hand back their source, and any other interface-typed source (a parameter,
    /// field or property) may be a <c>DbSet</c> at run time.
    /// </summary>
    private static bool IsAsyncIncapableSequence(
        IOperation? receiver, HashSet<ILocalSymbol>? localsInProgress = null)
    {
        var type = receiver?.Type;
        if (type is IArrayTypeSymbol)
            return true;

        if (type is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } named)
            return !named.IsIQueryable() && !IsAsyncEnumerable(named);

        if (receiver is IInvocationOperation invocation)
            return IsLinqToObjectsIterator(invocation.TargetMethod);

        return receiver is ILocalReferenceOperation localReference &&
               type is INamedTypeSymbol { TypeKind: TypeKind.Interface } interfaceType &&
               !interfaceType.IsIQueryable() &&
               IsAsyncIncapableLocal(localReference,
                   localsInProgress ?? new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default));
    }

    /// <summary>
    /// Every write to the local anywhere in its method, seen through a declaration initializer or a simple
    /// assignment, is an async-incapable sequence. Any other write (ref or out argument, deconstruction, a
    /// <c>foreach</c> or pattern variable) is not followed.
    /// </summary>
    private static bool IsAsyncIncapableLocal(ILocalReferenceOperation reference, HashSet<ILocalSymbol> localsInProgress)
    {
        var local = reference.Local;
        if (local.RefKind != RefKind.None || !localsInProgress.Add(local))
            return false;

        try
        {
            var root = (IOperation)reference;
            while (root.Parent != null)
                root = root.Parent;

            var writes = new List<IOperation>();
            foreach (var descendant in root.DescendantsAndSelf())
            {
                switch (descendant)
                {
                    case IVariableDeclaratorOperation declarator
                        when SymbolEqualityComparer.Default.Equals(declarator.Symbol, local):
                        if (declarator.Initializer != null)
                            writes.Add(declarator.Initializer.Value);
                        break;

                    case ILocalReferenceOperation other
                        when SymbolEqualityComparer.Default.Equals(other.Local, local):
                        if (!IsPlainReadOrSimpleWrite(other, writes))
                            return false;
                        break;
                }
            }

            return writes.Count > 0 &&
                   writes.All(write => IsAsyncIncapableSequence(write.UnwrapConversions(), localsInProgress));
        }
        finally
        {
            localsInProgress.Remove(local);
        }
    }

    private static bool IsAsyncEnumerable(INamedTypeSymbol type)
    {
        return type.AllInterfaces.Any(i =>
            i.Name == "IAsyncEnumerable" &&
            i.Arity == 1 &&
            i.ContainingNamespace?.ToDisplayString() == "System.Collections.Generic");
    }

    private static bool IsLinqToObjectsIterator(IMethodSymbol method)
    {
        var original = method.ReducedFrom ?? method;
        return original.ContainingType is { Name: "Enumerable" } containingType &&
               containingType.ContainingNamespace?.ToDisplayString() == "System.Linq" &&
               original.Name is "Where" or "Select" or "SelectMany" or "OrderBy" or "OrderByDescending" or "ThenBy" or
                   "ThenByDescending" or "Distinct" or "DistinctBy" or "Skip" or "Take" or "Concat" or "Union" or
                   "Intersect" or "Except" or "Reverse" or "GroupBy" or "Zip" or
                   "Empty" or "Range" or "Repeat" or "Append" or "Prepend" or "DefaultIfEmpty" or "TakeWhile" or "SkipWhile";
    }

    /// <summary>
    /// An interface-typed sequence (<c>IEnumerable&lt;T&gt;</c>, <c>IList&lt;T&gt;</c>, ...) could be a
    /// <c>DbSet&lt;T&gt;</c> at run time only when <c>T</c> is an entity. When no <c>DbContext</c> in this
    /// project or its references exposes a <c>DbSet&lt;T&gt;</c>, it is an in-memory sequence, such as
    /// VirtoCommerce's <c>AllRegisteredSettings.AsQueryable()</c>.
    /// </summary>
    private bool IsNonEntitySequence(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Interface } named || named.IsIQueryable())
            return false;

        var enumerable = named.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T
            ? named
            : named.AllInterfaces.FirstOrDefault(i =>
                i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T);
        if (enumerable == null)
            return false;

        var element = enumerable.TypeArguments[0];
        if (element.TypeKind is TypeKind.TypeParameter or TypeKind.Error || element.SpecialType == SpecialType.System_Object)
            return false;

        return !GetEntityTypes().Contains(element);
    }

    private HashSet<ITypeSymbol>? entityTypes;

    private HashSet<ITypeSymbol> GetEntityTypes()
    {
        var existing = entityTypes;
        if (existing != null)
            return existing;

        var found = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        CollectEntityTypes(compilation.Assembly.GlobalNamespace, found);
        foreach (var assembly in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            if (assembly.Name.StartsWith("Microsoft.", System.StringComparison.Ordinal) ||
                assembly.Name.StartsWith("System.", System.StringComparison.Ordinal) ||
                assembly.Name is "System" or "mscorlib" or "netstandard")
                continue;

            CollectEntityTypes(assembly.GlobalNamespace, found);
        }

        entityTypes = found;
        return found;
    }

    private static void CollectEntityTypes(INamespaceSymbol ns, HashSet<ITypeSymbol> found)
    {
        foreach (var member in ns.GetMembers())
        {
            if (member is INamespaceSymbol child)
            {
                CollectEntityTypes(child, found);
            }
            else if (member is INamedTypeSymbol type)
            {
                CollectEntityTypes(type, found);
            }
        }
    }

    private static void CollectEntityTypes(INamedTypeSymbol type, HashSet<ITypeSymbol> found)
    {
        foreach (var nested in type.GetTypeMembers())
            CollectEntityTypes(nested, found);

        if (type.TypeKind != TypeKind.Class || !type.IsDbContext())
            return;

        foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
        {
            if (property.Type is INamedTypeSymbol { TypeArguments.Length: 1 } set && set.IsDbSet())
                found.Add(set.TypeArguments[0]);
        }
    }

    private static bool IsQueryableAsQueryable(IMethodSymbol method)
    {
        var original = method.ReducedFrom ?? method;
        return original.Name == "AsQueryable" &&
               original.ContainingType is { Name: "Queryable" } containingType &&
               containingType.ContainingNamespace?.ToDisplayString() == "System.Linq";
    }
}
