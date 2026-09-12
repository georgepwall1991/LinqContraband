using Microsoft.EntityFrameworkCore;

namespace LinqContraband.Sample.Samples.LC049_DecimalMissingPrecision;

/// <summary>
///     Demonstrates the "decimal property relies on implicit EF Core precision" violation (LC049).
/// </summary>
/// <remarks>
///     <para>
///         <strong>The Crime:</strong> A <c>decimal</c> entity property with no explicit precision maps to
///         <c>decimal(18,2)</c>. Values with more than two fractional digits are silently truncated on save.
///     </para>
///     <para>
///         <strong>The Fix:</strong> Declare precision explicitly with <c>[Precision(p, s)]</c>,
///         <c>HasPrecision(p, s)</c>, or <c>HasColumnType(...)</c>. The code fix adds <c>[Precision(18, 2)]</c>,
///         EF Core's implicit default, so the mapping becomes explicit without changing the column type.
///     </para>
/// </remarks>
public static class DecimalMissingPrecisionSample
{
    public static void Run()
    {
        Console.WriteLine("Testing LC049 (design-time check, see DecimalPrecisionDbContext)...");
    }
}

public sealed class UnconfiguredPriceOrder
{
    public int Id { get; set; }

    // VIOLATION: relies on the implicit decimal(18,2) mapping; 19.999m saves as 20.00.
    public decimal Price { get; set; }
}

public sealed class ConfiguredPriceOrder
{
    public int Id { get; set; }

    // CORRECT: precision is declared explicitly.
    [Precision(18, 4)]
    public decimal Price { get; set; }
}

public sealed class DecimalPrecisionDbContext : DbContext
{
    public DbSet<UnconfiguredPriceOrder> UnconfiguredOrders { get; set; } = null!;
    public DbSet<ConfiguredPriceOrder> ConfiguredOrders { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseInMemoryDatabase("LC049");
    }
}
