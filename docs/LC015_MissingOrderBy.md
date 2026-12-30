---
layout: default
title: "LC015: Ensure OrderBy Before Skip/Take"
description: "LC015 flags Skip, Take, Last, ElementAt and Chunk on unordered EF Core queries, where the database may return rows in a different order each run."
---

# LC015: Ensure OrderBy Before Skip/Take

## In Plain Terms

Imagine a teacher asks you to "Skip the first 5 students and pick the next
one." If the students are standing in a line, you know who to pick. But if they are running around the playground
randomly, you have no idea who "the first 5" are, and you might pick a different person every time.

## Goal
Detect usages of `Skip()`, `Take()`, `Last()`/`LastOrDefault()` (and their async `LastAsync()`/`LastOrDefaultAsync()` forms), `ElementAt()`/`ElementAtOrDefault()` (and async), or `Chunk()` on an `IQueryable` that has not been ordered. Without an explicit ordering, the database is free to return rows in any order, so pagination, positional access, "last item" lookups, and chunked enumeration become non-deterministic.

## The Problem

When you paginate data ("get page 2") or ask for the "last" item, you implicitly assume the data is sorted. If it is not, the database is free to use any plan that returns the requested row count — and the chosen plan can change between runs as statistics update, the buffer cache warms, or parallelism kicks in. The user-visible failures:

1. **Flaky pagination**: the same row appears on page 1 and page 3, or a row is silently skipped — the page-window depends on whatever order the storage engine chose to surface rows in.
2. **Non-repeatable "last" lookups**: `Last()` returns different rows on consecutive runs, especially across a deploy that changes the plan.
3. **Chunked enumeration drift**: `Chunk(n)` produces partitions whose membership changes between iterations.

The rule also flags **misplaced** `OrderBy` calls that happen *after* pagination (e.g. `.Skip(10).OrderBy(...)`). This is almost always a bug: it sorts only the returned page, not the entire dataset, so the page boundary was already non-deterministic. It stays quiet when the `Skip`/`Take` is itself ordered upstream: `OrderByDescending(m => m.SentAt).Take(10).OrderBy(m => m.SentAt)` ("latest 10, shown oldest first") re-sorts a deterministic window on purpose.

### Example Violations
```csharp
// 1. Unordered pagination: which 10 rows get skipped?
var page2 = db.Users.Skip(10).Take(10).ToList();

// 2. Misplaced sort: takes an arbitrary 10 rows, then sorts that page.
var page3 = db.Users.Take(10).OrderBy(u => u.Name).ToList();

// 2b. Still unordered: the misplaced sort does not make the earlier Skip deterministic.
var page4 = db.Users.Skip(10).OrderBy(u => u.Name).Take(5).ToList();

// 3. Non-deterministic "last".
var newest = db.Events.LastOrDefault();

// 4. Positional access without ordering: which row is "at index 5"?
//    EF Core 6+ translates ElementAt to OFFSET/FETCH, which needs an ordering.
var sixth = db.Users.ElementAt(5);
```

### The Fix
Always order the query before pagination, "last", or chunked enumeration.

```csharp
var page2 = db.Users.OrderBy(u => u.Id).Skip(10).Take(10).ToList();
var newest = db.Events.OrderByDescending(e => e.OccurredAt).LastOrDefault();
```

## How the Code Fix Decides

LC015 ships an EF Core-aware code fix that inserts `.OrderBy(x => x.<key>)` immediately before the unordered operator — but it is intentionally conservative. The fix only registers when the entity type's primary key is unambiguous:

- A single property carrying `[Key]` from `System.ComponentModel.DataAnnotations` (including keys declared on a base type).
- A single property literally named `Id` (case-insensitive).
- A single property named `<EntityType>Id` (case-insensitive), the EF Core convention for entity-prefixed primary keys.

The fix **does not** register when:

