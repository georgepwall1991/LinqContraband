---
layout: default
title: "LC007: N+1 Database Execution Inside Loop"
description: "LC007 finds EF Core N+1 queries: Find, ToList, Count and other database calls that provably run once per loop iteration instead of once."
---

# LC007: N+1 Database Execution Inside Loop

## In Plain Terms

Imagine you need 10 eggs. You drive to the store, buy *one* egg, drive home.
Drive back, buy *one* egg, drive home. You do this 10 times. You spend all day driving instead of just buying the carton
at once.

## Goal
Catch EF Core database execution that is provably performed once per loop iteration.

## What LC007 Reports

### 1. Direct EF lookups inside loops
`Find` and `FindAsync` on `DbSet<T>` are reported when they execute inside `for`, `foreach` (including the deconstruction form `foreach (var (a, b) in …)`), `await foreach`, `while`, or `do` loops.

```csharp
foreach (var id in ids)
{
    var user = db.Users.Find(id);
}
```

### 2. Explicit loading inside loops
`Reference(...).Load/LoadAsync` and `Collection(...).Load/LoadAsync` are reported because they issue a separate database operation per entity.

```csharp
foreach (var user in db.Users.ToList())
{
    db.Entry(user).Collection(u => u.Orders).Load();
}
```

### 3. Query materialization, aggregates, and set-based executors on proven EF sources
LC007 reports materializers and executors such as `ToList`, `ToArray`, `Count`, `Any`, `First`/`Single`/`Last` (including leftover async twins), leftover aggregates (`Sum`/`Average`/`Min`/`Max` and leftover `SumAsync`), `ExecuteDelete`, and `ExecuteUpdate` when the query origin is provably EF-backed. Coverage pins leftover execution names the shipped `ToList`/`Count`/`Any`/`First`/`ExecuteDelete` fixtures do not isolate (`ToHashSet`/`ToHashSetAsync`, `ToDictionary`/`ToDictionaryAsync`, `ForEachAsync`, `LongCount`/`LongCountAsync`, `All`/`AllAsync`, `MinAsync`/`MaxAsync`/`AverageAsync`, `ExecuteUpdate`/`ExecuteUpdateAsync`). A lookalike `ForEachAsync` on a proven EF receiver still reports because the name gate is name-only.

```csharp
foreach (var user in db.Users.ToList())
{
    var orderCount = db.Entry(user).Collection(u => u.Orders).Query().Count();
}

while (queue.TryDequeue(out var userId))
{
    db.Users.Where(u => u.Id == userId).ExecuteDelete();
}
```

The analyzer follows direct EF roots such as `DbSet<T>`, `DbContext.Set<T>()`, navigation `Query()` calls, and single-assignment query local hops when the origin stays provable.
Deferred `AsEnumerable()` boundaries before terminal execution still report when the upstream source is provably EF-backed.
When a query materializer is used as the source of an inner `foreach`, LC007 still reports if that inner loop sits inside another loop and the source is re-executed once per outer iteration.

### 4. Helper methods that run the query
The most common hidden N+1 is a loop that calls a helper in the same project which runs the query. LC007 reads the helper's body and reports the call in the loop:

```csharp
foreach (var order in orders)
{
    var customer = await GetCustomerAsync(order.CustomerId, ct);
    // LC007: 'GetCustomerAsync' runs 'FirstOrDefaultAsync' on every iteration of the loop
}

private Task<Customer?> GetCustomerAsync(int id, CancellationToken ct) =>
    _db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
```

This covers ordinary and static methods, extension methods, local functions and (see below) interface and virtual methods whose source is in the project being analyzed, followed up to four calls deep (loop → `A` → `B` → `C` → `D` running the query). The helper's execution must be one LC007 would report if it were written in the loop: `Find`, an explicit load, or a materializer or executor on a provably EF-backed source such as `_db.Customers` or `db.Set<T>()`. The loop exemptions below (batch, drain, polling, retry, `Chunk`, level-by-level loops) apply at the call site exactly as they do to a direct query, and a `while`, `do` or `for` loop whose condition runs a query through a helper (`while (await HasPendingAsync())`) counts as a drain loop.

