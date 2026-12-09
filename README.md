# LinqContraband

<div align="center">

![LinqContraband icon — EF Core LINQ performance Roslyn analyzer](https://raw.githubusercontent.com/georgepwall1991/LinqContraband/master/icon.png)

### Stop Smuggling Bad Queries into Production

[![NuGet](https://img.shields.io/nuget/v/LinqContraband.svg)](https://www.nuget.org/packages/LinqContraband)
[![Downloads](https://img.shields.io/nuget/dt/LinqContraband.svg)](https://www.nuget.org/packages/LinqContraband)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/georgepwall1991/LinqContraband/blob/master/LICENSE)
[![Build](https://img.shields.io/github/actions/workflow/status/georgepwall1991/LinqContraband/dotnet.yml?label=build)](https://github.com/georgepwall1991/LinqContraband/actions/workflows/dotnet.yml)
[![Coverage](https://raw.githubusercontent.com/georgepwall1991/LinqContraband/master/.github/badges/coverage.svg)](https://github.com/georgepwall1991/LinqContraband/actions/workflows/dotnet.yml)

</div>

**Compile-time EF Core LINQ performance analyzer for .NET** — a high-signal Roslyn analyzer that catches N+1 queries, client-side evaluation, premature materialization, sync-over-async, missing AsNoTracking, raw SQL injection risks, and other DbContext query issues in the editor and CI—not production.

## The problem

Entity Framework Core and LINQ compile cleanly even when the query shape will hurt production. An N+1 `Find` inside a loop, `ToList()` before `Where`, a local method that forces client-side evaluation, sync-over-async on `DbContext`, or `FromSqlRaw($"...")` only fail under load, at 3 AM, or as a security incident.

Runtime profilers and code review miss what static analysis can prove from your `IQueryable` chains and EF Core API usage.

## What it catches

LinqContraband reports proven EF Core LINQ and DbContext pitfalls early:

- N+1 database execution inside loops (`Find`, materializers, explicit load)
- premature materialization (`ToList`/`AsEnumerable` before filters)
- client-side evaluation risk from non-translatable local methods
- sync-over-async EF Core calls in async methods
- missing or misused AsNoTracking (tracking tax, silent writes, mixed modes)
- Cartesian explosion and missing/excessive Include paths
- SaveChanges inside loops and nested SaveChanges
- raw SQL injection patterns (`FromSqlRaw` / `ExecuteSqlRaw` interpolation)
- DbContext lifetime and concurrent same-context operations
- unbounded materialization, projection waste, and pagination without OrderBy

When the analyzer cannot prove an EF-backed query shape statically, it **stays quiet**. High-signal feedback, not noisy guesses.

## Install

```xml
  <PackageReference Include="LinqContraband" Version="5.8.0" PrivateAssets="all" />
```

Or:

```bash
dotnet add package LinqContraband --version 5.8.0
```

**No runtime dependency** is added to your app. LinqContraband runs as a Roslyn analyzer during build and in supported IDEs (Visual Studio, Rider, VS Code / C# Dev Kit) and CI.

Install only from NuGet or from this repository. LinqContraband is not distributed as a standalone ZIP installer or executable; treat third-party ZIP downloads as untrusted.

- **Canonical source:** [github.com/georgepwall1991/LinqContraband](https://github.com/georgepwall1991/LinqContraband)
- **Official package:** [nuget.org/packages/LinqContraband](https://www.nuget.org/packages/LinqContraband)
- **Maintainer site:** [georgewall.uk](https://www.georgewall.uk/)
- **Documentation hub:** [georgepwall1991.github.io/LinqContraband](https://georgepwall1991.github.io/LinqContraband/)
- **EF Core analyzer rules:** [georgepwall1991.github.io/LinqContraband/ef-core-analyzer-rules](https://georgepwall1991.github.io/LinqContraband/ef-core-analyzer-rules/)
- **Async query guide:** [georgepwall1991.github.io/LinqContraband/ef-core-async-query-analyzer](https://georgepwall1991.github.io/LinqContraband/ef-core-async-query-analyzer/)
- **CancellationToken analyzer guide:** [georgepwall1991.github.io/LinqContraband/ef-core-cancellation-token-analyzer](https://georgepwall1991.github.io/LinqContraband/ef-core-cancellation-token-analyzer/)
- **Client-side evaluation guide:** [georgepwall1991.github.io/LinqContraband/ef-core-client-side-evaluation-analyzer](https://georgepwall1991.github.io/LinqContraband/ef-core-client-side-evaluation-analyzer/)
- **DbContext lifetime guide:** [georgepwall1991.github.io/LinqContraband/ef-core-dbcontext-lifetime-analyzer](https://georgepwall1991.github.io/LinqContraband/ef-core-dbcontext-lifetime-analyzer/)
- **Pagination OrderBy guide:** [georgepwall1991.github.io/LinqContraband/ef-core-pagination-orderby-analyzer](https://georgepwall1991.github.io/LinqContraband/ef-core-pagination-orderby-analyzer/)
- **Premature materialization guide:** [georgepwall1991.github.io/LinqContraband/ef-core-premature-materialization-analyzer](https://georgepwall1991.github.io/LinqContraband/ef-core-premature-materialization-analyzer/)
- **Projection analyzer guide:** [georgepwall1991.github.io/LinqContraband/ef-core-projection-analyzer](https://georgepwall1991.github.io/LinqContraband/ef-core-projection-analyzer/)
- **AsNoTracking analyzer guide:** [georgepwall1991.github.io/LinqContraband/ef-core-asnotracking-analyzer](https://georgepwall1991.github.io/LinqContraband/ef-core-asnotracking-analyzer/)
- **Include analyzer guide:** [georgepwall1991.github.io/LinqContraband/ef-core-include-analyzer](https://georgepwall1991.github.io/LinqContraband/ef-core-include-analyzer/)
- **ExecuteUpdate analyzer guide:** [georgepwall1991.github.io/LinqContraband/ef-core-executeupdate-analyzer](https://georgepwall1991.github.io/LinqContraband/ef-core-executeupdate-analyzer/)
- **SaveChanges loop analyzer guide:** [georgepwall1991.github.io/LinqContraband/ef-core-savechanges-in-loop-analyzer](https://georgepwall1991.github.io/LinqContraband/ef-core-savechanges-in-loop-analyzer/)
- **Query performance checklist:** [georgepwall1991.github.io/LinqContraband/ef-core-query-performance-checklist](https://georgepwall1991.github.io/LinqContraband/ef-core-query-performance-checklist/)
- **Link kit:** [georgepwall1991.github.io/LinqContraband/backlink-kit](https://georgepwall1991.github.io/LinqContraband/backlink-kit/)

## See it work

Product-flow diagrams from real sample diagnostics and shipped LC message formats:

### 1. Build / IDE diagnostics (EF Core LINQ)

![LinqContraband Roslyn analyzer warnings for EF Core LINQ performance — LC001 client-side evaluation, LC002 premature materialization, LC007 N+1, LC018 FromSqlRaw SQL injection](https://raw.githubusercontent.com/georgepwall1991/LinqContraband/master/assets/flow-ide-diagnostics.svg)

### 2. Before / after code fix (premature materialization)

![Before and after: EF Core ToList before Where fixed to filter then materialize with LC002 premature materialization code fix](https://raw.githubusercontent.com/georgepwall1991/LinqContraband/master/assets/flow-before-after-fix.svg)

### 3. Product loop — analyzer in IDE and CI

![LinqContraband product loop: Roslyn analyzer build diagnostics for DbContext and IQueryable in the IDE and ContinuousIntegrationBuild CI](https://raw.githubusercontent.com/georgepwall1991/LinqContraband/master/assets/flow-analyzer-ci-loop.svg)

## 30-second path

1. Reference the package with `PrivateAssets="all"`.
2. Keep writing EF Core LINQ as usual (`DbSet`, `IQueryable`, `Include`, `SaveChanges`).
3. Build in the IDE or with `ContinuousIntegrationBuild=true` on the command line so analyzers run.
4. Fix any `LC00x` warnings (many have code fixes).
5. Optionally promote critical rules to error in `.editorconfig` (see Configuration below).

## Feature snapshot

| Area | What LinqContraband does |
|------|--------------------------|
| N+1 queries | Flags database execution inside loops and SaveChanges-in-loop write amplification. |
| Materialization | Catches premature `ToList`/`AsEnumerable` and redundant second materializers. |
| Translation | Reports local methods and non-translatable string/date patterns that risk client-side evaluation. |
| Tracking | Guides AsNoTracking, silent-write, and mixed tracking-mode hazards. |
| Loading | Detects Cartesian explosion, missing Include, deep ThenInclude, excessive eager loading. |
| Async | Sync-over-async, missing CancellationToken, async stream buffering, concurrent DbContext use. |
| Raw SQL | Interpolated `FromSqlRaw`/`ExecuteSqlRaw` and constructed SQL string risks. |
| Modeling | Missing primary keys and explicit foreign-key properties when statically provable. |

## Compatibility

- **.NET / Roslyn hosts:** Visual Studio, Rider, VS Code (C# Dev Kit), and `dotnet build` / CI
- **EF Core:** Modern Entity Framework Core versions used with C# `IQueryable` / `DbContext` APIs
- **Package kind:** Development dependency analyzer (`PrivateAssets="all"`); no app runtime package

## Rule Details

> **49 rules** covering performance, correctness, and design pitfalls in Entity Framework Core queries.

## 🗺️ Rule Neighborhoods

The repository keeps the familiar `LC001`-style rule numbering, but the rules now also live in explicit neighborhoods:

| Domain | Rules |
| --- | --- |
| Query Shape & Translation | LC001, LC004, LC005, LC014, LC015, LC016, LC020, LC024 |
| Materialization & Projection | LC002, LC003, LC017, LC022, LC023, LC029, LC031, LC033, LC041 |
| Loading & Includes | LC006, LC019, LC028, LC038, LC042, LC045 |
| Execution & Async | LC007, LC008, LC026, LC036, LC043, LC046 |
| Change Tracking & Context Lifetime | LC009, LC010, LC013, LC025, LC030, LC039, LC040, LC044, LC048 |
| Bulk Operations & Set-Based Writes | LC012, LC032, LC035, LC047 |
| Schema & Modeling | LC011, LC027, LC049 |
| Raw SQL & Security | LC018, LC021, LC034, LC037 |

For a human-readable guide to the rule groups, see the
[EF Core analyzer rules page](https://georgepwall1991.github.io/LinqContraband/ef-core-analyzer-rules/). For loading
guidance, see the [EF Core Include analyzer guide](https://georgepwall1991.github.io/LinqContraband/ef-core-include-analyzer/).
For local methods in `IQueryable`, `StringComparison` overloads, and query translation boundaries, see the [EF Core client-side evaluation analyzer guide](https://georgepwall1991.github.io/LinqContraband/ef-core-client-side-evaluation-analyzer/).
For early `ToList` and `AsEnumerable` guidance, see the [EF Core premature materialization analyzer guide](https://georgepwall1991.github.io/LinqContraband/ef-core-premature-materialization-analyzer/).
For missing `OrderBy` before `Skip`, `Take`, `Last`, `ElementAt`, or `Chunk`, use the [EF Core pagination OrderBy analyzer guide](https://georgepwall1991.github.io/LinqContraband/ef-core-pagination-orderby-analyzer/).
For scoped service and background-worker safety, use the [EF Core DbContext lifetime analyzer guide](https://georgepwall1991.github.io/LinqContraband/ef-core-dbcontext-lifetime-analyzer/).
For `ToListAsync`, sync-over-async, cancellation tokens, and async stream buffering, use the [EF Core async query analyzer guide](https://georgepwall1991.github.io/LinqContraband/ef-core-async-query-analyzer/).
For whole-entity loads, scalar projection, nested `ToList` in `Select`, and identity `Select` calls, use the [EF Core projection analyzer guide](https://georgepwall1991.github.io/LinqContraband/ef-core-projection-analyzer/).
For tracking mode guidance, see the [EF Core AsNoTracking analyzer guide](https://georgepwall1991.github.io/LinqContraband/ef-core-asnotracking-analyzer/).
For set-based writes, see the [EF Core ExecuteUpdate analyzer guide](https://georgepwall1991.github.io/LinqContraband/ef-core-executeupdate-analyzer/).
For repeated writes, see the [EF Core SaveChanges in loop analyzer guide](https://georgepwall1991.github.io/LinqContraband/ef-core-savechanges-in-loop-analyzer/).
For missing `CancellationToken` arguments on async EF Core calls, see the [EF Core CancellationToken analyzer guide](https://georgepwall1991.github.io/LinqContraband/ef-core-cancellation-token-analyzer/).
For the full matrix of rule metadata, docs, and sample locations, see
[docs/rule-catalog.md](https://github.com/georgepwall1991/LinqContraband/blob/master/docs/rule-catalog.md).


### LC001: The Local Method Smuggler

When EF Core encounters a method it can't translate, it might switch to client-side evaluation (fetching all rows) or
throw a runtime exception. This turns a fast SQL query into a massive memory leak.

**👶 Explain it like I'm a ten year old:** Imagine hiring a translator to translate a book into Spanish, but you used
made-up slang words they don't know. They can't finish the job, so they hand you the *entire* dictionary and say "You
figure it out." You have to read the whole dictionary just to find one word.

**❌ The Crime:**

```csharp
// CalculateAge is a local C# method. EF Core doesn't know SQL for it.
var query = db.Users.Where(u => CalculateAge(u.Dob) > 18);
```

**✅ The Fix:**
Extract the logic outside the query.

```csharp
var minDob = DateTime.Now.AddYears(-18);
var query = db.Users.Where(u => u.Dob <= minDob);
```

Methods explicitly mapped for translation are exempt. LC001 will not report methods marked with
`[DbFunction]` or `EntityFrameworkCore.Projectables`' `[Projectable]` attribute.

---

### LC002: Premature Materialization

This is the "Select *" of EF Core. By materializing early, you transfer the entire table over the network, discard 99%
of it in memory, and keep the Garbage Collector busy.

**👶 Explain it like I'm a ten year old:** Imagine you want a pepperoni pizza. Instead of ordering just pepperoni, you
order a pizza with *every single topping in the restaurant*. When it arrives, you have to spend an hour picking off the
anchovies, pineapple, and mushrooms before you can eat. It’s a waste of food and time.

**❌ The Crime:**

```csharp
// ToList() executes the query (SELECT * FROM Users).
// Where() then filters millions of rows in memory.
var query = db.Users.ToList().Where(u => u.Age > 18);

// Same crime with other materializers: AsEnumerable, ToDictionary, etc.
var query2 = db.Users.AsEnumerable().Where(u => u.Age > 18);
var query3 = db.Users.ToDictionary(u => u.Id).Where(kvp => kvp.Value.Age > 18);

// Redundant second materializer
var query4 = db.Users.ToArray().ToList();
```

**✅ The Fix:**
Keep approved query work on the provider, then materialize once.

```csharp
// SELECT * FROM Users WHERE Age > 18
var query = db.Users.Where(u => u.Age > 18).ToList();
var query2 = db.Users.Where(u => u.Age > 18).ToDictionary(u => u.Id);
var query3 = db.Users.ToList();
```

**🛡️ Reliability Notes:**
- LC002 follows direct chains, single-assignment local hops, and collection constructors only when the `IQueryable` origin is provable.
- It gates lambda continuations through a conservative provider-safety classifier and stays silent on ambiguous multi-assignment, field/property provenance, delegated predicates, local/source methods, `Regex`, `StringComparison` string calls, and overloads without a clear `IQueryable`-safe equivalent.
- The fixer is intentionally conservative and skips risky cases such as local-hop rewrites, shape-changing materializers like `ToDictionary(...).Where(...)`, and ordering-sensitive `Last`/`LastOrDefault` continuations.

---

### LC003: Prefer Any() over Count() > 0

Count() > 0 forces the database to scan all matching rows to return a total number (e.g., 5000). Any() generates IF
EXISTS (...), allowing the database to stop scanning after finding just one match.

**👶 Explain it like I'm a ten year old:** Imagine you want to know if there are any cookies left in the jar. Count() > 0
is like dumping the entire jar onto the table and counting 500 cookies one by one just to say "Yes". Any() is like
opening the lid, seeing one cookie, and saying "Yes" immediately.

**❌ The Crime:**

```csharp
// Counts 1,000,000 rows just to see if one exists.
if (db.Users.Count() > 0) { ... }
```

**✅ The Fix:**

```csharp
// Checks IF EXISTS (SELECT 1 ...)
if (db.Users.Any()) { ... }
```

---

### LC004: Deferred Execution Leak

Passing `IQueryable<T>` to a method that takes `IEnumerable<T>` is only flagged when LinqContraband can prove that the
callee actually forces in-memory execution by iterating, counting, or materializing that parameter. This prevents
further provider-side composition and hides the real query cost.

**👶 Explain it like I'm a ten year old:** Imagine you have a coupon for "Build Your Own Burger". You give it to the
chef, but instead of letting you choose toppings, he immediately hands you a plain burger and says "Too late, I already
cooked it."

**❌ The Crime:**

```csharp
public void ProcessUsers(IEnumerable<User> users)
{
    // Iterates and fetches ALL users from DB immediately.
    foreach(var u in users) { ... }
}

// Passing IQueryable to IEnumerable parameter.
ProcessUsers(db.Users);
```

**✅ The Fix:**

Change the parameter to `IQueryable<T>` to allow composition, or explicitly call `.ToList()` at the call site if you
*intend* to fetch everything.

```csharp
public void ProcessUsers(IQueryable<User> users)
{
    // Now we can filter! SELECT ... WHERE Age > 10
    foreach(var u in users.Where(x => x.Age > 10)) { ... }
}
```

**🛡️ Reliability Notes:**
- LC004 reports only when the callee body is inspectable and proven to consume the sequence.
- Proven sinks include `foreach`, terminal/materializing `Enumerable` calls, same-compilation forwarding into another proven sink, and known BCL collection constructors such as `new List<T>(users)`.
- Framework methods, delegate invocations, custom constructors, non-source callees, already materialized arguments, and `IQueryable<T>` parameters stay quiet.

---

### LC005: Multiple OrderBy Calls

This is a logic bug that acts like a performance bug. The second OrderBy completely ignores the first. The database
creates a sorting plan for the first column, then discards it to sort by the second.

**👶 Explain it like I'm a ten year old:** Imagine telling someone to sort a deck of cards by Suit (Hearts, Spades...).
As soon as they finish, you say "Actually, sort them by Number (2, 3, 4...) instead." They did all that work for the
first sort for nothing because you changed the rules.

**❌ The Crime:**

```csharp
// Sorts by Name, then immediately discards it to sort by Age.
var query = db.Users.OrderBy(u => u.Name).OrderBy(u => u.Age);

// Same reset after a simple local hop.
var sorted = db.Users.OrderBy(u => u.Name);
var query2 = sorted.OrderBy(u => u.Age);
```

**✅ The Fix:**
Chain them properly.

```csharp
var query = db.Users.OrderBy(u => u.Name).ThenBy(u => u.Age);

var sorted = db.Users.OrderBy(u => u.Name);
var query2 = sorted.ThenBy(u => u.Age);
```

**🛡️ Reliability Notes:**
- LC005 follows direct fluent chains and single-assignment sorted locals.
- Static `Enumerable`/`Queryable` syntax is covered; the `ThenBy` fix is offered only when the receiver still has an ordered type.
- Locals widened to `IEnumerable<T>` or `IQueryable<T>` report as manual fixes.
- Reassigned locals, deconstruction writes, `out`/`ref` writes, fields, properties, and helper-method returns stay quiet unless the reset is visible in the current chain.
- Query-syntax double `orderby` clauses report, but the automatic `ThenBy` fix is offered only for fluent syntax.

---

### LC006: Cartesian Explosion Risk

If User has 10 Orders and 10 Roles, fetching both sibling collections in one SQL query creates 100 rows per User. With
1000 Users, that's 100,000 rows transferred. `AsSplitQuery` fetches Users, Orders, and Roles in separate, clean queries.

**👶 Explain it like I'm a ten year old:** Imagine a teacher asks 30 students what they ate. Instead of getting 30
answers, she asks every student to list every single fry they ate individually. You end up with thousands of answers ("I
ate fry #1", "I ate fry #2") instead of just "I had fries".

**❌ The Crime:**

```csharp
// Fetches Users * Orders * Roles rows.
var query = db.Users.Include(u => u.Orders).Include(u => u.Roles).ToList();
```

**✅ The Fix:**
Use `.AsSplitQuery()` to fetch related data in separate SQL queries.

```csharp
// Fetches Users, then Orders, then Roles (3 queries).
var query = db.Users.AsSplitQuery().Include(u => u.Orders).Include(u => u.Roles).ToList();
```

---

### LC007: N+1 Looper

Database queries have high fixed overhead (latency, connection pooling). Executing 100 queries takes ~100x longer than
executing 1 query that fetches 100 items. LC007 covers more than `Find(...)`: it catches explicit loading, query
materialization, aggregates, and EF set-based executors when they run once per iteration on a provably EF-backed
source.

**👶 Explain it like I'm a ten year old:** Imagine you need 10 eggs. You drive to the store, buy *one* egg, drive home.
Drive back, buy *one* egg, drive home. You do this 10 times. You spend all day driving instead of just buying the carton
at once.

**❌ The Crime:**

```csharp
foreach (var id in ids)
{
    // Executes 1 query per ID. Latency kills you here.
    var user = db.Users.Find(id);
}

// Explicit loading is the same trap in a different disguise.
foreach (var user in db.Users.ToList())
{
    db.Entry(user).Collection(u => u.Orders).Load();
}
```

**✅ The Fix:**
Fetch data in bulk outside the loop. When the problem is explicit loading, eager load it.

```csharp
// Executes 1 query for all IDs.
var users = db.Users.Where(u => ids.Contains(u.Id)).ToList();

// LC007 can auto-fix this shape to eager loading.
var usersWithOrders = db.Users.Include(u => u.Orders).ToList();
```

---

### LC008: Sync-over-Async

In web apps, threads are a limited resource. Blocking a thread to wait for SQL (I/O) means that thread can't serve other
users. Under load, this causes "Thread Starvation", leading to 503 errors even if CPU is low.

**👶 Explain it like I'm a ten year old:** Imagine a waiter taking your order, then walking into the kitchen and staring
at the chef for 20 minutes until the food is ready. No one else gets served. That's Sync-over-Async. Async means the
waiter takes the order and goes to serve other tables while the food cooks.

**❌ The Crime:**

```csharp
public async Task<List<User>> GetUsersAsync()
{
    // Blocks the thread while waiting for DB.
    return db.Users.ToList();
}
```

**✅ The Fix:**
Use the Async counterpart and await it.

```csharp
public async Task<List<User>> GetUsersAsync()
{
    // Frees up the thread while waiting.
    return await db.Users.ToListAsync();
}
```

---

### LC009: The Tracking Tax

EF Core takes a "snapshot" of every entity it fetches to detect changes. For a read-only dashboard, this snapshot
process consumes CPU and doubles the memory usage for every row.

**👶 Explain it like I'm a ten year old:** Imagine you go to a museum. You promise not to touch anything. But security
guards still follow you and take high-resolution photos of every painting you look at, just in case you decide to draw a
mustache on one. It wastes their time and memory.

**❌ The Crime:**

```csharp
public List<User> GetUsers()
{
    // EF Core tracks these entities, but we never modify them.
    return db.Users.ToList();
}
```

**✅ The Fix:**
Add `.AsNoTracking()` to the query.

```csharp
public List<User> GetUsers()
{
    // Pure read. No tracking overhead.
    return db.Users.AsNoTracking().ToList();

    // Or, if you need identity resolution without full tracking:
    return db.Users.AsNoTrackingWithIdentityResolution().ToList();
}
```

**🛡️ Reliability Notes:**
- The EF source is recognised both as a `DbSet<T>` property (`db.Users`) and as a `DbSet<T>` returned from a method — notably the generic-repository `context.Set<T>()` read path — and the code fix places `AsNoTracking()` on whichever source it finds.
- LC009 stays quiet when the query already opts a tracking mode, projects with `Select`, returns `IQueryable<T>`, sources from an `IQueryable`/`DbSet` parameter or local, or performs a write in the same method.
- `AsNoTracking()` changes behaviour: it skips identity resolution (use `AsNoTrackingWithIdentityResolution()` when shared instances matter) and must not be applied when the entity is mutated and saved later — including by a caller.

---

### LC010: SaveChanges Loop Tax

Opening and committing a database transaction is an expensive operation. Doing this inside a loop (e.g., for 100 items)
means 100 separate transactions, which can be 1000x slower than a single batched commit.

**👶 Explain it like I'm a ten year old:** Imagine mailing 100 letters. Instead of putting them all in the mailbox at
once, you put one in, wait for the mailman to pick it up, then put the next one in. It takes 100 days to mail your
invites!

**❌ The Crime:**

```csharp
foreach (var user in users)
{
    user.LastLogin = DateTime.Now;
    // Opens a transaction and commits for EVERY user.
    db.SaveChanges();
}
```

**✅ The Fix:**

Batch the changes and save once.

```csharp
foreach (var user in users)
{
    user.LastLogin = DateTime.Now;
}
// One transaction, one roundtrip.
db.SaveChanges();
```

**🛡️ Reliability Notes:**
- LC010 covers direct `for`, `foreach`, `await foreach`, `while`, and `do` loop saves.
- Local functions invoked from a loop are treated as per-iteration saves, but local functions or lambdas that are only declared inside a loop stay quiet.
- Catch-guarded retry loops that `break` or `return` immediately after a successful save stay quiet because they are one commit attempt, not an N+1 write.
- The fixer is deliberately narrow and only moves a terminal save out of a simple `do` loop.

---

### LC011: Entity Missing Primary Key

Entities in EF Core require a Primary Key to track identity. If you don't define one, EF Core might throw a runtime
exception or prevent you from updating the record later.

**👶 Explain it like I'm a ten year old:** Imagine a library where books have no titles or ISBN numbers. You ask for a
book, but because there's no unique way to identify it, the librarian can't find it, or worse, gives you the wrong one.

**❌ The Crime:**

```csharp
public class Product
{
    // No 'Id', 'ProductId', or [Key] attribute defined.
    public string Name { get; set; }
}
```

**✅ The Fix:**

Define a primary key using the `Id` convention, `[Key]`/`[PrimaryKey]` attributes, or Fluent API. If the type is
intentionally query-only or owned, mark it with `[Keyless]`, `HasNoKey()`, `[Owned]`, or `OwnsOne`/`OwnsMany`.

```csharp
// 1. Convention: Id or {ClassName}Id
public class Product
{
    public int Id { get; set; }
    public string Name { get; set; }
}

// 2. Attribute: [Key]
public class Product
{
    [Key]
    public int ProductCode { get; set; }
    public string Name { get; set; }
}

// 3. Fluent API (in OnModelCreating)
modelBuilder.Entity<Product>().HasKey(p => p.ProductCode);

// 4. Separate Configuration (IEntityTypeConfiguration<T>)
modelBuilder.ApplyConfiguration(new ProductConfiguration());

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.HasKey(p => p.ProductCode);
    }
}
```

---

### LC012: Optimize Bulk Delete

`RemoveRange()` fetches entities into memory before deleting them one by one (or in batches). `ExecuteDelete()` (EF Core
7+) performs a direct SQL DELETE, which is orders of magnitude faster.

**👶 Explain it like I'm a ten year old:** Imagine you want to throw away a pile of old magazines. `RemoveRange` is like
picking up each magazine, reading the cover, and then throwing it in the bin. `ExecuteDelete` is like dumping the whole
box in the bin at once.

**❌ The Crime:**

```csharp
var oldUsers = db.Users.Where(u => u.LastLogin < DateTime.Now.AddYears(-1));
// Fetches all old users into memory, then deletes them.
db.Users.RemoveRange(oldUsers);
```

**✅ The Fix:**

Use `ExecuteDelete()` for direct SQL execution.

```csharp
// Executes: DELETE FROM Users WHERE LastLogin < ...
db.Users.Where(u => u.LastLogin < DateTime.Now.AddYears(-1)).ExecuteDelete();
```

**⚠️ Warning:** `ExecuteDelete` bypasses EF Core Change Tracking, so `Deleted` events, save interceptors, and
client-side cascades won't fire, and it executes immediately instead of deferring to the next `SaveChanges()`. Always
verify those semantics are not required before deleting in bulk.

**🔧 Code fix:** A code fix rewrites `RemoveRange(query)` to `query.ExecuteDelete()` (with the warning comment above). In
an `async` context it instead emits `await query.ExecuteDeleteAsync()` so it never introduces a sync-over-async blocking
call; if only the synchronous overload is available in an async context, no fix is offered.

**🛡️ Reliability Notes:**
- LC012 reports only when one `RemoveRange(...)` argument is still query-shaped and EF-style `ExecuteDelete()` is available.
- The `ExecuteDelete()` availability check is bound to the real `Microsoft.EntityFrameworkCore` namespace, so project-local or lookalike helpers do not enable the rule.
- Mixed or multiple `RemoveRange(query, entity)` arguments stay quiet because no single `ExecuteDelete()` replacement preserves that call shape.
- LC012 stays quiet when a later `SaveChanges()` can commit the pending removals, including outside the immediate block, because that rewrite would change unit-of-work timing. Saves in mutually exclusive branches or on provably different freshly-created context locals do not suppress the analyzer or fixer.
- LC012 also stays quiet when the same compilation proves a tracked delete pipeline for that entity and context (LC047 evidence: `SaveChanges` conversion of `EntityState.Deleted`, or Fluent `ClientCascade` / `ClientSetNull` on the principal), including `DbSet<T>` parameters when any source context covers the entity. Rewriting those `RemoveRange` calls to `ExecuteDelete` would physically delete rows the model meant to convert or cascade in memory.
- The fixer is only offered when the query source can be rewritten without crossing context ownership; if a later save belongs to the query's context, the query flows through an arbitrary helper, or multiple query sources are combined, the diagnostic remains diagnostic-only.

---

### LC013: Disposed Context Query

EF Core `IQueryable` and `IAsyncEnumerable` queries are deferred, meaning they don't execute until you iterate them.
If you build a query using a local `DbContext` that is disposed (via `using`) and return that query, it will explode
when the caller tries to use it.

**👶 Explain it like I'm a ten year old:** Imagine buying a ticket to a movie. But the ticket is only valid *inside* the
ticket booth. As soon as you walk out to the theater (return the query), the ticket dissolves in your hand.

**❌ The Crime:**

```csharp
public IQueryable<User> GetUsers(bool adultsOnly)
{
    using var db = new AppDbContext();

    var query = db.Users;

    // The analyzer catches alias-based returns and conditional branches:
    return adultsOnly
        ? query.Where(u => u.Age >= 18)
        : query;
}
```

**✅ The Fix:**

Materialize the results (e.g., `.ToList()`) while the context is still alive.

```csharp
public List<User> GetUsers(bool adultsOnly)
{
    using var db = new AppDbContext();

    var query = adultsOnly
        ? db.Users.Where(u => u.Age >= 18)
        : db.Users;

    // Executes the query immediately. Safe to return.
    return query.ToList();
}
```

LC013 is analyzer-only. It does not offer an automatic code fix because the safe remediation depends on whether you
should materialize, change the return contract, or change the context lifetime.

---

### LC014: Avoid String Case Conversion in Queries

Using `ToLower()` or `ToUpper()` inside a LINQ query (e.g., `Where` clause) prevents the database from using an index on
that column. This forces a full table scan, which is significantly slower for large datasets.

**👶 Explain it like I'm a ten year old:** Imagine looking for "John" in a phone book. If you look for "John", you can
jump straight to 'J'. But if you decide to convert every single name in the book to lowercase first, you have to read
*every single name* from A to Z to check if it matches "john".

**❌ The Crime:**

```csharp
// Forces a full table scan because the index on 'Name' cannot be used.
var user = db.Users.Where(u => u.Name.ToLower() == "john").FirstOrDefault();
```

**✅ The Fix:**

Use database collation, a normalized search column, or provider-specific collation support. Do not blindly rewrite EF
queries to `string.Equals(..., StringComparison.OrdinalIgnoreCase)`; provider translation and index behavior vary.

```csharp
// Rely on DB collation when the column/index is configured case-insensitively.
var user = db.Users.Where(u => u.Name == "john").FirstOrDefault();
```

**🛡️ Reliability Notes:**
- LC014 reports only when the case conversion is tied to a proven EF-backed query source.
- The converted value counts as column-derived whether it depends on the parameter through the receiver (`u.Name.ToLower()`) or through a method's arguments (`string.Concat(u.First, u.Last).ToLower()`); constant-only values (`string.Concat("a", "b").ToLower()`) stay quiet.
- `Join` and `GroupJoin` key selectors are checked against their own source: EF outer/inner keys can report, but in-memory inner keys and result-selector projections stay quiet.
- There is no automatic fixer because the right remediation depends on database collation, provider translation, and index design.

---

### LC015: Deterministic Pagination Requires OrderBy

Pagination (`Skip`/`Take`) and fetching the `Last` item rely on a specific sort order. If the query is unordered, the
database can return results in any random order, making pagination unpredictable and `Last()` results non-deterministic.
When a single query chain contains both `Skip(...)` and `Take(...)`, LinqContraband reports one primary warning for the
unordered chain instead of duplicating the same root-cause message on both calls.
LC015 also follows simple query aliases, so an ordered `IQueryable<T>` local does not produce a false warning and a
later `OrderBy(...)` on a paged local still reports the misplaced sort. It is scoped to EF-backed query chains and stays
quiet for explicit LINQ-to-Objects `AsQueryable()` sources. A misplaced downstream sort does not make later pagination
deterministic, so `Skip(...).OrderBy(...).Take(...)` reports both the missing upstream order and the misplaced sort.

**👶 Explain it like I'm a ten year old:** Imagine a teacher asks you to "Skip the first 5 students and pick the next
one." If the students are standing in a line, you know who to pick. But if they are running around the playground
randomly, you have no idea who "the first 5" are, and you might pick a different person every time.

**❌ The Crime:**

```csharp
// Randomly skips 10 rows. The result is unpredictable.
var page2 = db.Users.Skip(10).Take(10).ToList();

// Which user is "Last"? Random.
var last = db.Users.Last();

// Chunks of 10 users. But who is in the first chunk? Random.
var chunks = db.Users.Chunk(10).ToList();
```

**✅ The Fix:**
Explicitly sort the data first.
For misplaced sorts such as `db.Users.Skip(10).OrderBy(...)`, move the existing `OrderBy` before `Skip`/`Take`; the fixer
does not add another sort after pagination.

```csharp
// Defined order: Sort by ID, then skip.
var page2 = db.Users.OrderBy(u => u.Id).Skip(10).Take(10).ToList();

// Defined order: Sort by Date, then get last.
var last = db.Users.OrderBy(u => u.CreatedAt).Last();

// Defined order: Sort by Name, then chunk.
var chunks = db.Users.OrderBy(u => u.Name).Chunk(10).ToList();
```

---

### LC016: Avoid DateTime.Now in Queries

Using `DateTime.Now`, `DateTime.UtcNow`, `DateTimeOffset.Now`, or `DateTimeOffset.UtcNow` inside a LINQ query prevents the database execution plan from being cached
efficiently because the constant value changes every millisecond. It also makes unit testing impossible without mocking
the system clock.

**👶 Explain it like I'm a ten year old:** Imagine baking a cake. If the recipe says "Bake for 30 minutes," you can use
it every day. But if the recipe says "Bake until the clock shows exactly 4:03 PM on Tuesday," you can only use it once,
and then you have to write a new recipe.

**❌ The Crime:**

```csharp
// The value of DateTime.Now is baked into the SQL as a constant.
// This constant changes every time, forcing a new query plan.
var query = db.Users.Where(u => u.Dob < DateTime.Now);
```

**✅ The Fix:**
Store the date in a variable before the query.
The fixer uses a unique local name if `now` is already in scope.
For expression-bodied methods and local functions, the fixer converts the arrow body to a block and captures the clock value before the rewritten query expression. Static query lambdas remain diagnostic-only because extracting a local would create an invalid capture.
Use an injected or otherwise controlled clock when the value must be deterministic in tests, and prefer `UtcNow` for persisted timestamps unless the model intentionally stores local time. If the business rule needs the database server's clock, choose an explicit provider-supported function instead of relying on a direct `DateTime.Now` member inside the LINQ expression.

```csharp
// The variable is passed as a parameter (@p0). The plan is cached.
var now = DateTime.Now;
var query = db.Users.Where(u => u.Dob < now);
```

---

### LC017: Whole Entity Projection

Loading entire entities when you only need a few properties wastes bandwidth, memory, and CPU. For large entities with
10+ properties, this can result in 10-40x more data transfer than necessary.

**👶 Explain it like I'm a ten year old:** Imagine you want to know your friend's phone number. Instead of asking for
just the number, you ask them to recite their entire autobiography—name, address, favorite foods, every vacation
they've ever taken. You only needed one fact, but you got a whole book.

**❌ The Crime:**

```csharp
// Loads all 12 columns for every product, but only uses Name
var products = db.Products.Where(p => p.Price > 100).ToList();
foreach (var p in products)
{
    Console.WriteLine(p.Name);  // Only Name is ever accessed!
}
```

**✅ The Fix:**
Use `.Select()` to project only what you need. The built-in fixer takes the safe route and inserts an anonymous-type
projection so existing downstream property access still compiles, including supported null-conditional and indexed
entity-property access shapes.

```csharp
// Safe fixer output: projects only the needed property but preserves p.Name usage
var products = db.Products
    .Where(p => p.Price > 100)
    .Select(p => new { p.Name })
    .ToList();

foreach (var p in products)
{
    Console.WriteLine(p.Name);
}
```

---

### LC018: Avoid Raw Query SQL with Interpolation

Using interpolated strings (`$"{var}"`) with `FromSqlRaw(...)` or `SqlQueryRaw<T>(...)` is a major security risk. It
embeds variables directly into the SQL string, bypassing parameterization and opening your database to SQL injection
attacks.

**👶 Explain it like I'm a ten year old:** Imagine a bank where you write your name on a slip to get money. If you use
a special pen that lets you erase "Name: John" and write "Give John everything in the vault," you've just robbed the
bank. Raw query SQL with interpolated strings is like using that erasable pen.

**❌ The Crime:**

```csharp
// Potential SQL Injection!
var users = db.Users.FromSqlRaw($"SELECT * FROM Users WHERE Name = '{name}'").ToList();
var ids = db.Database.SqlQueryRaw<int>($"SELECT Id FROM Users WHERE Name = {name}").ToList();
```

**✅ The Fix:**
Use `FromSqlInterpolated`/`FromSql` for entity queries or `SqlQuery<T>` for scalar/keyless queries, and remove SQL quotes around interpolated values so EF can parameterize them.

```csharp
// Safe: EF Core handles parameterization
var users = db.Users.FromSqlInterpolated($"SELECT * FROM Users WHERE Name = {name}").ToList();
var ids = db.Database.SqlQuery<int>($"SELECT Id FROM Users WHERE Name = {name}").ToList();
```

**🛡️ Reliability Notes:**
- LC018 owns direct interpolated-string and direct non-constant `+` concatenation passed straight into `FromSqlRaw(...)` and `SqlQueryRaw<T>(...)`.
- Interpolated strings only report when an interpolation hole contains runtime data; no-hole and constant-only interpolations stay quiet.
- LC018 binds to EF Core namespaces and queryable/DbSet or `DatabaseFacade` receivers exactly, so same-named extension methods in lookalike namespaces or on unrelated receiver types stay quiet.
- The fixer rewrites direct `FromSqlRaw(...)` interpolation to `FromSqlInterpolated(...)` and direct `SqlQueryRaw<T>(...)` interpolation to `SqlQuery<T>(...)`, preserving generic type arguments.
- The fixer is not offered when an interpolation hole is inside SQL quotes, such as `'{name}'`; that rewrite needs manual quote removal.
- Broader constructed-SQL flows such as local aliases, `string.Format(...)`, `string.Concat(...)`, and `StringBuilder` are covered by `LC037`.

---

### LC019: Conditional Include Expression

Using a conditional (ternary or null-coalescing) expression inside `Include()` or `ThenInclude()` **always** throws
`InvalidOperationException` at runtime. EF Core does not support conditional navigation loading.

**👶 Explain it like I'm a ten year old:** Imagine you're at a restaurant and you tell the waiter "If it's Tuesday,
bring me pizza; otherwise bring me pasta" — but this waiter only understands one order at a time. He gets confused and
drops your plate on the floor every single time.

**❌ The Crime:**

```csharp
// ALWAYS throws InvalidOperationException at runtime
var orders = db.Orders.Include(o => useCustomer ? o.Customer : o.Supplier).ToList();
```

**✅ The Fix:**
Split into separate conditional Include calls.

```csharp
var query = db.Orders.AsQueryable();
if (useCustomer)
    query = query.Include(o => o.Customer);
else
    query = query.Include(o => o.Supplier);
var orders = query.ToList();
```

---

### LC020: StringComparison Smuggler

Using `string.Contains`, `StartsWith`, or `EndsWith` with a `StringComparison` argument in a LINQ query often cannot be
translated to SQL. This forces EF Core to pull all records from the database and filter them in your app's memory.
LC020 only reports when the string receiver depends on the query parameter; local enumerable predicates inside a query
predicate are ignored.

**👶 Explain it like I'm a ten year old:** Imagine asking a robot to find all red blocks in a giant bin. But you give
the robot a very complicated rule: "Find blocks that are red, but only if they are the exact shade of 'Sunset Crimson'
from a specific 1990s crayon box." The robot gets confused and just hands you the *entire* bin to sort yourself.

**❌ The Crime:**

```csharp
// Likely to cause client-side evaluation
var users = db.Users.Where(u => u.Name.Contains("admin", StringComparison.OrdinalIgnoreCase)).ToList();
```

**✅ The Fix:**
Use the simple overload. Databases are usually configured with a specific case-sensitivity (collation) anyway.

```csharp
// Translates to SQL LIKE
var users = db.Users.Where(u => u.Name.Contains("admin")).ToList();
```

---

### LC021: Avoid IgnoreQueryFilters

Global query filters are often used for critical security and logic, like multi-tenancy or soft-deletes. Using
`IgnoreQueryFilters()` bypasses these protections and can lead to data leaks.

**👶 Explain it like I'm a ten year old:** Imagine a high-security building where every door has a lock. `IgnoreQueryFilters`
is like a skeleton key that opens every single door at once. It's powerful, but if you use it by accident, you might
end up somewhere you're not supposed to be.

**❌ The Crime:**

```csharp
// Might accidentally see data from other tenants or deleted items
var allUsers = db.Users.IgnoreQueryFilters().ToList();
```

**✅ The Fix:**
Ensure that bypassing global filters is intentional and necessary for the specific task (e.g., admin tools).

**🛡️ Reliability Notes:**
- LC021 reports only EF Core's real `IgnoreQueryFilters()` extension on `IQueryable<T>`; instance methods, `IEnumerable<T>` helpers, and non-EF queryable helpers stay quiet.
- Named-filter calls such as `query.IgnoreQueryFilters(filterKeys)` still report because they bypass the named global filters passed to EF Core.
- Intentional bypasses should be local and reviewed. Use a narrow `#pragma warning disable LC021` block or a targeted `SuppressMessage` with a concrete justification.
- The fixer removes only `.IgnoreQueryFilters()`, including named-filter and static extension-method wrappers with named or positional arguments, from the query chain; do not apply it to approved tenant-admin, soft-delete restore, or audit workflows.

---

### LC022: Nested Collection Materialization Inside Projection

Calling `ToList()`, `ToArray()`, or similar collection materializers inside a `Select()` projection on an IQueryable
can be expensive or provider-version sensitive. Modern EF Core can translate some correlated collection projections,
so this rule is advisory and should prompt a query-shape review.

**👶 Explain it like I'm a ten year old:** Imagine you ask a baker to put frosting on 100 cupcakes. But for each
cupcake, you tell them "First, put all the frosting in a separate bowl, then frost the cupcake from the bowl." The baker
gets frustrated because they could just frost the cupcake directly — the extra bowl step is pointless and slows
everything down.

**❌ The Crime:**

```csharp
// Nested collection materialization inside the projection
var result = db.Users.Select(u => u.Orders.ToList()).ToList();
```

**✅ The Fix:**
Project directly, use split queries when appropriate, or keep the materializer when a DTO contract requires a concrete list.

```csharp
// EF Core projects the collection natively
var result = db.Users.Select(u => u.Orders).ToList();
```

**🛡️ Reliability Notes:**
- LC022 applies to normal `IQueryable.Select(...)` projections where the collection materializer may add avoidable work.
- The fixer removes only safe `ToList()` shapes where the receiver type already matches the materialized type; DTO/object initializer, argument, array, dictionary, set, and type-changing shapes stay manual.
- Grouped projections like `GroupBy(...).Select(g => g.ToList())` are owned by `LC024`, which gives the more specific non-translatable `GroupBy` guidance.

---

### LC023: Suggest Find/FindAsync

`FirstOrDefault(x => x.Id == id)` always goes to the database. `Find(id)` first checks if the entity is already loaded
in your app's memory (the Change Tracker), which is much faster.

**👶 Explain it like I'm a ten year old:** Imagine you want to know if you have a blue shirt. `FirstOrDefault` is like
driving to the store to buy a new one just to check. `Find` is like looking in your closet first. If it's in the closet,
you save a trip!

**❌ The Crime:**

```csharp
// Always hits the database
var user = db.Users.FirstOrDefault(u => u.Id == userId);
```

**✅ The Fix:**
Use `Find` or `FindAsync` for primary key lookups.

```csharp
// Checks local memory first, then DB if not found
var user = db.Users.Find(userId);
```

LC023 honors visible Fluent API `HasKey(...)` configuration, then a single-part `[PrimaryKey(...)]` attribute, before falling back to the real `System.ComponentModel.DataAnnotations.KeyAttribute` and `Id`/`{EntityName}Id` conventions (an explicit `[Key]` always beats the `Id` convention regardless of declaration order). A key predicate hoisted into a single-assignment `Expression<Func<TEntity, bool>>` local is resolved like the inline form (the fixer stays diagnostic-only there). It ignores same-name fake attributes and stays silent for
partial composite-key lookups because `Find(...)` needs the complete configured key value set.
The fixer is only offered when the key value is independent of the predicate parameter; column-to-column predicates such
as `x.Id == x.OtherId` remain diagnostic-only because `Find(x.OtherId)` would reference `x` outside the lambda.

---

### LC024: GroupBy with Non-Translatable Projection

EF Core can only translate `g.Key` and aggregate functions (`Count`, `LongCount`, `Sum`, `Average`, `Min`, `Max`) inside a
`GroupBy().Select()` projection. Accessing group elements directly (e.g., `g.ToList()`, `g.Where()`, `g.First()`)
forces client-side evaluation or throws.

**👶 Explain it like I'm a ten year old:** Imagine a teacher asks "How many students are in each class?" That's easy —
just count the names on the list. But if the teacher says "For each class, tell me every single thing every student had
for lunch," the teacher has to go ask every student individually. The counting is quick; the lunch survey is not.

**❌ The Crime:**

```csharp
// g.ToList() can't be translated to SQL
var result = db.Orders.GroupBy(o => o.CustomerId)
    .Select(g => new { Key = g.Key, Items = g.ToList() }).ToList();
```

**✅ The Fix:**
Use only Key and aggregate functions in GroupBy projections.

```csharp
var result = db.Orders.GroupBy(o => o.CustomerId)
    .Select(g => new { Key = g.Key, Count = g.Count(), Total = g.Sum(o => o.Amount) }).ToList();
```

**🛡️ Reliability Notes:**
- LC024 owns grouped element access such as `g.ToList()`, `g.Where(...)`, and `g.First()` inside `GroupBy(...).Select(...)`.
- Query-syntax grouping with `group ... by ... into g select ...` follows the same rule boundaries as fluent `GroupBy(...).Select(...)`.
- Aggregate exemptions apply only to known LINQ/EF aggregate methods invoked directly on the grouping, such as `g.Count()` or `Enumerable.Count(g)`.
- That grouped-projection case is intentionally excluded from `LC022` so one rule owns the diagnostic.

---

### LC025: AsNoTracking with Update/Remove

`AsNoTracking()` is great for speed, but it tells EF Core "I'm only reading this." If you then try to `Update()` or
`Remove()` that entity, EF Core has to "guess" what changed, which leads to inefficient SQL that updates every single
column.

**👶 Explain it like I'm a ten year old:** Imagine you check out a library book but tell the librarian, "I'm just going
to look at the pictures." Then you go home and rewrite three chapters. When you return it, the librarian has to re-read
the *entire* book to figure out what you changed.

**❌ The Crime:**

```csharp
// Fetches as read-only
var user = db.Users.AsNoTracking().First(u => u.Id == id);
user.Name = "New Name";
// EF Core has to update ALL columns because it wasn't tracking changes
db.Users.Update(user);
db.Entry(user).State = EntityState.Modified;
```

**✅ The Fix:**
Remove `AsNoTracking()` if you plan to modify the entity.

```csharp
// Tracked by default
var user = db.Users.First(u => u.Id == id);
user.Name = "New Name";
// EF Core knows exactly which column changed
db.SaveChanges();
```

**🛡️ Reliability Notes:**
- LC025 follows the nearest previous local origin, so a later `AsNoTracking()` assignment does not taint an earlier write.
- LC025 requires EF Core's actual `AsNoTracking` extension namespace; project-local same-name helpers stay quiet.
- `Entry(entity).State = EntityState.Modified` and `EntityState.Deleted` are treated as write paths; non-write states such as `Unchanged` stay quiet.
- When the outermost `Select` projects to a newly-constructed object (`Select(u => new User { ... })` or an anonymous type) the rule stays quiet, because constructed instances are never change-tracked regardless of `AsNoTracking()`; identity/navigation projections (`u => u`, `u => u.Manager`) — and a wrapper that is later unwrapped back to the entity — still report.
- The fixer removes `AsNoTracking()` from direct declarations, simple assignments, and foreach collection expressions when that is the safe local origin.

---

### LC026: Missing CancellationToken

Async database operations can take time. If a user cancels their request, the server should stop the query. If you don't
pass a `CancellationToken`, the database keeps working for a user who is no longer there!

**👶 Explain it like I'm a ten year old:** Imagine you ask a robot to go get you a ball from a very far away field.
Halfway there, you change your mind and shout "Stop!" If the robot isn't listening for your shout (no CancellationToken),
it will walk all the way to the field, get the ball, and walk all the way back, even though you don't want it anymore.
It’s a waste of the robot's battery!

**❌ The Crime:**

```csharp
public async Task<List<User>> GetUsers(CancellationToken ct)
{
    // Violation: CancellationToken is ignored
    return await db.Users.ToListAsync();
}
```

**✅ The Fix:**
Pass the token to the async method.

```csharp
public async Task<List<User>> GetUsers(CancellationToken ct)
{
    // Correct: Robot is listening!
    return await db.Users.ToListAsync(ct);
}
```

**Reliability Notes:**
- LC026 only reports when a `CancellationToken` local or parameter is available at the call site.
- The fixer prefers `cancellationToken`, then `ct`, and replaces explicit `default` / `CancellationToken.None` token arguments instead of appending a duplicate token.

---

### LC027: Missing Explicit Foreign Key Property

A navigation property (e.g., `public Customer Customer { get; set; }`) without a corresponding FK property causes EF
Core to create a "shadow property" behind the scenes. Shadow FKs make it harder to set relationships without loading the
navigation entity, produce less efficient API serialization, and can cause subtle performance issues.

**👶 Explain it like I'm a ten year old:** Imagine you have a friend's phone number written on a secret sticky note
hidden under your desk. When someone asks "What's your friend's number?", you have to crawl under the desk to find it.
If you just wrote the number in your address book (an explicit FK), anyone could look it up instantly.

**❌ The Crime:**

```csharp
public class Order
{
    public int Id { get; set; }
    // No CustomerId — EF creates a shadow FK
    public Customer Customer { get; set; }
}
```

**✅ The Fix:**
Add an explicit FK property.

```csharp
public class Order
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; }
}
```

**Reliability Notes:**
- LC027 ignores collection navigations, owned types, `[ForeignKey]` annotations, and relationships configured with `HasForeignKey(...)`.
- `HasForeignKey(...)` is recognised on direct Fluent chains and on single-assignment relationship-builder locals, including split `WithMany(...)` and `WithOne(...)` continuations; reassigned builder locals stay conservative.
- The fixer preserves the principal key type from conventions, real key attributes, or visible single-property Fluent `HasKey(...)` configuration, and emits nullable FK properties for optional nullable navigations.

---

### LC028: Deep ThenInclude Chain

`ThenInclude` chains deeper than 3 levels generate complex SQL with many LEFT JOINs. This is usually a sign of
over-fetching — loading deeply nested data that should be projected with `Select` instead.

LC028 reports the first `ThenInclude(...)` call that exceeds the configured depth. The default maximum depth is `3`;
raise `dotnet_code_quality.LC028.max_depth` in `.editorconfig` for reviewed queries where deeper eager loading is
intentional.

**👶 Explain it like I'm a ten year old:** Imagine asking your friend to bring their mom, who brings their grandma, who
brings their great-grandma, who brings their great-great-grandma. At some point, the car is full and everyone is
uncomfortable. It's better to just ask for the specific people you actually need.

**❌ The Crime:**

```csharp
// 4 levels deep — complex JOIN query
var orders = db.Orders
    .Include(o => o.Customer)
    .ThenInclude(c => c.Address)
    .ThenInclude(a => a.Country)
    .ThenInclude(c => c.Region)
    .ThenInclude(r => r.Continent)
    .ToList();
```

**✅ The Fix:**
Use `Select` projection to load only the needed nested data, split the query, or suppress the diagnostic with a local
justification when the deep graph is intentional.

```csharp
var orders = db.Orders.Select(o => new {
    o.Id,
    CustomerName = o.Customer.Name,
    Country = o.Customer.Address.Country.Name
}).ToList();
```

---

### LC029: Redundant Identity Select

`Select(x => x)` tells the database or enumerable pipeline "For every item, return that item." It's the default
behavior, so writing it out just makes your code harder to read. LC029 also catches statement-bodied identity lambdas
such as `Select(x => { return x; })` on enumerable sources.

**👶 Explain it like I'm a ten year old:** Imagine you ask a friend to go to the store and buy apples. But then you say,
"And for every apple you find, make sure the apple you bring back is an apple." Your friend will look at you funny
because they were already going to do that!

**❌ The Crime:**

```csharp
// Violation: Does nothing
var users = db.Users.Select(u => u).ToList();

// Violation: AsEnumerable is the real boundary; Select still does nothing
var users = db.Users.AsEnumerable().Select(u => u).ToList();
```

**✅ The Fix:**
Remove the redundant Select. If the query needs an explicit client-side or materialization boundary, keep that boundary
directly with `AsEnumerable()`, `AsAsyncEnumerable()`, `ToList()`, or `ToArray()` instead of using identity projection
as a marker. Static `Enumerable.Select(...)` calls, concrete enumerable receivers such as `List<T>`, awaited-task
projections such as `Select(async x => await x)`, explicit-cast projections such as `Select<Base, Base>(x => (Derived)x)`,
and type-changing projections such as `Select(x => (object)x)` stay unreported because removing them is not the same safe fluent rewrite.
Parenthesized, explicitly cast, and null-forgiven fluent receivers still report when the projection is an identity.

```csharp
// Correct
var users = db.Users.ToList();

// Correct: boundary preserved
var users = db.Users.AsEnumerable().ToList();
```

---

### LC030: DbContext Lifetime Review

Holding a `DbContext` as a field or property is a lifetime smell when the containing type is long-lived.
`DbContext` is not thread-safe and is designed to be short-lived. LC030 stays strict by default: it reports only when
the type is proven long-lived, such as hosted services, conventional middleware, `AddHostedService<T>()`,
`AddSingleton(...)`, or explicit singleton `DbContext` registrations.

**👶 Explain it like I'm a ten year old:** Imagine you have one paintbrush (DbContext) that everyone in the class has
to share at the same time. Paint gets mixed up, bristles break, and everyone makes a mess! Instead, give each person
their own paintbrush from a box (IDbContextFactory) when they need one, and put it back when they're done.

**❌ The Crime:**

```csharp
public sealed class Worker : BackgroundService
{
    private readonly AppDbContext _db; // Review: long-lived hosted services should not hold DbContext directly
    public Worker(AppDbContext db) => _db = db;
}
```

**✅ The Fix:**
Review the service registration first. If the type is long-lived, use `IDbContextFactory` to create short-lived
instances or move the work into a scoped component. This rule is manual-only because the correct fix depends on the
application architecture.

```csharp
public class MySingletonService
{
    private readonly IDbContextFactory<AppDbContext> _factory;
    public MySingletonService(IDbContextFactory<AppDbContext> factory) => _factory = factory;

    public void DoWork()
    {
        using var db = _factory.CreateDbContext();
        // ...
    }
}
```

Optional `.editorconfig` knobs:

```ini
dotnet_code_quality.LC030.detection_mode = expanded
dotnet_code_quality.LC030.long_lived_types = MyApp.IAlwaysSingleton;MyApp.LongLivedBase
```

---

### LC031: Unbounded Query Materialization

Calling `.ToList()` or `.ToArray()` on an IQueryable chain from a `DbSet` without any `Take()`, `First()`, `Single()`,
or similar bounding method risks loading an entire table into memory — the most common cause of out-of-memory errors in
production EF Core apps.

**👶 Explain it like I'm a ten year old:** Imagine you go to a library and say "Give me every book." The librarian
starts piling books onto a cart — thousands and thousands of them. Your arms break. You only needed the first 10! You
should have said "Give me the first 10 books" instead.

**❌ The Crime:**

```csharp
// Could load millions of rows into memory
var users = db.Users.Where(u => u.IsActive).ToList();

var querySyntaxUsers =
    (from user in db.Users
     where user.IsActive
     select user).ToList();
```

**✅ The Fix:**
Add a real row bound to the query, usually `Take()` or ordered `Skip()`/`Take()` pagination.

```csharp
// Loads at most 1000 rows
var users = db.Users
    .Where(u => u.IsActive)
    .OrderBy(u => u.Id)
    .Take(1000)
    .ToList();
```

**🛡️ Reliability Notes:**
- LC031 follows method-syntax chains, `DbContext.Set<TEntity>()`, query-syntax expressions, and simple single-assignment aliases when the DbSet origin is provable.
- Bounded query-syntax results such as `.Take(100).ToList()` stay quiet, and LINQ-to-Objects query syntax is ignored.
- `Where`, `OrderBy`, `Skip` without `Take`, `TakeLast`, `Chunk`, and query options such as `AsNoTracking` do not prove a capped result set.
- LC031 has no automatic fixer because the right answer may be pagination, keyset/cursor paging, a background export, streaming/batching, or a narrow reviewed suppression for an intentional full scan.

---

### LC032: ExecuteUpdate for Bulk Scalar Updates

When a `foreach` loop loads tracked EF entities only to assign scalar properties and then immediately calls
`SaveChanges()`, EF Core has to materialize and track every row first. `ExecuteUpdate()` turns the same bulk change into
one set-based SQL update.

**👶 Explain it like I'm a ten year old:** Imagine you need to put the same sticker on 10,000 boxes. The slow way is
opening every box, touching it, and closing it again. The fast way is using a big stamp machine that marks all matching
boxes at once.

**❌ The Crime:**

```csharp
using var db = new AppDbContext();

foreach (var user in db.Users.Where(u => u.IsActive))
{
    user.Name = "Archived";
}

db.SaveChanges();
```

**✅ The Fix:**
Use `ExecuteUpdate()` when you are making a uniform scalar change and do not need change tracking callbacks.

```csharp
db.Users
    .Where(u => u.IsActive)
    .ExecuteUpdate(setters => setters.SetProperty(u => u.Name, "Archived"));
```

**⚠️ Warning:** `ExecuteUpdate()` bypasses change tracking and entity callbacks, so this rule stays advisory and does
not offer an automatic fixer.

---

### LC033: FrozenSet Membership Cache

If a `private static readonly HashSet<T>` is initialized once and then used only for `Contains(...)`, you are paying
for mutability you never use. On .NET 8+, `FrozenSet<T>` is a better fit for these membership caches.

**👶 Explain it like I'm a ten year old:** Imagine you made a VIP guest list and then laminated it forever. You do not
need an editable whiteboard anymore. A laminated list is faster to check and nobody can accidentally scribble on it.

**❌ The Crime:**

```csharp
private static readonly HashSet<string> ElevatedRoles = new(StringComparer.OrdinalIgnoreCase)
{
    "admin",
    "ops"
};

var elevated = roles.Where(role => ElevatedRoles.Contains(role)).ToList();
```

**✅ The Fix:**
Convert the cache to `FrozenSet<T>` when the set is built once and only used for membership checks.

```csharp
private static readonly FrozenSet<string> ElevatedRoles = new string[] { "admin", "ops" }
    .ToFrozenSet(StringComparer.OrdinalIgnoreCase);
```

**🛡️ Reliability Notes:**
- LC033 only reports `private static readonly HashSet<T>` fields with inline initializers that can be rewritten safely.
- It requires every source reference in the compilation to be a direct `Contains(...)` use and skips aliases, enumeration, mutation, and expression-tree usage.
- The fixer is intentionally narrow and bails out if the field declaration no longer matches the analyzer-proven shape.

---

### LC034: Avoid ExecuteSqlRaw with Interpolation

Passing interpolated input into `ExecuteSqlRaw(...)` or `ExecuteSqlRawAsync(...)` builds raw SQL text and can open the
door to SQL injection. EF Core already provides a safe interpolated path for this.

**👶 Explain it like I'm a ten year old:** Imagine writing a note to the cafeteria that says "Throw away lunch for
${name}". If somebody scribbles extra instructions into the blank, the cafeteria might throw away *everybody's* lunch.
You want a form with a locked box for the name instead.

**❌ The Crime:**

```csharp
await db.Database.ExecuteSqlRawAsync($"DELETE FROM Users WHERE Name = '{name}'");
```

**✅ The Fix:**
Use EF Core's safe interpolated API and remove SQL quotes around interpolated values so EF can parameterize them.

```csharp
await db.Database.ExecuteSqlAsync($"DELETE FROM Users WHERE Name = {name}");
```

**🛡️ Reliability Notes:**
- LC034 only offers a fixer for direct interpolated-string calls with no additional raw SQL parameters.
- The fixer is not offered when an interpolation hole is inside SQL quotes, such as `'{name}'`; that rewrite needs manual quote removal.
- LC034 owns direct interpolated-string and direct non-constant `+` concatenation passed straight into `ExecuteSqlRaw(...)` and `ExecuteSqlRawAsync(...)`.
- Interpolated strings only report when an interpolation hole contains runtime data; no-hole and constant-only interpolations stay quiet.
- LC034 binds to EF Core namespaces and `DatabaseFacade` receivers exactly, so same-named extension methods in lookalike namespaces or on unrelated receiver types stay quiet.
- More complex string-building cases are covered separately by
  [LC037](https://github.com/georgepwall1991/LinqContraband/blob/master/docs/LC037_RawSqlStringConstruction.md).

---

### LC035: Missing Where before ExecuteDelete / ExecuteUpdate

`ExecuteDelete()` and `ExecuteUpdate()` are powerful because they affect rows in bulk. That also means a missing
filter can delete or update an entire table in one statement.

**👶 Explain it like I'm a ten year old:** Imagine you meant to erase one line on the whiteboard, but instead you
pressed the giant "erase whole board" button.

**❌ The Crime:**

```csharp
await db.Users.ExecuteDeleteAsync();
```

**✅ The Fix:**
Add a real filter before the bulk operation.

```csharp
await db.Users
    .Where(u => !u.IsActive)
    .ExecuteDeleteAsync();

await (from user in db.Users
       where !user.IsActive
       select user)
    .ExecuteDeleteAsync();
```

**⚠️ Warning:** This rule is advisory only. There is no safe automatic fixer because LinqContraband cannot guess the
missing predicate for you.

**🛡️ Reliability Notes:**
- LC035 treats fluent `.Where(...)`, query-syntax `where`, simple filtered local query variables, straight-line filtered local reassignments, definitely assigned filtered `if`/`else` locals, and all-filtered ternary/switch-expression receivers as explicit filters.
- The `.Where(...)` proof is semantic: project-local methods that merely use the same name do not hide a full-table operation.
- Conditional local reassignments and conditional receivers stay conservative whenever one execution path can still target the full entity set.
- Query syntax without a `where` clause still reports because it can target the full entity set.
- LC035 binds to EF Core namespaces exactly, so same-named bulk helpers in lookalike namespaces stay quiet.

---

### LC036: DbContext Captured Across Threads

`DbContext` is not thread-safe. Capturing it into `Task.Run(...)`, `Parallel.ForEach(...)`, or thread-pool callbacks
can produce race conditions, disposal bugs, and very confusing data-access failures.

**👶 Explain it like I'm a ten year old:** Imagine two people trying to write in the same notebook at the exact same
time. They bump elbows, write over each other, and ruin the page.

**❌ The Crime:**

```csharp
await Task.Run(() => db.Users.Count());

int CountUsers() => db.Users.Count();
await Task.Run(CountUsers);
```

**✅ The Fix:**
Create a fresh context inside the delegate, typically via `IDbContextFactory<TContext>`.

```csharp
await Task.Run(async () =>
{
    await using var innerDb = await factory.CreateDbContextAsync();
    return await innerDb.Users.CountAsync();
});
```

**🛡️ Reliability Notes:**
- LC036 covers lambda, anonymous-method, and directly passed local-function callbacks for thread-work APIs.
- LC036 stays quiet when the callback creates and uses its own fresh context.
- This rule defaults to `Warning` because cross-thread `DbContext` use is both common and high-risk.

---

### LC037: Raw SQL String Construction

Even if the final call site is `FromSqlRaw(...)` or `ExecuteSqlRaw(...)`, the real bug often starts earlier: string
concatenation, `string.Format(...)`, or `StringBuilder` assembling SQL from user input.

**👶 Explain it like I'm a ten year old:** Imagine building a train track out of random spare pieces and hoping the
train still goes where you wanted. One bad piece and it flies off the rails.

**❌ The Crime:**

```csharp
var sql = "SELECT * FROM Users WHERE Name = '" + name + "'";
var users = db.Users.FromSqlRaw(sql).ToList();
```

**✅ The Fix:**
Use EF Core's parameterized or safe interpolated APIs instead of hand-built SQL strings.

```csharp
var users = db.Users
    .FromSql($"SELECT * FROM Users WHERE Name = {name}")
    .ToList();
```

**🛡️ Reliability Notes:**
- LC037 catches `string.Concat(...)`, `string.Format(...)`, fluent or statement-based `StringBuilder.Append(...)`, and local alias hops when the raw SQL flow is provable.
- For simple local variables, LC037 uses the latest guaranteed declaration or assignment before the raw SQL call; conditional constructed writes remain suspicious unless a later guaranteed assignment overwrites them.
- Statement-based `StringBuilder` construction reports when a non-constant append can still flow into `ToString()`, including null-conditional appends, local dynamic append values, loop-carried and compound-assigned append locals, caught-throw continuations with exact, alias, ordinary base, user-defined base, and framework base exception catches, constructor copies from tainted builders, and conditional builder aliases; constant-only builders, variable-capacity constructors, per-iteration constant append-local resets, path-dominated constant append-local overwrites, constant compound assignments, terminating-branch local writes, safe alias clears, short-circuit reset attempts, only-surviving-branch clears, same-loop branch exits, try/catch-contained branch clears, catch-exiting throws, guaranteed `finally` clears, and guaranteed fluent or direct `Clear()` resets are handled deliberately.
- Direct interpolated-string and direct non-constant `+` call-site patterns are intentionally owned by `LC018` (`FromSqlRaw`) and `LC034` (`ExecuteSqlRaw*`).

---

### LC038: Excessive Eager Loading

Long `Include(...)` / `ThenInclude(...)` chains can explode query size, duplicate data, and create very expensive SQL.
Past a certain point, a projection or split strategy is usually clearer and cheaper.

**👶 Explain it like I'm a ten year old:** Imagine ordering a backpack, then asking the shop to also stuff in your
books, your desk, your chair, and your whole bedroom. Technically they can try, but it becomes a terrible delivery.

**❌ The Crime:**

```csharp
var users = db.Users
    .Include(u => u.Orders)
    .Include(u => u.Roles)
    .Include(u => u.Addresses)
    .Include(u => u.Payments)
    .ToList();
```

**✅ The Fix:**
Project only what you need, split the query, or load related data in more focused steps.

```csharp
var users = db.Users
    .AsSplitQuery()
    .Include(u => u.Orders)
    .Include(u => u.Roles)
    .ToList();
```

**⚙️ Configuration:** Tune the threshold with `dotnet_code_quality.LC038.include_threshold` in your
`.editorconfig`. The default is `4`.

**🛡️ Reliability Notes:**
- LC038 counts include chains only when the EF root is provable.
- Query-shaping calls before the include chain, such as `Where`, `OrderBy`, `Take`, `AsNoTracking`, `AsSplitQuery`, and `TagWith`, still preserve the EF root for counting.
- The rule stays advisory; reviewed aggregate loads can raise the threshold in `.editorconfig`.

---

### LC039: Nested SaveChanges

Calling `SaveChanges()` or `SaveChangesAsync()` repeatedly on the same context in one method often means extra
round-trips, fragmented units of work, and a higher chance of partial persistence.

**👶 Explain it like I'm a ten year old:** Imagine mailing each page of your homework in a separate envelope instead of
sending one finished packet.

**❌ The Crime:**

```csharp
db.Users.Add(user);
await db.SaveChangesAsync();

db.AuditEntries.Add(audit);
await db.SaveChangesAsync();
```

**✅ The Fix:**
Batch related work and save once when the unit of work is complete.

```csharp
db.Users.Add(user);
db.AuditEntries.Add(audit);
await db.SaveChangesAsync();
```

**🛡️ Reliability Notes:**
- LC039 is advisory and suppresses obvious transaction-boundary patterns, repeated saves inside one explicit transaction `using` block (statement or `using`/`await using` local declaration), and mutually exclusive `if`/`else` or `switch`-section saves.
- If the split save is intentional, keep it explicit with a transaction or a clear comment boundary.

---

### LC040: Mixed Tracking and No-Tracking

Mixing tracked queries with `AsNoTracking()` queries on the same proven `DbContext` in one method often signals muddled
intent. It makes it harder to reason about updates, identity resolution, and why some entities are tracked while others
are not.

**👶 Explain it like I'm a ten year old:** Imagine half your soccer team is wearing jerseys with numbers and the other
half is invisible. The coach cannot tell who is on the field anymore.

**❌ The Crime:**

```csharp
var user = await db.Users.FirstAsync(u => u.Id == id);
var related = await db.Users.AsNoTracking().Where(u => u.ManagerId == id).ToListAsync();
```

**✅ The Fix:**
Pick one tracking mode for the method, or split the work so each scope has a single clear purpose.

```csharp
var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == id);
var related = await db.Users.AsNoTracking().Where(u => u.ManagerId == id).ToListAsync();
```

**🛡️ Reliability Notes:**
- LC040 only reports when the same proven context can materialize both tracked and no-tracking entities on one execution path.
- Straight-line local query aliases are resolved at the materialization point, so reassigned locals can still report for the same context while different-context or conditional reassignments stay quiet.
- Mutually exclusive `if`/`else` and `switch` tracking choices are ignored, but later materialization is still compared against every reachable earlier mode.
- Transparent query options such as `AsSplitQuery()` and `TagWith(...)` do not change tracking mode, and an explicit transaction does not make mixed modes safe by itself.
- LC040 has no automatic fixer because the right answer may be fully tracked, fully no-tracking, or a split workflow with separate scopes/contexts.

---

### LC041: Single-Entity Scalar Projection

If you fetch a whole entity with `First*` or `Single*` and then immediately read just one scalar property, you are
over-fetching. Push that projection into SQL instead.

**👶 Explain it like I'm a ten year old:** Imagine asking the library to deliver an entire encyclopedia just because you
wanted to read one sentence.

**❌ The Crime:**

```csharp
var user = await db.Users.FirstAsync(u => u.Id == id);
return user.Name;
```

**✅ The Fix:**
Project the one value you need before materializing.

```csharp
return await db.Users
    .Where(u => u.Id == id)
    .Select(u => u.Name)
    .FirstAsync();
```

**🛡️ Reliability Notes:**
- LC041 only reports analyzer-proven single-property reads and ignores entity escapes or property writes.
- The fixer targets guarded `var` local patterns with `First`/`Single` materializers.
- `*OrDefault` diagnostics stay manual-only because projecting first can change no-row/null behavior.

---

### LC042: Missing Query Tags

Complex EF queries are much easier to find and diagnose in logs when they carry a `TagWith(...)` label. Without tags,
slow-query analysis turns into guesswork.

**👶 Explain it like I'm a ten year old:** Imagine a giant pile of lunch boxes with no names on them. When something
goes wrong, nobody knows which lunch belongs to whom.

**❌ The Crime:**

```csharp
var users = await db.Users
    .Where(u => u.IsActive)
    .OrderBy(u => u.Name)
    .Take(50)
    .ToListAsync();
```

**✅ The Fix:**
Add a meaningful query tag near the root of the chain.

```csharp
var users = await db.Users
    .TagWith("Active users list")
    .Where(u => u.IsActive)
    .OrderBy(u => u.Name)
    .Take(50)
    .ToListAsync();
```

**⚙️ Configuration:** Tune the complexity threshold with `dotnet_code_quality.LC042.query_operator_threshold`. The
default is `3`.

---

### LC043: Async Enumerable Buffering

If an `IAsyncEnumerable<T>` is buffered into a list or array and then immediately looped once, you lose the streaming
benefit and hold everything in memory for no reason.

**👶 Explain it like I'm a ten year old:** Imagine waiting for every toy to arrive in one giant pile before you start
playing, even though you could play with each toy as soon as it shows up.

**❌ The Crime:**

```csharp
var users = await stream.ToListAsync();

foreach (var user in users)
{
    Console.WriteLine(user.Name);
}
```

**✅ The Fix:**
Stream the sequence directly with `await foreach`.

```csharp
await foreach (var user in stream)
{
    Console.WriteLine(user.Name);
}
```

**🛡️ Reliability Notes:**
- LC043 intentionally targets a narrow, analyzer-proven v1 pattern: immediate buffering followed by one linear loop in the same method.
- The buffered call must come from a proven `IAsyncEnumerable<T>` source; custom non-stream `ToListAsync`/`ToArrayAsync` helpers stay quiet.
- Buffers captured by nested lambdas or local functions stay quiet because the fixer would otherwise remove a local that later code still needs.
- The fixer rewrites only those safe cases and does not try to transform broader async-stream usage.

---

### LC044: AsNoTracking Silent-Write

If you load an entity with `AsNoTracking()`, change one of its properties, and then call `SaveChanges`, EF Core persists
nothing. There is no exception, no log — the UI reports success and the database never changes.

**👶 Explain it like I'm a ten year old:** Imagine writing corrections on a photocopy and then asking the teacher to
re-grade your exam. The teacher only re-reads the original exam, so your corrections are ignored.

**❌ The Crime:**

```csharp
var user = db.Users.AsNoTracking().FirstOrDefault(u => u.Id == id);
user.Name = "New Name";
db.SaveChanges(); // <-- persists nothing; returns 0
```

**✅ The Fix:**
Either drop `AsNoTracking` so the entity is tracked from the start, or explicitly mark the detached entity for persistence.

```csharp
// Option A: track from origin
var user = db.Users.FirstOrDefault(u => u.Id == id);
user.Name = "New Name";
db.SaveChanges();

// Option B: persist the existing detached mutation
var user = db.Users.AsNoTracking().FirstOrDefault(u => u.Id == id);
user.Name = "New Name";
db.Users.Update(user); // or db.Entry(user).State = EntityState.Modified;
db.SaveChanges();
```

`Attach` is safe when it runs before the mutation. Calling it after changing the entity snapshots the changed value as
`Unchanged`, so that existing write is still lost; use `Update`/`UpdateRange` or explicit `Modified`/`Added` state instead.

**🛡️ Reliability Notes:**
- LC044 only fires when the chain `AsNoTracking origin → property mutation → SaveChanges on the same context` is
  provable inside one method and no persistence-enabling tracking operation intervenes.
- A guaranteed `Attach`/`AttachRange` before the property mutation is safe because EF tracks the later write. After the
  mutation, only `Update`/`UpdateRange` or `Entry(entity).State = Modified|Added` suppresses; an optional branch operation
  still reports because another path can mutate and save the entity while it remains untracked.
  Explicit detach (`Entry(entity).State = Detached`) or `ChangeTracker.Clear()` before `SaveChanges` also keeps LC044 live.
- Nested graph proof distinguishes constant indexer arguments without sentinel collisions and excludes unconfigured
  field-only paths. Exception flow includes exact and implicit try-to-catch/finally saves plus calls before branch persistence, condition
  evaluations, property getters, and indexers that can bypass persistence into a handler that still reaches `SaveChanges`.
- Ambiguous dataflow, mutations in branches that never reach `SaveChanges`, and entities that arrive as parameters are
  intentionally skipped to keep false positives at zero.

---

### LC045: Missing Include

If you materialize a query (`ToList`, `FirstOrDefault`, …) and then read a navigation property the query did not
`Include`, the access can trigger a read-side N+1 with lazy-loading proxies. Without lazy loading, it can remain
`null` or empty when explicit loading, `AutoInclude`, and relationship fix-up have not populated it.

LC045 honours exact top-level `OnModelCreating` configuration such as
`modelBuilder.Entity<Order>().Navigation(o => o.Customer).AutoInclude()` for the exact queried context and
navigation. A query that calls `IgnoreAutoIncludes()` still reports, as do conditional, runtime-valued,
early-exit-guarded, deferred, hidden-slot, later unproven, or indirect model configurations that the analyzer
cannot prove. Constructed generic context symbols are matched back to their original override declarations.

**👶 Explain it like I'm a ten year old:** You ordered a burger but didn't ask for fries. Now either the kitchen makes
a separate trip for every single fry you reach for (slow!), or there are simply no fries on your plate and you go
hungry (null!).

**❌ The Crime:**

```csharp
var orders = db.Orders.ToList();
foreach (var o in orders)
{
    Console.WriteLine(o.Customer.Name); // N+1, or null when no other loading mechanism applies
}
```

**✅ The Fix:**
Eagerly load the navigation (the code fix does this for you), or project exactly what you need.

```csharp
// Option A: eager load
var orders = db.Orders.Include(o => o.Customer).ToList();

// Option B: project
var rows = db.Orders.Select(o => new { o.Id, CustomerName = o.Customer.Name }).ToList();
```

**🛡️ Reliability Notes:**
- LC045 only fires when the whole story is provable inside one method: a DbSet-rooted chain of shape-preserving
  operators (`Where`, `OrderBy`, `Include`, …), a proven materialized, synchronously `foreach`-enumerated, or
  `await foreach`-streamed entity origin, and a navigation access on it. Inline collection materializers, direct query
  roots, nested collection paths, exact `Enumerable` element extraction — including the filtered `First`/`Single`/`Last`
  overloads, `MinBy`/`MaxBy`, and extraction from a view — and iteration over an element-preserving
  in-memory view of the materialized collection (`Where`, `OrderBy`, `Skip`, `Take`, `Distinct`, `Reverse`,
  `AsEnumerable`) are covered.
- Any `Select`/`Join`/custom operator or dynamic `Include(variable)` makes the query stay quiet. A later reassignment
  or escape (return, helper call, lambda capture, or external store) suppresses only subsequent uncertain reads of
  that entity origin; a proven read before it still reports. Escaping one extracted entity does not poison a sibling,
  but escaping their materialized collection root makes every still-root-derived origin uncertain.
- Navigation setters (`o.Customer = c`) and collection mutations (`o.Items.Add(...)`) are recognized write patterns
  and are not flagged. A setter satisfies a later read only for the same entity and only when every path to the read
  performs the write; a one-branch or different-entity write does not hide a missing `Include`.
- The code fix extends an existing lambda `Include` when the query already covers a prefix of the flagged path, so a
  nested finding appends `.ThenInclude(...)` instead of restating the prefix as a second `Include`.
- The code fix only wraps sources that are statically `IQueryable<T>`; if a DbSet-rooted query has already been widened
  to `IEnumerable<T>`, LC045 still reports but leaves the Include placement to you. On an `await foreach` the fix
  restores the async bridge — `db.Set.Include(x => x.Nav).AsAsyncEnumerable()` — because `Include` alone would leave a
  source that is no longer an `IAsyncEnumerable<T>`.
- `await foreach` is analysed only over a proven EF stream (the exact `AsAsyncEnumerable()` bridge, or a source that is
  still statically `IQueryable<T>`); an arbitrary `IAsyncEnumerable<T>` stays quiet. Arbitrary callbacks/delegate forms,
  predicate/default-value element extraction overloads, custom lookalikes, and repository or `IQueryable` parameter
  roots remain conservative boundaries. Exact inline
  `List<T>.ForEach` and single-source `Enumerable` callbacks — `Where`/`Select`/`Any`/`All`, ordering key selectors,
  `SkipWhile`/`TakeWhile`, the `Count`/`Sum`/`Average`/`Min`/`Max` aggregates, and the
  `ToDictionary`/`ToLookup`/`GroupBy`/`SelectMany`/`DistinctBy` grouping callbacks — plus property-pattern reads, use
  the same origin-flow proof while the original materialized collection generation remains active. The grouping
  operators keep the entities in their result, so they report the read inside the callback and still count as an escape.
- Nested reads carry the navigation prefix through both a `foreach` over a navigation collection and an inline callback
  over it, so `order.Items.Sum(i => i.Product.Price)` reports `Items.Product`. Effectful
  `Where` predicates and entity-returning `Select` projections stay conservative; scalar `Select` projections do
  not suppress later proven reads.
- Null-guarded reads still fire deliberately: under proxies the null check itself can trigger the N+1, and without
  another loading mechanism a consistently null navigation makes the guard dead code hiding the missing `Include`.
  Regrouped conditional paths such as
  `(order?.Customer)?.Address?.City` report the full `Customer.Address` navigation, including inline materializer
  and inherited-navigation forms, while conditional method-call results stay outside the queried receiver path.

---

### LC046: Concurrent DbContext Operations

Starting a second EF Core operation before the first finishes can use one `DbContext` concurrently. EF Core does not
support that overlap.

**❌ The Crime:**

```csharp
var users = db.Users.ToListAsync(cancellationToken);
var roles = db.Roles.ToListAsync(cancellationToken); // LC046
await Task.WhenAll(users, roles);
```

**✅ The Fix:**
Await the operations sequentially, or create a separate context for each genuinely parallel operation.

```csharp
var users = await db.Users.ToListAsync(cancellationToken);
var roles = await db.Roles.ToListAsync(cancellationToken);
```

**🛡️ Reliability Notes:**
- LC046 reports only when both async EF Core operations and their shared context origin are provable.
- A discarded operation in a `foreach` reports at the loop-body invocation when the source is an inline array
  initializer with at least two elements and the discard is the loop body's only statement. This repeated-loop pass
  stays quiet for unknown, empty, or singleton sources and for conditionally exited, sequentially awaited, or
  multi-statement bodies; ordinary direct-overlap analysis still applies within the loop body.
- Sequential awaits, separate contexts, per-item factories, branch-exclusive flow, custom lookalikes, and ambiguous
  repository query origins stay quiet.
- `Task.Run`, `Parallel`, thread-pool, `Thread`, and timer context capture remains LC036's responsibility.
- There is no automatic fix because sequential execution and separate contexts have different transaction, tracking,
  lifetime, and consistency semantics.

---

### LC047: ExecuteDelete Bypasses the Tracked Delete Pipeline

`ExecuteDelete` issues a SQL `DELETE`. It does not run `SaveChanges` overrides, save interceptors, or client-cascade
fix-up. A `HasQueryFilter(e => !e.IsDeleted)` model still looks protected because already-deleted rows stay hidden,
while live rows are physically destroyed.

**❌ The Crime:**

```csharp
public override int SaveChanges()
{
    foreach (var entry in ChangeTracker.Entries())
    {
        if (entry.State == EntityState.Deleted)
        {
            entry.State = EntityState.Modified;
            ((ISoftDelete)entry.Entity).IsDeleted = true;
        }
    }
    return base.SaveChanges();
}

await db.Users.Where(u => u.LastLogin < cutoff).ExecuteDeleteAsync(); // LC047
```

**✅ The Fix:**
When the conversion writes a single bool property, keep the set-based write:

```csharp
await db.Users
    .Where(u => u.LastLogin < cutoff)
    .ExecuteUpdateAsync(setters => setters.SetProperty(u => u.IsDeleted, true));
```

**🔧 Code fix:** Offered only when Proof A names a single property assigned constant `true` that exists on the entity.
Client cascade and multi-property conversions stay diagnostic-only.

**🛡️ Reliability Notes:**
- LC047 reports only when the compilation proves a `SaveChanges` / interceptor Deleted conversion or Fluent
  `ClientCascade` / `ClientSetNull` on the deleted principal. Generic contexts, derived interceptor types,
  `OnConfiguring` locals assigned from `new TInterceptor()`, and same-type `OnModelCreating` helpers are in
  scope. One-to-one Fluent reports only when `HasForeignKey<TDependent>` names the dependent.
- `HasQueryFilter` alone, name heuristics, unregistered interceptors, DI-only interceptor registration,
  `IEntityTypeConfiguration` Fluent, lookalike `ExecuteDelete` helpers, and framework `DbContext` parameters
  stay quiet.
- LC012 does not rewrite `RemoveRange` to `ExecuteDelete` when the same evidence covers that entity and
  context, including `DbSet<T>` parameters when any source context covers the entity.

---

### LC048: Lost Update Risk

A tracked read-modify-write can silently overwrite another writer when the replacement value is derived from stale
loaded state and the entity has no proven optimistic-concurrency protection.

**❌ The Crime:**

```csharp
var order = await db.Orders.SingleAsync(order => order.Id == id);
order.Quantity += amount; // LC048
await db.SaveChangesAsync();
```

**✅ The Fix:**
Choose the protection that matches the operation. Add a concurrency token and handle conflicts deliberately:

```csharp
public sealed class Order
{
    public int Id { get; set; }
    public int Quantity { get; set; }

    [Timestamp]
    public byte[] Version { get; set; } = null!;
}
```

For translatable arithmetic that does not need tracked aggregate behavior, make the database update atomic:

```csharp
await db.Orders
    .Where(order => order.Id == id)
    .ExecuteUpdateAsync(setters => setters
        .SetProperty(order => order.Quantity, order => order.Quantity + amount));
```

**🛡️ Reliability Notes:**
- LC048 reports on the scalar property mutation and attaches the same-context `SaveChanges` call as an additional
  location. Compound assignments, increments, self-read assignments, and same-property guarded state transitions
  are covered.
- Stable entity/context aliases, common shape-preserving query operators, and direct private same-file mutation or
  save helpers retain the proof.
- Blind writes, untracked queries, missing or different-context saves, row-version protection, concurrency protection
  on the mutated property, explicit EF Core transactions, and atomic updates stay quiet.
- Projections, custom query operators, computed context properties, lookalike APIs, and ambiguous repository or
  cross-file helper flows are intentional conservative boundaries.
- There is no automatic fix because concurrency tokens, atomic updates, and transactions differ in schema, conflict
  handling, tracking, isolation, retry, and behavioral semantics.

See the
[full LC048 specification](https://github.com/georgepwall1991/LinqContraband/blob/master/docs/LC048_LostUpdateRisk.md).

### LC049: Decimal Missing Precision

A `decimal` entity property with no explicit precision maps to `decimal(18,2)` by default. Values with more
than two fractional digits are silently truncated on save — `19.999m` persists as `20.00` with no exception.

**❌ The Crime:**

```csharp
public sealed class Order
{
    public int Id { get; set; }
    public decimal Price { get; set; } // LC049
}
```

**✅ The Fix:**
Declare precision explicitly. The code fix adds `[Precision(18, 2)]` — EF Core's implicit default — so the
mapping becomes intentional without changing the column type or requiring a migration:

```csharp
public sealed class Order
{
    public int Id { get; set; }

    [Precision(18, 4)]
    public decimal Price { get; set; }
}
```

**🛡️ Reliability Notes:**
- LC049 covers `decimal`/`decimal?` on `DbSet` entities and owned types (`OwnsOne`/`OwnsMany`, `[Owned]`).
- `[Precision]`, `[Column(TypeName)]`, `[NotMapped]`, `HasPrecision`, `HasColumnType`, `HasConversion`,
  `Ignore`, `Properties<decimal>().HavePrecision(...)`, and `ConfigureConventions` all suppress it.
- String-based configuration, `nameof` references, and single-assignment builder locals are recognized.
- Nested owned-type chains deeper than one level stay conservative.

See the
[full LC049 specification](https://github.com/georgepwall1991/LinqContraband/blob/master/docs/LC049_DecimalMissingPrecision.md).

---

## ⚙️ Configuration

You can configure the severity of these rules in your `.editorconfig` file:

```ini
[*.cs]
dotnet_diagnostic.LC001.severity = error
dotnet_diagnostic.LC002.severity = error
dotnet_diagnostic.LC003.severity = warning

# Optional rule-specific thresholds
dotnet_code_quality.LC038.include_threshold = 4
dotnet_code_quality.LC042.query_operator_threshold = 3
```

Advisory rules such as `LC009`, `LC017`, `LC023`, `LC026`, `LC027`, `LC029`, `LC030`, `LC031`, `LC032`, `LC033`,
`LC035`, `LC038`, `LC039`, `LC040`, `LC041`, `LC042`, and `LC043` default to `Info` so they surface as
hints without drowning out higher-confidence warnings.

## 🤝 Contributing

Found a new way to smuggle bad queries? [Open an issue](https://github.com/georgepwall1991/LinqContraband/issues) or
submit a
PR!

License: [MIT](https://github.com/georgepwall1991/LinqContraband/blob/master/LICENSE)
