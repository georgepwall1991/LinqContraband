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

Add `[Precision(precision, scale)]` to the property, or configure `HasPrecision(precision, scale)` / `HasColumnType("decimal(p,s)")` in `OnModelCreating` or an `IEntityTypeConfiguration<T>`. The code fix inserts `[Precision(18, 2)]` — EF Core's implicit default on SQL Server — so the mapping becomes explicit. **Provider caveat:** on providers whose default decimal mapping is unconstrained (e.g. Npgsql's `numeric`), applying the fix changes the column type and requires a migration; choose the precision your domain needs rather than accepting the default blindly.

## Safe shapes

LC049 does not report when precision is established by any of:

- `[Precision(p, s)]` on the property
- `[Column(TypeName = "...")]` on the property
- `[NotMapped]` on the property or navigation, or `Ignore(...)` in fluent configuration
- `Property(e => e.X).HasPrecision(...)`, `.HasColumnType(...)`, or `.HasConversion<...>()` in `OnModelCreating`, `ConfigureConventions`, or an `IEntityTypeConfiguration<T>` that the context actually applies via `ApplyConfiguration`/`ApplyConfigurationsFromAssembly` (including explicit interface implementations)
- `modelBuilder.Properties<decimal>().HavePrecision(...)` / `HaveColumnType(...)` / `HaveConversion<...>()`, or the same in `ConfigureConventions` — including conventions inherited from a base `DbContext`. `Properties<decimal?>()` covers only `decimal?` properties.
- `modelBuilder.Ignore<T>()` removes the entity from the model entirely
- String-based configuration (`Property("Price")`, `Entity("Namespace.Order")`) and `nameof` property references
- Single-assignment builder locals for both entity builders (`var order = modelBuilder.Entity<Order>(); order.Property(...)`) and property builders (`var price = ...Property(...); price.HasPrecision(...)`)
- Owned types configured through `OwnsOne`/`OwnsMany` lambdas or fluent chains (`OwnsOne(o => o.Total).Property(t => t.Value)`), tracked per navigation so configuring `Subtotal.Amount` does not mask an unconfigured `Tax.Amount`
- `decimal?`, `System.Decimal`, and `Nullable<decimal>` spellings in `Properties<T>()` conventions

Non-`decimal` properties, static properties, non-public properties, get-only properties, and types not exposed through `DbSet` or owned navigation are never flagged. Inherited entity properties are checked against the concrete entity's configuration.

## Non-goals

- Nested `OwnsOne`/`OwnsMany` chains deeper than one level are not resolved; configuration inside them suppresses by property name rather than reporting.
- A `HasPrecision` on a *different* entity's same-named property does not suppress the diagnostic — configuration is matched per entity and per owned navigation.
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
