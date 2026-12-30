using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace LinqContraband.Extensions;

public static partial class AnalysisExtensions
{
    /// <summary>
    /// The loop's body runs at most once, so work inside it is not repeated per item:
    /// <list type="bullet">
    /// <item>a <c>foreach</c> over a LanguageExt <c>Option&lt;T&gt;</c>, which holds zero or one value
    /// (<c>foreach (var user in maybeUser) { ... }</c> is that library's idiom for "if present"), or over the
    /// sequence form of an <c>Option&lt;T&gt;</c> or <c>Either&lt;L, R&gt;</c>
    /// (<c>foreach (var list in maybeList.RightToSeq()) { ... }</c>), which holds the same zero or one value;</item>
    /// <item>a loop whose body ends in a top-level <c>return</c>, <c>throw</c>, <c>break</c> or <c>yield break</c>
    /// and contains no <c>continue</c> or <c>goto</c> that could start another pass.</item>
    /// </list>
    /// </summary>
    public static bool RunsAtMostOnce(this ILoopOperation loop)
    {
        if (loop is IForEachLoopOperation forEach)
        {
            var collection = forEach.Collection.UnwrapConversions();
            if (IsZeroOrOneValueContainer(collection.Type) || IsZeroOrOneValueSequence(collection))
                return true;
        }

        var body = loop.Syntax switch
        {
            CommonForEachStatementSyntax forEachStatement => forEachStatement.Statement,
            ForStatementSyntax forStatement => forStatement.Statement,
            WhileStatementSyntax whileStatement => whileStatement.Statement,
            DoStatementSyntax doStatement => doStatement.Statement,
            _ => null
        };

        if (body is not BlockSyntax { Statements.Count: > 0 } block || !ExitsLoop(block.Statements[block.Statements.Count - 1]))
            return false;

        foreach (var node in block.DescendantNodes(descendIntoChildren: node => !IsNestedFunction(node)))
        {
            if (node is GotoStatementSyntax)
                return false;

            if (node is ContinueStatementSyntax continueStatement && ReferenceEquals(NearestLoop(continueStatement), loop.Syntax))
                return false;
        }

        return true;
    }

    /// <summary>
    /// The loop walks a list whose length the source code fixes, so the work inside it does not grow with the
    /// data: <c>foreach (var role in new[] { "Admin", "User" })</c> or
    /// <c>foreach (var status in Enum.GetValues&lt;Status&gt;())</c>. See <see cref="IsSequenceFixedInSource"/>.
    /// </summary>
    public static bool IteratesItemsFixedInSource(this ILoopOperation loop, CancellationToken cancellationToken = default)
    {
        return loop is IForEachLoopOperation forEach && forEach.Collection.IsSequenceFixedInSource(cancellationToken);
    }

    /// <summary>
    /// A LINQ sequence with a constant cap of at most one cannot cause repeated work,
    /// whether enumerated by foreach or a per-element callback. Also accept a
    /// sequence written out where it is used: an array with an initializer (<c>new[] { a, b }</c>), a
    /// collection built from added items alone (<c>new List&lt;int&gt; { 1, 2 }</c>, with no constructor argument or
    /// member initializer that could carry data), or the values or names of an enum, also behind <c>Cast&lt;T&gt;()</c>. A local counts when
    /// its one assignment in the method is such an array or enum call: an array cannot grow afterwards, a list can.
    /// </summary>
    public static bool IsSequenceFixedInSource(this IOperation sequence, CancellationToken cancellationToken = default)
    {
        var current = UnwrapEnumCast(sequence.UnwrapConversions());
        if (IsInlineArrayOrEnumValues(current) || IsSingleItemLinqSequence(current))
            return true;

        if (current is IObjectCreationOperation { Arguments.Length: 0, Initializer: { } initializer })
            return IsListOfAddedItems(initializer);

        if (current is not ILocalReferenceOperation localReference ||
            localReference.FindOwningExecutableRoot() is not { } executableRoot)
        {
            return false;
        }

        var assignments = LocalAssignmentCache.GetAssignments(executableRoot, localReference.Local, cancellationToken);
        return assignments.Count == 1 &&
               assignments[0].SpanStart < localReference.Syntax.SpanStart &&
               IsInlineArrayOrEnumValues(UnwrapEnumCast(assignments[0].Value.UnwrapConversions()));
    }

    /// <summary>
    /// <c>{ 1, 2, 3 }</c>: one <c>Add</c> per item written. A member initializer (<c>{ Items = ids }</c>) can hand
    /// the object any amount of data.
    /// </summary>
    private static bool IsListOfAddedItems(IObjectOrCollectionInitializerOperation initializer)
    {
        foreach (var item in initializer.Initializers)
        {
            if (item is not IInvocationOperation { TargetMethod.Name: "Add" })
                return false;
        }

        return true;
    }

