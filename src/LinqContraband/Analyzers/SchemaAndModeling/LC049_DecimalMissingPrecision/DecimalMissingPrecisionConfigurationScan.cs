using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LinqContraband.Analyzers.LC049_DecimalMissingPrecision;

public sealed partial class DecimalMissingPrecisionAnalyzer
{
    private static void ScanOnModelCreating(
        INamedTypeSymbol dbContextType,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        // Walk the base chain so configuration inherited from a base context applies.
        // An override that never calls base.X replaces the base implementation.
        foreach (var methodName in new[] { "OnModelCreating", "ConfigureConventions" })
        {
            var current = dbContextType;
            while (current != null && current.SpecialType != SpecialType.System_Object)
            {
                var method = current.GetMembers(methodName).OfType<IMethodSymbol>().FirstOrDefault();
                if (method == null)
                {
                    current = current.BaseType;
                    continue;
                }

                var callsBase = false;
                foreach (var syntaxRef in method.DeclaringSyntaxReferences)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var syntax = syntaxRef.GetSyntax(cancellationToken);
                    ProcessConfigurationSyntax(syntax, compilationModel, null, scan, cancellationToken);

                    if (CallsBaseConfiguration(syntax, methodName))
                        callsBase = true;
                }

                if (!callsBase)
                    break;

                current = current.BaseType;
            }
        }
    }

    private static bool CallsBaseConfiguration(SyntaxNode syntax, string methodName)
    {
        return syntax.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(invocation =>
            invocation.Expression is MemberAccessExpressionSyntax memberAccess &&
            memberAccess.Expression is BaseExpressionSyntax &&
            memberAccess.Name.Identifier.Text == methodName);
    }

    private static void ScanEntityTypeConfigurations(
        CompilationModel compilationModel,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        var configInterface =
            compilationModel.Compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.IEntityTypeConfiguration`1");
        if (configInterface == null)
            return;

        // Directly applied configurations are scanned as their constructed symbols so
        // generic definitions like PriceConfig<Order> bind T to the real entity.
        // A work queue (not foreach) because scanning a Configure body can discover
        // further ApplyConfiguration calls and grow AppliedConfigTypes.
        var scanned = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        var queue = new Queue<INamedTypeSymbol>(scan.AppliedConfigTypes);
        while (queue.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var applied = queue.Dequeue();
            if (!scanned.Add(applied))
                continue;

            ScanConfigurationType(applied, configInterface, compilationModel, scan, cancellationToken);

            foreach (var discovered in scan.AppliedConfigTypes)
            {
                if (!scanned.Contains(discovered))
                    queue.Enqueue(discovered);
            }
        }

        foreach (var type in compilationModel.GetAllTypes(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (scanned.Contains(type))
                continue;

            // EF only applies a configuration class when the context asks for it:
            // ApplyConfiguration(new X()) / ApplyConfiguration<T>() or
            // ApplyConfigurationsFromAssembly(...). An unused declaration configures nothing.
            var appliedViaAssembly = scan.AppliesAllConfigurations ||
                                     (type.ContainingAssembly != null &&
                                      IsAssemblyApplied(scan, type));
            if (!appliedViaAssembly)
                continue;

            // Assembly discovery requires a parameterless constructor on a concrete
            // class; EF skips abstract types and ctor-gated configurations.
            if (!scan.AppliesAllConfigurations && !IsInstantiableConfiguration(type))
                continue;

            ScanConfigurationType(type, configInterface, compilationModel, scan, cancellationToken);
        }
    }

    private static bool IsAssemblyApplied(ConfigurationScan scan, INamedTypeSymbol type)
    {
        // An unfiltered application covers every configuration in the assembly.
        if (scan.AppliedAssemblies.Contains(type.ContainingAssembly))
            return true;

        // A filtered application covers everything except its exclusions.
        foreach (var (assembly, excluded) in scan.FilteredAssemblies)
        {
            if (SymbolEqualityComparer.Default.Equals(assembly, type.ContainingAssembly) &&
                !excluded.Contains(type))
                return true;
        }

        return false;
    }

    private static void ScanConfigurationType(
        INamedTypeSymbol type,
        INamedTypeSymbol configInterface,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        foreach (var iface in type.AllInterfaces)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!SymbolEqualityComparer.Default.Equals(iface.OriginalDefinition, configInterface) ||
                iface.TypeArguments.Length == 0 ||
                iface.TypeArguments[0] is not INamedTypeSymbol entityType)
            {
                continue;
            }

            // Resolve the interface member implementation so explicit implementations
            // (void IEntityTypeConfiguration<T>.Configure(...)) are found too.
            var interfaceConfigure = iface.GetMembers("Configure").OfType<IMethodSymbol>().FirstOrDefault();
            var configureMethod = interfaceConfigure != null
                ? type.FindImplementationForInterfaceMember(interfaceConfigure) as IMethodSymbol
                : type.GetMembers("Configure").OfType<IMethodSymbol>().FirstOrDefault();
            if (configureMethod == null)
                continue;

            foreach (var syntaxRef in configureMethod.DeclaringSyntaxReferences)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var syntax = syntaxRef.GetSyntax(cancellationToken);
                ProcessConfigurationSyntax(syntax, compilationModel, entityType, scan, cancellationToken);
            }
        }
    }

    private static bool IsInstantiableConfiguration(INamedTypeSymbol type)
    {
        if (type.IsAbstract || type.TypeKind != TypeKind.Class)
            return false;

        // EF Core 10's assembly scanner accepts public and non-public parameterless ctors.
        return type.InstanceConstructors.Length == 0 ||
               type.InstanceConstructors.Any(c => !c.IsStatic && c.Parameters.Length == 0);
    }

    private static void ProcessConfigurationSyntax(
        SyntaxNode syntax,
        CompilationModel compilationModel,
        INamedTypeSymbol? configuredEntityType,
        ConfigurationScan scan,
        CancellationToken cancellationToken)
    {
        var semanticModel = compilationModel.Compilation.GetSemanticModel(syntax.SyntaxTree);
        var builderLocals = BuildBuilderLocalMap(syntax, compilationModel, configuredEntityType, scan,
            semanticModel, cancellationToken);

        foreach (var invocation in syntax.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
                continue;

            var methodName = memberAccess.Name.Identifier.Text;
            switch (methodName)
            {
                case "OwnsOne":
                case "OwnsMany":
                    var ownedType = ResolveOwnedType(invocation, compilationModel, configuredEntityType,
                        builderLocals, semanticModel, cancellationToken);
                    if (ownedType != null)
                        scan.OwnedEntities.Add(ownedType);
                    break;

                case "HasPrecision":
                case "HasColumnType":
                case "HasConversion":
                case "HavePrecision":
                case "HaveColumnType":
                case "HaveConversion":
                    RecordConfiguredProperty(invocation, compilationModel, configuredEntityType,
                        builderLocals, scan, semanticModel, cancellationToken);
                    break;

                case "Ignore":
                    RecordIgnore(invocation, compilationModel, configuredEntityType,
                        builderLocals, scan, semanticModel, cancellationToken);
                    break;

                case "ApplyConfiguration":
                    RecordApplyConfiguration(invocation, compilationModel, scan,
                        semanticModel, cancellationToken);
                    break;

                case "ApplyConfigurationsFromAssembly":
                    RecordApplyConfigurationsFromAssembly(invocation, compilationModel, scan,
                        semanticModel, cancellationToken);
                    break;
            }
        }
    }

    private static void RecordConfiguredProperty(
        InvocationExpressionSyntax invocation,
        CompilationModel compilationModel,
        INamedTypeSymbol? configuredEntityType,
        BuilderLocalMap builderLocals,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // modelBuilder.Properties<decimal>().HavePrecision(...) configures every decimal column.
        var globalTarget = GetGlobalConventionTarget(invocation, semanticModel, cancellationToken);
        if (globalTarget == GlobalConventionTarget.Decimal)
        {
            scan.GlobalDecimalConfigured = true;
            return;
        }

        if (globalTarget == GlobalConventionTarget.NullableDecimal)
        {
            scan.GlobalNullableDecimalConfigured = true;
            return;
        }

        var propertyCall = FindCallInReceiverChain(invocation, "Property");
        string? propertyName;
        PropertyContext context;

        if (propertyCall != null)
        {
            propertyName = ExtractPropertyName(propertyCall);
            if (propertyName == null)
                return;

            context = ResolvePropertyContext(propertyCall, compilationModel, configuredEntityType,
                builderLocals, scan, semanticModel, cancellationToken);
        }
        else
        {
            // var price = builder.Property(o => o.Price); price.HasPrecision(18, 4);
            var root = ExtractRootIdentifier(invocation);
            if (root == null)
                return;

            var symbol = semanticModel.GetSymbolInfo(root, cancellationToken).Symbol;
            if (symbol == null ||
                !builderLocals.PropertyLocals.TryGetValue(symbol, out var local))
                return;

            propertyName = local.PropertyName;
            context = local.Context;
        }

        RecordConfiguration(scan, context, propertyName, configured: true);
    }

    private static void RecordIgnore(
        InvocationExpressionSyntax invocation,
        CompilationModel compilationModel,
        INamedTypeSymbol? configuredEntityType,
        BuilderLocalMap builderLocals,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // modelBuilder.Ignore<T>() removes the entity from the model entirely.
        if (invocation.Expression is MemberAccessExpressionSyntax memberAccess &&
            memberAccess.Name is GenericNameSyntax generic &&
            generic.Identifier.Text == "Ignore" &&
            generic.TypeArgumentList.Arguments.Count == 1)
        {
            var ignored = ResolveTypeSyntax(generic.TypeArgumentList.Arguments[0], compilationModel,
                semanticModel, cancellationToken);
            if (ignored != null)
                scan.IgnoredEntities.Add(ignored);
            return;
        }

        var propertyName = ExtractPropertyName(invocation);
        if (propertyName == null)
            return;

        // modelBuilder.Ignore("Namespace.Order") is also entity-level.
        if (configuredEntityType == null &&
            invocation.ArgumentList.Arguments.Count == 1 &&
            invocation.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax literal &&
            FindCallInReceiverChain(invocation, "Entity") == null &&
            FindEnclosingOwnsCall(invocation) == null)
        {
            var ignored = compilationModel.FindTypeByName(literal.Token.ValueText, cancellationToken);
            if (ignored != null)
            {
                scan.IgnoredEntities.Add(ignored);
                return;
            }
        }

        var context = ResolvePropertyContext(invocation, compilationModel, configuredEntityType,
            builderLocals, scan, semanticModel, cancellationToken);
        RecordConfiguration(scan, context, propertyName, configured: false);
    }

    private static void RecordConfiguration(
        ConfigurationScan scan,
        PropertyContext context,
        string propertyName,
        bool configured)
    {
        var target = configured ? scan.ConfiguredProperties : scan.IgnoredProperties;

        if (context.IsOwned)
            target.Add(GetOwnedPropertyKey(context.OwnedOwner!, context.OwnedNavigation!, propertyName));
        else if (context.EntityType != null)
            target.Add(GetPropertyKey(context.EntityType, propertyName));
        else
            scan.AmbiguousConfiguredNames.Add(propertyName);
    }

    private enum GlobalConventionTarget
    {
        None,
        Decimal,
        NullableDecimal
    }

    private static GlobalConventionTarget GetGlobalConventionTarget(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // Descend the receiver chain: configurationBuilder.Properties<decimal>().HavePrecision(...)
        var current = invocation;
        while (true)
        {
            var target = GetPropertiesConventionTarget(current, semanticModel, cancellationToken);
            if (target != GlobalConventionTarget.None)
                return target;

            if (current.Expression is MemberAccessExpressionSyntax memberAccess &&
                memberAccess.Expression is InvocationExpressionSyntax inner)
            {
                current = inner;
                continue;
            }

            return GlobalConventionTarget.None;
        }
    }

    private static GlobalConventionTarget GetPropertiesConventionTarget(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
            return GlobalConventionTarget.None;

        if (memberAccess.Name is not GenericNameSyntax generic || generic.Identifier.Text != "Properties")
            return GlobalConventionTarget.None;

        if (generic.TypeArgumentList.Arguments.Count != 1)
            return GlobalConventionTarget.None;

        var type = ResolveTypeSyntax(generic.TypeArgumentList.Arguments[0], null, semanticModel, cancellationToken);
        if (type == null)
            return GlobalConventionTarget.None;

        // Properties<decimal>() and Properties<decimal?>() configure distinct CLR types.
        if (type.SpecialType == SpecialType.System_Decimal)
            return GlobalConventionTarget.Decimal;

        return IsNullableDecimal(type) ? GlobalConventionTarget.NullableDecimal : GlobalConventionTarget.None;
    }

    private static void RecordApplyConfiguration(
        InvocationExpressionSyntax invocation,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // The configuration class always comes from the argument's type:
        //   ApplyConfiguration(new OrderConfiguration())
        //   ApplyConfiguration<Order>(new OrderConfiguration())  // generic arg is the ENTITY
        //   ApplyConfiguration<OrderConfiguration>()             // no argument
        if (invocation.ArgumentList.Arguments.Count >= 1)
        {
            var argument = invocation.ArgumentList.Arguments[0].Expression;
            var argumentType = ResolveConfigurationArgumentType(argument, invocation,
                semanticModel, cancellationToken);
            if (argumentType != null)
                scan.AppliedConfigTypes.Add(argumentType);
            else
                scan.AppliesAllConfigurations = true;
            return;
        }

        if (invocation.Expression is MemberAccessExpressionSyntax memberAccess &&
            memberAccess.Name is GenericNameSyntax generic &&
            generic.TypeArgumentList.Arguments.Count == 1)
        {
            var configType = ResolveTypeSyntax(generic.TypeArgumentList.Arguments[0], compilationModel,
                semanticModel, cancellationToken);
            if (configType != null)
                scan.AppliedConfigTypes.Add(configType);
            else
                scan.AppliesAllConfigurations = true;
            return;
        }

        // Unresolvable shape: stay conservative.
        scan.AppliesAllConfigurations = true;
    }

    private static void RecordApplyConfigurationsFromAssembly(
        InvocationExpressionSyntax invocation,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (invocation.ArgumentList.Arguments.Count == 0)
        {
            scan.AppliedAssemblies.Add(compilationModel.Compilation.Assembly);
            return;
        }

        var assemblyArgument = invocation.ArgumentList.Arguments[0].Expression;

        // A predicate filters which configurations apply.
        //   ApplyConfigurationsFromAssembly(asm, t => t == typeof(OtherConfig))
        if (invocation.ArgumentList.Arguments.Count >= 2)
        {
            var predicate = invocation.ArgumentList.Arguments[1].Expression;
            if (!TryEvaluatePredicate(predicate, assemblyArgument,
                compilationModel, scan, semanticModel, cancellationToken))
            {
                // Unanalyzable predicate: assume everything in the assembly applies.
                AddAssemblyArgument(assemblyArgument, compilationModel, scan, semanticModel,
                    cancellationToken);
            }

            return;
        }

        AddAssemblyArgument(assemblyArgument, compilationModel, scan, semanticModel, cancellationToken);
    }

    private static bool TryEvaluatePredicate(
        ExpressionSyntax predicate,
        ExpressionSyntax assemblyArgument,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // Understood shapes:
        //   t => t == typeof(A) [|| t == typeof(B)]   — include only the named types
        //   t => t != typeof(A) [&& t != typeof(B)]   — apply the assembly minus exclusions
        // Anything else (IsAssignableFrom, method calls, mixed operators) is unanalyzable.
        var lambda = predicate as LambdaExpressionSyntax;
        var body = lambda?.Body as ExpressionSyntax;
        if (body == null)
            return false;

        var mode = ClassifyPredicate(body);
        if (mode == PredicateMode.Include)
        {
            var included = new List<INamedTypeSymbol>();
            if (!TryCollectTypes(body, Microsoft.CodeAnalysis.CSharp.SyntaxKind.EqualsExpression,
                    Microsoft.CodeAnalysis.CSharp.SyntaxKind.LogicalOrExpression, included,
                    compilationModel, semanticModel, cancellationToken))
                return false;

            foreach (var type in included)
                scan.AppliedConfigTypes.Add(type);

            return true;
        }

        if (mode == PredicateMode.Exclude)
        {
            var excluded = new List<INamedTypeSymbol>();
            if (!TryCollectTypes(body, Microsoft.CodeAnalysis.CSharp.SyntaxKind.NotEqualsExpression,
                    Microsoft.CodeAnalysis.CSharp.SyntaxKind.LogicalAndExpression, excluded,
                    compilationModel, semanticModel, cancellationToken))
                return false;

            // Exclusions are scoped to this invocation: another call may apply the
            // same assembly without them.
            var assembly = ResolveAssemblyArgument(assemblyArgument, compilationModel,
                semanticModel, cancellationToken);
            if (assembly == null)
                return false;

            scan.FilteredAssemblies.Add((assembly, excluded));
            return true;
        }

        return false;
    }

    private enum PredicateMode
    {
        Unknown,
        Include,
        Exclude
    }

    private static PredicateMode ClassifyPredicate(ExpressionSyntax expression)
    {
        switch (expression)
        {
            case BinaryExpressionSyntax binary
                when binary.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.EqualsExpression):
                return PredicateMode.Include;
            case BinaryExpressionSyntax binary
                when binary.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.NotEqualsExpression):
                return PredicateMode.Exclude;
            case BinaryExpressionSyntax binary
                when binary.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.LogicalOrExpression):
                return ClassifyPredicate(binary.Left) == PredicateMode.Include &&
                       ClassifyPredicate(binary.Right) == PredicateMode.Include
                    ? PredicateMode.Include
                    : PredicateMode.Unknown;
            case BinaryExpressionSyntax binary
                when binary.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.LogicalAndExpression):
                return ClassifyPredicate(binary.Left) == PredicateMode.Exclude &&
                       ClassifyPredicate(binary.Right) == PredicateMode.Exclude
                    ? PredicateMode.Exclude
                    : PredicateMode.Unknown;
            case ParenthesizedExpressionSyntax parenthesized:
                return ClassifyPredicate(parenthesized.Expression);
            default:
                return PredicateMode.Unknown;
        }
    }

    private static bool TryCollectTypes(
        ExpressionSyntax expression,
        Microsoft.CodeAnalysis.CSharp.SyntaxKind comparisonKind,
        Microsoft.CodeAnalysis.CSharp.SyntaxKind joinKind,
        List<INamedTypeSymbol> collected,
        CompilationModel compilationModel,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        switch (expression)
        {
            // t == typeof(X) / t != typeof(X) (either operand order)
            case BinaryExpressionSyntax binary when binary.IsKind(comparisonKind):
                var operand = binary.Left is TypeOfExpressionSyntax leftTypeOf ? leftTypeOf
                    : binary.Right as TypeOfExpressionSyntax;
                if (operand == null)
                    return false;

                var type = ResolveTypeSyntax(operand.Type, compilationModel, semanticModel, cancellationToken);
                if (type == null)
                    return false;

                collected.Add(type);
                return true;

            case BinaryExpressionSyntax binary when binary.IsKind(joinKind):
                return TryCollectTypes(binary.Left, comparisonKind, joinKind, collected,
                           compilationModel, semanticModel, cancellationToken) &&
                       TryCollectTypes(binary.Right, comparisonKind, joinKind, collected,
                           compilationModel, semanticModel, cancellationToken);

            case ParenthesizedExpressionSyntax parenthesized:
                return TryCollectTypes(parenthesized.Expression, comparisonKind, joinKind, collected,
                    compilationModel, semanticModel, cancellationToken);

            default:
                return false;
        }
    }

    private static INamedTypeSymbol? ResolveConfigurationArgumentType(
        ExpressionSyntax argument,
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var type = semanticModel.GetTypeInfo(argument, cancellationToken).Type as INamedTypeSymbol;

        // An interface-typed local (IEntityTypeConfiguration<Order> config = new OrderConfig())
        // hides the concrete implementation; resolve the declarator initializer.
        if (type is { TypeKind: TypeKind.Interface } &&
            argument is IdentifierNameSyntax identifier &&
            semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol is ILocalSymbol local)
        {
            // A reassigned local's initializer is stale; use the reaching assignment instead.
            var reaching = FindReachingDefinition(local, invocation, semanticModel, cancellationToken);
            if (reaching != null)
            {
                var concrete = semanticModel.GetTypeInfo(reaching, cancellationToken).Type
                    as INamedTypeSymbol;
                if (concrete != null && concrete.TypeKind == TypeKind.Class)
                    return concrete;
            }
        }

        return type is { TypeKind: TypeKind.Class or TypeKind.Interface } && type.TypeKind != TypeKind.Error
            ? type
            : null;
    }

    private static ExpressionSyntax? FindReachingDefinition(
        ILocalSymbol local,
        InvocationExpressionSyntax useSite,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // The last simple assignment or initializer before the use site wins.
        // Multiple candidate definitions (different branches) are ambiguous: bail.
        ExpressionSyntax? best = null;
        var bestPosition = -1;
        var ambiguous = false;

        foreach (var syntaxRef in local.DeclaringSyntaxReferences)
        {
            if (syntaxRef.GetSyntax(cancellationToken) is VariableDeclaratorSyntax declarator &&
                declarator.Initializer?.Value is { } initializer &&
                initializer.SpanStart < useSite.SpanStart)
            {
                best = initializer;
                bestPosition = initializer.SpanStart;
            }
        }

        var method = useSite.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
        if (method == null)
            return best;

        foreach (var assignment in method.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.SpanStart >= useSite.SpanStart)
                continue;

            if (assignment.Left is not IdentifierNameSyntax identifier)
                continue;

            var symbol = semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol;
            if (!SymbolEqualityComparer.Default.Equals(symbol, local))
                continue;

            if (assignment.Right.SpanStart == bestPosition)
            {
                ambiguous = true;
                continue;
            }

            if (assignment.Right.SpanStart > bestPosition)
            {
                best = assignment.Right;
                bestPosition = assignment.Right.SpanStart;
            }
        }

        return ambiguous ? null : best;
    }

    private static void AddAssemblyArgument(
        ExpressionSyntax expression,
        CompilationModel compilationModel,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var assembly = ResolveAssemblyArgument(expression, compilationModel, semanticModel, cancellationToken);
        if (assembly != null)
            scan.AppliedAssemblies.Add(assembly);
    }

    private static IAssemblySymbol? ResolveAssemblyArgument(
        ExpressionSyntax expression,
        CompilationModel compilationModel,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // typeof(SomeType).Assembly — unwrap the member access to the typeof operand.
        if (expression is MemberAccessExpressionSyntax memberAccess &&
            memberAccess.Name.Identifier.Text == "Assembly" &&
            memberAccess.Expression is TypeOfExpressionSyntax typeOf &&
            ResolveTypeSyntax(typeOf.Type, compilationModel, semanticModel, cancellationToken) is
                { ContainingAssembly: { } assembly })
        {
            return assembly;
        }

        // A bare typeof(SomeType) is not an assembly; anything else (variables,
        // Assembly.GetExecutingAssembly(), ...) resolves to the current assembly.
        return expression is TypeOfExpressionSyntax ? null : compilationModel.Compilation.Assembly;
    }

    private static InvocationExpressionSyntax? FindCallInReceiverChain(
        ExpressionSyntax expression,
        string methodName)
    {
        var current = expression;
        while (true)
        {
            switch (current)
            {
                case InvocationExpressionSyntax invocation:
                    if (invocation.Expression is MemberAccessExpressionSyntax invocationAccess &&
                        invocationAccess.Name.Identifier.Text == methodName)
                        return invocation;
                    current = invocation.Expression;
                    continue;
                case MemberAccessExpressionSyntax memberAccess:
                    current = memberAccess.Expression;
                    continue;
                default:
                    return null;
            }
        }
    }

    private static string? ExtractPropertyName(InvocationExpressionSyntax propertyCall)
    {
        if (propertyCall.ArgumentList.Arguments.Count == 0)
            return null;

        var argument = propertyCall.ArgumentList.Arguments[0].Expression;

        // builder.Property("Price") / builder.Ignore("Price")
        if (argument is LiteralExpressionSyntax literal)
            return literal.Token.ValueText;

        // builder.Property(nameof(Order.Price))
        if (argument is InvocationExpressionSyntax nameofInvocation &&
            nameofInvocation.Expression is IdentifierNameSyntax nameofIdentifier &&
            nameofIdentifier.Identifier.Text == "nameof" &&
            nameofInvocation.ArgumentList.Arguments.Count == 1)
        {
            return ExtractLastMemberName(nameofInvocation.ArgumentList.Arguments[0].Expression);
        }

        // builder.Property(e => e.Price) / builder.Property(e => (object)e.Price)
        if (argument is LambdaExpressionSyntax lambda)
        {
            var body = lambda switch
            {
                SimpleLambdaExpressionSyntax simple => simple.Body,
                ParenthesizedLambdaExpressionSyntax parenthesized => parenthesized.Body,
                _ => null
            };

            return body is ExpressionSyntax bodyExpression
                ? ExtractLastMemberName(bodyExpression)
                : null;
        }

        return null;
    }

    private static string? ExtractLastMemberName(ExpressionSyntax expression)
    {
        while (true)
        {
            switch (expression)
            {
                case MemberAccessExpressionSyntax memberAccess:
                    return memberAccess.Name.Identifier.Text;
                case CastExpressionSyntax cast:
                    expression = cast.Expression;
                    continue;
                case ParenthesizedExpressionSyntax parenthesized:
                    expression = parenthesized.Expression;
                    continue;
                default:
                    return null;
            }
        }
    }

    private sealed class PropertyContext
    {
        public INamedTypeSymbol? EntityType;
        public INamedTypeSymbol? OwnedOwner;
        public string? OwnedNavigation;
        public bool IsOwned => OwnedOwner != null && OwnedNavigation != null;
    }

    private static PropertyContext ResolvePropertyContext(
        InvocationExpressionSyntax propertyCall,
        CompilationModel compilationModel,
        INamedTypeSymbol? configuredEntityType,
        BuilderLocalMap builderLocals,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // Inside an OwnsOne/OwnsMany configuration lambda the builder targets the owned type.
        var ownsCall = FindEnclosingOwnsCall(propertyCall)
            ?? FindCallInReceiverChain(propertyCall, "OwnsOne")
            ?? FindCallInReceiverChain(propertyCall, "OwnsMany");
        if (ownsCall != null)
        {
            // The callback overloads return the OWNER's builder:
            //   Entity<Order>().OwnsOne(o => o.Total, b => { }).Property(o => o.Price)
            // configures Order.Price, not an owned property.
            if (ownsCall.ArgumentList.Arguments.Count >= 2 &&
                FindEnclosingOwnsCall(propertyCall) == null)
            {
                var callbackOwner = ResolveOwnerEntity(ownsCall, compilationModel, configuredEntityType,
                    builderLocals, semanticModel, cancellationToken);
                return new PropertyContext { EntityType = callbackOwner };
            }

            var navigation = ExtractPropertyName(ownsCall);

            // A nested OwnsOne inside another OwnsOne lambda targets the intermediate
            // owned type, which we cannot resolve syntactically. Recording the root
            // owner would mis-key the configuration; stay ambiguous instead.
            var enclosingOwns = FindEnclosingOwnsCall(ownsCall);
            if (enclosingOwns != null)
                return new PropertyContext();

            var owner = ResolveOwnerEntity(ownsCall, compilationModel, configuredEntityType,
                builderLocals, semanticModel, cancellationToken);
            if (navigation != null && owner != null)
                return new PropertyContext { OwnedOwner = owner, OwnedNavigation = navigation };

            return new PropertyContext();
        }

        // modelBuilder.Entity<T>().Property(...) chains name the entity directly.
        var entityCall = FindCallInReceiverChain(propertyCall, "Entity");
        if (entityCall != null)
        {
            return new PropertyContext
            {
                EntityType = ResolveEntityTypeArgument(entityCall, compilationModel, semanticModel, cancellationToken)
            };
        }

        // modelBuilder.Entity<T>(b => b.Property(...)): the callback parameter targets T.
        var enclosingEntityCall = FindEnclosingEntityCall(propertyCall);
        if (enclosingEntityCall != null)
        {
            return new PropertyContext
            {
                EntityType = ResolveEntityTypeArgument(enclosingEntityCall, compilationModel,
                    semanticModel, cancellationToken)
            };
        }

        // A single-assignment builder local (var order = modelBuilder.Entity<Order>(); order.Property(...)).
        var root = ExtractRootIdentifier(propertyCall);
        if (root != null)
        {
            var symbol = semanticModel.GetSymbolInfo(root, cancellationToken).Symbol;
            if (symbol != null)
            {
                // var total = order.OwnsOne(o => o.Total); total.Property(m => m.Amount)...
                if (builderLocals.OwnedLocals.TryGetValue(symbol, out var ownedLocal))
                    return new PropertyContext
                    {
                        OwnedOwner = ownedLocal.Owner,
                        OwnedNavigation = ownedLocal.Navigation
                    };

                if (builderLocals.EntityLocals.TryGetValue(symbol, out var localEntity))
                    return new PropertyContext { EntityType = localEntity };
            }
        }

        // Inside IEntityTypeConfiguration<T>.Configure the builder targets T.
        return new PropertyContext { EntityType = configuredEntityType };
    }

    private static InvocationExpressionSyntax? FindEnclosingEntityCall(SyntaxNode node)
    {
        var current = node.Parent;
        while (current != null)
        {
            if (current is LambdaExpressionSyntax lambda &&
                lambda.Parent is ArgumentSyntax argument &&
                argument.Parent is ArgumentListSyntax argumentList &&
                argumentList.Parent is InvocationExpressionSyntax entityCall &&
                entityCall.Expression is MemberAccessExpressionSyntax entityAccess &&
                entityAccess.Name.Identifier.Text == "Entity")
            {
                return entityCall;
            }

            current = current.Parent;
        }

        return null;
    }

    private static INamedTypeSymbol? ResolveOwnerEntity(
        InvocationExpressionSyntax ownsCall,
        CompilationModel compilationModel,
        INamedTypeSymbol? configuredEntityType,
        BuilderLocalMap builderLocals,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var entityCall = FindCallInReceiverChain(ownsCall, "Entity");
        if (entityCall != null)
            return ResolveEntityTypeArgument(entityCall, compilationModel, semanticModel, cancellationToken);

        var root = ExtractRootIdentifier(ownsCall);
        if (root != null)
        {
            var symbol = semanticModel.GetSymbolInfo(root, cancellationToken).Symbol;
            if (symbol != null && builderLocals.EntityLocals.TryGetValue(symbol, out var localEntity))
                return localEntity;
        }

        // modelBuilder.Entity<Order>(b => b.OwnsOne(o => o.Total)): the callback
        // parameter's owner is the enclosing Entity<Order> call.
        var enclosingEntityCall = FindEnclosingEntityCall(ownsCall);
        if (enclosingEntityCall != null)
            return ResolveEntityTypeArgument(enclosingEntityCall, compilationModel,
                semanticModel, cancellationToken);

        return configuredEntityType;
    }

    private static InvocationExpressionSyntax? FindEnclosingOwnsCall(SyntaxNode node)
    {
        var current = node.Parent;
        while (current != null)
        {
            if (current is LambdaExpressionSyntax lambda &&
                lambda.Parent is ArgumentSyntax argument &&
                argument.Parent is ArgumentListSyntax argumentList &&
                argumentList.Parent is InvocationExpressionSyntax ownsCall &&
                ownsCall.Expression is MemberAccessExpressionSyntax ownsAccess &&
                ownsAccess.Name.Identifier.Text is "OwnsOne" or "OwnsMany")
            {
                return ownsCall;
            }

            current = current.Parent;
        }

        return null;
    }

    private static INamedTypeSymbol? ResolveOwnedType(
        InvocationExpressionSyntax ownsCall,
        CompilationModel compilationModel,
        INamedTypeSymbol? configuredEntityType,
        BuilderLocalMap builderLocals,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (ownsCall.Expression is not MemberAccessExpressionSyntax memberAccess)
            return null;

        // OwnsOne<T>() / OwnsMany<T>() generic overloads name the owned type directly.
        if (memberAccess.Name is GenericNameSyntax generic &&
            generic.TypeArgumentList.Arguments.Count == 1)
        {
            return ResolveTypeSyntax(generic.TypeArgumentList.Arguments[0], compilationModel,
                semanticModel, cancellationToken);
        }

        // OwnsOne(e => e.Address): resolve the navigation property's type on the owning entity.
        var navName = ExtractPropertyName(ownsCall);
        if (navName == null)
            return null;

        // order.OwnsOne(o => o.Total) where order is an entity-builder local.
        var ownerType = ResolveOwnerEntity(ownsCall, compilationModel, configuredEntityType,
            builderLocals, semanticModel, cancellationToken);

        if (ownerType == null)
            return null;

        var navProperty = FindProperty(ownerType, navName);
        if (navProperty?.Type is not INamedTypeSymbol navType)
            return null;

        // OwnsMany navigations are collections; the owned type is the element type.
        return ResolveOwnedElementType(navType);
    }

    private static IPropertySymbol? FindProperty(INamedTypeSymbol entityType, string name)
    {
        var current = entityType;
        while (current != null && current.SpecialType != SpecialType.System_Object)
        {
            foreach (var member in current.GetMembers(name))
            {
                if (member is IPropertySymbol property)
                    return property;
            }

            current = current.BaseType;
        }

        return null;
    }

    private static INamedTypeSymbol? ResolveEntityTypeArgument(
        InvocationExpressionSyntax entityCall,
        CompilationModel compilationModel,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (entityCall.Expression is MemberAccessExpressionSyntax memberAccess)
        {
            // modelBuilder.Entity<Order>()
            if (memberAccess.Name is GenericNameSyntax generic &&
                generic.TypeArgumentList.Arguments.Count == 1)
            {
                return ResolveTypeSyntax(generic.TypeArgumentList.Arguments[0], compilationModel,
                    semanticModel, cancellationToken);
            }

            // modelBuilder.Entity("Namespace.Order")
            if (entityCall.ArgumentList.Arguments.Count > 0 &&
                entityCall.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax literal)
            {
                return compilationModel.FindTypeByName(literal.Token.ValueText, cancellationToken);
            }
        }

        return null;
    }

    private static INamedTypeSymbol? ResolveTypeSyntax(
        TypeSyntax typeSyntax,
        CompilationModel? compilationModel,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // Semantic resolution handles same-named types in different namespaces and
        // spellings like System.Decimal / decimal? / Nullable<decimal>.
        var type = semanticModel.GetTypeInfo(typeSyntax, cancellationToken).Type as INamedTypeSymbol;
        if (type != null && type.TypeKind != TypeKind.Error)
            return type;

        return compilationModel?.FindTypeByName(typeSyntax.ToString(), cancellationToken);
    }

    private static IdentifierNameSyntax? ExtractRootIdentifier(ExpressionSyntax expression)
    {
        var current = expression;
        while (true)
        {
            switch (current)
            {
                case MemberAccessExpressionSyntax memberAccess:
                    current = memberAccess.Expression;
                    continue;
                case InvocationExpressionSyntax invocation:
                    current = invocation.Expression;
                    continue;
                case IdentifierNameSyntax identifier:
                    return identifier;
                default:
                    return null;
            }
        }
    }

    private sealed class BuilderLocalMap
    {
        // Keyed by local symbol so same-named locals in sibling blocks stay distinct.
        public Dictionary<ISymbol, INamedTypeSymbol?> EntityLocals { get; } =
            new(SymbolEqualityComparer.Default);

        public Dictionary<ISymbol, (INamedTypeSymbol? Owner, string? Navigation)> OwnedLocals { get; } =
            new(SymbolEqualityComparer.Default);

        public Dictionary<ISymbol, (PropertyContext Context, string PropertyName)> PropertyLocals { get; } =
            new(SymbolEqualityComparer.Default);

        // Tracks which builder local and call each entry was derived from so a
        // reassignment can re-resolve the dependent context.
        public Dictionary<ISymbol, (ISymbol RootSymbol, InvocationExpressionSyntax Call)> LocalDependencies { get; } =
            new(SymbolEqualityComparer.Default);
    }

    private static BuilderLocalMap BuildBuilderLocalMap(
        SyntaxNode syntax,
        CompilationModel compilationModel,
        INamedTypeSymbol? configuredEntityType,
        ConfigurationScan scan,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // Track single-assignment locals bound to Entity<T>(), OwnsOne/OwnsMany, or
        // Property(...) chains:
        //   var order = modelBuilder.Entity<Order>();
        //   order.Property(o => o.Price).HasPrecision(18, 4);
        //   var total = order.OwnsOne(o => o.Total);
        //   total.Property(m => m.Amount).HasPrecision(18, 4);
        //   var price = order.Property(o => o.Price);
        //   price.HasPrecision(18, 4);
        var map = new BuilderLocalMap();
        var assigned = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

        foreach (var declarator in syntax.DescendantNodes().OfType<VariableDeclaratorSyntax>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (declarator.Initializer?.Value is not InvocationExpressionSyntax initializer)
                continue;

            var localSymbol = semanticModel.GetDeclaredSymbol(declarator, cancellationToken);
            if (localSymbol == null)
                continue;

            var propertyCall = FindCallInReceiverChain(initializer, "Property");
            if (propertyCall != null)
            {
                var propertyName = ExtractPropertyName(propertyCall);
                if (propertyName == null)
                    continue;

                var context = ResolvePropertyContext(propertyCall, compilationModel, configuredEntityType,
                    map, scan, semanticModel, cancellationToken);
                map.PropertyLocals[localSymbol] = (context, propertyName);

                // Remember the receiver local and call this context depends on so a
                // reassignment can re-resolve it.
                var root = ExtractRootIdentifier(propertyCall);
                if (root != null &&
                    semanticModel.GetSymbolInfo(root, cancellationToken).Symbol is { } rootSymbol &&
                    !SymbolEqualityComparer.Default.Equals(rootSymbol, localSymbol))
                    map.LocalDependencies[localSymbol] = (rootSymbol, propertyCall);
                continue;
            }

            var ownsCall = FindCallInReceiverChain(initializer, "OwnsOne")
                ?? FindCallInReceiverChain(initializer, "OwnsMany");
            if (ownsCall != null)
            {
                // The callback overload returns the owner's entity builder, not an
                // owned-navigation builder.
                if (ownsCall.ArgumentList.Arguments.Count >= 2)
                {
                    var callbackOwner = ResolveOwnerEntity(ownsCall, compilationModel,
                        configuredEntityType, map, semanticModel, cancellationToken);
                    map.EntityLocals[localSymbol] = callbackOwner;
                    continue;
                }

                var navigation = ExtractPropertyName(ownsCall);
                var owner = ResolveOwnerEntity(ownsCall, compilationModel, configuredEntityType,
                    map, semanticModel, cancellationToken);
                map.OwnedLocals[localSymbol] = (owner, navigation);
                continue;
            }

            var entityCall = FindCallInReceiverChain(initializer, "Entity");
            if (entityCall == null)
                continue;

            map.EntityLocals[localSymbol] =
                ResolveEntityTypeArgument(entityCall, compilationModel, semanticModel, cancellationToken);
        }

        // A reassigned local resolves to its reaching definition: the last simple
        // assignment in the same method. Unresolvable or ambiguous receivers are dropped.
        foreach (var assignment in syntax.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.Left is IdentifierNameSyntax identifier &&
                semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol is { } assignedSymbol)
                assigned.Add(assignedSymbol);
        }

        foreach (var symbol in assigned)
        {
            var reaching = FindReachingBuilderAssignment(symbol, syntax, semanticModel, cancellationToken);
            if (reaching == null)
            {
                map.EntityLocals.Remove(symbol);
                map.OwnedLocals.Remove(symbol);
                map.PropertyLocals.Remove(symbol);
                continue;
            }

            // Re-resolve the reaching call like a declarator initializer.
            var entityCall = FindCallInReceiverChain(reaching, "Entity");
            if (entityCall != null)
            {
                map.EntityLocals[symbol] =
                    ResolveEntityTypeArgument(entityCall, compilationModel, semanticModel, cancellationToken);
                map.OwnedLocals.Remove(symbol);
                map.PropertyLocals.Remove(symbol);
                continue;
            }

            var ownsCall = FindCallInReceiverChain(reaching, "OwnsOne")
                ?? FindCallInReceiverChain(reaching, "OwnsMany");
            if (ownsCall != null && ownsCall.ArgumentList.Arguments.Count < 2)
            {
                var navigation = ExtractPropertyName(ownsCall);
                var owner = ResolveOwnerEntity(ownsCall, compilationModel, configuredEntityType,
                    map, semanticModel, cancellationToken);
                map.OwnedLocals[symbol] = (owner, navigation);
                map.EntityLocals.Remove(symbol);
                map.PropertyLocals.Remove(symbol);
                continue;
            }

            map.EntityLocals.Remove(symbol);
            map.OwnedLocals.Remove(symbol);
            map.PropertyLocals.Remove(symbol);
        }

        // Re-resolve contexts derived from reassigned receivers against the updated map.
        foreach (var pair in map.LocalDependencies)
        {
            if (!assigned.Contains(pair.Value.RootSymbol))
                continue;

            var context = ResolvePropertyContext(pair.Value.Call, compilationModel, configuredEntityType,
                map, scan, semanticModel, cancellationToken);
            if (context.EntityType == null && !context.IsOwned)
                map.PropertyLocals.Remove(pair.Key);
            else if (map.PropertyLocals.TryGetValue(pair.Key, out var entry))
                map.PropertyLocals[pair.Key] = (context, entry.PropertyName);
        }

        return map;
    }

    private static InvocationExpressionSyntax? FindReachingBuilderAssignment(
        ISymbol local,
        SyntaxNode scope,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // The last simple assignment to the local in the method wins. Conditional or
        // ambiguous writes are unresolvable.
        InvocationExpressionSyntax? best = null;
        var bestPosition = -1;

        foreach (var assignment in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.Left is not IdentifierNameSyntax identifier)
                continue;

            var symbol = semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol;
            if (!SymbolEqualityComparer.Default.Equals(symbol, local))
                continue;

            if (assignment.Right is InvocationExpressionSyntax call &&
                assignment.Right.SpanStart > bestPosition)
            {
                best = call;
                bestPosition = call.SpanStart;
            }
        }

        return best;
    }

}
