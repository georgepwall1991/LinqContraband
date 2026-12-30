using System.Collections.Immutable;
using System.Runtime.InteropServices;
using LinqContraband.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

internal static class SampleChecks
{
    public static async Task Run(int rounds = 0, int seed = 0)
    {
        var root = Path.GetFullPath("../../samples/LinqContraband.Sample");
        var files = new[] { "Data", "Samples" }.SelectMany(dir =>
            Directory.GetFiles(Path.Combine(root, dir), "*.cs", SearchOption.AllDirectories))
            .Order(StringComparer.Ordinal).ToArray();
        var sources = files.Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: path)).ToArray();
        var imports = CSharpSyntaxTree.ParseText("""
            global using System;
            global using System.Collections.Generic;
            global using System.IO;
            global using System.Linq;
            global using System.Net.Http;
            global using System.Threading;
            global using System.Threading.Tasks;
            """);
        var refs = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path)).ToArray();
        var types = typeof(RuleCatalog).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(DiagnosticAnalyzer).IsAssignableFrom(t) && t.IsDefined(typeof(DiagnosticAnalyzerAttribute), false)).ToArray();
        var supported = types.SelectMany(t => ((DiagnosticAnalyzer)Activator.CreateInstance(t)!).SupportedDiagnostics).Select(d => d.Id).ToHashSet();
        var ids = RuleCatalog.All.Select(r => r.Id).ToHashSet();
        if (!supported.IsSupersetOf(ids)) throw new InvalidOperationException("Missing analyzer for a catalog rule");
        // The SDK sample verifier checks EF1004. This driver loads only our analyzers.
        if (typeof(Microsoft.EntityFrameworkCore.DbContext).Assembly.GetName().Version!.Major >= 11)
            ids.Remove("LC051");
        var original = CSharpCompilation.Create("Samples", sources.Append(imports), refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));

        async Task<ulong[]> Analyze(string variant, int? variantSeed = null)
        {
            var random = variantSeed.HasValue ? new Random(variantSeed.Value) : null;
            var trees = sources.Select(tree => variant == "original" ? tree :
                CSharpSyntaxTree.ParseText(new Rewrite(variant, original.GetSemanticModel(tree), random).Visit(tree.GetRoot())!.ToFullString(), path: tree.FilePath)).ToArray();
            var compilation = CSharpCompilation.Create("Samples", trees.Append(imports), refs,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
            foreach (var d in compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
                throw new InvalidOperationException(d.ToString());
            var rules = types.Select(t => (DiagnosticAnalyzer)Activator.CreateInstance(t)!).ToImmutableArray();
            var diagnostics = await compilation.WithAnalyzers(rules).GetAnalyzerDiagnosticsAsync();
            var keys = new List<ulong>();
            foreach (var d in diagnostics)
            {
                var location = d.Location.GetLineSpan();
                int file = Array.IndexOf(files, location.Path);
                if (file < 0 || !d.Id.StartsWith("LC", StringComparison.Ordinal))
                    throw new InvalidOperationException(d.ToString());
                keys.Add((ulong.Parse(d.Id[2..]) << 48) | ((ulong)file << 32) | (uint)(location.StartLinePosition.Line + 1));
            }
            if (variant == "original" && !ids.SetEquals(diagnostics.Select(d => d.Id)))
                throw new InvalidOperationException("Original samples must exercise every catalog rule");
            Console.WriteLine($"{variant}: {keys.Count} findings from {keys.Select(k => k >> 48).Distinct().Count()}/{ids.Count} rules");
            return keys.Order().ToArray();
        }

        var baseline = await Analyze("original");
        int totalChanges = 0;
        string[] modes = ["escaped identifiers", "parenthesized receivers", "parenthesized calls", "parenthesized lambdas"];
        for (int i = 0; i < modes.Length + rounds; i++)
        {
            int? variantSeed = i < modes.Length ? null : unchecked(seed + i - modes.Length);
            var mode = variantSeed.HasValue ? $"mixed seed {variantSeed}" : modes[i];
            var actual = await Analyze(mode, variantSeed);
            var changes = new int[baseline.Length + actual.Length];
            int n = Compare(baseline, (nuint)baseline.Length, actual, (nuint)actual.Length, changes, (nuint)changes.Length);
            if (Trap() != 0 || n < 0) throw new InvalidOperationException("Blood comparison failed");
            totalChanges += n;
            Console.WriteLine($"{mode}: {n} changed observations");
            foreach (int index in changes.Take(n))
            {
                ulong key = index < 0 ? baseline[-index - 1] : actual[index - 1];
                Console.WriteLine($"{(index < 0 ? "lost" : "added")} LC{key >> 48:000} {Path.GetFileName(files[(int)(key >> 32) & 65535])} line {(uint)key}");
            }
        }
        if (totalChanges != 0) throw new InvalidOperationException("Sample diagnostics changed");
    }

    private sealed class Rewrite(string mode, SemanticModel model, Random? random) : CSharpSyntaxRewriter
    {
        // For a mixed round, choose independently at each eligible syntax node.
        private bool Apply(string transformation) => random == null ? mode == transformation : random.Next(2) == 0;

        public override SyntaxToken VisitToken(SyntaxToken token)
        {
            if (Apply("escaped identifiers") && token.IsKind(SyntaxKind.IdentifierToken) &&
                token.Parent?.FirstAncestorOrSelf<AttributeSyntax>() == null &&
                !token.IsMissing && SyntaxFacts.GetContextualKeywordKind(token.ValueText) == SyntaxKind.None)
                return SyntaxFactory.Identifier(token.LeadingTrivia, SyntaxKind.IdentifierToken,
                    "@" + token.ValueText, token.ValueText, token.TrailingTrivia);
            return base.VisitToken(token);
        }

        public override SyntaxNode VisitMemberAccessExpression(MemberAccessExpressionSyntax node)
        {
            var result = (MemberAccessExpressionSyntax)base.VisitMemberAccessExpression(node)!;
            if (Apply("parenthesized receivers") && result.Expression is IdentifierNameSyntax id &&
                model.GetSymbolInfo(node.Expression).Symbol is ILocalSymbol or IParameterSymbol)
                return result.WithExpression(SyntaxFactory.ParenthesizedExpression(id.WithoutTrivia()).WithTriviaFrom(id));
            if (Apply("parenthesized calls") && result.Expression is InvocationExpressionSyntax call &&
                !node.Ancestors().OfType<ConditionalAccessExpressionSyntax>().Any())
                return result.WithExpression(SyntaxFactory.ParenthesizedExpression(call.WithoutTrivia()).WithTriviaFrom(call));
            return result;
        }

        public override SyntaxNode VisitSimpleLambdaExpression(SimpleLambdaExpressionSyntax node)
        {
            var result = (SimpleLambdaExpressionSyntax)base.VisitSimpleLambdaExpression(node)!;
            if (!Apply("parenthesized lambdas") || result.Body is not ExpressionSyntax body ||
                body is ThrowExpressionSyntax or AssignmentExpressionSyntax ||
                model.GetSymbolInfo(node).Symbol is not IMethodSymbol { ReturnsVoid: false }) return result;
            return result.WithBody(SyntaxFactory.ParenthesizedExpression(body.WithoutTrivia()).WithTriviaFrom(body));
        }
    }

    [DllImport("rowlimit", EntryPoint = "sample_delta")]
    private static extern int Compare(ulong[] before, nuint n, ulong[] after, nuint m, [Out] int[] changes, nuint length);
    [DllImport("rowlimit", EntryPoint = "blood_last_trap_code")]
    private static extern int Trap();
}