A call through an interface, or to an `abstract` or `virtual` method, is followed into every implementation the project declares, and reported when all of them run a query:

```csharp
foreach (var order in orders)
{
    var customer = _customers.GetById(order.CustomerId);
    // LC007: 'GetById' runs 'FirstOrDefault' on every iteration of the loop
}

public interface ICustomerRepository { Customer? GetById(int id); }

public class CustomerRepository : ICustomerRepository
{
    public Customer? GetById(int id) => _db.Customers.FirstOrDefault(c => c.Id == id);
}
```

For an interface, the implementations are the concrete classes and structs of the project that implement it, generic ones included (`IRepository<T>` and `EfRepository<T>`). For a class method they are the receiver's class and the classes derived from it, so `dbReader.Read(id)` is judged on `DbReader` and its subclasses even when a sibling `FakeReader` does not query. A decorator that forwards to the same interface method (logging, metrics) counts as whatever it wraps. Implementations in other projects, such as test doubles, are out of sight and are not counted.

A mediator call is followed to the request's handler rather than into the mediator. `mediator.Send(new GetCustomerName(id))` (MediatR's `Send`, a `SendAsync`, or Wolverine's `InvokeAsync`) in a loop or a per-element lambda is reported when the project declares between one and eight handlers for the request's type and every one of them runs a query. A handler is a concrete type implementing a generic interface whose name contains `Handler` and whose first type argument is the request type (`IRequestHandler<GetCustomerName, string>`); its methods that take the request are what run. The request's static type must be a concrete class or struct, so a request typed as `IRequest<T>` is not followed. `Publish` (notifications, which may have no handler or many) and other method names are not followed, and neither are handlers in another project. Coverage pins leftover mediator shapes the shipped `Send` fixtures do not isolate (`InvokeAsync`, a bodiless `SendAsync`, a struct request, `IMessageHandler<TRequest, TResponse>`, `ICommandHandler<TRequest, TResponse>.Execute`, nine handlers, a lookalike `InvokeAsync` over `IProcessor<T>`).

```csharp
foreach (var id in customerIds)
    names.Add(await mediator.Send(new GetCustomerName(id)));   // LC007: each Send runs GetCustomerNameHandler's query
```

LC007 stays quiet on a helper call when:
- the concrete receiver is unknown and the implementations disagree: one of them reads a list, a dictionary or a cache, is memoized, or has no source to read. An in-memory or caching implementation means the loop may never reach the database;
- the interface, or the receiver's class, is not declared in the project being analyzed (`IComparer<T>`, a contract from another project), has no implementation here, or has more than eight;
- the helper exists only as metadata without an exported summary, or its source belongs to another project without a summary (the scanner follows those, see "Helpers in another project" below);
- the query sits in a lambda or local function the helper only declares, such as a cache factory `_cache.GetOrCreateAsync(key, _ => db.Customers.FirstAsync(...))`;
- the helper is memoized: it calls a cache API (`TryGetValue`, `ContainsKey`, `GetOrAdd`, `GetOrCreate`, any `*Cache*` type), assigns with `??=` or reads with `??` a field or property, or returns early from an `if` that reads a field or property of its own type before the query;
- the helper's query is inside a loop of its own (reported there once, or exempt there as a batch loop);
- the helper only builds and returns an `IQueryable`: calling it runs nothing. Executing its result in the loop is reported as a direct execution, see "Queries a helper returns" below;
- the query source is a parameter (`IQueryable<T>`, `DbSet<T>` or a `List<T>`), which LC007 cannot prove is EF-backed.

The code fix is not offered for helper calls.