- The entity has two or more `[Key]`-annotated properties (composite key). A partial-key `OrderBy` would not produce deterministic pagination, which is exactly the failure LC015 exists to surface.
- The entity is `[Keyless]` (a SQL view or query type, `Microsoft.EntityFrameworkCore.KeylessAttribute`). It has no primary key, so even an `Id`-named property is just an ordinary column — ordering by it is no more deterministic than not ordering, so the fix would be misleading.
- No `[Key]` attribute is present and the entity has no `Id` or `<EntityType>Id` property (e.g. configured purely via Fluent API, owned types, projections, anonymous types, value tuples).
- The reported operator is the **misplaced** variant (`OrderBy` after `Skip`/`Take`). Inserting another `OrderBy` would preserve the wrong query shape; the user has to move the existing call instead.

> **Composite keys configured only in Fluent `OnModelCreating`** (`modelBuilder.Entity<T>().HasKey(e => new { e.Id, e.TenantId })`) cannot be detected from source — the analyzer never sees the model. For such an entity with a conventional `Id` property the fix may still register and offer a partial-key `OrderBy(x => x.Id)`; treat the suggestion with care and order by **every** key part by hand (see below).

When the fix does not register, the analyzer still reports the diagnostic. Treat the warning as a prompt to pick the right stable key by hand, using the guidance below.

## Picking a Stable Key in the No-Fix Case

The "stable" in *stable ordering* is domain-specific — the analyzer cannot know what stability means for your data. Patterns that work well:

- **Primary key first.** A surrogate `Id` or `<EntityType>Id` is the safest default, even when the user thinks they want chronological order — primary keys never tie and never change.
- **Composite keys: order by every key part.** `query.OrderBy(x => x.OrderId).ThenBy(x => x.LineNumber).Skip(...)`. Missing any part of the composite key reintroduces non-determinism.
- **Time-series: timestamp plus tiebreaker.** `OrderByDescending(e => e.OccurredAt).ThenBy(e => e.Id)` — two events with the same timestamp need a stable tiebreaker, or pagination drifts at the seam.
- **Avoid floating-point and case-insensitive text sorts.** Both can produce different orderings under different collations or precision modes; pagination across them is fragile.
- **Do not rely on insert order, ROWID, or "the natural order".** Storage engines deliberately do not preserve insert order; relying on it is the original failure mode this rule catches.

For shapes where ordering genuinely does not matter (a one-shot bulk export, a `.Last()` over a single-row materialized view, a test fixture), suppress with `#pragma warning disable LC015` on the local line and a comment explaining the assumption.

## Analyzer Logic

After Distinct, Union, Intersect, Except or Concat, order the result again before paging. A sort or page before the set operation does not establish an order for the new result.

### ID: `LC015`
### Category: `Reliability`
### Severity: `Warning`

### Notes
LC015 evaluates EF-backed `IQueryable<T>` chains where pagination or "last row" operators depend on a deterministic order, including simple local aliases assigned from `DbSet<T>` or `DbContext.Set<T>()` before pagination. It also follows aliases that already contain `OrderBy(...)`, `Skip(...)`, or `Take(...)`, so ordered locals do not warn and misplaced sorting after a paged local is still diagnosed. It stays quiet for explicit LINQ-to-Objects sources such as `new List<T>().AsQueryable()` because database row ordering is not involved.

A project's own query helper counts as ordering when its body calls `OrderBy`, `OrderByDescending`, `ThenBy` or `ThenByDescending`, as in `query = ApplySort(query, sortBy, direction)` or `db.Users.SortBy(field)`, and so does any call that returns `IOrderedQueryable<T>`. A helper from another assembly counts when its name contains `Sort` or `Order` (`ApplySorting`, `ApplyOrdering`). Prepending `OrderBy(x => x.Id)` after such a helper would replace the sort the caller asked for, so LC015 stays quiet rather than offer that fix. A helper that sorts only on some paths still counts; add a final key inside the helper if the default path can page unordered.

