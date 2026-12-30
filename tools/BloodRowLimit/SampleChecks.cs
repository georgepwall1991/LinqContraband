using System.Collections.Immutable;
using System.Runtime.InteropServices;
using LinqContraband.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

internal static class SampleChecks
{
    public static async Task Run(int rounds = 0, int seed = 0, bool mixedOnly = false)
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
        var ef = typeof(Microsoft.EntityFrameworkCore.DbContext).Assembly.GetName().Version!.Major;
        if (ef >= 11)
            ids.Remove("LC051");
        var fileIndex = files.Select((path, index) => (path, index)).ToDictionary(f => f.path, f => f.index);
        var controls = SafeControls.Create(refs);
        var original = CSharpCompilation.Create("Samples", sources.Append(imports), refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));

        async Task<ulong[]> Analyze(string variant, int? variantSeed = null)
        {
            var random = variantSeed.HasValue ? new Random(variantSeed.Value) : null;
            CSharpCompilation Transform(CSharpCompilation input)
            {
                if (variant == "original") return input;
                var trees = input.SyntaxTrees.Select(tree => tree.FilePath.Length == 0 ? tree :
                    CSharpSyntaxTree.ParseText(new Rewrite(variant, input.GetSemanticModel(tree), random)
                        .Visit(tree.GetRoot())!.ToFullString(), path: tree.FilePath));
                return input.RemoveAllSyntaxTrees().AddSyntaxTrees(trees);
            }

            var compilation = Transform(original);
            var safe = Transform(controls);
            foreach (var d in compilation.GetDiagnostics().Concat(safe.GetDiagnostics()))
                if (d.Severity == DiagnosticSeverity.Error)
                    throw new InvalidOperationException($"{variant}: {d}");
            var rules = types.Select(t => (DiagnosticAnalyzer)Activator.CreateInstance(t)!).ToImmutableArray();
            var diagnostics = await compilation.WithAnalyzers(rules).GetAnalyzerDiagnosticsAsync();
            var keys = new List<ulong>();
            foreach (var d in diagnostics)
            {
                var location = d.Location.GetLineSpan();
                if (!fileIndex.TryGetValue(location.Path, out int file) || !d.Id.StartsWith("LC", StringComparison.Ordinal))
                    throw new InvalidOperationException(d.ToString());
                keys.Add((ulong.Parse(d.Id[2..]) << 48) | ((ulong)file << 32) | (uint)(location.StartLinePosition.Line + 1));
            }
            if (variant == "original" && !ids.SetEquals(diagnostics.Select(d => d.Id)))
                throw new InvalidOperationException("Original samples must exercise every catalog rule");
            var safeDiagnostics = await safe.WithAnalyzers(rules).GetAnalyzerDiagnosticsAsync();
            var hits = diagnostics.ToLookup(d => d.Id);
            var unexpected = safeDiagnostics.Where(d => d.Id == d.Location.SourceTree?.FilePath).ToLookup(d => d.Id);
            foreach (var d in safeDiagnostics)
                if (!d.Id.StartsWith("LC", StringComparison.Ordinal)) throw new InvalidOperationException(d.ToString());
            foreach (var rule in RuleCatalog.All)
            {
                var count = hits[rule.Id].Count();
                var warnings = unexpected[rule.Id].Count();
                if (CatalogPair(int.Parse(rule.Id[2..]), ef, count, warnings) != 1 || Trap() != 0)
                    throw new InvalidOperationException($"{variant}: {rule.Id} findings={count} control={warnings}");
            }
            Console.WriteLine($"{variant}: Blood accepted {RuleCatalog.All.Length} sample/control pairs");
            Console.WriteLine($"{variant}: {keys.Count} findings from {keys.Select(k => k >> 48).Distinct().Count()}/{ids.Count} rules");
            return keys.Order().ToArray();
        }

        var baseline = await Analyze("original");
        int totalChanges = 0;
        string[] modes = ["escaped identifiers", "parenthesized receivers", "parenthesized calls", "parenthesized lambdas"];
        for (int i = mixedOnly ? modes.Length : 0; i < modes.Length + rounds; i++)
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

    // Keep document multiplicity. An edit that removes two findings in one file and
    // creates a new one in another would pass a project-wide count check.
    internal static void VerifyRemoval(ulong[] before, ulong[] after, ulong editedFile)
    {
        var changes = new int[before.Length + after.Length];
        int count = Compare(before, (nuint)before.Length, after, (nuint)after.Length, changes, (nuint)changes.Length);
        if (Trap() != 0 || count <= 0) throw new InvalidOperationException("Blood found no diagnostic removal");
        bool removed = false;
        foreach (int index in changes.AsSpan(0, count))
        {
            if (index >= 0) throw new InvalidOperationException("Edit introduced the diagnostic in another document");
            removed |= before[-index - 1] == editedFile;
        }
        if (!removed) throw new InvalidOperationException("No diagnostic removed in the edited document");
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

    [DllImport("rowlimit", EntryPoint = "catalog_pair")]
    private static extern int CatalogPair(int rule, int ef, int findings, int controlWarnings);

    [DllImport("rowlimit", EntryPoint = "sample_delta")]
    private static extern int Compare(ulong[] before, nuint n, ulong[] after, nuint m, [Out] int[] changes, nuint length);
    [DllImport("rowlimit", EntryPoint = "blood_last_trap_code")]
    private static extern int Trap();
}