    private static IOperation UnwrapEnumCast(IOperation sequence)
    {
        while (sequence is IInvocationOperation { TargetMethod.Name: "Cast" or "OfType" } cast &&
               (cast.TargetMethod.ReducedFrom ?? cast.TargetMethod).ContainingType is
               {
                   Name: "Enumerable",
                   ContainingNamespace: { Name: "Linq", ContainingNamespace.Name: "System" }
               } &&
               cast.GetInvocationReceiver() is { } receiver)
        {
            sequence = receiver;
        }

        return sequence;
    }

    private static bool IsInlineArrayOrEnumValues(IOperation sequence)
    {
        return sequence is IArrayCreationOperation { Initializer: not null } ||
               sequence is IInvocationOperation
               {
                   TargetMethod:
                   {
                       Name: "GetValues" or "GetNames",
                       ContainingType.SpecialType: SpecialType.System_Enum
                   }
               };
    }

    /// <summary>
    /// Every path that runs <paramref name="operation"/> then leaves <paramref name="loop"/> before another pass:
    /// the operation sits in a <c>return</c> or <c>throw</c>, or a later statement of a block it is in is a
    /// <c>return</c>, <c>throw</c>, <c>yield break</c> or a <c>break</c> out of this loop, with no <c>continue</c> or
    /// <c>goto</c> in between (<c>if (match) { await db.SaveChangesAsync(); return; }</c>). A statement that holds the
    /// operation and can itself <c>continue</c> (<c>if (db.SaveChanges() &gt; 0) continue; break;</c>) does not count, and
    /// neither does any operation inside a <c>try</c> whose <c>catch</c> is inside the loop: an exception thrown before
    /// the exit lands in that <c>catch</c>, which can carry on to another pass.
    /// </summary>
    public static bool LeavesLoopAfter(this IOperation operation, ILoopOperation loop)
    {
        var loopSyntax = loop.Syntax;
        var loopBody = loopSyntax switch
        {
            CommonForEachStatementSyntax forEachStatement => forEachStatement.Statement,
            ForStatementSyntax forStatement => forStatement.Statement,
            WhileStatementSyntax whileStatement => whileStatement.Statement,
            DoStatementSyntax doStatement => doStatement.Statement,
            _ => null
        };

        if (loopBody == null || !loopBody.Span.Contains(operation.Syntax.Span) || IsInsideTryWithCatch(operation.Syntax, loopSyntax))
            return false;

        for (SyntaxNode? current = operation.Syntax; current != null && current != loopSyntax; current = current.Parent)
        {
            if (IsNestedFunction(current))
                return false;

            if (current is ReturnStatementSyntax or ThrowStatementSyntax)
                return true;

            // A catch or finally block runs on a path the try body may not have taken; stop looking there.
            if (current is CatchClauseSyntax or FinallyClauseSyntax)
                return false;

            if (current is StatementSyntax statement && current.Parent is BlockSyntax block)
            {
                // The statement holding the operation may branch back to the loop before reaching a later exit.
                if (CanRestartOrJump(statement, loopSyntax))
                    return false;

                var index = block.Statements.IndexOf(statement);
                for (var next = index + 1; next < block.Statements.Count; next++)
                {
                    var following = block.Statements[next];
                    if (IsExitOf(following, loopSyntax))
                        return true;

                    if (CanRestartOrJump(following, loopSyntax))
                        return false;
                }
            }
        }

        return false;
    }

    private static bool IsExitOf(StatementSyntax statement, SyntaxNode loopSyntax)
    {
        if (statement is ReturnStatementSyntax or ThrowStatementSyntax)
            return true;

        if (statement is YieldStatementSyntax yieldStatement)
            return yieldStatement.IsKind(SyntaxKind.YieldBreakStatement);

        return statement is BreakStatementSyntax && ReferenceEquals(NearestBreakTarget(statement), loopSyntax);
    }

