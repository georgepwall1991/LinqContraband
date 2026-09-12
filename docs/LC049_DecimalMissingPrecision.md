---
layout: default
title: "LC049: Decimal property relies on implicit EF Core precision"
---

# LC049: Decimal property relies on implicit EF Core precision

## What it flags

Flags `decimal` and `decimal?` properties on `DbSet` entity types (including owned types) that have no explicit precision configured. EF Core maps these to `decimal(18,2)` by default.

## Why it matters

The implicit `decimal(18,2)` mapping silently truncates values with more than two fractional digits — `19.999m` saves as `20.00`. There is no exception and no log; the data loss only surfaces when someone reads the column back. Declaring precision explicitly makes the mapping intentional and reviewable.

## Typical fix

Add `[Precision(precision, scale)]` to the property, or configure `HasPrecision(precision, scale)` / `HasColumnType("decimal(p,s)")` in `OnModelCreating` or an `IEntityTypeConfiguration<T>`. The code fix inserts `[Precision(18, 2)]` — EF Core's implicit default — so the mapping becomes explicit without changing the generated column type or requiring a migration. Adjust the scale to the domain requirement (money often wants 4, measurements may want more).

## Safe shapes

LC049 does not report when precision is established by any of:

- `[Precision(p, s)]` on the property
- `[Column(TypeName = "...")]` on the property
- `[NotMapped]` on the property, or `Ignore(...)` in fluent configuration
- `Property(e => e.X).HasPrecision(...)`, `.HasColumnType(...)`, or `.HasConversion<...>()` in `OnModelCreating`, `ConfigureConventions`, or an `IEntityTypeConfiguration<T>`
- `modelBuilder.Properties<decimal>().HavePrecision(...)` / `HaveColumnType(...)`, or the same in `ConfigureConventions`
- String-based configuration (`Property("Price")`, `Entity("Namespace.Order")`) and `nameof` property references
- Single-assignment builder locals (`var order = modelBuilder.Entity<Order>(); order.Property(...)`)
- Owned types configured through `OwnsOne`/`OwnsMany` lambdas

Non-`decimal` properties, static properties, get-only properties, and types not exposed through `DbSet` or owned navigation are never flagged.

## Non-goals

- Nested `OwnsOne`/`OwnsMany` chains deeper than one level are not resolved; configuration inside them suppresses by property name rather than reporting.
- A `HasPrecision` on a *different* entity's same-named property does not suppress the diagnostic — configuration is matched per entity.
- The rule does not judge whether `decimal(18,2)` is the *right* precision, only that the choice is explicit.

## Samples

See `samples/LinqContraband.Sample/Samples/LC049_DecimalMissingPrecision/` for a focused example.

## The crime

```csharp
public sealed class Order
{
    public int Id { get; set; }
    public decimal Price { get; set; } // maps to decimal(18,2) implicitly
}
```

## A better shape

```csharp
public sealed class Order
{
    public int Id { get; set; }

    [Precision(18, 4)]
    public decimal Price { get; set; }
}
```
