using System.Collections.Generic;
using System.Collections.Immutable;
using LinqContraband.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LinqContraband.Analyzers.LC049_DecimalMissingPrecision;

/// <summary>
/// Detects decimal entity properties that rely on EF Core's implicit decimal(18,2) mapping.
/// The default scale silently truncates values that need more than two fractional digits.
/// Diagnostic ID: LC049
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class DecimalMissingPrecisionAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "LC049";
    private const string Category = "Reliability";
    private static readonly LocalizableString Title = "Decimal property relies on implicit EF Core precision";

    private static readonly LocalizableString MessageFormat =
        "Decimal property '{0}' on entity '{1}' has no explicit precision and maps to decimal(18,2). Add [Precision], HasPrecision, or HasColumnType to prevent silent truncation.";

    private static readonly LocalizableString Description =
        "EF Core maps decimal properties to decimal(18,2) by default. Values with more than two fractional digits are silently truncated on save. Declare precision explicitly with the Precision attribute, HasPrecision, or HasColumnType.";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        Title,
        MessageFormat,
        Category,
        DiagnosticSeverity.Warning,
        true,
        Description,
        helpLinkUri: "https://github.com/georgepwall1991/LinqContraband/blob/master/docs/LC049_DecimalMissingPrecision.md");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(InitializeCompilation);
    }

    private static void InitializeCompilation(CompilationStartAnalysisContext context)
    {
        var compilationModel = new CompilationModel(context.Compilation);
        context.RegisterSymbolAction(
            symbolContext => AnalyzeDbContext(symbolContext, compilationModel),
            SymbolKind.NamedType);
    }

    private static void AnalyzeDbContext(SymbolAnalysisContext context, CompilationModel compilationModel)
    {
        context.CancellationToken.ThrowIfCancellationRequested();
        var namedType = (INamedTypeSymbol)context.Symbol;

        if (!namedType.IsDbContext()) return;
        if (namedType.Name == "DbContext" &&
            namedType.ContainingNamespace?.ToString() == "Microsoft.EntityFrameworkCore")
            return;

        var entityTypes = CollectDbSetEntityTypes(namedType);
        if (entityTypes.Count == 0) return;

        var scan = new ConfigurationScan();
        ScanOnModelCreating(namedType, compilationModel, scan, context.CancellationToken);
        ScanEntityTypeConfigurations(compilationModel, scan, context.CancellationToken);

        if (scan.HasGlobalDecimalConfiguration) return;

        ExpandOwnedEntities(entityTypes, scan.OwnedEntities, context.CancellationToken);

        foreach (var entityType in entityTypes)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            CheckEntityForMissingPrecision(entityType, scan, context);
        }
    }

    private static HashSet<INamedTypeSymbol> CollectDbSetEntityTypes(INamedTypeSymbol dbContextType)
    {
        var entityTypes = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var member in dbContextType.GetMembers())
        {
            if (member is IPropertySymbol property &&
                property.Type is INamedTypeSymbol namedType &&
                namedType.IsDbSet() &&
                namedType.TypeArguments.Length == 1 &&
                namedType.TypeArguments[0] is INamedTypeSymbol entityType)
            {
                entityTypes.Add(entityType);
            }
        }

        return entityTypes;
    }

    private static void ExpandOwnedEntities(
        HashSet<INamedTypeSymbol> entityTypes,
        HashSet<INamedTypeSymbol> ownedEntities,
        System.Threading.CancellationToken cancellationToken)
    {
        // Owned types contribute columns to the owner's table, so their decimals need precision too.
        var queue = new Queue<INamedTypeSymbol>(entityTypes);
        while (queue.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entity = queue.Dequeue();

            foreach (var member in entity.GetMembers())
            {
                if (member is not IPropertySymbol property ||
                    property.Type is not INamedTypeSymbol propertyType)
                    continue;

                if (!IsOwnedType(propertyType, ownedEntities)) continue;
                if (entityTypes.Add(propertyType))
                    queue.Enqueue(propertyType);
            }
        }
    }

    private static bool IsOwnedType(INamedTypeSymbol type, HashSet<INamedTypeSymbol> ownedEntities)
    {
        if (ownedEntities.Contains(type)) return true;

        foreach (var attribute in type.GetAttributes())
        {
            var attributeClass = attribute.AttributeClass;
            if (attributeClass?.Name == "OwnedAttribute" &&
                attributeClass.ContainingNamespace?.ToString() == "Microsoft.EntityFrameworkCore")
                return true;
        }

        return false;
    }

    private static void CheckEntityForMissingPrecision(
        INamedTypeSymbol entityType,
        ConfigurationScan scan,
        SymbolAnalysisContext context)
    {
        foreach (var member in entityType.GetMembers())
        {
            if (member is not IPropertySymbol property) continue;
            if (property.IsStatic || property.IsIndexer || property.SetMethod == null) continue;
            if (!IsDecimal(property.Type)) continue;
            if (HasPrecisionSuppressingAttribute(property)) continue;
            if (scan.IgnoredProperties.Contains(GetPropertyKey(entityType, property.Name))) continue;
            if (scan.ConfiguredProperties.Contains(GetPropertyKey(entityType, property.Name))) continue;
            if (scan.AmbiguousConfiguredNames.Contains(property.Name)) continue;

            var location = property.Locations.Length > 0 ? property.Locations[0] : null;
            if (location == null || !location.IsInSource) continue;

            context.ReportDiagnostic(Diagnostic.Create(Rule, location, property.Name, entityType.Name));
        }
    }

    private static bool IsDecimal(ITypeSymbol type)
    {
        if (type.SpecialType == SpecialType.System_Decimal) return true;

        return type is INamedTypeSymbol named &&
               named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
               named.TypeArguments.Length == 1 &&
               named.TypeArguments[0].SpecialType == SpecialType.System_Decimal;
    }

    private static bool HasPrecisionSuppressingAttribute(IPropertySymbol property)
    {
        foreach (var attribute in property.GetAttributes())
        {
            var attributeClass = attribute.AttributeClass;
            if (attributeClass == null) continue;

            var name = attributeClass.Name;
            var ns = attributeClass.ContainingNamespace?.ToString();

            if (name == "PrecisionAttribute" && ns == "Microsoft.EntityFrameworkCore")
                return true;

            if (name == "NotMappedAttribute" && ns == "System.ComponentModel.DataAnnotations.Schema")
                return true;

            if (name == "ColumnAttribute" && ns == "System.ComponentModel.DataAnnotations.Schema")
            {
                foreach (var named in attribute.NamedArguments)
                {
                    if (named.Key == "TypeName")
                        return true;
                }
            }
        }

        return false;
    }

    private static string GetPropertyKey(INamedTypeSymbol entityType, string propertyName)
    {
        return entityType.ToDisplayString() + "|" + propertyName;
    }

    private sealed class ConfigurationScan
    {
        public HashSet<INamedTypeSymbol> OwnedEntities { get; } =
            new(SymbolEqualityComparer.Default);

        public HashSet<string> ConfiguredProperties { get; } =
            new(System.StringComparer.Ordinal);

        public HashSet<string> IgnoredProperties { get; } =
            new(System.StringComparer.Ordinal);

        public HashSet<string> AmbiguousConfiguredNames { get; } =
            new(System.StringComparer.Ordinal);

        public bool HasGlobalDecimalConfiguration { get; set; }
    }
}
