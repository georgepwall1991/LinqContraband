using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Editing;
using Microsoft.CodeAnalysis.Simplification;

namespace LinqContraband.Analyzers.LC049_DecimalMissingPrecision;

/// <summary>
/// Provides code fixes for LC049. Adds [Precision(18, 2)] — EF Core's implicit default —
/// so the mapping becomes explicit without changing the generated column type.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(DecimalMissingPrecisionFixer))]
[Shared]
public sealed class DecimalMissingPrecisionFixer : CodeFixProvider
{
    public sealed override ImmutableArray<string> FixableDiagnosticIds =>
        ImmutableArray.Create(DecimalMissingPrecisionAnalyzer.DiagnosticId);

    public sealed override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null) return;

        var diagnostic = context.Diagnostics.First();
        var token = root.FindToken(diagnostic.Location.SourceSpan.Start);
        if (token.Parent is null) return;

        var propertyDecl = token.Parent.AncestorsAndSelf().OfType<PropertyDeclarationSyntax>().FirstOrDefault();
        if (propertyDecl == null) return;
        // Fluent removals (SetPrecision(null) + SetScale(null)) defeat an
        // attribute: [Precision] cannot undo a removal that runs after it.
        if (diagnostic.Properties.TryGetValue("FluentRemoval", out var removed) &&
            removed == "true")
            return;
        // LC049 can fire on a property that already carries [Precision] when
        // fluent configuration removed its facets; adding a second attribute
        // produces CS0579 (the attribute disallows duplicates). Resolve
        // semantically so aliases like [P(18, 4)] are caught too.
        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken)
            .ConfigureAwait(false);

        // [Precision] exists only on EF Core 6+; on older targets the fix would
        // not compile.
        if (semanticModel?.Compilation.GetTypeByMetadataName(
                "Microsoft.EntityFrameworkCore.PrecisionAttribute") == null)
            return;

        if (semanticModel != null)
        {
            foreach (var attribute in propertyDecl.AttributeLists.SelectMany(l => l.Attributes))
            {
                // Derived attributes (MoneyPrecisionAttribute : PrecisionAttribute)
                // apply precision too — a second [Precision] narrows the scale.
                var attributeType = semanticModel.GetTypeInfo(attribute, context.CancellationToken).Type;
                for (var current = attributeType;
                     current != null;
                     current = current.BaseType)
                {
                    if (current.Name == "PrecisionAttribute" &&
                        current.ContainingNamespace?.ToString() == "Microsoft.EntityFrameworkCore")
                        return;
                }
            }
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                "Add [Precision(18, 2)] attribute",
                c => ApplyFixAsync(context.Document, propertyDecl, c),
                "AddPrecisionAttribute"),
            diagnostic);
    }

    private static async Task<Document> ApplyFixAsync(
        Document document,
        PropertyDeclarationSyntax propertyDecl,
        CancellationToken cancellationToken)
    {
        var editor = await DocumentEditor.CreateAsync(document, cancellationToken).ConfigureAwait(false);

        var indent = GetIndentationTrivia(propertyDecl);
        var attributeList = BuildPrecisionAttributeList();

        PropertyDeclarationSyntax newProperty;
        if (propertyDecl.AttributeLists.Count == 0)
        {
            // No attributes yet: the new list inherits the property's leading trivia
            // (doc comments stay above the attribute) and the property keeps its indent.
            newProperty = propertyDecl
                .WithLeadingTrivia(indent)
                .AddAttributeLists(attributeList
                    .WithLeadingTrivia(propertyDecl.GetLeadingTrivia())
                    .WithTrailingTrivia(NewLineWithIndent(indent)));
        }
        else
        {
            // Existing attributes: append after them on their own line; the property's
            // declaration token already carries the newline + indent before it.
            newProperty = propertyDecl.AddAttributeLists(
                attributeList.WithLeadingTrivia(NewLineWithIndent(indent)));
        }

        editor.ReplaceNode(propertyDecl, newProperty);

        // Adding the EF Core import can make existing names ambiguous (a domain
        // EntityState collides with Microsoft.EntityFrameworkCore.EntityState).
        // Keep the qualified attribute when the import would change bindings.
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        // Only a compilation-unit import covers the whole file; a namespace-scoped
        // using leaves other namespaces unimported, where EnsureUsing would add a
        // file-level import that can ambiguate existing names.
        var importsEf = root is CompilationUnitSyntax unit &&
            unit.Usings.Any(u => u.Name?.ToString() == "Microsoft.EntityFrameworkCore");
        if (!importsEf && await WouldIntroduceAmbiguity(document, cancellationToken).ConfigureAwait(false))
        {
            return editor.GetChangedDocument();
        }

        editor.EnsureUsing("Microsoft.EntityFrameworkCore");

        // Reduce the Simplifier annotation so the attribute renders as [Precision(18, 2)]
        // when the name binds cleanly, or stays qualified when an alias or a colliding
        // PrecisionAttribute would otherwise break the reference.
        var changed = editor.GetChangedDocument();
        return await Simplifier.ReduceAsync(changed, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Whether importing Microsoft.EntityFrameworkCore would make an existing
    /// type-bound identifier ambiguous with an EF Core type of the same name.
    /// </summary>
    private static async Task<bool> WouldIntroduceAmbiguity(
        Document document,
        CancellationToken cancellationToken)
    {
        var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var compilation = await document.Project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
        if (semanticModel == null || root == null || compilation == null)
            return true;

        foreach (var name in root.DescendantNodes().OfType<SimpleNameSyntax>())
        {
            if (name.Parent is MemberAccessExpressionSyntax memberAccess &&
                memberAccess.Name == name)
                continue;

            if (name.Parent is QualifiedNameSyntax qualifiedName &&
                qualifiedName.Right == name)
                continue;

            var bound = semanticModel.GetSymbolInfo(name, cancellationToken).Symbol
                as INamedTypeSymbol;
            // Attribute names bind to their constructor, not the type.
            if (bound == null &&
                name.Ancestors().OfType<AttributeSyntax>().Any() &&
                semanticModel.GetSymbolInfo(name, cancellationToken).Symbol is IMethodSymbol ctor)
            {
                bound = ctor.ContainingType;
            }
            if (bound == null)
                continue;

            // Attribute references bind with or without the Attribute suffix:
            // [Index] collides with Microsoft.EntityFrameworkCore.IndexAttribute.
            // Match by name across every arity — DbSet<T> collides with
            // Microsoft.EntityFrameworkCore.DbSet<TEntity> too.
            foreach (var candidate in new[] { name.Identifier.ValueText, name.Identifier.ValueText + "Attribute" })
            {
                foreach (var efType in EfCoreTypesNamed(compilation, candidate))
                {
                    if (!SymbolEqualityComparer.Default.Equals(bound, efType))
                        return true;
                }
            }
        }

        // Extension references: a queryable.ToListAsync() invocation or a method
        // group (Func<...> f = query.ToListAsync) bound to another library's
        // extension becomes ambiguous once EF Core's is imported.
        var invokedExtensionNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in root.DescendantNodes()
                     .Where(n => n is MemberAccessExpressionSyntax or MemberBindingExpressionSyntax))
        {
            var invokedName = member switch
            {
                MemberAccessExpressionSyntax access => access.Name.Identifier.Text,
                MemberBindingExpressionSyntax binding => binding.Name.Identifier.Text,
                _ => null
            };
            if (invokedName == null)
                continue;

            if (semanticModel.GetSymbolInfo(member, cancellationToken).Symbol
                    is IMethodSymbol { MethodKind: MethodKind.ReducedExtension } method &&
                method.ContainingNamespace?.ToString() != "Microsoft.EntityFrameworkCore")
            {
                invokedExtensionNames.Add(invokedName);
            }
        }

        if (invokedExtensionNames.Count > 0 &&
            EfCoreExtensionMethodNames(compilation).Overlaps(invokedExtensionNames))
            return true;

        return false;
    }

    private static IEnumerable<INamedTypeSymbol> EfCoreTypesNamed(Compilation compilation, string name)
    {
        var efNamespace = compilation.GlobalNamespace.GetNamespaceMembers()
            .FirstOrDefault(n => n.Name == "Microsoft")
            ?.GetNamespaceMembers().FirstOrDefault(n => n.Name == "EntityFrameworkCore");
        if (efNamespace == null)
            yield break;

        foreach (var type in efNamespace.GetTypeMembers(name))
            yield return type;
    }

    private static HashSet<string> EfCoreExtensionMethodNames(Compilation compilation)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var efNamespace = compilation.GlobalNamespace.GetNamespaceMembers()
            .FirstOrDefault(n => n.Name == "Microsoft")
            ?.GetNamespaceMembers().FirstOrDefault(n => n.Name == "EntityFrameworkCore");
        if (efNamespace == null)
            return names;

        foreach (var type in efNamespace.GetTypeMembers())
        {
            if (!type.IsStatic)
                continue;

            foreach (var member in type.GetMembers())
            {
                if (member is IMethodSymbol { IsExtensionMethod: true } method)
                    names.Add(method.Name);
            }
        }

        return names;
    }

    private static AttributeListSyntax BuildPrecisionAttributeList()
    {
        return SyntaxFactory.AttributeList(
            SyntaxFactory.SingletonSeparatedList(
                SyntaxFactory.Attribute(
                    SyntaxFactory.ParseName("global::Microsoft.EntityFrameworkCore.Precision")
                        .WithAdditionalAnnotations(Simplifier.Annotation))
                    .WithArgumentList(SyntaxFactory.AttributeArgumentList(
                        SyntaxFactory.SeparatedList(new[]
                        {
                            SyntaxFactory.AttributeArgument(
                                SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression,
                                    SyntaxFactory.Literal(18))),
                            SyntaxFactory.AttributeArgument(
                                SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression,
                                    SyntaxFactory.Literal(2)))
                        })))));
    }

    private static SyntaxTriviaList NewLineWithIndent(SyntaxTriviaList indent)
    {
        return SyntaxFactory.TriviaList(SyntaxFactory.ElasticCarriageReturnLineFeed).AddRange(indent);
    }

    private static SyntaxTriviaList GetIndentationTrivia(PropertyDeclarationSyntax property)
    {
        var leading = property.GetLeadingTrivia();
        for (var i = leading.Count - 1; i >= 0; i--)
        {
            if (leading[i].IsKind(SyntaxKind.WhitespaceTrivia))
                return SyntaxFactory.TriviaList(leading[i]);
            if (leading[i].IsKind(SyntaxKind.EndOfLineTrivia))
                break;
        }

        return SyntaxFactory.TriviaList();
    }
}
