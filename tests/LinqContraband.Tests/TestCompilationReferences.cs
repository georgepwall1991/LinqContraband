using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace LinqContraband.Tests;

/// <summary>
/// Keep the test host out of synthetic projects. Referencing xUnit changes how
/// the scanner classifies projects, and .NET 11 host dependencies can duplicate
/// the pinned Microsoft.Extensions assemblies copied by CopyEfCoreTestReferences.
/// Roslyn metadata references are immutable and can be shared across compilations.
/// </summary>
internal static class TestCompilationReferences
{
    internal static ImmutableArray<MetadataReference> Framework { get; } =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path) is "mscorlib.dll" or "netstandard.dll" ||
                           Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal))
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToImmutableArray();

    internal static ImmutableArray<MetadataReference> WithEfCore { get; } =
        Framework.AddRange(Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "efcore"), "*.dll")
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)));
}