    /// <summary>
    /// The node is in the body of a <c>try</c> with a <c>catch</c> inside the loop. Every later exit on the node's path is
    /// inside that <c>try</c> too, so an exception before the exit can be handled and the loop carries on.
    /// </summary>
    private static bool IsInsideTryWithCatch(SyntaxNode node, SyntaxNode loopSyntax)
    {
        for (SyntaxNode? child = node, current = node.Parent;
             current != null && current != loopSyntax;
             child = current, current = current.Parent)
        {
            if (current is TryStatementSyntax { Catches.Count: > 0 } tryStatement && child == tryStatement.Block)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The statement can leave its block without leaving <paramref name="loopSyntax"/>: a <c>goto</c>, a <c>continue</c>
    /// of a loop outside the statement, or a <c>break</c> of a <c>switch</c> or loop outside the statement other than
    /// <paramref name="loopSyntax"/> itself. Either way a later exit in the block can be skipped.
    /// </summary>
    private static bool CanRestartOrJump(StatementSyntax statement, SyntaxNode loopSyntax)
    {
        foreach (var node in statement.DescendantNodesAndSelf(descendIntoChildren: node => !IsNestedFunction(node)))
        {
            if (node is GotoStatementSyntax)
                return true;

            if (node is ContinueStatementSyntax continueStatement && IsOutside(NearestLoop(continueStatement), statement))
                return true;

            if (node is BreakStatementSyntax breakStatement &&
                NearestBreakTarget(breakStatement) is { } target &&
                !ReferenceEquals(target, loopSyntax) &&
                IsOutside(target, statement))
                return true;
        }

        return false;
    }

    private static bool IsOutside(SyntaxNode? target, SyntaxNode statement)
    {
        return target != null && !statement.Span.Contains(target.Span);
    }

    private static SyntaxNode? NearestBreakTarget(SyntaxNode node)
    {
        for (var current = node.Parent; current != null; current = current.Parent)
        {
            if (current is CommonForEachStatementSyntax or ForStatementSyntax or WhileStatementSyntax or DoStatementSyntax or SwitchStatementSyntax)
                return current;

            if (IsNestedFunction(current))
                return null;
        }

        return null;
    }

    private static bool ExitsLoop(StatementSyntax statement)
    {
        return statement is ReturnStatementSyntax or ThrowStatementSyntax or BreakStatementSyntax ||
               statement is YieldStatementSyntax yieldStatement && yieldStatement.IsKind(SyntaxKind.YieldBreakStatement);
    }

    private static SyntaxNode? NearestLoop(SyntaxNode node)
    {
        for (var current = node.Parent; current != null; current = current.Parent)
        {
            if (current is CommonForEachStatementSyntax or ForStatementSyntax or WhileStatementSyntax or DoStatementSyntax)
                return current;

            if (IsNestedFunction(current))
                return null;
        }

        return null;
    }

    private static bool IsNestedFunction(SyntaxNode node)
    {
        return node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax;
    }

    // Walk backwards with the largest input that still yields at most one item.
    // Skip relaxes the bound, Append tightens it. Several int counts can accumulate.
    private static bool IsSingleItemLinqSequence(IOperation sequence)
    {
        long remaining = 1;
        while (sequence is IInvocationOperation call)
        {
            var method = call.TargetMethod.ReducedFrom ?? call.TargetMethod;
            if (method.ContainingType is not
                {
                    Name: "Enumerable" or "Queryable",
                    ContainingNamespace: { Name: "Linq", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } }
                })
                return false;

            if (method.Name == "Empty")
                return true;
            if (method.Name is "Append" or "Prepend")
            {
                if (remaining == 0)
                    return false;
                remaining--;
            }
            else if (method.Name == "DefaultIfEmpty")
            {
                if (remaining == 0)
                    return false;
            }
            else if (method.Name is not ("Where" or "Select" or "Skip" or "SkipLast" or
                "Take" or "TakeLast" or "Repeat" or "Range" or "Distinct" or "OrderBy" or
                "OrderByDescending" or "ThenBy" or "ThenByDescending" or "Reverse" or "AsQueryable" or
                "AsEnumerable" or "ToList" or "ToArray"))
                return false;

            // Named arguments can put the predicate or count before the source.
            IOperation? source = null;
            foreach (var argument in call.Arguments)
            {
                if (argument.Parameter?.Ordinal == 0)
                    source = argument.Value.UnwrapConversions();
                else if (argument.Parameter?.Name == "count" &&
                         argument.Value.ConstantValue is { HasValue: true, Value: int count })
                {
                    if (method.Name is "Skip" or "SkipLast")
                    {
                        if (count > 0) remaining += count;
                    }
                    else if (count <= remaining)
                        return true;
                }
            }
            if (method.Name is "Range" or "Repeat")
                return false;
            if (source == null)
                return false;
            sequence = source;
        }

        return false;
    }

    private static bool IsZeroOrOneValueContainer(ITypeSymbol? type)
    {
        return type is INamedTypeSymbol { Arity: 1, Name: "Option" or "OptionUnsafe" } named &&
               named.ContainingNamespace is { Name: "LanguageExt", ContainingNamespace.IsGlobalNamespace: true };
    }

    /// <summary>
    /// <c>option.ToSeq()</c>, <c>either.RightToSeq()</c> and their list, array and enumerable forms: the zero or one
    /// value of a LanguageExt <c>Option&lt;T&gt;</c> or <c>Either&lt;L, R&gt;</c> as a sequence.
    /// </summary>
    private static bool IsZeroOrOneValueSequence(IOperation collection)
    {
        if (collection is not IInvocationOperation { Instance: { } receiver, Arguments.Length: 0 } invocation)
            return false;

        var receiverType = receiver.UnwrapConversions().Type;
        if (IsZeroOrOneValueContainer(receiverType))
            return invocation.TargetMethod.Name is "ToSeq" or "ToList" or "ToArray" or "AsEnumerable";

        return receiverType is INamedTypeSymbol { Arity: 2, Name: "Either" or "EitherUnsafe" } named &&
               named.ContainingNamespace is { Name: "LanguageExt", ContainingNamespace.IsGlobalNamespace: true } &&
               invocation.TargetMethod.Name is "RightToSeq" or "LeftToSeq" or "RightToList" or "LeftToList" or
                   "RightToArray" or "LeftToArray" or "RightAsEnumerable" or "LeftAsEnumerable" or
                   "ToSeq" or "ToList" or "ToArray" or "AsEnumerable";
    }
}