#### Direct calls and known inputs
LC007 follows a local interface variable initialized with a concrete repository, a directly assigned lambda, and a scalar compiled EF query. It recognizes relational `ExecuteSql` calls. It also checks a source helper that consumes a queryable argument or invokes a callback in a foreach over another parameter. The helper must leave the parameters intact. The evidence belongs to the call site, so passing an in-memory sequence elsewhere stays safe.

A dictionary miss followed by a write of the query result under the same property key counts as memoization. A cache keyed by the row’s own primary key still gets a warning. Check distinct-key cardinality for other keys separately. A tracked `Include(o => o.Customer)` can satisfy `db.Customers.Find(o.CustomerId)` through EF's identity map. This heuristic assumes conventional keys and the default tracking behavior. Recheck custom mappings and global tracking settings.

#### Helpers in another project
A normal reference assembly omits method bodies. To make direct calls visible in the IDE and in `dotnet build`, install LinqContraband in both projects and add this item to the **data library** project.

```xml
<ItemGroup>
  <AssemblyMetadata Include="LinqContraband.ExportNPlusOne" Value="true" />
</ItemGroup>
```

Rebuild the library with SDK assembly info generation enabled. Alternatively put `[assembly: System.Reflection.AssemblyMetadata("LinqContraband.ExportNPlusOne", "true")]` in its source. The generator adds versioned assembly attributes for public, nonvirtual methods on public types. These identify methods by signature and record a query, a save or an EF query factory. The attributes are visible to consumers of the assembly. A factory alone is deferred. LC007 checks where the caller executes it. The analyzer needs no scanner or native library. Libraries built without these attributes remain opaque.

The [scanner](/LinqContraband/ef-core-query-scanner/) builds the whole solution. `dnx LinqContraband.Scan` reports a per-item call as LC007 when its target, in any project of the solution, runs a query. That covers a method or static helper of another project, an interface declared in one project and implemented in another (when every implementation outside test projects runs a query), and a service that calls on into a repository, up to four methods deep. The message reads `'GetById' runs 'Find' in another project on every iteration of the loop`. The loop exemptions on this page, `#pragma warning disable LC007` and the configured severity apply at the call site.

The scanner can also join an external factory whose returns are all EF queries to a per-item terminal in the caller. A factory call by itself is deferred.

#### Queries a helper returns
A repository that hands out an `IQueryable` moves the query's root out of sight. LC007 reads a method or property of the project whose type is `IQueryable<T>` or `DbSet<T>` and treats its result as EF-backed when every `return` is:

```csharp
foreach (var customer in customers)
{
    var open = _orders.Query().Count(o => o.CustomerId == customer.Id);
    // LC007: Executing 'Count' inside a loop
}

public class OrderRepository
{
    public IQueryable<Order> Query() => _db.Orders.AsNoTracking();
}
```

This is followed two members deep (`Recent()` returning `Query().Where(...)`), through an interface or virtual method when every implementation in the project agrees, and into expression-bodied or block-bodied property getters that are not overridable. It stays quiet when any `return` is in-memory (`_list.AsQueryable()`), a parameter, or otherwise unprovable, and for auto-properties, which have no body to read.

### 5. Lambdas that run once per element
A lambda passed to an in-memory operator is a loop written as an expression. LC007 reports a database execution, or a call to a helper that runs one, directly inside it:

```csharp
var customers = ids.Select(id => db.Customers.First(c => c.Id == id)).ToList();

orders.ForEach(order => order.LineCount = db.OrderLines.Count(l => l.OrderId == order.Id));

var withOrders = customers.Where(c => db.Orders.Any(o => o.CustomerId == c.Id)).ToList();

var counts = await Task.WhenAll(ids.Select(id => db.Orders.CountAsync(o => o.CustomerId == id)));

Parallel.ForEach(ids, id => Process(db.Customers.Find(id)));
```