The misplaced-sort report fires only when the nearest `Skip`/`Take` before the sort has no ordering of its own. When an `OrderBy`/`OrderByDescending`/`ThenBy` chain, a recognized sort helper, or an `IOrderedQueryable<T>` source sits before that `Skip`/`Take` (directly, or through a simple local), the window is a deterministic top-N or page and sorting it again (`OrderByDescending(x => x.Id).Take(scanLimit).Where(...).OrderByDescending(x => x.Id).Take(count)`) is intentional, so LC015 stays quiet and no fix is offered.

The order must be established upstream of the reported operator; an `OrderBy` after `Skip` or `Take` still leaves the page selection non-deterministic, and it does not suppress the missing-order warning when later pagination continues from that already-arbitrary page boundary, including through simple query or sorted-query aliases.

## Rule Boundary

- **vs LC005** (multiple `OrderBy` calls): LC005 fires when consecutive `OrderBy` calls reset the sort. LC015 fires when *no* upstream ordering exists for a pagination/last/chunk operator. They can co-occur: `db.Users.OrderBy(x => x.Name).OrderBy(x => x.Id).Skip(10)` would trip LC005 (second `OrderBy` resets) but LC015 would stay quiet (an `OrderBy` is present).
- **vs LC023** (`Find` over `FirstOrDefault` on PK): LC023 looks for `FirstOrDefault(x => x.Id == ...)` patterns and suggests `Find`. LC015 cares only about ordering of pagination — the two rules can fire on the same query without overlap.
- **Misplaced-OrderBy diagnostic** is a separate `MisplacedRule` descriptor and is reported on the trailing `OrderBy` invocation itself; the fixer deliberately does not register for it because a mechanical "add another OrderBy" would entrench the bug.
- **`TakeLast`/`SkipLast` are intentionally *not* flagged.** EF Core cannot translate them to SQL at all — they throw "could not be translated" even after an `OrderBy` ([dotnet/efcore#25242](https://github.com/dotnet/efcore/issues/25242), [#17065](https://github.com/dotnet/efcore/issues/17065)) — so "add an ordering" would be the wrong advice. The operator itself, not a missing ordering, is the problem.

## Test Cases

### Violations
```csharp
db.Users.Skip(10);
db.Users.Where(x => x.Active).Skip(5);
db.Users.Last();
db.Users.LastOrDefault();
await db.Users.LastAsync();                           // async terminal, EF requires an upstream OrderBy
await db.Users.LastOrDefaultAsync();
db.Users.ElementAt(5);                               // positional access (OFFSET/FETCH) needs ordering
db.Users.ElementAtOrDefault(5);
await db.Users.ElementAtOrDefaultAsync(5);
db.Users.Select(x => x.Name).Chunk(10);
db.Users.Take(10).OrderBy(u => u.Name);              // misplaced OrderBy
db.Users.Skip(10).OrderBy(u => u.Name).Take(5);      // missing upstream order and misplaced OrderBy
```

### Valid
```csharp
db.Users.OrderBy(x => x.Id).Skip(10);
db.Users.OrderByDescending(x => x.Date).Last();
db.Users.OrderByDescending(x => x.Id).Take(10).OrderBy(x => x.Id);    // ordered window re-sorted for display
db.Users.OrderBy(x => x.Name).Skip(20).Take(10).OrderByDescending(x => x.Id); // ordered page re-sorted
db.Users.OrderBy(x => x.Id).Where(x => x.Active).Skip(10);            // order preserved through Where
db.Users.OrderBy(x => x.Id).Select(x => x.Name).Skip(10);             // order preserved through projection
var ordered = db.Users.OrderBy(x => x.Id); ordered.Skip(10);          // ordered alias
new List<User>().AsQueryable().Skip(10);                              // LINQ-to-Objects, no DB ordering involved
```
