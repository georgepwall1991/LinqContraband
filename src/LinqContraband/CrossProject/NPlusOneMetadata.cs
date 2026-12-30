using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using LinqContraband.Analyzers.LC007_NPlusOneLooper;
using LinqContraband.Analyzers.LC010_SaveChangesInLoop;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace LinqContraband.CrossProject;

/// <summary>Opt-in summaries for direct calls. Only the producer needs access to method bodies.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class NPlusOneMetadata : IIncrementalGenerator
{
    private const string Enable = "LinqContraband.ExportNPlusOne";
    private const string Prefix = "LinqContraband.NPlusOne.v1.";
    private static readonly ConditionalWeakTable<IAssemblySymbol, Dictionary<string, string>> Index = new();

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterSourceOutput(context.CompilationProvider, Generate);
    }

    private static IEnumerable<KeyValuePair<string, string>> Entries(IAssemblySymbol assembly)
    {
        foreach (var attribute in assembly.GetAttributes())
        {
            if (attribute.AttributeClass is { Name: "AssemblyMetadataAttribute" } type &&
                type.ContainingNamespace.ToDisplayString() == "System.Reflection" &&
                attribute.ConstructorArguments.Length == 2 &&
                attribute.ConstructorArguments[0].Value is string key &&
                attribute.ConstructorArguments[1].Value is string value)
                yield return new KeyValuePair<string, string>(key, value);
        }
    }

    private static void Generate(SourceProductionContext context, Compilation compilation)
    {
        if (!Entries(compilation.Assembly).Any(entry => entry.Key == Enable && entry.Value == "true"))
            return;

        var token = context.CancellationToken;
        var queries = NPlusOneLooperHelperCache.For(compilation);
        var saves = SaveChangesInLoopAnalyzer.CreateSaveHelperCache(compilation);
        var facts = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var symbol in compilation.GetSymbolsWithName(static _ => true, SymbolFilter.Member, token))
        {
            token.ThrowIfCancellationRequested();
            if (symbol is not IMethodSymbol { MethodKind: MethodKind.Ordinary, DeclaredAccessibility: Accessibility.Public } method ||
                method.IsAbstract || method.IsVirtual || method.IsOverride || method.IsExtern ||
                method.ContainingType.TypeKind == TypeKind.Interface || !IsPublic(method.ContainingType) ||
                method.GetDocumentationCommentId() is not { } id)
                continue;

            var query = NPlusOneLooperAnalysis.GetMethodExecution(method, queries, token);
            var save = NPlusOneLooperAnalysis.GetMethodExecution(method, saves, token);
            if (query.Length != 0) facts["Q" + id] = query;
            if (save.Length != 0) facts["S" + id] = save;
            if (NPlusOneLooperAnalysis.ExportsEfQuery(method, queries, token)) facts["F" + id] = "1";
        }

        if (facts.Count == 0) return;
        var source = new StringBuilder();
        foreach (var fact in facts)
        {
            source.Append("[assembly: global::System.Reflection.AssemblyMetadataAttribute(")
                .Append(SymbolDisplay.FormatLiteral(Prefix + fact.Key, true)).Append(", ")
                .Append(SymbolDisplay.FormatLiteral(fact.Value, true)).AppendLine(")]");
        }
        context.AddSource("LinqContraband.NPlusOne.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static bool IsPublic(INamedTypeSymbol? type)
    {
        for (; type != null; type = type.ContainingType)
            if (type.DeclaredAccessibility != Accessibility.Public) return false;
        return true;
    }

    private static Dictionary<string, string> Read(IAssemblySymbol assembly)
    {
        var facts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in Entries(assembly))
        {
            if (!entry.Key.StartsWith(Prefix, StringComparison.Ordinal)) continue;
            var key = entry.Key.Substring(Prefix.Length);
            facts[key] = facts.ContainsKey(key) ? string.Empty : entry.Value;
        }
        return facts;
    }

    internal static bool HasSummary(IMethodSymbol method)
    {
        if (method.ContainingAssembly == null) return false;
        var facts = Index.GetValue(method.ContainingAssembly, Read);
        return facts.Count != 0 && method.GetDocumentationCommentId() is { } id &&
               (facts.ContainsKey("Q" + id) || facts.ContainsKey("S" + id) || facts.ContainsKey("F" + id));
    }

    internal static string Lookup(IMethodSymbol method, string kind)
    {
        method = (method.ReducedFrom ?? method).OriginalDefinition;
        if (method.IsAbstract || method.IsVirtual || method.IsOverride || method.ContainingAssembly == null)
            return string.Empty;
        var facts = Index.GetValue(method.ContainingAssembly, Read);
        return facts.Count > 0 && method.GetDocumentationCommentId() is { } id &&
               facts.TryGetValue(kind + id, out var value) ? value : string.Empty;
    }
}