This covers the `System.Linq.Enumerable` and `ParallelEnumerable` operators that take a delegate (`Select`, `SelectMany`, `Where`, `Any`, `All`, `Count`, `First`, `Single`, `Last`, `Sum`, `Min`, `Max`, `Average`, `OrderBy`, `ThenBy`, `GroupBy`, `ToDictionary`, `ToLookup`, `TakeWhile`, `SkipWhile`, `Zip`, the accumulator of `Aggregate`, and their variants, including query syntax over an in-memory collection), `List<T>` and `Array` methods such as `ForEach`, `ConvertAll`, `Find`, `FindAll`, `Exists` and `RemoveAll`, and the body of `Parallel.ForEach`, `Parallel.ForEachAsync` and `Parallel.For`.

Coverage pins leftover per-element operators that the shipped `Select`/`Where`/`ForEach`/`ToDictionary`/`Sum`/`OrderByDescending`/`ConvertAll`/`Exists`/`Parallel.ForEach` fixtures do not isolate (`SelectMany`, `Any`, `All`, `Count`, `LongCount`, `First`/`FirstOrDefault`, `Last`/`LastOrDefault`, `Single`/`SingleOrDefault`, `Min`/`Max`/`Average`, `MinBy`/`MaxBy`, `OrderBy`, `ThenBy`/`ThenByDescending`, `GroupBy`, `ToLookup`, `DistinctBy`, `TakeWhile`/`SkipWhile`, the accumulator of `Aggregate`, `Zip`, `ForAll`, `List.Find`/`FindAll`/`FindIndex`/`FindLast`/`FindLastIndex`/`TrueForAll`/`RemoveAll`, `Parallel.For` and `Parallel.ForEachAsync`). A leftover name on an unrelated collection stays quiet. Does not restage leftover load-once wrap or leftover execution-method files.

A helper passed as a method group is the same loop without the lambda, so it is reported on the method group: `ids.Select(LoadCustomer)`, `orderIds.Select(repository.CountLines)` and `Parallel.ForEach(ids, Refresh)`, through an interface or virtual method under the same rule as a call.

LC007 stays quiet on a lambda when:
- it is an expression tree, or sits inside one: `db.Customers.Where(c => db.Orders.Any(o => o.CustomerId == c.Id))` and `db.Customers.Where(c => ids.Any(id => db.Orders.Any(o => o.CustomerId == id)))` are one query each, because the provider translates the whole predicate;
- the operator is not one of the above, even if it shares a name with one (an `Option<T>.Select`, a cache factory, `Task.Run`, `new Lazy<T>(...)`), or the lambda or method group is only stored in a delegate variable;
- another lambda sits between the operator and the query, such as a cache factory inside a `Select`;
- it is the result selector of `Aggregate`, which runs once;
- the operator walks `Chunk(...)` batches (`ids.Chunk(500).Select(batch => db.Customers.Where(c => batch.Contains(c.Id)).ToList())`), which is one query per batch.

The code fix is not offered inside lambdas.

## What LC007 Intentionally Ignores
- Plain LINQ-to-Objects or `AsQueryable()` sources
- `AsEnumerable()` aggregates over already in-memory collections
- Aggregates, lookups, or filters over already materialized `List<T>`/array/local DTO collections inside loops
- Ambiguous `IQueryable` provenance through parameters, fields, properties, or multi-assignment locals
- Query construction inside loops when no execution method is invoked
- `Reference(...)` and `Collection(...)` access without `Load`, `LoadAsync`, or `Query()` execution
- Invocations nested inside local functions or other lambdas declared in the loop body, such as a cache factory (a call to such a local function from the loop is a helper call, and a lambda that an in-memory operator runs per element is reported, see above)
- Loop-source materialization that happens once before iteration, such as the `db.Users.ToList()` part of a `foreach`
- `while`, `do` and `for` loops that run until the database says they are done, as long as the loop condition does not walk an item source of its own (see below)
- Load-once guards that run the query at most once (see below)
- A `foreach` over `Enumerable.Empty<T>()`, a zero- or one-element Range or Repeat, or a query capped by `Take(1)`. A constant Skip or SkipLast reduces a known upper bound. For example, `ids.Take(2).Skip(1)` and `ids.TakeLast(1)` can each yield at most one item. DefaultIfEmpty can turn zero into one. A filter or projection preserves the cap. Appending items or flattening a sequence can reintroduce repetition. The same bound applies to per-element callbacks such as `ids.Take(1).Select(...)`. Coverage pins leftover pass-through names the shipped `Take`/`Skip`/`Where`/`Select`/`ToArray` fixtures do not isolate (`SkipLast`, leftover `TakeLast`, `Distinct`, `Reverse`, `OrderBy`, `OrderByDescending`, leftover `AsQueryable`, `AsEnumerable`, `ToList`); a leftover-named `Distinct` on an unrelated type still reports. `ThenBy`/`ThenByDescending` stay unpinned because they require `OrderBy`. An outer loop can still run the query repeatedly.
- Loops that cannot run the query twice: a `foreach` over a LanguageExt `Option<T>` or `OptionUnsafe<T>` (zero or one value, the library's "if present" idiom) or over the sequence form of an `Option<T>` or `Either<L, R>` / `EitherUnsafe<L, R>` (`maybeList.RightToSeq()`, `option.ToSeq()`, and the leftover list, array and enumerable forms `ToList` / `ToArray` / `AsEnumerable` / `LeftToSeq` / `RightToList` / `RightToArray` / `LeftToArray` / `RightAsEnumerable` / `LeftAsEnumerable`), a body whose last statement is a `return`, `throw`, `break` or `yield break` with no `continue` or `goto` in it, and a query on a path that leaves the loop, such as `if (match) return await db.Users.FirstAsync(...);` or a query followed in its block by `return`/`break`/`yield break` in a `foreach`, `for`, `while` or `do`. An outer per-item loop around them still reports, as does a `break` that only leaves a `switch` or a `goto` that skips the exit.
- Loops over a list whose length the source code fixes: `foreach (var role in new[] { "Admin", "User" })`, a collection built from an initializer alone (`new List<int> { 1, 2, 3 }`), the values or names of an enum (`Enum.GetValues<OrderStatus>()`, `Enum.GetValues(typeof(T)).Cast<T>()`), a local whose only assignment is such an array or enum call, and a per-element lambda over any of them (`new[] { 1, 2, 3 }.Select(id => db.Users.Find(id))`). The number of queries is the same however much data there is, so it is not an N+1; one grouped query may still be tidier. An outer per-item loop around it still reports, and so does anything the data can size: `new int[count]`, `new List<int>(ids) { 0 }`, `new[] { 1, 2 }.Concat(ids)`, `Enumerable.Range(0, count)`, a local that is assigned twice, and a list held in a local (it can grow after it is declared). A list held in a field, a `for` loop with a constant bound, a C# 12 collection expression (`foreach (var id in (int[])[1, 2, 3])`, a local that only holds one, `(List<int>)[1, 2, 3]`, a collection expression of tuples, or a spread of data), a span-backed collection expression (`foreach (var id in (ReadOnlySpan<int>)[1, 2, 3])`, a local that only holds one, or a spread of data), and a `stackalloc` array (`stackalloc int[] { 1, 2, 3 }`, or `stackalloc int[count]`) are not followed. A bare `foreach (var id in [1, 2, 3])` has no target type.

### Batch, polling and retry loops

A loop that queries until the data runs out issues one query per batch, not one per item, so LC007 stays quiet on it. This covers keyset and paged batching, batched deletes, drain loops, `BackgroundService` polling and catch-guarded retries:

```csharp
var lastId = 0;
while (true)
{
    var batch = await db.Orders.Where(o => o.Id > lastId).OrderBy(o => o.Id).Take(500).ToListAsync(ct);
    if (batch.Count == 0) break;           // the batch decides when the loop ends
    lastId = batch[^1].Id;
    Process(batch);
}

while (await db.Outbox.Take(1000).ExecuteDeleteAsync(ct) > 0) { }

while (!ct.IsCancellationRequested)
{
    Dispatch(await db.Outbox.Where(m => m.SentAt == null).ToListAsync(ct));
    await Task.Delay(TimeSpan.FromSeconds(5), ct);
}
```

A `while`, `do` or `for` loop counts as one of these when:
- the query result decides when the loop stops: the execution sits in the loop condition, or its result (or a local computed from it, such as `hasMore = batch.Count == size`) is read by the condition or by an `if` that breaks out of the loop or returns;
- the loop condition itself queries the database (`while (await db.Jobs.AnyAsync(...))`);
- the loop body waits with `Task.Delay` or `Thread.Sleep`, or the condition waits on `PeriodicTimer.WaitForNextTickAsync`; or
- the execution sits in a `try` with a `catch`, and the `try` breaks out of the loop or returns after it succeeds, or returns the query's result directly (`try { return await db.Orders.CountAsync(ct); } catch (TimeoutException) when (attempt < 3) { }`); or
- the query pages by a counter the loop advances: its `Skip(...)` reads the counter (`Skip(page * size)`, or an `offset` the body increases) and its `Take(...)` reads more than one row; or
- the loop is a batch drain loop (`while` or `do` only): another query in the same iteration is bounded by `Take(n)` with `n` other than 0 or 1, and its result ends the loop as in the first point, such as the row count an `ExecuteDelete` returns or the length, count or emptiness of the materialized batch. Every query in that iteration, including the delete or update that works on the batch, then runs once per batch.

```csharp
var found = int.MaxValue;
while (found >= options.BatchSize)
{
    var query = db.PersistedGrants.Where(g => g.Expiration < now).OrderBy(g => g.Expiration);
    var expired = await query.Take(options.BatchSize).AsNoTracking().ToArrayAsync(ct);
    found = expired.Length;                 // a short batch ends the loop
    if (found > 0)
    {
        await query.Where(g => g.Expiration <= expired[^1].Expiration).ExecuteDeleteAsync(ct); // quiet: one per batch
    }
}
```

The exemption only applies when the loop condition reads nothing but constants, integer counters (including an integer setting such as `_options.BatchSize`, read through fields and properties that are not collections), `bool` flags, cancellation, database executions and values derived from the query result. A condition that walks items of its own, such as `queue.TryDequeue(out var id)`, `reader.Read()` or `i < ids.Length`, still reports, even when the loop also breaks on the result. Queries in a `foreach` report, except over `Chunk(...)` as below, and so does a query inside a batch loop that sits in an outer per-item loop.

A `foreach` over `ids.Chunk(n)` is the usual way to keep an `IN` list under the database's parameter limit, and it stays quiet when the query reads the whole chunk: `batch.Contains(...)`, the chunk passed as an argument, or a local built from it such as `batch.ToHashSet()`:

```csharp
foreach (var batch in seriesIds.Chunk(500))
{
    var series = await db.Series.Where(s => batch.Contains(s.Id)).ToListAsync(ct); // one query per chunk
}
```

A query that reads one element of the chunk (`batch[0]`, `batch.First()`) or runs inside a nested `foreach (var id in batch)` still reports.

### Level-by-level hierarchy walks

Walking a tree one level per query is the usual way to avoid a query per node, so LC007 stays quiet on it too:

```csharp
var frontier = new List<Guid> { rootId };
while (frontier.Count > 0)
{
    var next = await db.Folders
        .Where(f => frontier.Contains(f.ParentId))   // the whole level in one query
        .Select(f => f.Id)
        .ToListAsync(ct);
    frontier = new List<Guid>();
    foreach (var id in next)
        if (visited.Add(id)) frontier.Add(id);      // the next level comes from the result
}
```

This applies when the loop condition reads a collection that the loop refills from the query result (`Add`, `AddRange`, `Enqueue`, `Push` or `UnionWith` with values from it, or an assignment), and the query uses that collection only as a whole: `frontier.Contains(...)`, or `frontier` passed as an argument, directly or through locals the query is built from. A worklist that takes one item at a time still reports, because it runs one query per node:

```csharp
while (pending.Count > 0)
{
    var id = pending.Dequeue();
    var children = db.Folders.Where(f => f.ParentId == id).Select(f => f.Id).ToList(); // LC007
    foreach (var child in children) pending.Enqueue(child);
}
```

### Load-once guards

A query that only fills a local the first time the loop needs it runs once, not once per item:

```csharp
CategoryDefinition definition = null;
foreach (var item in items)
{
    if (definition == null)
        definition = await db.Definitions.FirstAsync(d => d.Key == key, ct); // quiet: runs once
    // or: definition ??= await db.Definitions.FirstAsync(d => d.Key == key, ct);
    Apply(definition, item);
}
```

This applies when the query's result is assigned to a local declared before the loop, the assignment is `??=` or sits directly in the then-branch of an `if` whose condition is `x == null` or `x is null` (optionally combined with `&&`), and nothing else writes that local inside the loop or from a lambda or local function. The same holds for a guarded helper call. Coverage pins leftover element-preserving wraps the shipped `Where`/`First` fixtures do not isolate (`OrderBy`, `OrderByDescending`, `Skip`, `Take`, `Distinct`, `Reverse`, `OfType`, `AsEnumerable`, `AsNoTracking`, `AsNoTrackingWithIdentityResolution`, `Include`, `IgnoreQueryFilters`, `AsSplitQuery`, `TagWith`); a leftover lookalike name on the EF receiver still reports. `ThenBy`/`ThenByDescending` stay unpinned because they require `OrderBy`. `ThenInclude` stays unpinned because it is reached through `Include`. Coverage pins leftover load-once wraps the shipped `Where`/`First` fixtures do not isolate (`SkipWhile`, `TakeWhile`, `SkipLast`, `TakeLast`, `AsTracking`, `AsSingleQuery`, `IgnoreAutoIncludes`, `TagWithCallSite`); a leftover lookalike name on the EF receiver still reports. `AsQueryable` and `AsAsyncEnumerable` stay unpinned. A local declared inside the loop (or inside an outer loop that repeats the guard), a local reset inside the loop, a guard on a different local, an `||` or `!= null` condition, and an assignment in the `else` branch still report. The assignment must leave the local non-null, or the guard stays open: `FirstOrDefault`, `SingleOrDefault`, `Find` and their async forms (which return `null` when no row matches), a helper whose result is nullable, marked `[return: MaybeNull]`, or carries no nullable annotations, a value passed through an `as` or user-defined conversion, a `Select` projection or in-memory source in code without nullable annotations (its element can be null), a guard using a user-defined `==` or conversion, an assignment inside a `try` whose `catch` lets the loop continue, and a local also reachable through a `ref` alias or passed by `ref` to a call still report.

## Fixer Behavior
LC007 offers a fixer only for conservative, analyzer-proven explicit-loading cases.

- It rewrites unconditional strongly-typed `Reference(...).Load/LoadAsync` and `Collection(...).Load/LoadAsync` inside `foreach` or `await foreach` loops to eager loading with `Include(...)`.
- It updates the loop source query and removes the per-item load statement.
- It does not offer a fix for helper-method calls, per-element lambdas, string-based navigation access, `Find`, aggregates, `Query().Count()`, filtered navigation queries, conditional loads, or control-flow-heavy loops.

## Example Fix

```csharp
// Before
foreach (var user in db.Users.ToList())
{
    db.Entry(user).Collection(u => u.Orders).Load();
    Console.WriteLine(user.Id);
}

// After
foreach (var user in db.Users.Include(u => u.Orders).ToList())
{
    Console.WriteLine(user.Id);
}
```

## Metadata

### ID: `LC007`
### Category: `Performance`
### Severity: `Warning`
