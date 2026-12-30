# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [5.21.0] - 2026-12-30

### Added

- LC007 and LC010 can consume opt-in query, query factory and save summaries from a referenced library. Add `<AssemblyMetadata Include="LinqContraband.ExportNPlusOne" Value="true" />` in an item group in the library and install the analyzer in both projects.
- The optional Blood validation runner accepts `--runs` to exercise distinct reproducible seeds with one build.

### Fixed

- LC045 no longer offers a caller edit for a query in another document. It requires unconditional proxy setup before suppressing a missing include.
- LC007 checks constructor assignments before using readonly delegate initializers. The scanner follows saves through projects with partial query summaries.

- LC007 and LC010 follow more repository calls and callbacks, and the scanner follows deferred EF query factories across project boundaries.
- LC044 recognizes explicit property updates after attachment. LC053 distinguishes independent context models. LC054 now explains when an existing transaction causes a migration warning or failure.

- LC026 checks whole EF namespace segments. Methods under unrelated names such as `Microsoft.EntityFrameworkCoreHelpers` no longer trigger cancellation advice.

- LC007 and LC010 follow constant Skip and SkipLast counts, TakeLast bounds and DefaultIfEmpty when deciding whether a loop can repeat.

- LC007 and LC010 recognize foreach and per-element callback inputs capped at one element, including LINQ filters and projections after Take(1).
- LC045 follows the final tracking switch on preloads and reads, including the QueryTrackingBehavior overload of AsTracking.
- LC046 detects concurrent calls through a nonvirtual DbSet property that returns `Set<T>()` on the same context.

- LC057 honors scalar DefaultIfEmpty and reports empty aggregate risks when a filter invalidates an earlier row check.
- LC060 detects EF async calls on more LINQ to Objects sequences, including Empty, Range, Repeat and Append. It allocates the set used to track local variables only when following a local.
- LC062 recognizes sub-millisecond tick constants as polls and still reports an unguarded Result after the poll.

- LC003 suggests negated Any for `Count() < 1` and `Count() <= 0`, including reversed and async comparisons. Its fixer handles escaped method names.
- LC005 follows overwritten EF sorts through intermediate calls. LC050 recognizes sorts discarded by Distinct through Reverse and redundant AsQueryable. LC015 requires a new ordering after set operations before paging.
- LC056 follows same-type casts over stored procedures and recognizes comments next to EXEC or EXECUTE without allocating a keyword array.
- LC011 recognizes escaped fluent configuration names such as `@HasKey`.

- LC031 now reports SQLite queries with an unlimited count such as `LIMIT 0-1` or `LIMIT 5, 0-1` and accepts parenthesized counts such as `LIMIT (10)`. The raw SQL check scans the text directly, avoiding the token list and uppercased word allocations.

### Changed

- All 63 analyzers reuse their immutable diagnostic lists. Common namespace checks walk Roslyn symbols directly. LC012 and LC047 defer tracked-delete analysis until a candidate appears and scan source types in the current assembly. LC026 avoids scope lookup for calls already passing a token.

- Build with the .NET 11 SDK and run tests and sample verification on .NET 8 through 11. The EF Core 11 sample expects EF1004 in place of LC051.

- Coverage tests pin leftover names and shapes the shipped fixtures did not isolate, so dropping one entry from a rule's name list now fails a test named after it: LC002 continuation names after a materializer (`Select`, `OrderByDescending`, `Skip`, `Take`, `LongCount`, `All`, `First`, `FirstOrDefault`, `Single`, `Min`, `Max`, `Sum`, `Average`), LC007 and LC010 single-pass loop arms (`OptionUnsafe<T>`, a branch `yield break`, `for` and `do` exit paths, a `goto` that skips the exit) and mediator dispatch (Wolverine `InvokeAsync`, a bodiless `SendAsync`, a struct request, a non-`IRequestHandler` `*Handler*` interface, nine handlers for one request), LC008 `SyncToAsyncMap` terminals (`ToDictionary`/`ToHashSet`, the `Single`/`Last` families, aggregates, `ExecuteUpdate`/`ExecuteDelete`), LC023 `SingleOrDefault`, LC037 `ExecuteSqlRawAsync` construction, LC038 transparent query shapers (`Skip`, `OrderByDescending`, `ThenBy`/`ThenByDescending`) and a `DbSet<T>` field, LC048 single-entity terminals (`FirstOrDefault`, `LastOrDefault`, `FirstOrDefaultAsync`, `SingleAsync`, `LastOrDefaultAsync`), LC050 pass-through names (`ThenByDescending`, `AsNoTrackingWithIdentityResolution`, `AsTracking`, `TagWithCallSite`, `IgnoreQueryFilters`, `IgnoreAutoIncludes`, `Include`, `ThenInclude`, `AsSplitQuery`, `AsSingleQuery`) and LC060 fixer twins (`Single`, `Last`, `ElementAt`, `ElementAtOrDefault`, `Min`, `Average`). Lookalike calls on unrelated types are pinned as quiet. No analyzer behavior change.

## [5.20.0] - 2026-11-26

### Added

- LC007 and LC010 follow a mediator call in a loop or a per-element lambda to the request's handler: `foreach (var id in ids) names.Add(await mediator.Send(new GetCustomerName(id)));` reports when the project's handler for `GetCustomerName` runs a query (LC007) or saves (LC010). `Send`, `SendAsync` and `InvokeAsync` (MediatR, Wolverine, hand-written mediators) are followed when the request's static type is a concrete class or struct and the project declares one to eight handlers for it (a type implementing a generic `*Handler*` interface whose first type argument is the request), all of which query or save. `Publish`, a request typed as an interface, and handlers in another project are not followed. N+1 benchmark recall 88 to 91 of 105 (mediator cases 0 to 3 of 3), false positives unchanged at 3 of 49.

### Changed

- Coverage tests pin leftover names and shapes the shipped fixtures did not isolate, so dropping one entry from a rule's name list now fails a test named after it: LC001 translation-critical hosts, LC007 execution and terminal names, per-element operators and load-once wraps, LC007 and LC010 fixed-source non-goals (`ImmutableArray.Create`, a `static readonly` array field, a constant-bound `for`), generic `Enum.GetValues<T>()`, collection expressions, spans, `stackalloc` and leftover LanguageExt `Either`/`EitherUnsafe` sequence forms, LC009 attached-entity wraps, LC010 periodic-flush counter types, LC015 pagination and sort names, LC017 collection mutators, LC021 deleted-rows chain operators, LC024 group operators and `Convert` names, LC035 irregular, classical and similar plurals, LC045 preload wraps and collection mutators, LC046 async sinks and LC056 composing operators. No analyzer behavior changes; 366 tests (folded from the Cursor test-pin drafts #712 to #760).

## [5.19.0] - 2026-11-11

### Added

- `LinqContraband.Scan` follows a loop's call into another project of the solution and reports it as LC007 or LC010: `foreach (var order in orders) { _customers.GetById(order.CustomerId); }` in the web project, `ICustomerRepository` in the domain project and `_db.Customers.Find(id)` in the infrastructure project is now one LC007 finding on the call in the loop, and a repository whose `Add` calls `SaveChanges` in another project is an LC010 finding. A build cannot see this, because the compiler gets a referenced project without method bodies; in a scan build the analyzer logs what each method runs, calls and implements, and the scanner joins those facts across projects. It covers methods, static and extension helpers, generic repositories, per-element lambdas and method groups, interface and virtual calls when every implementation outside test projects agrees (at most eight), forwarding decorators, and a service between the loop and the repository, up to four methods deep. In-memory and caching implementations, NuGet package code, and the batch, retry and single-pass loops the rules exempt stay quiet; `#pragma`, `[SuppressMessage]`, `NoWarn` and `.editorconfig` severities for LC007 and LC010 apply at the call site. `--no-cross-project` turns the pass off. The analyzer package itself reports nothing new and exports nothing outside a scan.
- An N+1 benchmark (`tools/NPlusOneBenchmark`) with 154 cases. Each case runs against SQLite at two data sizes and counts as an N+1 only if the larger database cost it more round trips; LC007, LC010 and LC045 are then scored on the same sources. CI fails when `tools/NPlusOneBenchmark/results.md` is out of date, so every change in N+1 detection shows up as a diff of gained and lost cases. The summary is published on the [N+1 detector page](https://georgepwall1991.github.io/LinqContraband/ef-core-n-plus-one-query-detector/), generated by the same run. No analyzer behaviour changes.

### Fixed

- LC007 and LC010 stay quiet on a loop over a list whose length the source code fixes: `foreach (var status in Enum.GetValues<OrderStatus>()) counts[status] = db.Orders.Count(o => o.Status == status);` and `foreach (var role in new[] { "Admin", "User" }) { ... }` run the same number of queries or saves however much data there is, which is not an N+1. This covers an array with an initializer, a collection built from an initializer alone (`new List<int> { 1, 2, 3 }`), the values or names of an enum (also behind `Cast<T>()`), a local whose only assignment is such an array or enum call, and a per-element lambda over any of them. An outer per-item loop around it still reports, and so does anything the data can size: `new int[count]`, `new List<int>(ids) { 0 }`, `new[] { 1, 2 }.Concat(ids)`, `Enumerable.Range(0, count)`, a local assigned twice, and a list held in a local. Benchmark false positives go from 5 to 3 of 49 safe cases; the remaining three are reports the rules make on purpose (see the benchmark README).
- LC045 stays quiet on a reference navigation to a table that was loaded whole before the query: after `db.Customers.Load();`, `foreach (var order in db.Orders.ToList()) names.Add(order.Customer.Name);` no longer asks for `Include(o => o.Customer)`. EF Core fixes the reference up to the customer it already tracks, and a lazy-loading proxy does not query for it again (two round trips at any data size on the N+1 benchmark, with and without lazy loading). The `Load()` or `LoadAsync()` has to be a statement in a block that encloses the query, before it, on the same context variable and on the whole set (no `Where`, `Take` or `AsNoTracking`). Longer paths are covered step by step: `order.Customer.Address` needs both tables loaded, `item.Product` under `Include(o => o.Items)` needs the products. Still reported: a no-tracking query, a filtered or conditional preload, another context, a method that calls `ChangeTracker.Clear()`, and collection navigations, where fix-up fills the collection but a lazy-loading proxy still queries once per owner (the benchmark's new case `L21` measures it). Benchmark false positives go from 7 to 5 of 49 safe cases.
- LC010 stays quiet on a save every N items: `if (++pending % 1000 == 0) db.SaveChanges();` in a loop that adds rows, the usual way a long import keeps the change tracker small. Three guards are accepted, on the save or on a call to a same-project helper that saves: `counter % n == k` on an integer local (or the `for` loop's own variable) that the loop only advances by one, `counter >= n` with `counter = 0;` in the same branch, and `buffer.Count >= n` with `buffer.Clear();` in the same branch. It still reports a guard that reads the item (`if (order.Id % 2 == 0)`), a threshold without a reset, `% 1`, a guard joined with `||`, a counter stepped by another loop, and a counter declared inside an outer per-item loop. Found by the N+1 benchmark, where false positives go from 8 to 7 of 49 safe cases.
- LC007 and LC010 stay quiet on a retry loop whose attempt returns the query or the save: `for (var attempt = 1; ; attempt++) { try { return db.Orders.Count(); } catch (TimeoutException) when (attempt < 3) { } }`, and the same loop around `return await db.SaveChangesAsync(ct);`. Both rules already accepted a catch-guarded attempt followed by `break` or `return`; the `return` that carries the result itself was not recognised, at any depth inside the `try`. LC007 keeps reporting a `foreach` with the same body, because it walks items, and both rules keep reporting a `try`/`catch` in a loop with no exit after a success. Found by the N+1 benchmark, where false positives go from 9 to 8 of 49 safe cases.
- LC045 reports a navigation read in a plain `foreach` over a `DbSet`: `foreach (var order in db.Orders) total += order.Lines.Count;`. EF Core's `DbSet<T>` implements `GetEnumerator` explicitly, so the compiler converts the set to `IEnumerable<T>` for the loop, and LC045 took the converted type to mean "not a query". The loop over `db.Orders.ToList()` or `db.Orders.Where(...)` already reported; the bare set, `db.Set<T>()` and a query cast to `IEnumerable<T>` in the loop header now do too, with the usual `Include` fix. The test mocks declared a public `GetEnumerator`, which is why this went unnoticed; they now match EF Core. Found by the N+1 benchmark, where lazy-load recall goes from 16 of 20 to 17 of 20 and overall recall from 80.8% to 81.7%, with no new false positives.
- LC045 reads through a computed property the entity declares itself: with `public string CustomerLabel => $"{Id} for {Customer.Name}";` on `Order`, `foreach (var order in db.Orders.ToList()) labels.Add(order.CustomerLabel);` now reports the missing `Include(o => o.Customer)` on `order.CustomerLabel`, because reading the member runs the getter. Nested paths (`Customer.Address`), collection navigations (`Items.Count`) and a member read on a loaded navigation (`order.Customer.CityLabel`) are covered, and the entity can live in another file of the project. A getter that could load the navigation itself (it calls a method on the entity, passes the entity on, or assigns the navigation), an auto-property and a `virtual` or overriding property stay quiet. Benchmark recall goes from 82.7% to 83.7%, with no new false positives.
- LC045 reads a mapper passed as a method group the way it reads the lambda it replaces: `orders.Select(ToDto)` with `private static OrderDto ToDto(Order order) => new(order.Id, order.Customer.Name);` now reports the missing `Include(o => o.Customer)`, as `orders.Select(o => new OrderDto(o.Id, o.Customer.Name))` always did. This covers every per-element operator LC045 already follows (`Select`, `Where`, `Any`, `Count`, `OrderBy`, `ToDictionary`, `List<T>.ForEach`, ...) when the method is a local function of the same method or a private method in the same file, so its body is certain. A mapper that loads the navigation itself, assigns it first or hands the entity on stays quiet, and so do public or overridable methods, methods on another type, generic methods and the indexed overload. Benchmark recall goes from 81.7% to 82.7%, with no new false positives.
- LC007 stays quiet on a same-project helper call in a loop that runs it at most once (`foreach (...) { var user = Load(id); ...; return user; }`, or a call followed by `break` or `return`), as it already did for a query written in the loop itself.
- LC007 and LC010 report a query or save inside a lambda that an in-memory operator runs once per element: `ids.Select(id => db.Customers.First(c => c.Id == id))`, `orders.ForEach(...)`, `customers.Where(c => db.Orders.Any(...))` over a list, `Task.WhenAll(ids.Select(...))`, `Parallel.ForEach`, `Array.ConvertAll`, query syntax over an in-memory collection, and a same-project helper called from such a lambda. Expression-tree lambdas and lambdas nested inside one (a single translated query), cache factories, `Task.Run`, delegates stored in variables, the result selector of `Aggregate`, `Chunk(...)` batches and, for LC010, a context owned by the element stay quiet. On the N+1 benchmark this takes lambda cases from 5 of 20 to 20 of 20 and overall recall from 50.0% to 64.4%, with no new false positives. No code fix is offered inside a lambda.
- LC007 follows a loop's call through an interface, or to an `abstract` or `virtual` method, into every implementation the project declares, and reports the call when all of them run a query: `foreach (var order in orders) { var c = _customers.GetById(order.CustomerId); }` with `CustomerRepository : ICustomerRepository` in the same project, a generic `IRepository<T>`/`EfRepository<T>` pair, or a service that calls the repository for each item. A class receiver is judged on its own class and subclasses, and a decorator that forwards to the same interface method counts as whatever it wraps. LC007 stays quiet when the implementations disagree (an in-memory, cached or memoized one), when the interface or receiver class is not declared in the project, and when there are no implementations or more than eight. On the N+1 benchmark, interface and virtual query cases go from 0 of 8 to 8 of 8 and overall recall from 64.4% to 72.1%, with no new false positives.
- LC007 treats a query returned by a same-project method or property as EF-backed when every `return` is: `repository.Query().Count(o => o.CustomerId == id)`, `OrdersOf(db, id).ToList()` and `catalog.Products.Count(...)` in a loop now report, two members deep and through an interface or virtual method when every implementation agrees. A member that can return an in-memory `AsQueryable()`, a parameter or anything unprovable, and an auto-property, stay quiet. On the N+1 benchmark, queryable-helper cases go from 2 of 6 to 5 of 6 and overall recall from 72.1% to 75.0%, with no new false positives.
- LC007 reports a same-project helper that runs a query when it is passed as a method group to a per-element operator: `orderIds.Select(repository.CountLines)`, `ids.Select(LoadCustomer)` and `Parallel.ForEach(ids, Refresh)` are the lambda form without the lambda. The same rules apply as for a call (up to three calls deep, through an interface or virtual method when every implementation queries), and a method group stored in a delegate variable or passed to `Task.Run` stays quiet. Benchmark recall goes from 79.8% to 80.8%.
- LC007 and LC010 treat a `foreach` over the sequence form of a LanguageExt `Option<T>` or `Either<L, R>` (`foreach (var list in maybeList.RightToSeq())`, `option.ToSeq()`, and the list, array and enumerable forms) as a loop that runs at most once, as they already did for a `foreach` over the `Option<T>` itself. Found on ErsatzTV's `AddTraktListHandler`.
- LC010 follows a per-item call into a same-project helper that saves and reports the call: a repository whose `Add` calls `SaveChanges`, a unit of work whose `Commit` runs for every item, or a service method that saves, up to three calls deep and through an interface or virtual method when every implementation saves. It stays quiet when the helper saves a context it declares itself, when the object it is called on or a context passed to it is created per item, and on the batch, retry and single-pass loops LC010 already exempts. The fixer does not move a helper call. On the N+1 benchmark, save cases go from 9 of 17 to 14 of 17 and overall recall from 75.0% to 79.8%, with no new false positives.

## [5.18.0] - 2026-11-01

### Fixed

- LC035 counts a `Filter(x => ...)` method taking an `Expression<Func<T, bool>>` as a filter (LanguageExt, ErsatzTV), and stays quiet on `ExecuteDelete` over a bare table inside a bare `Clear`/`Purge`/`Truncate`/`Wipe` method whose only parameters are cancellation tokens (Squidex snapshot stores, 7 to 0).
- LC011 treats the join entity of `UsingEntity<TJoin>(...)` declared inside an applied `IEntityTypeConfiguration<T>` as keyed, as it already did in `OnModelCreating` (ErsatzTV `CollectionItem`).
- LC007 and LC010 skip loops that cannot run the query or save twice: a `foreach` over a LanguageExt `Option<T>`, a body that always ends in `return`/`throw`/`break`, and a call on the path that leaves the loop (`await db.SaveChangesAsync(); return;`). A `continue`, `goto` or `switch` `break` on the call's path before the exit, or a call inside a `try` whose `catch` is in the loop, still counts as another pass. An outer per-item loop still reports. Found in ErsatzTV (LC010 24 to 1, LC007 164 to 127).

### Changed

- Coverage tests pin previously untested operator, materializer and name arms for LC002, LC004, LC013, LC014, LC016, LC017, LC025, LC031, LC032, LC035, LC039, LC040, LC041, LC042, LC045, LC048, LC049, LC050, LC051, LC055, LC062, LC063 and the scanner, so dropping one of those names fails its own test. Rule docs list the newly pinned shapes. No analyzer behavior changes.

### Security

- Pin CI actions to verified commit hashes and NuGet dependency graphs to content hashes; require locked restores in CI and agent setup. Remove committed EF Core test binaries in favor of the existing NuGet restore.
- Verify SHA-512 hashes of EF Core test metadata packages and SHA-256 hashes of downloaded link-check executables before use.
- Add FsCheck fuzz coverage for scanner argument parsing and update Scorecard to recognize C# property tests.
- Limit workflow token permissions, publish coverage as artifacts instead of pushing to master, and invoke NuGet publishing as a reusable workflow without Actions write permission.
- Publish SLSA build provenance attestations for both NuGet packages as nuget.org serves them, after checking their content matches the build (verify with `gh attestation verify <package>.nupkg --repo georgepwall1991/LinqContraband`), and drop the NuGet cache from the publishing job so a poisoned Actions cache cannot reach a release.
- Pin the `upload-sarif` step inside the root `action.yml` to a commit hash, and trim `exclude` globs without `xargs`, which failed on quotes.
- Audit every workflow, `action.yml` and the Dependabot config with zizmor on each change and weekly; document each deliberate exception inline. Scorecard now runs with job-scoped permissions instead of `read-all`.
- Dependabot waits 7 days (14 for major versions) before proposing a new release.
- The scanner's job-summary code fences are longer than any backtick run in the quoted source line, so scanned code cannot break out of the fence.

## [5.17.0] - 2026-10-02

### Fixed

- LC060 now reports an async EF Core operator over `AsQueryable()` on an interface-typed local, such as `IList<Item> items = new List<Item>();`, when every write to the local in the method is an array, a concrete in-memory collection or a LINQ to Objects iterator. A local that any write fills from a parameter, field or `DbSet` still stays quiet.
- LC059 now reports a conditional `connection?.Dispose()` or `connection?.DisposeAsync()` on the connection returned by `GetDbConnection()`, which still disposes the context's connection whenever it is not null. The fix removes a `connection?.Dispose();` statement.
- LC031 no longer reports three bounded or non-materializing shapes found scanning Oqtane, Piranha and fullstackhero: a `ToList()`/`ToArray()` nested inside an expression-tree lambda passed to a query operator, such as a correlated `db.Posts.Where(p => p.BlogId == b.Id).ToList()` inside a `Select` projection (only the outer terminal is judged, and an expression tree over an in-memory `AsQueryable()`, one held in a local or passed to another method, which can be compiled and run in memory, still reports); `FromSql`/`FromSqlRaw`/`FromSqlInterpolated` roots whose constant SQL limits rows at the outer level (`LIMIT n`, `TOP n`, `FETCH FIRST/NEXT n ROWS`, `OFFSET ... FETCH`), while a limit only inside parentheses, a comment (including MySQL `#`), a literal or a PostgreSQL dollar-quoted string, `TOP n PERCENT`, a parenthesized `TOP` expression, `WITH TIES` and top-level `UNION` still report; and `Where(x => ids.Contains(x.Prop)).GroupBy(x => x.Prop).Select(g => new { g.Key, Count = g.Count() })`, which is bounded by the in-memory key list when `Contains` is collection membership, the grouping key is the filtered property and the projection reads only the key and aggregates.
- LC001 now trusts a method mapped with `modelBuilder.HasDbFunction(...)` when the `MethodInfo` comes from a local or a `readonly` field whose initializer is `typeof(T).GetMethod(...)` or `GetRuntimeMethod(...)` with a constant name, as in fullstackhero's `var asText = typeof(F).GetMethod(nameof(F.AsText)); modelBuilder.HasDbFunction(asText!)`. Before this, queries using the mapped method were reported even though EF Core translates them. A local that is reassigned, passed by `ref`/`out` or deconstructed into, a readonly field assigned again in a constructor, a mutable field, and a `MethodInfo` from any other expression stay untrusted.
- LC021 no longer offers its fix on `IgnoreQueryFilters()` when the same query chain reads deleted or archived rows, as in `Where(p => p.IsDeleted)`, `p.DeletedAt != null`, `p.IsArchived == true` or `p.Id == id && p.IsDeleted`. That is restore and purge code, and removing the call would make the query always empty. It still reports, because the parameterless call also turns off any tenant filter. The marker has to be a row property named for the row's own deletion state (`IsDeleted`, `SoftDeletedAt`, `ArchivedOn`, but not `CanDelete`, `IsNotDeleted` or `HasDeletedComments`), presence checks count only on non-Boolean columns, the chain back to the query root must be row-preserving `Queryable`/EF Core operators only, and named overloads (`IgnoreQueryFilters(["Tenant"])`) keep the fix.
- LC040 now reports only when the tracked and the no-tracking reads on one context are over the same entity type, or over a base type and a type derived from it. Editing tracked `AclRecords` next to an `AsNoTracking()` lookup of `CustomerRoles` cannot leave one entity both tracked and untracked, so it no longer reports. This was the main LC040 noise on Smartstore and fullstackhero.
- LC009 no longer reports the tracked branch of an explicit tracking switch, such as `if (tracking) return db.Pages.First(...); return db.Pages.AsNoTracking().First(...);` or the same choice made with a ternary or `switch`: a branch counts when a `bool` named like `tracking` selects it for tracking, or when a sibling branch runs the same `DbSet` query with `AsNoTracking()` (Oqtane, 7 reports). It also stays quiet on `FromSqlRaw`/`FromSql`/`FromSqlInterpolated` whose constant SQL starts with `UPDATE`, `DELETE`, `INSERT` or `MERGE`, and on an entity that becomes a navigation of a newly created entity (`new Product { Category = category }`, `product.Categories.Add(category)`), which must stay tracked or EF Core inserts it again; this was most of Smartstore's 132 seed-data reports.
- LC006 no longer reports sibling collection Includes that initialize a local when every use of that local applies `AsSplitQuery()` before running it, for example `var q = db.Users.Include(u => u.Orders).Include(u => u.Roles); ... q.AsSplitQuery().ToList()`. Deferred operators like `Where` or `OrderBy` after the Includes are allowed. A use without the split, a downstream `AsSingleQuery()`, a split applied only after the query is materialized or after a project helper, a returned or passed-along local, or a reassigned local still reports.
- LC007 no longer reports a query behind a load-once guard inside a loop, such as `if (def == null) def = await db.Defs.FirstAsync(...)`, the `is null` form, or `def ??= ...`, when `def` is a local declared before the loop, nothing else writes it inside the loop or from a lambda or local function, and the assigned value cannot be null: the query runs at most once. `FirstOrDefault`, `Find` and helpers with a nullable result still report, because a lookup that finds no row leaves the guard open. Guarded helper calls are covered too. A local declared inside the loop, a local reset in the loop, a guard on a different variable, an `||` or `!= null` condition, or an assignment in the `else` branch still report.
- LC010 no longer reports `SaveChanges` on a context created fresh inside the loop body by `IDbContextFactory<T>.CreateDbContext()` or `CreateDbContextAsync()`, by `scope.ServiceProvider.GetRequiredService<T>()` or `GetService<T>()` on a scope created in the same iteration with `CreateScope()` or `CreateAsyncScope()`, or by a non-virtual same-project helper whose whole body is `new T(...)`. Each iteration owns its unit of work, so the save is not an N+1 write. Contexts or scopes created outside the loop, contexts resolved from the root provider, and helpers that return a shared field still report.
- LC023 no longer suggests `Find` when an entity may carry a global query filter the analyzer cannot read: a context, or a base context, whose `OnModelCreating` lives in a referenced assembly (fullstackhero's `BaseDbContext` with `AppendGlobalQueryFilter<ISoftDeletable>`), Finbuckle's `MultiTenantDbContext`, `[MultiTenant]` or `IsMultiTenant()`, `Entity(type).HasQueryFilter` or `SetQueryFilter` loops, and generic `Entity<T>()` helpers whose constraints the entity satisfies. `Find` returns tracked entities without applying query filters, so the rewrite could bring back soft-deleted or other-tenant rows. LC023 also stays quiet on contexts freshly created from `IDbContextFactory`, where the empty change tracker means `Find` saves nothing. Microsoft bases such as `IdentityDbContext` still report.
- LC061 no longer reports a compiled query inside a cache factory lambda wrapped in a cast or parentheses (`Cache.GetOrAdd(key, (Func<string, Blog>)(_ => ...))`), or inside `LazyInitializer.EnsureInitialized(valueFactory: ..., target: ref _byId)` and other static cache calls whose named arguments put the cache after the factory.
- LC063 no longer reports a transaction in a method called from a lambda that is invoked in place inside the strategy delegate (`strategy.Execute(() => ((Action)(() => Save()))())`), or from a lambda kept in a local whose only use is the strategy's delegate argument (`Action work = () => Save(); strategy.Execute(work);`). The local may be passed in parentheses or through a cast, and declared in top-level statements. If it is also invoked, passed elsewhere or reassigned, it still reports. A lambda invoked in place that is `async` counts when its task is awaited right there (directly or through `ConfigureAwait`), or for code before its first `await` outside any loop that awaits; the rest of its body runs after the strategy delegate returns, so a transaction there now reports. A derived context's `OnConfiguring` override now inherits the base context's retries only when its `base.OnConfiguring(...)` call binds to the overridden method, not to another overload.
- LC062 no longer reports `.Result` guarded by a zero-timeout poll written as `task.Wait(0) == true`, `task.Wait(0) != false`, `task.Wait(0) is true` or as one side of `&&` (`if (ready && task.Wait(0))`, `task.Wait(0) && task.Result.Count > 0`), and no longer reports `Wait(TimeSpan.FromMilliseconds(0))` or the other `TimeSpan.FromXxx(0)` timeouts, which only poll. `== false`, `!= true` and `||` guards still report.

### Changed

- LC022 no longer reports nested `ToList()`, `ToArray()` or `ToHashSet()` in a `Select` projection when the project references EF Core 8 or later with a relational provider (not Cosmos). EF Core 8 and later translate these to the same SQL as the bare navigation. A nested `ToDictionary(...)` still reports there, with a message saying EF Core cannot translate it and it throws at run time (on EF Core 3.0 or later), and nested `ToListAsync`/`ToArrayAsync`/`ToHashSetAsync` still report as an advisory. Projects on EF Core 7 or older keep the advisory report.

## [5.16.0] - 2026-09-27

### Added

- LC060 reports EF Core async operators (`ToListAsync`, `FirstOrDefaultAsync`, `CountAsync`, `AnyAsync`, `SumAsync`, `ToDictionaryAsync`, `ForEachAsync`, `LoadAsync`, `AsAsyncEnumerable` and the rest of `EntityFrameworkQueryableExtensions`) on a query built with `AsQueryable()` over a list, array or other in-memory collection. That query is an `EnumerableQuery<T>`, which does not implement `IAsyncEnumerable<T>`, so every such call throws `InvalidOperationException` at run time (dotnet/efcore#35666). It follows `Queryable` operators, EF Core's `AsNoTracking`/`Include`/`TagWith`, locals whose every write is in memory, and non-overridable helpers in the same project. It stays quiet on `DbSet` queries, `AsQueryable()` over something already queryable, `IQueryable` and `IEnumerable` parameters and fields, MockQueryable's `BuildMock()`, and collections that implement `IAsyncEnumerable<T>`. The fix replaces `await q.ToListAsync(ct)` with `q.ToList()`, dropping the `await` and the cancellation token. LC060 joins the `critical` preset.
- LC061 reports `EF.CompileQuery` and `EF.CompileAsyncQuery` calls that compile the query again on every call: the delegate invoked straight away, kept in a local that is only invoked, returned from an expression-bodied property or getter, returned from a private factory whose callers only invoke it, or stored on `this` or `base` from an ordinary method without an `if` whose condition guarantees that member is null. Compiling on every call costs more than the ordinary LINQ query, which at least hits EF Core's query cache; the EF Core docs keep compiled queries in a `static readonly` field. It stays quiet on static fields and properties (including static initializers that invoke the delegate once), static constructors and top-level statements, instance field initializers that store the delegate and constructors, `??=` and null-guarded lazy stores, private factories called only from static initializers or a static constructor, a `Lazy<T>` kept in a field (a `Lazy<T>` built and read on every call reports), `GetOrAdd`/`GetOrCreate`/`Lazy<T>` factories and `AddOrUpdate`'s add factory (but reports a delegate nested inside the factory, or passed as the cached value, which compiles on every call, and `AddOrUpdate`'s update factory, which runs whenever the key exists), dictionary stores, factory lambdas and non-private factory methods. Cache factories are matched to the real `ConcurrentDictionary`, `ImmutableInterlocked`, `LazyInitializer`, `IMemoryCache`, `HybridCache` and `Lazy<T>` APIs by symbol, so a project's own `GetOrAdd` reports, and a cache only counts when it is kept outside the call: a receiver that is a field, auto-property or parameter, a `ref` target that is a field or `ref` parameter, or a `Lazy<T>`/`AsyncLazy<T>` stored straight into a field or property of this instance or a static one in an initializer, a constructor, with `??=` or behind a null guard. Any local cache or per-call Lazy reports. The fix moves the call into a `private static readonly` field placed first in the type, so it is set before any other static initializer runs, typed with the delegate it returns. It is withheld when the query lambda reads a local, a parameter, the instance or a static member of the type, when the member sits inside an `#if`, `#elif` or `#else` region, when another partial declaration of the type has static initialization, when a preprocessor directive sits in front of the type's first member, or when the member's nullable context differs from the top of the type.
- LC062 reports blocking on an EF Core async call with `.Result`, `.Wait()` or `.GetAwaiter().GetResult()`, such as `db.Users.ToListAsync().Result` or `db.SaveChangesAsync().Wait()`, in any method. Sync-over-async holds a thread while the database works and needs another to finish the task, which starves the thread pool under load and deadlocks under a `SynchronizationContext` (WinForms, WPF, classic ASP.NET). It covers EF Core query operators, `SaveChangesAsync`, `FindAsync`, `AddAsync`, `AddRangeAsync`, `ExecuteDeleteAsync`/`ExecuteUpdateAsync` and the `Database` async methods (`MigrateAsync`, `BeginTransactionAsync`, `ExecuteSqlRawAsync`, ...), including `ValueTask` results and tasks stored in a local. It stays quiet on zero-timeout waits such as `Wait(0)`, `Wait(TimeSpan.Zero)`, `Wait(default)` and `Wait(new TimeSpan(0))`, which only poll, and when the task was already awaited or proven complete (`await Task.WhenAll(t1, t2)`, `task.IsCompletedSuccessfully ? task.Result : ...`), on tasks that do not come from EF Core, and on in-memory `AsQueryable()` queries. In async code the fix awaits the task, except inside the `try` block of a statement with a catch clause, where awaiting changes the exception from `AggregateException` and so which handler runs. There is no synchronous fix: async-only interceptors (`SaveChangesInterceptor`, `DbCommandInterceptor`), async-only overrides and argument evaluation make it impossible to prove `ToList()` or `SaveChanges()` equivalent. Comments before `.Result` or `.Wait()` are kept; a preprocessor directive inside the expression withholds the fix. LC008 is the reverse case. LC062 joins the `critical` preset.
- LC063 reports `Database.BeginTransaction`, `BeginTransactionAsync`, `UseTransaction` and `UseTransactionAsync` on a context configured with a retrying execution strategy (`EnableRetryOnFailure()` on an EF Core provider options builder, or `ExecutionStrategy(...)` creating a strategy derived from `ExecutionStrategy`) when the transaction does not run through `Database.CreateExecutionStrategy()`. EF Core throws "The configured execution strategy ... does not support user-initiated transactions" on the first query or `SaveChanges` inside it, often only in production where retries are on. It ties each configuration to its context through `AddDbContext<T>`-style registrations and `DbContextOptionsBuilder<T>` (keeping constructed generic contexts apart, and matching the registered type exactly) and `OnConfiguring` (which also covers derived contexts, unless a derived override replaces it without calling `base.OnConfiguring`), and stays quiet inside the `operation` or `verifySucceeded` delegates passed to `Execute`/`ExecuteAsync`/`ExecuteInTransaction` (not a delegate passed as `state`) (or to a project method whose every use of the delegate forwards it to one), in methods whose every caller in the project runs under the strategy (directly inside such a delegate, as the method group passed to it, or through other such methods, with mutually recursive methods judged together; a local function declared inside a strategy lambda is judged by where it is called), on contexts without a retrying configuration, and when retries are set to 0. The fix moves the transaction and the rest of its block into `strategy.ExecuteAsync(async () => { ... })` (or `Execute` for synchronous code) when the context receiver cannot change between the two reads: `this`, a `readonly` field, a non-overridable get-only auto-property, or a parameter or local the method never writes. Code that calls `ConfigureAwait` with anything but the constant `true` gets no fix. LC063 joins the `critical` preset.

### Fixed

- LC039 no longer reports a save after an `if` whose branch saves and then returns or throws, as in Moonglade's request counter (`if (entity is null) { db.Add(entity); await db.SaveChangesAsync(ct); return 1; } entity.RequestCount++; await db.SaveChangesAsync(ct);`). The two saves never run in the same call. A save before the `if` still pairs with the save after it, a later save in a `finally` block still reports, and a `throw` that an enclosing `catch` swallows before the later save does not count as leaving the method. Catches are matched in order by the thrown type: the first unfiltered catch that definitely receives it decides, and it swallows the throw only if it does not itself return or throw. An earlier save in a branch exclusive with the later save is passed over, so a reachable save before both still pairs with it. Whether a branch or catch can fall through to the later save comes from control-flow analysis, so `catch { if (retry) return; else throw; }` counts as leaving. A transaction boundary inside a skipped early-exit branch, or in a branch exclusive with the later save, no longer separates the surrounding saves. A throw only counts as caught when every catch that could receive it, filtered or not, resumes; a constant `when (false)` filter is never entered and `when (true)` counts as no filter. LC039 does not follow `goto` and stays quiet on goto-joined paths. Only throws and exits ending after the earlier save (including one that contains it, such as `throw Create(db.SaveChanges())`) can show that both saves run, and a later save in a `finally` reports only when the earlier save is in that `try` or `catch`.
- LC001, LC004, LC016, LC020 and LC022 recognise more queries that run on LINQ to Objects and stay quiet on them: `AsQueryable()` over a value typed as `ICollection<T>`, `IList<T>`, `IReadOnlyCollection<T>`, `IReadOnlyList<T>`, `ISet<T>` or `IReadOnlySet<T>` (no EF query type implements these), and over the result of a `System.Linq.Enumerable` operator such as `Select` or `Where` when every sequence it enumerates, including each sequence a `SelectMany` collection selector returns, is itself in memory (`_orders.Select(...)` over a `List<T>`). Enumerable operators are lazy, so `db.Users.AsEnumerable().Where(...).AsQueryable()` and operators over a bare `IEnumerable<T>` still report, as does `AsEnumerable()`, `Cast<T>()` or `OfType<T>()` over anything not proven in memory.
- LC001 no longer reports a method called in a delegate lambda that runs before the query is built, as in SimpleIdServer's `_representations.Select(r => Enrich(r)).AsQueryable().Where(r => r.ResourceType == type)`. Only methods inside an expression tree are reported; a delegate lambda nested in a query lambda still is.
- LC008 no longer reports a sync terminal on the in-memory shapes above, such as Cofoundry's `dbVersion.CustomEntityVersionPageBlocks.AsQueryable().FilterActive().Where(...).Select(...).ToList()` over an `ICollection<T>` entity navigation. It does not trust an opaque helper from a referenced project or package whose body it cannot see: such a helper can return static or injected query state whatever it is handed, so a sync terminal after it still reports, as in SimpleIdServer's `scimFilter.EvaluateAttributes(...AsQueryable(), false).ToList()`.
- LC035 no longer reports a bulk delete or update on a whole table when the method says it empties that table, as in Moonglade's `ClearAllData()` and its `ClearActivityLogsCommandHandler` and `ClearMentionsCommandHandler` (21 reports). The call must run on a bare table (`db.Logs` or `db.Set<Log>()`), and the method, local function or handler type name, minus a trailing `Async`, must start with a clearing verb, `All` and the table or a whole-set noun such as `Data` or `Rows` (`ClearAllData`, `DeleteAllSessions`), or `Clear`, `Purge`, `Truncate` or `Wipe` followed by the table (`ClearMentions`, `ClearCategoriesAsync`). The table is the entity's plural, including irregular and classical ones such as `People`, `Series`, `Analyses`, `Axes`, `Criteria` and `Heroes` (while `Iris` stays regular as `Irises`), or the DbSet name. Irregular and classical plurals come from fixed word lists, and any other word takes only the regular plural, so `ClearSaves` over `Safe` still reports and `ClearQuizzes` over `Quiz` stays quiet. The nearest named method or local function decides, and only a one-word local function such as `Truncate()` defers to the name around it. A generic entry point such as `Handle`, `Consume` or `Perform`, with or without `Async`, is read by its type name, so `ClearUsersConsumer.ConsumeAsync` counts. `DeleteAllInactiveUsers` (also as a local function inside `ClearUsers`), `PreviewDeleteAllUsers`, `ClearAddress` over `Addresses`, `ClearUserSession`, `ClearCache`, `ResetPassword` and a query passed in as a parameter still report.
- LC024 no longer reports element accessors and group sub-sequences in a GroupBy projection when the project references EF Core 8 or later with a relational provider (not Cosmos), which translate them to SQL: `g.First()`, `g.OrderByDescending(f => f.Version).FirstOrDefault()`, `g.FirstOrDefault(p)`, `Last` after an `OrderBy`, `Single`, `ElementAt`, `g.Where(p)` and `g.ToList()`. The latest-row-per-group query `GroupBy(f => f.CorrelationId).Select(g => g.First())`, as in SimpleIdServer's form store, is the common case. With EF Core 7 or older they still report, and a helper method over the group, a method call inside the chain's lambdas, `new Summary(g)` and an unordered `g.Last()` still report on every version.
- LC011 no longer reports a many-to-many join entity named in `UsingEntity<TJoin>(...)`, such as Moonglade's `PostTagEntity` in `HasMany(p => p.Tags).WithMany(p => p.Posts).UsingEntity<PostTagEntity>(...)`: EF Core keys it by convention with the composite of its two foreign keys. It also reads `ApplyConfigurationsFromAssembly(GetType().Assembly)` and `this.GetType().Assembly` in the context as the current assembly, so the `HasKey` calls in that assembly's configurations count, as in modular-monolith-with-ddd, where eight `MeetingsContext` entities were reported. A context that declares its own `GetType`, and another object's `GetType().Assembly`, are not read that way.
- LC011 counts `UsingEntity<TJoin>(...)` only when the call binds to EF Core's own method, declared in the referenced `Microsoft.EntityFrameworkCore` assembly itself, so a project method or another package's method with the same name, even one declared in the `Microsoft.EntityFrameworkCore` namespace, no longer hides a missing key on `TJoin`. It also reads `GetType().Assembly` as the current assembly only in a non-abstract context: in an abstract context `GetType()` returns a derived type that may be declared in another assembly, so its entities report as before.

## [5.15.0] - 2026-09-25

### Fixed

- LinqContraband.Scan no longer fails the build when a repository raises every analyzer diagnostic, or a whole category, to an error in `.editorconfig` (`dotnet_analyzer_diagnostic.severity = error`). Before, the scan stopped with "dotnet build reported errors" and exit code 3, as on evolutionary-architecture-by-example's Fitnet (`error LC031`), and the projects depending on the failing one were not scanned. The scan build now resets each LinqContraband rule and EF1002/EF1003 to its default severity, and those findings are reported at that severity. A rule set by its own id (`dotnet_diagnostic.LCxxx.severity`) still keeps that setting, and compiler errors still fail the scan.
- LC009 now treats an entity, or a list of them, as returned when it is an element of a returned tuple literal, nested tuples included. Such methods stay quiet by default like any other returned entity (`return (verifyResult, credential, key);`, where the caller updates `credential.SignCount` and saves it, as in bit Boilerplate's WebAuthn controller), and `dotnet_code_quality.LC009.report_returned_entities = true` reports them again. A tuple that carries only values read from the entity, a tuple stored in a local first, and a tuple returned from a lambda still report.
- LC011 reads keys from builder methods passed as method groups, as in `builder.Entity<PackageType>(BuildPackageTypeEntity)`, and from configuration helpers declared in C# 14 extension blocks (`extension(ModelBuilder modelBuilder) { ... }`), whose receiver belongs to the block rather than to the method. Seen in BaGet, where `PackageType` and `TargetFramework` were reported although their keys are set with `HasKey(x => x.Key)`, and in Duende IdentityServer, where `DeviceFlowCodes` was reported although `ConfigurePersistedGrantContext` sets `HasKey(x => new { x.UserCode })`. Entities whose builder never sets a key, and extension-block helpers that `OnModelCreating` never calls, still report.
- LC015 no longer reports a sort after `Skip`/`Take` when that `Skip`/`Take` is itself ordered upstream. `OrderByDescending(m => m.SentAt).Take(10).OrderBy(m => m.SentAt)` ("latest 10, shown oldest first") and Skoruba Duende admin's `OrderByDescending(x => x.Id).Take(scanLimit).Where(...).OrderByDescending(x => x.Id).Take(count)` re-sort a deterministic window on purpose. The exemption also applies through an ordered local or a recognized sort helper. `db.Users.Take(10).OrderBy(...)` and `Skip(..).Take(..).OrderByDescending(...)` with no ordering before the window still report.
- LC002 no longer reports, or fixes, a filter after the materializer that repeats a `Where` the query already ran in SQL, such as `(await db.PersistedGrants.Where(x => x.Key == key).ToArrayAsync(ct)).SingleOrDefault(x => x.Key == key)`. The in-memory check is deliberate: a case-insensitive database collation can return rows the exact C# comparison rejects, and the fix folded the check back into SQL, which removed it. Each `&&` condition of the in-memory predicate must compare the same member to the same value with the same operator as a filter applied upstream, directly or through a query local. Seen 13 times in Duende IdentityServer's EntityFramework.Storage stores. A different member, value or operator, an extra condition, `||`, a filter behind a `Select`, and `ToList().Where(...)` with no upstream filter still report.
- LC035 no longer hangs the build on a bulk delete or update whose query comes from a helper on the same object, such as VirtoCommerce's `BuildExpiredQuery(repository, cutoff, batchSize).ExecuteDeleteAsync()`. The walk up the query moved from the helper call's implicit `this` back to the call itself and never ended; the compiler ran until it was killed. A helper whose body filters now counts as a filter even when it is `virtual`, as VirtoCommerce's is.
- LC035 no longer reports a filtered query built once and then deleted in batches, as in Duende IdentityServer's token cleanup (`var query = db.PersistedGrants.Where(x => x.Expiration < now).OrderBy(...); while (...) found = await query.Take(batchSize).ExecuteDeleteAsync(ct);`, 5 reports). An assignment inside a loop or `try` block was treated as optional even when the delete sat in the same loop or block. An unfiltered reassignment later in the loop body, which the next pass reaches, now reports. LC035 also follows a query parameter to its callers, as in Blogifier and Smartstore, where `DeleteAsync` filters and a `DeleteInternalAsync(IQueryable<T> query)` helper runs `ExecuteDeleteAsync()`: it stays quiet when every call site in the project passes a filtered query, and reports the call site that passes an unfiltered one, such as `DeleteInternalAsync(_db.Set<T>())`. A helper with no visible callers, or one used as a delegate, virtual or an interface implementation, still reports on the bulk call. A project helper whose every `return` applies `Where`, such as `ApplyExpiredFilter(query)`, now counts as a filter.
- LC008 no longer reports sync `Count`, `ToList`, `ToArray` and other terminals on queries that are provably in-memory collections wrapped with `AsQueryable()`, so its fix no longer turns them into `CountAsync` or `ToListAsync`, which throw at run time on LINQ to Objects ("The source IQueryable doesn't implement IAsyncEnumerable"). It follows a local through every write in its method, each of which must be in-memory or composed from the same local, and it follows non-virtual helpers in the same project whose returned `IQueryable<T>` is built only from one parameter, checking the argument passed for it. `DbSet` properties, `Set<T>()`, repository queries rooted in a `DbSet`, helpers called with an EF query, locals written through `ref`, `out` or `??=`, and `AsQueryable()` over an interface-typed `IEnumerable<T>` of an entity type (one some `DbContext` exposes as a `DbSet<T>`) still report. Seen in Skoruba Duende admin, Duende IdentityServer's `PersistedGrantStore`, VirtoCommerce's settings search and Ombi.
- LC007 stays quiet on batch drain loops: a `while` or `do` loop in which a `Take(n)` query's result ends the loop (the row count `ExecuteDelete` returns, or the length, count or emptiness of the materialized batch) runs once per batch, not once per item, so every query in that iteration stays quiet, including the delete that works on the batch. The loop condition may also read an integer setting such as `_options.BatchSize`. Seen 17 times in Duende IdentityServer's `TokenCleanupService` and in Smartstore's cleanup tasks. A loop over a queue, a `Take` query whose result never ends the loop, `Take(1)` and per-item queries nested inside the drain loop still report.

### Added

- LC059 reports `using`, `await using`, `Dispose()` and `DisposeAsync()` on the connection from `Database.GetDbConnection()`. The `DbContext` owns and disposes that connection, and disposing it breaks later queries and `SaveChanges` on the context and on pooled contexts (dotnet/efcore#12992). It stays quiet on commands created from the connection and on `Close()`. The fix removes the disposal. LC059 joins the `critical` preset.
- LC058 reports a `TransactionScope` created without `TransactionScopeAsyncFlowOption.Enabled` in async code when an `await` runs while the scope is open. After the await the ambient transaction is gone: EF Core commands run outside it, and disposing the scope throws. The fix passes `TransactionScopeAsyncFlowOption.Enabled` through the matching constructor overload. LC058 joins the `critical` preset.
- LC057 reports `Min`, `Max` and `Average` (and `MinAsync`, `MaxAsync`, `AverageAsync`) over a non-nullable value on an EF Core query. SQL returns `NULL` when no row matches, and EF Core throws "Sequence contains no elements". It follows `DbSet`, `Set<T>()`, query locals and the project's own repository and query helpers. It stays quiet on nullable selectors, `IQueryable` parameters, in-memory queries, `GroupBy` groups, and aggregates guarded by `Any()` or `Count()` on the same query. The fix casts the value to its nullable type (`Max(p => (decimal?)p.Price)`) and adds `?? default` where the code needs the non-nullable result.
- LC007 reports a loop that calls a helper method in the same project which runs the query, the most common hidden N+1: `foreach (var order in orders) { var customer = await GetCustomerAsync(order.CustomerId, ct); }` with `GetCustomerAsync` returning `_db.Customers.FirstOrDefaultAsync(...)` now reports "'GetCustomerAsync' runs 'FirstOrDefaultAsync' on every iteration of the loop". LC007 follows ordinary, static and extension methods and local functions declared in source up to three calls deep, and applies its batch, drain, polling and retry exemptions at the loop. It stays quiet on overridable or interface methods, helpers from metadata or another project, queries inside cache factories or other lambdas the helper only declares, memoized helpers, helpers that only build an `IQueryable`, and loops whose condition runs a query through a helper. No code fix is offered for helper calls. Across nine real apps this found 5 new reports (bit Boilerplate, Blogifier, BlazorBoilerplate), all loops that really run a query per item.

## [5.14.0] - 2026-09-25

### Changed

- LC009 no longer reports queries whose entities the method returns to its caller, such as repository getters (`return await db.Users.FirstOrDefaultAsync(...)`). The caller, which the analyzer cannot see, usually changes and saves them: on Kavita, 7 of 8 sampled callers did. Set `dotnet_code_quality.LC009.report_returned_entities = true` to report them again. Queries on a context the method creates itself, returns from lambdas and local functions, and entities read or handed on inside the method still report. Kavita's LC009 reports drop from 152 to 34.

### Fixed

- LC009 no longer reports a `Join` or `GroupJoin` whose result selector projects only scalars into an anonymous type, which loads no entity, and it sees writes through `var stats = await db.Stats.SingleOrDefaultAsync(...) ?? new Stats();`. On Kavita these were 4 of the 157 LC009 reports, plus 1 write path. Anonymous types that hold an entity still report.
- The LC001, LC006, LC015 and LC017 code fixes keep the call they insert (`AsEnumerable()`, `AsSplitQuery()`, `OrderBy(...)`, `Select(...)`) on the source's line in a query split over lines. It used to land on a line of its own at column 0, as seen on eShop, Kavita, BTCPay Server and Bitwarden. LC009 was fixed the same way earlier.
- LC009 withholds its `AsNoTracking()` fix when entities reached through a navigation of the loaded entity are passed on or stored in another object, including from a `foreach` over the navigation. On Kavita, the fix detached `Series` entities that a migration then put into new tracked collections, where duplicates of one key fail to attach. LC009 still reports those queries.
- LC002 no longer reports, or fixes, a filter or projection after `ToList()` or `AsEnumerable()` that reads a computed, get-only or `[NotMapped]` property of the row, or a non-string indexer. Its fix moved `db.Users.ToList().Where(u => u.Display == "ann!")` into SQL, where EF Core threw "could not be translated". Those materializations are needed.
- Code fixes that add a using (LC001, LC004, LC006, LC007, LC008, LC009, LC012, LC015, LC017, LC032, LC033, LC041, LC042, LC045, LC047 and LC051) no longer add one that a `global using` in another file, such as the SDK's implicit usings, or a namespace-scoped using already provides. That duplicate raised IDE0005 and failed builds with `EnforceCodeStyleInBuild`. A new using now goes below a leading copyright header instead of above it, and into its sorted place when the file's usings are already sorted.
- The LC043 code fix keeps the comments and blank lines above the buffered declaration it removes. They move onto the new `await foreach`; before, they were deleted with the declaration, as with the sample's `// ADVISORY` comment.
- The LC042 code fix no longer duplicates a `#pragma` or comment that sits above the query's terminal in a multi-line chain. The new `.TagWith(...)` line copied the terminal's whole leading trivia, so BTCPay Server's `#pragma warning restore CA1307` appeared twice. It now copies only the indentation.
- LC026 no longer reports, or fixes, a call inside a `static` local function or `static` lambda by passing the enclosing method's token. The fix wrote `ToListAsync(ct)` with an outer `ct`, which a static function cannot capture (CS8421). A token the static function declares itself is still passed.
- The LC008 code fix is no longer offered inside a `lock` body or an unsafe context (an `unsafe` block, or an `unsafe` method, local function or type), where the `await` it inserts does not compile (CS1996, CS4004). LC008 still reports those calls.

## [5.13.0] - 2026-09-25

### Added
- `linqcontraband-scan --fix` applies the rules' code fixes to your source files, then scans again and reports what is left. It runs `dotnet format analyzers` with the scanner's analyzer injected, so the project does not need to reference the package, and lists the files it changed. `--rules` and `--skip-rules` pick which rules are fixed, and `--exclude` keeps matching files as they were. On Microsoft's eShop Catalog API it fixed 12 of 25 findings (LC008, LC023, LC042 and some LC009) in 4 files, and the project still built.

### Fixed
- The LC020 and LC012 fix titles now say what the fix changes. Removing an ignore-case or non-constant `StringComparison` hands case sensitivity to the database collation, which on SQLite turned a 1-row match into 0 rows, so that fix reads "Remove StringComparison argument (database collation decides case sensitivity)". LC012's fix reads "Use ExecuteDelete() (deletes immediately, not on SaveChanges)": `RemoveRange` waits for `SaveChanges`, and in the repo's own sample, which never saves, the fix turned a no-op into a real delete.
- The LC016 code fix no longer breaks the build, throws or freezes a loop's clock. Applied to BTCPay Server, Bitwarden and a probe project, it declared a `now` that clashed with a local in an enclosing block (CS0136), declared `now` twice when Fix All ran over neighbouring `case` sections or statements (CS0128), threw on an embedded statement such as `if (flag) return ...;`, shadowed a field named `now`, hoisted a read out of a `while` condition so the loop never saw the time move, and replaced only the first of two reads in a query expression. It now picks a name unused anywhere in the member and not bound to any symbol in scope, applies Fix All one fix at a time, wraps an embedded statement in a block, offers no fix for a read in a loop condition or `for` incrementor, and replaces every matching read in a query expression.
- The LC023 code fix no longer produces a `Find` call that throws. `Find` checks the key value's type against the key property's type and throws `ArgumentException` when they differ, so `db.Tags.FirstOrDefault(t => t.Id == id)` with a `long` key and an `int` id used to become `db.Tags.Find(id)`, which compiled and then failed at run time. The fix now casts a widening numeric value to the key type (`db.Tags.Find((long)id)`) and is not offered for a nullable value or one converted through a user-defined operator, such as a strongly typed ID. LC023 still reports those lookups.
- The LC001 code fix is no longer offered where the query must stay an `IQueryable<T>`. `AsEnumerable()` turns it into an `IEnumerable<T>`, so the fix broke the build in 9 of the 10 places it was applied to BTCPay Server and Kavita: `query = query.Where(i => GetOrderId(i.Blob) == id)` with an `IQueryable<T>` local, a chain that continued into `ToArrayAsync()`, and a query passed to an `IQueryable<T>` parameter. It is also withheld for a result returned as `IQueryable<T>`, a `var` local later used one of those ways, a stored `Expression<...>` passed to a later `Queryable` operator, and a local method called on a sub-query of the row inside a projection, where moving the whole query to the client would read navigations that were never loaded. LC001 still reports all of these.
- The LC005 code fix is no longer offered when the resetting `OrderBy` sorts a local, field or parameter that another statement already sorted, such as `query.OrderBy(x => x.IsRead).ThenBy(x => x.Position)` where `query` ends in `OrderBy(x => x.Position)`. The last `OrderBy` is the primary key in EF Core and LINQ to Objects, so rewriting it to `ThenBy` made the earlier key primary and returned a different row; applying the fix to Kavita's reading-list lookup picked the wrong item. LC005 still reports these, and the fix stays available for two sorts in one chain.
- LC035 no longer slows the build to a crawl on a bulk delete whose query is built through a long chain of optionally composed locals (`var q1 = ...; if (a) q1 = q1.Where(...); var q2 = q1; ...`). It walked every path through the chain again for each read, which doubled with each local; each local and read position is now walked once. It also reads `q = q.OrderBy(...)` correctly: the `q` on the right-hand side is the value before the assignment, so a filtered query that is then re-sorted no longer reports as unfiltered, and an unfiltered one still reports.
- The LC009 code fix no longer puts `AsNoTracking()` on a line of its own at column 0 when the query is split over lines (`db.Users` on one line, `.Where(...)` on the next). The line break after the `DbSet` was kept both inside and after the new call. A `linqcontraband-scan --fix` run on Microsoft's eShop showed it. The fix now gives `db.Users.AsNoTracking()` on the source line and leaves the rest of the chain as it was.

## [5.12.0] - 2026-09-24

### Added
- The scanner's report now shows where each rule fired. Under "Findings", every rule lists its first three findings with the file, line and column, the message and the line of code, so the report can be acted on without opening the SARIF file. `--findings <n>` changes how many are listed per rule, `--findings all` lists every finding, and `--findings 0` leaves the section out.
- The scanner can gate CI. `--fail-on error|warning|info` makes it exit with code 1 when a finding at that severity or higher is reported (the default, `none`, keeps exit code 0). `--rules` and `--skip-rules` take comma-separated rule IDs, and `--exclude` leaves out findings in files matching a glob such as `tests/**`, `**/Migrations/**` or just `Migrations`. Filtered findings are left out of the SARIF report as well, and the summary says how many were left out.
- Scanner baselines, so CI can fail only on new findings. `--baseline <file>` takes the SARIF report of an earlier scan: the text report lists only findings it does not have, `--fail-on` counts only those, and the summary says how many known findings it left out. Every SARIF result now carries a `linqContrabandFingerprint/v1` partial fingerprint built from the rule, the file and the line of code without whitespace, so a finding still matches after it moves to another line. With a baseline, the SARIF report keeps every finding and marks each one `new` or `unchanged`.
- `--html <file>` writes the scan as one self-contained HTML page to share: summary figures, the rules that fired, and every finding with its message and two lines of code either side, with the finding's line highlighted. A search box and severity toggles narrow the list, and the page follows the reader's light or dark setting. It loads nothing from the network.
- A GitHub Action for the scanner: `uses: georgepwall1991/LinqContraband@v5.12.0` installs the matching `LinqContraband.Scan`, scans, and takes `fail-on`, `baseline`, `exclude`, `args` and `upload-sarif` inputs. The report reaches code scanning before a `fail-on` failure fails the job. In GitHub Actions the scanner also appends a Markdown report to the job summary (each rule with its findings linked to their lines) and annotates the most severe findings on the pull request's changed lines; `--no-github` turns that off, and `--summary <file>` writes the Markdown report anywhere. SARIF rules now carry the rule's full description, a `help` text linking its page, and `efcore` plus category tags, which code scanning shows on each alert.

### Fixed
- LC017 no longer reports a query that loads tracked entities to change them through a navigation or a method. It counted only direct property writes such as `e.Name = ...` as changes, so a loop that did `library.FileTypes.Add(...)`, `user.Preferences.Theme = ...` or `order.Archive()` and then saved was reported as a read-only load, and its fix projected it to an anonymous type: the build stayed green, but `SaveChanges` saved nothing. A scan of Kavita found four such loops. Writes through a navigation chain, mutating calls on a navigation collection (`Add`, `Remove`, `Clear` and similar), and calls to the entity's own methods now count as changes.
- `dotnet format analyzers` now applies every LinqContraband fix it can. It asks a fixer about a rule's first finding only and fixes the rest with the same code action, so when that first finding was one the fixer deliberately leaves alone (an LC009 query whose entities leave the method, an LC007 loop it cannot rewrite safely) it fixed none of the rule's findings and logged "didn't return a Fix All action". The fixers now use the action offered for the first finding that has a fix. A Fix All in the IDE is unchanged, since it always names the action the user picked.
- LC015 no longer reports paging after a project's own sort helper, such as `query = ApplySort(query, sortBy, direction); query.Skip(...).Take(...)` or `db.Users.SortBy(field).Take(10)`, when the helper's body calls `OrderBy`/`ThenBy`, nor after any call that returns `IOrderedQueryable<T>`. Its code fix put `OrderBy(x => x.Id)` in front of the page, which replaced the sort the user asked for; a scan of fullstackhero reported four search handlers this way and a scan of Smartstore one. A helper from another assembly counts when its name contains `Sort` or `Order`. A helper that only filters still reports.
- LC041 no longer reports a materializer that is only part of the value a local receives, such as `var c = db.Currencies.FirstOrDefault(x => x.Code == "EUR") ?? db.Currencies.First();` or `var c = flag ? db.Currencies.First() : null;`. The local holds whichever side ran, so its code fix projected one side to a scalar and left `Currency ?? int`, which does not compile. A scan of Smartstore reported four such lines. A materializer that is the whole value, including through `await` and `ConfigureAwait(false)`, still reports.
- LC014 no longer hangs the build on a query composed in place with a case conversion in its predicate, such as `query = query.Where(u => u.Name.ToLower() == name)`. The `query` read on the right-hand side starts after the assignment it sits in, so LC014 resolved it to that same assignment and walked the same chain forever, the way LC040 did before 5.11.0. A scan of ABP's OpenIddict module never finished. LC014 now reads the value the local held before that assignment, so a query composed from a `DbSet` still reports, and the test that runs every analyzer over self-reassigned query locals now includes case conversions, date reads, local methods and string comparisons inside the reassigned predicates.
- LC027 reads relationship configuration from the project's own helpers that `OnModelCreating` calls with the `ModelBuilder` or an `EntityTypeBuilder<T>`, and from chains that start at a `var b = builder.Entity<T>()` local or an `Entity<T>(b => ...)` lambda. It also skips `[NotMapped]` and computed navigations, and the principal side of a one-to-one whose target has a `{Entity}Id` key back. A scan of BTCPay Server reported three configured or unmapped navigations, and a scan of Jellyfin one principal-side navigation.
- LC010 no longer reports a `SaveChanges` that runs once per batch: in a `foreach` over `Chunk(...)`, or in a loop that pages, keysets, drains or polls the database a batch at a time (the loops LC007 already treats as one query per batch). Saving per batch keeps the change tracker small on large jobs, and a scan of Kavita reported three such migrations. A batch loop inside an outer per-item loop still reports.
- LC007 no longer reports a query that runs once per batch: in a `foreach` over `ids.Chunk(n)` whose query reads the whole chunk (`batch.Contains(x.Id)`, the chunk passed as an argument, or `batch.ToHashSet()`), or in a counted loop that pages with `Skip(page * size).Take(size)`. Those are the usual ways to keep a query's `IN` list or result size bounded, and a scan of Kavita reported five of them. A query that reads one element of the chunk, runs per item inside it, or takes one row per iteration still reports.
- LC009 no longer reports a query that a helper reshapes into DTOs or scalars without a visible `Select`, such as AutoMapper's `db.Orders.ProjectTo<OrderDto>(mapper.ConfigurationProvider).ToListAsync()` or an extension that returns IDs. EF Core does not track what those queries return, so `AsNoTracking()` changes nothing. A scan of Kavita reported this shape 94 times, 37% of its LC009 reports. A helper that returns the root entity, a derived type, a navigation's entity or another `DbSet`'s entity still reports.
- LC002 no longer reports `(await query.ToListAsync()).ToLookup(...)` or a `ToImmutable*()` call after an async materializer. EF Core has no `ToLookupAsync` or `ToImmutable*Async`, so buffering the query first is the only way to build them without blocking; a scan of Bitwarden reported two such lookups. The redundant-materializer message now names both calls the right way round ("'ToListAsync' already materialized the sequence, so 'ToHashSet' copies it again; materialize once with 'ToHashSet'"). It used to call the second, necessary call redundant.
- LC024 no longer reports a grouped projection that wraps an aggregate in a conversion, such as Bitwarden's `Convert.ToBoolean(g.Min(c => Convert.ToInt32(c.ReadOnly)))`, or rounds one, as in `Math.Round(g.Average(c => c.Amount), 2)`. The outer call works on the aggregate's result, not on the group's elements, and EF Core translates single-argument `System.Convert` conversions inside the aggregate's selector. A scan of Bitwarden reported this shape four times. A user method inside the selector, or a conversion of a group element such as `Convert.ToBoolean(g.First().ReadOnly)`, still reports.
- LC040 no longer reports a method that picks one tracking mode per call. A tracked read in an `if` branch that ends in `return` or `throw`, followed by a no-tracking read after the `if` (`if (track) return await query.ToListAsync(); return await query.AsNoTracking().ToListAsync();`), never runs both. It also skips reads that a helper reshapes into something other than the entity, such as AutoMapper's `ProjectTo<Dto>()` or an extension that selects IDs, because EF Core does not track them. A scan of Kavita reported six methods this way, and none after the fix.
- LC035 accepts a project's own `Where` overload that takes a predicate expression, when the call passes a lambda. BTCPay Server declares `Where<T>(this DbSet<T>, Expression<Func<T, bool>>)`, which forwards to `Queryable.Where`, so `context.ApiKeyPermissionUsages.Where(u => u.ApiKeyId == id).ExecuteDeleteAsync()` bound to it and LC035 said no `Where()` filter was present. A `Where` that takes anything else, such as a string reason, still does not count as a filter.
- LC011 reads keys from more of the model configuration. It reported an entity whose key is set inside the `Entity<T>(b => b.HasKey(...))` lambda, a common way to configure several things on one entity; one whose `HasKey` or `HasNoKey` is in a helper that `OnModelCreating` passes its `ModelBuilder` or an `EntityTypeBuilder<T>` to, such as a static `OnModelCreating(ModelBuilder)` on each entity or a `modelBuilder.ConfigureUsers()` extension; and any entity declared in another project, such as a separate models or domain project, however its key was configured. A scan of BTCPay Server, Kavita and Bitwarden reported 17 entities this way, and none after the fix. An entity whose helper is never called from `OnModelCreating` still reports.

## [5.11.0] - 2026-09-23

### Added
- `LinqContraband.Scan`, a .NET tool that scans a solution without adding the package to it. `dnx LinqContraband.Scan` (.NET 10 SDK) or `linqcontraband-scan` (after `dotnet tool install -g LinqContraband.Scan`) builds the solution, project or directory with the analyzers injected, then prints the rules that fired ranked by severity and count, the most affected files, and a link to each rule's page. It also writes a SARIF 2.1.0 report with paths relative to the git repository, ready for GitHub code scanning's `upload-sarif`. The tool ships the analyzer it was released with, replaces any LinqContraband version the project already references, forces analyzers on, and neither treats warnings as errors nor applies a `LinqContrabandPreset` during the scan, so one project's findings cannot stop the projects that depend on it from being scanned. Findings reported once per target framework are counted once, and suppressed ones are left out. The report also includes EF Core's EF1002 and EF1003 SQL injection warnings, which LC018 and LC034 leave to EF Core 8 and later. The new [scanner guide](https://georgepwall1991.github.io/LinqContraband/ef-core-query-scanner/) includes a code scanning workflow.

### Changed
- The README no longer says analyzers need `ContinuousIntegrationBuild=true` to run on the command line; that was this repository's own build setting, and a plain `dotnet build` runs them in any project that references the package. It now says that `dotnet build` does not print `Info` diagnostics and how to see them (the `strict` preset or a SARIF log), and its example thresholds for LC038 and LC042 no longer repeat the defaults.

### Fixed
- LC040 no longer hangs the build on a query composed in place, such as `query = query.Where(...)` followed by `query.ToList()`. The `query` read on the right-hand side starts after the assignment it sits in, so LC040 resolved it to that same assignment and walked the same chain forever; a scan of BTCPay Server kept the compiler busy for more than ten minutes on one project. It now reads the value the local held before that assignment, so a composed query counts as tracked or no-tracking like any other. LC045 looped the same way when the local's first value came from an `out` argument, and the shared local-value lookup most rules use now refuses to resolve a read to the assignment it sits in. A new test runs every analyzer in the package over these shapes with a time limit.
- LC007 no longer reports a hierarchy walked one level per query: a `while (frontier.Count > 0)` loop whose query reads the whole frontier (`frontier.Contains(x.ParentId)`, or the frontier passed as an argument) and whose result refills it. That is one query per level, the usual way to avoid a query per node, and a scan of Jellyfin reported it three times. A worklist that takes one node at a time (`Dequeue`, `Pop`, `frontier[0]`) still reports.
- LC001 no longer reports pgvector's distance functions (`CosineDistance`, `L2Distance`, `MaxInnerProduct` and the rest in `Pgvector.EntityFrameworkCore`), which the pgvector EF Core plugin translates to SQL. A scan of Microsoft's eShop reference app flagged its semantic search, `db.CatalogItems.OrderBy(c => c.Embedding.CosineDistance(vector))`, as client evaluation. A new `dotnet_code_quality.LC001.trusted_namespaces` option trusts every method in the listed namespaces (comma-separated, child namespaces included), for other translator plugins and a project's own `IMethodCallTranslator`.
- LC009 reports `db.Orders.AsEnumerable().Where(...).ToList()` once. `AsEnumerable()` defers the query, so it runs at the outer `ToList()`, and the rule reported both calls. It now reports the outer materializer and keeps reporting `AsEnumerable()` when nothing after it reports the query, such as a `foreach` over the filtered sequence or a `Select` to a non-entity shape before `ToList()`.
- The LC008 and LC012 code fixes add `using Microsoft.EntityFrameworkCore;` when the file does not have it. `users.ToList()` binds through `System.Linq` alone and `RemoveRange` is a `DbSet` method, but the `ToListAsync()`, `CountAsync()` and `ExecuteDelete()` calls the fixes wrote are EF Core extension methods, so the fixed file failed to build with CS1061. The using is added only when no file, namespace or global using already provides the method, and `SaveChangesAsync()`/`FindAsync()` rewrites add none. The LC041 fix likewise adds `using System.Linq;` when the `Where`/`Select` it inserts would not bind, as happens after `FirstAsync` imported through EF Core alone.
- The LC027 code fix names the principal key's type the way the dependent entity's file can see it. A key type from a namespace that file does not import, such as a strongly typed ID, used to come out as a bare name that did not compile; it is now namespace-qualified.
- LC023 reports again in projects with more than 64 source files (generated files included), which is most real applications. Above that size it stopped reading `HasKey` and `HasQueryFilter` configuration from other files and, with it, stopped trusting the `Id`/`<Type>Id` convention, so `db.Users.FirstOrDefault(u => u.Id == id)` was never reported. The configuration scan now always covers the whole project and stays cheap: only files whose text mentions `HasKey`, `HasNoKey` or `HasQueryFilter` are analyzed, and that check is remembered per file between edits. A `HasKey` on another property or a global query filter in any file still keeps it quiet. LC023 also stays quiet on `HasNoKey()` and `[Keyless]` entities, where `Find` throws, and reads the key from `[PrimaryKey(...)]`, staying quiet when that key is composite.
- LC030's `dotnet_code_quality.LC030.long_lived_types` option now takes more than one type. It split the list on `;`, as the docs showed, but `.editorconfig` and `.globalconfig` files treat `;` (and `#`) as the start of a comment, so every type after the first was silently ignored. Separate the types with commas instead (`MyApp.IAlwaysSingleton, MyApp.LongLivedBase`); the LC030 page now says so. `dotnet_code_quality.LC001.trusted_attributes` already took commas and is unchanged.
- The LC043 code fix is now offered when the buffered stream comes from a call chain, such as `await db.Users.AsAsyncEnumerable().ToListAsync()`. The fixer looked for the call starting from its first token, `db`, found the inner `AsAsyncEnumerable()` call instead of `ToListAsync()`, and dropped the fix. LC001, LC012, LC020 and LC023 had the same problem: LC001 offered no fix for `GetRules().Allows(u.Age)`, LC012 none for `db.Users().RemoveRange(query)`, LC023 none for a `DbSet` returned by a method, and LC020 offered a fix for `x.Trim().Contains("a", StringComparison.OrdinalIgnoreCase)` that changed nothing. All five fixers now act on the reported call.
- LC029 no longer reports `Select(v => v!)` over nullable elements, such as `names.Where(n => n != null).Select(n => n!)` on an `IEnumerable<string?>`. The projection turns the sequence into `IEnumerable<string>` for nullable analysis, so removing it, as the code fix did, produced nullable warnings (build errors under `TreatWarningsAsErrors`). `Select(v => v!)` over elements that are already non-nullable is still reported.
- LC033 now reports on real .NET 8, 9 and 10 projects. It looked for `ToFrozenSet` only among the compilation's own source declarations, so it found the framework's `System.Collections.Frozen.FrozenSet.ToFrozenSet` only when a project declared a copy of it, as the tests and the sample did, and stayed silent everywhere else. It now reads `ToFrozenSet` from the referenced framework assemblies, keeps accepting a source-declared polyfill, and still stays quiet on frameworks without `FrozenSet<T>`. The code fix's output is now tested against the real .NET 8 `FrozenSet` API.
- LC009's code fix no longer breaks raw SQL queries. It put `AsNoTracking()` before `FromSqlRaw`, `FromSql` and `FromSqlInterpolated`, which only exist on `DbSet<T>`, so `db.Users.FromSqlRaw(...).ToList()` became `db.Users.AsNoTracking().FromSqlRaw(...).ToList()` and did not compile. The fix now goes after the raw SQL call (`db.Users.FromSqlRaw(...).AsNoTracking().ToList()`), and after any other operator that only accepts a `DbSet<T>`, such as the SQL Server temporal operators or your own helpers on `DbSet<T>`. When no position compiles, LC009 reports without a fix.
- The LC002, LC006, LC008, LC009, LC021, LC026 and LC029 code fixes work when the reported call is passed straight to another method, as in `Count(db.Users.ToList())` or `sink.Consume(query.Select(x => x))`. The call then covers the same text as the argument around it, and the fixes looked up that argument instead of the call. LC021 and LC029 then rewrote the outer call: `sink.Consume(query.IgnoreQueryFilters())` became `query` and `sink.Consume(query.Select(x => x))` became `sink`, and with a plain `Consume(...)` they offered a fix that changed nothing. The others offered no fix. LC026 also needed its token lookup fixed: an omitted token looked like an argument written as that same outer argument, so the fix changed nothing.
- LC009's message no longer reads `Method ''` for a query inside a lambda, such as `Task.Run(() => db.Users.ToList())`. It names the method that contains the lambda, the property for a getter, the type for a constructor, and `<top-level statements>` in a top-level program.
- LC009 and LC031 report `db.Orders.ToList().Where(o => o.Total > 1).ToList()` once instead of twice. The walk back from the outer `ToList()` went through the inner one to `db.Orders` and treated the in-memory copy as a second EF query, so both rules reported the inner and the outer call, and LC031's message said the outer call "materializes from 'Orders'". The same happened with `(await db.Orders.ToListAsync()).Where(...).ToList()`, `ToArray().ToArray()`, `ToList().First()`, and, for LC031, a `ToList()` on a local that holds the loaded list. Both rules now stop at the materializer that runs the query and report only that one. LC009 still follows the entities through the outer call, so a `foreach` that changes them keeps the query quiet and a returned list still reports without a fix.

## [5.10.0] - 2026-09-23

### Changed
- LC042 scores query shape instead of counting method names. Joins, `GroupBy` and `SelectMany` count twice, tracking, filter and split-query options (`AsNoTracking`, `IgnoreQueryFilters`, `AsSplitQuery`, ...) no longer count, and a predicate passed to the terminal (`Count(o => ...)`) counts once. Only real `Queryable` and EF Core operators are scored; a chain through an unknown helper stays quiet. Query syntax is now analyzed, subqueries inside an outer query's lambda are no longer reported separately, `Sum`/`Min`/`Max`/`Average` count as terminals, and the diagnostic sits on the terminal method name.
- The rule catalog cards on the documentation site show each rule's one-line summary, and `llms.txt` ends with a generated list of every rule with its severity, code-fix availability, page link and summary. Both come from each rule page's description through `RuleCatalogDocGenerator`.
- The README (also the NuGet readme) shows the OpenSSF Scorecard badge, and the documentation site's link previews use a new 1280x640 social card (source in `tools/SocialCard/`) instead of the old diagnostics screenshot, which still said 45 rules.
- The rule catalog page has a search box that filters rules by ID or keyword as you type, with toggles for rules that have a code fix and for warnings. `?q=` links open it pre-filtered. Without JavaScript the page stays a plain list.
- The documentation site takes its rule count from the generated rule data instead of hard-coded numbers, several of which still said 45 or 47. The rule guide and the query performance checklist now cover LC048, LC049 and LC050.
- The documentation home page's hero image no longer shows a stale "45 rules active" count. It is now rendered from `tools/SocialCard/hero.html`, and the hero title no longer runs off the screen on phones.
- LC018 and LC034 no longer double-report lines that EF Core's own analyzers already flag. EF Core 8+ reports interpolated SQL passed straight to `FromSqlRaw`, `SqlQueryRaw`, `ExecuteSqlRaw` and `ExecuteSqlRawAsync` as EF1002, and EF Core 10+ reports concatenated SQL there as EF1003, each with its own fix. LC018 and LC034 now stay quiet on exactly those calls and keep reporting what EF misses: concatenation on EF Core 8 and 9, reordered named `sql:` arguments, EF Core 7 and older, and non-relational providers such as Cosmos. Set `dotnet_code_quality.LC018.defer_to_ef_analyzers = false` (or `LC034`) if your build excludes EF Core's analyzers. The `security`, `critical` and `strict` presets now also make EF1002 and EF1003 build errors, so they keep failing the build on those lines. LC037 does not overlap EF's analyzers and is unchanged.
- LC026 no longer reports an explicit `CancellationToken.None`, which is how code says an operation must not be cancelled (audit writes, compensating saves in `finally`). Omitted tokens and `default` still report. Set `dotnet_code_quality.LC026.report_explicit_none = true` to report `CancellationToken.None` again.

### Fixed
- LC001 no longer reports methods that EF Core or a query-expansion library translates: methods marked with LINQKit's `[Expandable]`, NeinLinq's `[InjectLambda]` or DelegateDecompiler's `[Computed]`, and methods mapped with `modelBuilder.HasDbFunction(...)` (`typeof(T).GetMethod(nameof(T.M))` or `() => T.M(...)`) instead of `[DbFunction]`. Projects with their own translation attribute can list it in `dotnet_code_quality.LC001.trusted_attributes`.
- LC045 now reads `AutoInclude()` from configurations applied with `modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly)` or `Assembly.GetExecutingAssembly()`, the most common way to register `IEntityTypeConfiguration<T>` classes. It used to treat the call as unknown and report every navigation those configurations auto-include. A scan with a predicate, over another project's assembly, or containing a configuration LC045 cannot follow still reports as before.
- LC031 no longer reports a query that goes through a project's own `IQueryable` helper, such as `db.Orders.Paginate(page, 50).ToList()` or `db.Orders.WithSpecification(spec).ToList()`. The analyzer cannot see what the helper does, and helpers like these usually exist to page or bound the query. Key lookups also count as bounded: a `Where` that filters on the entity's key (`Id`, `<Type>Id` or a `[Key]` property) against one value or a `Contains` list returns at most that many rows. LC031 now reports `db.Users.AsEnumerable().Take(10).ToList()`, because a `Take` after `AsEnumerable()` runs in memory after the whole table has been read.
- LC007 no longer reports `while`, `do` and `for` loops that run until the database says they are done. That covers keyset and paged batch loops that stop on an empty or short batch, batched `ExecuteDelete` loops, drain loops whose condition queries the database, polling loops that wait with `Task.Delay`, `Thread.Sleep` or `PeriodicTimer`, and catch-guarded retries. These issue one query per batch or attempt, not one per item. The rule's own documentation recommends batching, yet it flagged batch loops at Warning. Loops whose condition walks an item source of their own (`queue.TryDequeue(out var id)`, `reader.Read()`, `i < ids.Length`), and every `foreach`, still report.
- LC017 no longer reports queries that load tracked entities in order to change them. Before, a property write such as `e.UpdatedAt = now`, `e.Count++` or `e.Total += x` counted as a property read, so a load-mutate-save loop was reported. Its fix then projected to an anonymous type whose members are read-only (CS0200) and which cannot be saved. LC017 also stays quiet when the list or an entity is stored in a field, property, another local, an object initializer, an array or a tuple, because its later use is out of sight.
- LC026 no longer counts tokens the call cannot use: a local declared later in the method, or an instance field or property seen from a `static` method. It reported those calls, and its fix inserted the token and broke the build (CS0841, CS0120).
- The LC009 code fix no longer offers `AsNoTracking()` when the queried entities leave the method (returned, passed to another method, stored in a field or another variable, or handed to a delegate). Code the analyzer cannot see may change and save them, and the fix, or Fix All across a solution, would silently turn that save into a no-op. The rule still reports those queries. LC009 also now recognises more write paths and stays quiet on them: a method of the entity's own type (`order.Ship()`), a change to a navigation collection (`order.Lines.Add(line)`), a field write, a mapper writing into the entity (`mapper.Map(dto, order)`, `patch.ApplyTo(order)`), and `UpdateRange`.
- LC001, LC004, LC016, LC020 and LC022 no longer report queries that provably run on LINQ to Objects: a chain that starts at `AsQueryable()` over an array or concrete collection (`list.AsQueryable().Where(...)`, including through a `BuildMock()`-style `IQueryable` helper or a single-assignment local), or at `new EnumerableQuery<T>(...)`. Unit tests, in-memory repositories and MockQueryable-style fakes build queries this way, and none of these EF translation concerns apply to them. `AsQueryable()` over an `IEnumerable<T>` (which may be a `DbSet` at runtime), `IQueryable` parameters, fields, properties, `DbSet`s and reassigned locals still report.
- The LC018 code fix now rewrites `FromSqlRaw($"...")` to `FromSql($"...")` instead of `FromSqlInterpolated`, which EF Core 11 marks obsolete (CS0618, a build error under `TreatWarningsAsErrors`) and Cosmos never had. It checks what the rewritten call binds to, falls back to `FromSqlInterpolated` only on EF Core 6 and older, and offers no fix when the only candidate is obsolete or missing. The diagnostic message names the same API.

### Added
- LC042 code fix: tag the query with `TagWith("Type.Member")`, named after the enclosing member, or with `TagWithCallSite()` when the referenced EF Core version has it.
- LC051 (Warning, code fix) reports `ToAsyncEnumerable()` on an EF Core query. The `System.Linq.AsyncEnumerable` overload (built into .NET 10, and the `System.Linq.Async` package before it) treats the query as a plain `IEnumerable<T>`, so EF Core runs it synchronously and blocks a thread for every row. The fixer switches to EF Core's `AsAsyncEnumerable()` and adds `using Microsoft.EntityFrameworkCore;` when needed. Sources that are not EF Core queries (locals, in-memory `AsQueryable()`, helpers) stay quiet, and the rule turns itself off when EF Core 11 or later is referenced, since EF Core 11 ships its own check.
- LC052 (Warning) reports `DateTime.Now`, `DateTime.UtcNow`, `DateTime.Today`, `DateTimeOffset.Now`/`UtcNow`, `Guid.NewGuid()` and `Guid.CreateVersion7()` inside EF Core `HasData(...)` seed data and `HasDefaultValue(...)`, directly or through up to three single-assignment locals or `static readonly` fields. The value is baked into the model, so every run builds a different model, `migrations add` never settles, and since EF Core 9 `Migrate()` throws `PendingModelChangesWarning`. Fixed literals, `HasDefaultValueSql(...)`, and values from helpers stay quiet. There is no code fix: the replacement is a literal only the author can choose, or provider-specific SQL.
- LC053 (Warning, code fix) reports an entity type with more than one unnamed EF Core `HasQueryFilter` call. EF Core keeps only the last unnamed filter, so a tenant or soft-delete filter set in another configuration class silently stops applying. It also reports unnamed filters mixed with named ones, which EF Core 10 rejects when it builds the model. Calls in mutually exclusive branches and `HasQueryFilter(null)` stay quiet. Conflicts inside one method are reported as you type; conflicts across methods or classes are reported at build time. The fixer merges two same-block unnamed filters into one with `&&`.
- LC054 (Warning, code fix) reports `Database.Migrate()` / `MigrateAsync()` inside a transaction begun on the same context with `BeginTransaction` / `BeginTransactionAsync`. That was the recommended resilient-migration pattern before EF Core 9; from EF Core 9, `Migrate` manages its own transaction and lock and throws on a user transaction, so the app fails at startup. The rule runs only against EF Core 9 or later and stays quiet when the transaction has been committed, rolled back, disposed or handed to other code, when it belongs to another context, for `TransactionScope` (which EF Core suppresses while migrating), and when the project ignores `RelationalEventId.MigrationsUserTransactionWarning`. The fixer removes a transaction that wraps nothing but `Migrate`. The `critical` preset makes LC054 a build error.
- LC055 (Warning, code fix) reports an `OnModelCreating` override that never calls `base.OnModelCreating(...)` when the base context configures the model, such as ASP.NET Core Identity's `IdentityDbContext` or a project base context with query filters. Skipping the base call drops that configuration: Identity fails at startup with a missing-key error, and a project base context silently loses its filters. The rule stays quiet for contexts that derive from `DbContext` directly, for base overrides that are empty or only forward to `DbContext`, and whenever the context calls `base.OnModelCreating` anywhere, including helpers and other partial parts. The fixer inserts the base call as the first statement. The `critical` preset makes LC055 a build error.
- LC056 (Warning, code fix) reports LINQ operators that EF Core must translate around a stored procedure call: `FromSql`, `FromSqlRaw`, `FromSqlInterpolated`, `Database.SqlQuery` or `SqlQueryRaw` whose SQL starts with `EXEC` or `EXECUTE`, followed by `Where`, `OrderBy`, `Include`, `FirstOrDefault`, `CountAsync` and similar. EF Core cannot wrap `EXEC` in a subquery and throws at run time. Pass-through calls such as `AsNoTracking()` and `TagWith()` are followed; `ToList`, `AsEnumerable`, `AsAsyncEnumerable`, `SELECT` and `WITH` SQL, and SQL whose start is not a compile-time constant stay quiet. The fixer inserts `AsEnumerable()` (or `AsAsyncEnumerable()` when only that compiles) before the composing operator and is withheld when the rewrite would not compile. The `critical` preset makes LC056 a build error.
- A diagnostic suppressor hides the .NET SDK's CA1862, CA1304, CA1305, CA1307, CA1309, CA1310 and CA1311 warnings inside EF Core query lambdas. Their fixes (`StringComparison` and `CultureInfo` overloads, `ToLowerInvariant()`, `ToString(IFormatProvider)`) cannot be translated to SQL, so following them made the query throw. A warning is hidden only when the flagged call reads a parameter of a lambda that EF Core translates: one passed to a `Queryable` or EF Core query operator, `HasQueryFilter`, or an `ExecuteUpdate` setter, including query syntax and nested lambdas. In-memory LINQ, `list.AsQueryable()`, value converters, calls on captured variables, and standalone expressions keep their warnings, and projects without EF Core are untouched. Add the suppression id (`LCS` plus the CA number, such as `LCS1862`) to `<NoWarn>` to switch one off.

## [5.9.0] - 2026-09-22

### Added
- One-line severity presets. Set `<LinqContrabandPreset>` in a project file or `Directory.Build.props` to `security` (SQL injection rules LC018, LC034, and LC037 fail the build), `critical` (security plus the runtime-failure and data-loss rules LC013, LC019, LC036, LC044, LC046, LC047, and LC048), `strict` (warnings become errors, advisories become warnings), or `essentials` (advisory rules off). Presets combine with `;`, ship as global analyzer configs generated from the rule catalog, and yield to `.editorconfig` and user `.globalconfig` entries. An unknown preset name raises an `LCPRESET` build warning.
- LC049 (Info, code fix) reports an EF Core `Include` / `ThenInclude` on a query whose `Select` projects the entity into scalars, DTOs, or anonymous types. EF Core ignores those includes, so they load nothing and mislead readers. The rule stays quiet when the projection can still return an entity (`o => o`, `new { Order = o }`, `o => o.Customer`, `new { o.Lines }`, `o.Lines.Select(l => l.Product)`, or an entity passed to a helper), after `AsEnumerable()`, and across shape-changing operators. The fixer removes the ignored `Include` together with its `ThenInclude` calls; Fix All clears every ignored include in a chain at once.
- LC050 (Warning, code fix) reports `Distinct()` after `OrderBy` / `OrderByDescending` on a queryable with no `Skip` / `Take` in between. SQL `DISTINCT` does not keep row order, so EF Core drops the `ORDER BY` and the results come back unsorted. LINQ to Objects, `AsQueryable()` over in-memory data, and `Distinct(comparer)` stay quiet. The fixer moves a sort chain after `Distinct()`, or, when the sort key is the projected value, rewrites `OrderBy(o => o.Name).Select(o => o.Name).Distinct()` to `Select(o => o.Name).Distinct().OrderBy(x => x)`. It declines when the result initializes a `var` local that is later reassigned, because the fixed expression is an `IOrderedQueryable<T>`.

### Changed
- Every rule page on the documentation site now has its own search description, a consistent `LCxxx: Name` title, a Home / Rule catalog breadcrumb (also in its structured data), and previous/next rule links. A test keeps descriptions present, unique and sized for search results.
- The documentation site has a 404 page (kept out of search indexes and the sitemap) that points back to the rule catalog and setup guide. The sitemap no longer stamps every page with the build date as its last-modified time.
- Each rule page on the documentation site opens with a box showing the rule's default severity, whether a code fix exists, its category and domain, the `.editorconfig` line to change its severity, and links to its sample and analyzer source. The data comes from the rule catalog through a generated `docs/_data/rules.json`, which CI checks for staleness.

## [5.8.1] - 2026-09-22

### Changed
- Diagnostic help links now open each rule's page on the documentation site instead of the raw markdown file on GitHub.
- The README (also the NuGet readme) is now a short landing page with a rule table generated from the rule catalog; full rule write-ups live on the per-rule docs pages, which gain an "In Plain Terms" section.
- Releases are automated: after a `chore: release X.Y.Z` PR merges and `master` is green, the `vX.Y.Z` tag and GitHub Release (notes from this changelog) are created automatically and the NuGet publish is dispatched. Publishing fails when the tag and csproj `Version` differ, uses NuGet Trusted Publishing instead of a long-lived API key, and CI checks that the csproj version has a changelog section. The README install snippet no longer hardcodes a version.

### Fixed
- LC044 now walks implicit `params` array initializers and variable initializers when proving async-helper completion, so post-await mutations completed by `Task.WhenAll`/`WaitAll` or store-then-await reach the caller's `SaveChanges`. Prefix-only pins from 5.8.0 hid those IOperation parents.
- LC044 now treats assignment-store completion (`t = Helper(); await t` / `Wait` / `Result` / `WhenAll` / `WaitAll` / `GetResult`) and collection-expression combinators (`Task.WhenAll([Helper()])`) as completing an async helper before `SaveChanges`. Stored `await t.ConfigureAwait(false)` unwraps the configured-await wrapper. Prefix-only and declarator-only pins hid those IOperation parents.
- Analyzers no longer crash in the IDE when the DbContext, entity configuration, or a called helper lives in a referenced project. IDE workspaces hand analyzers project references as compilation references, so those symbols expose syntax trees from another compilation, and asking for their semantic model threw `ArgumentException`. The exception surfaced as AD0001 and switched the rule off for the whole project. LC047 crashed at compilation start whenever the context was declared in another project, which also disabled LC012's tracked-delete check. LC004, LC045, LC046 and LC048 had the same latent crash in their declaration walks. Declarations from other projects are now treated like metadata, which matches what a command-line build (where project references are assemblies) already reports. A cross-project test compiles a data library and an app against real EF Core and runs every analyzer over the app.

## [5.8.0] - 2026-09-10

### Fixed
- LC044 now qualifies callee-side persistence against caller-side invalidation: a detach or `ChangeTracker.Clear()` between the lifted local-function call and `SaveChanges` reports a lost mutation, while a save completed inside the callee protects it from later clears. Sibling tracking helpers invoked in the caller persist like caller-side attaches (dominance plus no intervening invalidation), and reattachments evaluated as call arguments count only when unconditional (`?:` arms, short-circuit right operands, `?.`, and `??=` right operands excluded). Same-block dominance requires non-optional control flow, nested-helper straight-line bodies, and iterator helpers are excluded.
- LC046 accepts direct local-function helpers with any number of parameters (arity cap removed). Captured context aliases resolve at declaration scope; by-reference context parameters with a later same-call argument stay out; captured context-carrying locals (contexts, sets, queries, facades) must be single-assignment with no untracked writes through each call. Awaits past `do`-loop exits require no skipping `break`/`continue` (condition, incrementor, and unconditional-`finally` exemptions), and returns inside uninvoked non-escaping closures no longer count as task completion.
- LC047 DI interceptor evidence requires the `AddInterceptors` receiver rooted in the registration options parameter: fluent chains and stable single-assignment aliases count, while detached builders and rebound aliases (including `ref`/`out`, deconstruction, and nested-function rebinds) do not. Writes after the registration call are ignored.
- LC048 same-invocation guard-subset checks discharge guards proven by the call's constant arguments, so a reattach/update after a reset guarded by a literal is recognized and the untrack-repersist cycle reports.
- LC044 links async local-function mutations to the caller's save through task completion, not just a direct `await`: `Task.WhenAll`/`WaitAll` combinators, synchronous `Wait()`/`Result`/`GetAwaiter().GetResult()` completion, and store-then-await locals all count. An unawaited async helper still reports mutations in its synchronous pre-await prefix, and a post-mutation throw inside an async callee only diverts the save when the call is awaited. `entry.State = EntityState.Unchanged` now attaches without persisting pending mutations (Attach semantics) and `EntityState.Deleted` tracks the entity for deletion, so both orderings around those assignments are modeled.
- LC047 links Deleted-state dominance to the tested entry symbol instead of a coarse flag: state conversions and property writes only count as soft-delete evidence when they root at the entry proven `Deleted` by the branch, including through helper calls via argument-to-parameter mapping. A helper converting an unrelated entry no longer reports.

### Added
- New rule `LC048` detects lost-update risks in tracked EF Core read-modify-write flows. It reports compound, increment/decrement, self-read, and guarded same-property mutations that reach `SaveChanges` on the proven originating context without optimistic concurrency protection. The warning is placed on the mutation and links the save as an additional location.
- LC048 follows stable entity, query, and context aliases plus direct private same-file mutation/save helpers. It stays quiet for blind last-write-wins assignments, `AsNoTracking` results, missing or different-context saves, row-version protection, concurrency protection on the mutated property, explicit EF transaction APIs, atomic `ExecuteUpdate`, projections, custom query operators, computed context properties, and non-EF lookalikes.
- LC048 is manual-only because adding a concurrency token, issuing an atomic conditional update, and selecting an isolation strategy have different schema, retry, transaction, and business semantics.

## [5.7.65] - 2026-08-16

### Fixed
- LC046 now reports same-context EF tasks accumulated in a provably multi-item loop through a fresh empty framework `HashSet<T>.Add` or `Queue<T>.Enqueue`, including an `ICollection<T>` local whose proven construction is `HashSet<T>`. `ConcurrentBag<T>`, custom `Add` types, escaped or reassigned accumulators, interface-targeted collection expressions, `HashSet`/`Queue` constructed from an existing collection, unknown `ICollection<T>` parameters, and multi-statement mixed non-EF enqueue bodies stay quiet. Fresh empty `List<T>` accumulation is unchanged.

## [5.7.64] - 2026-08-16

### Fixed
- LC046 now reports repeated calls to a direct three-parameter local helper when the existing one- and two-parameter safety proofs still hold: a stable captured context, or exactly one `DbContext` parameter evaluated first and bound to the same proven context at both calls, with companion parameters unused or used only in non-throwing direct EF arguments. An omitted optional third parameter can retain the diagnostic when the default cannot prevent the task from starting. Helpers with four or more parameters, helper chains, branches, multi-operation bodies, distinct or reassigned contexts, throwing call-site or helper-body arguments including nullable instance method-group receivers, definitely cancelled forwarded tokens, two `DbContext` parameters, and helper-local contexts remain quiet.

## [5.7.63] - 2026-08-16

### Fixed
- LC047 Proof A now requires a Deleted-state test to dominate the conversion assignment: the same `if` body (`entry.State == EntityState.Deleted` or `is EntityState.Deleted` on `EntityEntry` / `EntityEntry<T>`), statements after `if (entry.State != EntityState.Deleted) continue` / `return` in a block with no `goto`, or a `switch (entry.State)` arm that includes `EntityState.Deleted`. Same-type helpers and local functions inherit that dominance from the call site; uncalled local functions and anonymous functions are not scanned. Sibling Deleted-log plus Added/Modified property writes, an undominated cast no longer narrows a context-wide conversion, conversion in the `else` of a Deleted check, conversion after `if (Deleted) continue`, a non-`EntityEntry` `State` property, a `switch` on an unrelated `EntityState` value, Detached assignment, and switch arms that convert only Added/Modified stay quiet. LC012 is gated on the same evidence so `RemoveRange` is not rewritten into a hard DELETE.

## [5.7.62] - 2026-08-16

### Fixed
- LC047 now reports `ExecuteDelete` / `ExecuteDeleteAsync` when a `SaveChangesInterceptor` / `ISaveChangesInterceptor` with a proven Deleted-state conversion is registered on `AddDbContext<TContext>`, `AddDbContextPool<TContext>`, or `AddDbContextFactory<TContext>` (`Microsoft.Extensions.DependencyInjection.EntityFrameworkServiceCollectionExtensions`) through an inline options lambda that calls `DbContextOptionsBuilder.AddInterceptors`. Derived interceptor types, interceptor locals assigned outside the lambda, constructors, top-level statements, and constructed generic contexts are included. Unregistered interceptors, a different generic context, non-generic `AddDbContext(Type, ...)`, lookalike `AddDbContext` / `AddInterceptors` APIs (including a same-named type in `Microsoft.EntityFrameworkCore`), method-group or helper-only options configuration, and framework `DbContext` stay quiet. LC012 is gated on the same evidence so `RemoveRange` is not rewritten into a hard DELETE.

## [5.7.61] - 2026-08-16

### Fixed
- LC047 now reports `ExecuteDelete` / `ExecuteDeleteAsync` when Fluent `OnDelete(ClientCascade|ClientSetNull)` lives on an applied `IEntityTypeConfiguration<T>`: `ApplyConfiguration(new TConfig())`, a single-assignment configuration local, a derived configuration type, expression-bodied `Configure`, same-type configuration helpers including constructed generics, and `ApplyConfigurationsFromAssembly` of the current compilation (`typeof(T).Assembly`, `Assembly.GetExecutingAssembly()`, or a single-assignment local of either). FromAssembly stays quiet for a predicate argument and for types EF would not construct: abstract, generic (including nested types of open generics), or lacking a public parameterless constructor. `Configure` uses the interface implementation actually invoked, so a derived override that replaces `ClientCascade` with database `Cascade` stays quiet. Unapplied configurations, external assemblies, database `Cascade`, dependent deletes, query-filter-only configuration, lookalike `ApplyConfiguration` APIs, and a different context than the one that applied the configuration stay quiet. The cascade fixer remains withheld. LC012 is gated on the same evidence so `RemoveRange` is not rewritten into a hard DELETE.

## [5.7.60] - 2026-08-16

### Added
- LC047 warns when `ExecuteDelete` / `ExecuteDeleteAsync` bypasses a proven tracked delete pipeline: a `SaveChanges` or registered interceptor conversion of `EntityState.Deleted`, or Fluent `OnDelete(ClientCascade|ClientSetNull)` on the deleted principal. `HasQueryFilter` alone stays quiet. When Proof A names a single bool property assigned `true`, a code fix rewrites the call to `ExecuteUpdate` / `ExecuteUpdateAsync` `SetProperty`.

### Changed
- LC012 no longer reports or offers `ExecuteDelete` when the same LC047 pipeline evidence covers the `RemoveRange` entity and context, including `DbSet<T>` parameters when any source context covers that entity, so the package cannot auto-fix a tracked delete into a hard SQL `DELETE`.

### Fixed
- Pre-ship review of LC047: the fixer now inserts `SetProperty` after the source argument on unreduced `RelationalQueryableExtensions.ExecuteDelete(query)` calls; constructed generic contexts match their unbound definition; derived interceptor types and base-typed locals assigned from `new TInterceptor()` count as registered; Proof B uses `ReferenceCollectionBuilder<TPrincipal, TDependent>` type arguments, requires `HasForeignKey<TDependent>` for `HasOne().WithOne()`, and follows same-type `OnModelCreating` helpers.

## [5.7.59] - 2026-08-13

### Fixed
- Shared code-fix helper `EnsureUsing` no longer crashes after an in-flight `ReplaceNode` when the file has no file-level `using` directives. That shape is common with implicit/global usings. The helper now applies `AddUsings` to the current compilation unit so inner replacements survive, and a second call for the same namespace is a no-op.

## [5.7.58] - 2026-08-10

### Fixed
- LC046 now reports repeated calls to a direct two-parameter local helper when exactly one parameter is the `DbContext` used directly by the returned EF task, both calls bind it to the same proven context, the context argument is evaluated first, and the remaining parameter is unused or used only in non-throwing direct EF arguments. Reordered named arguments and an omitted optional companion can retain the diagnostic, and source-earlier named arguments can establish a required local used by the EF call. Distinct or reassigned contexts, explicit context-receiver conversions, throwing call or helper-body arguments including nullable instance method-group receivers, throwing parameter transforms, invalid required values including directly bound or captured stable locals, transformed required values, wrapped or definitely cancelled forwarded tokens, helpers whose returned operation ambiguously depends on two context parameters, and helpers with three or more parameters remain quiet.

## [5.7.57] - 2026-08-10

### Fixed
- LC046 now reports repeated calls to a direct two-parameter local helper returning an EF task over a stable captured context when both call arguments and every direct EF use of either parameter are proven non-throwing. A definitely cancelled token forwarded to the EF operation remains quiet because it can prevent the task from starting. Two-parameter helpers whose context comes from a parameter, helpers with three or more parameters, helper-local or reassigned contexts, throwing argument evaluation, chains, branches, and multi-operation bodies remain outside the proof.

## [5.7.56] - 2026-08-10

### Fixed
- LC046 now reports repeated calls to a direct local helper with one parameter when the helper returns the task over a stable captured context, each call argument is proven non-throwing, and any use of the parameter is limited to non-throwing direct EF arguments. The same safety proof now prevents existing one-`DbContext`-parameter helper forms from reporting when property or factory call arguments, or a captured-context helper's use of that parameter, can fault before a task starts. Helper-local or reassigned captured contexts and potentially throwing argument evaluation remain quiet; multiple parameters, helper chains, and richer bodies remain outside the proof.

## [5.7.55] - 2026-08-10

### Fixed
- LC046 now reports repeated calls to a source-visible local function whose sole parameter is a `DbContext` and whose only body operation directly returns a recognised EF Core task over that parameter, when each call passes the same proven context. A stable context captured instead of the parameter continues to report. Distinct or reassigned context arguments, helper-local contexts, a single non-`DbContext` parameter, multiple parameters, helper chains, and richer bodies remain outside the direct parameter-binding proof.

## [5.7.54] - 2026-08-10

### Fixed
- LC046 now reports same-context overlaps hidden behind repeated calls to a parameterless local function whose only body operation directly returns a recognised EF Core task over a captured stable context. Parameterized helpers, helper chains, multi-operation bodies, and contexts created inside the helper remain quiet.

## [5.7.53] - 2026-08-10

### Fixed
- LC046 now reports repeated same-context EF tasks added through an `ICollection<T>` or `IList<T>` local when the local is proven to be a fresh empty framework `List<T>`. Interface parameters, interface-targeted collection expressions, and other unproven collection implementations remain quiet, so the broader source type does not weaken the runtime collection proof.

## [5.7.52] - 2026-08-09

### Added
- The collection-callee shape introduced in 5.7.51 joins the LC045 fixer-coverage contract, which its own rule required in that change. The fixer handles it correctly — a fix is offered, it compiles, and it clears the diagnostic — so nothing was hidden by the omission, but this is the second time the corpus has gone stale, and the contract now records both lapses. Nothing enforces the rule mechanically, so it is worth checking the corpus whenever a shape starts reporting.

## [5.7.51] - 2026-08-09

### Fixed
- LC045 now reports a navigation read inside a private method in the same file that is handed the materialized collection and only iterates it. `Print(orders)` where `private void Print(List<Order> orders) { foreach (var o in orders) ... }` was silenced, because passing the collection was an escape. This is the collection-passing counterpart to the closure form of 5.7.47 and the entity-passing form of 5.7.50. The callee's loop variable gets an iteration origin bound at the call, so every existing fact applies unchanged. Handing the collection on, indexing it, re-materializing it, or declaring the method anything other than private all keep the escape.

## [5.7.50] - 2026-08-09

### Fixed
- LC045 now reports a navigation read inside a private method in the same file that is handed the entity and only reads navigations on it. `private void Render(Order o) => Console.WriteLine(o.Customer.Name);` called from a loop over the collection was silenced, because passing the entity was an escape. This is the shape real code uses, where 5.7.48 covered only local functions. A private method cannot be overridden, so the body found is the body that runs, and requiring the same syntax tree keeps the semantic model free. Anything callable from outside the type, a callee that loads the navigation, and a callee that passes the entity on all keep the escape.
- This also closes a false negative in an existing case: `orders.ToDictionary(o => Key(o))` where `Key` reads a navigation was quiet because the helper call was an escape, and now reports.

## [5.7.49] - 2026-08-09

### Fixed
- LC045 now judges each call site of an entity-taking local function on its own. 5.7.48 required exactly one call site, on the reasoning that two callers may hand the callee different entities; binding the parameter per call makes that unnecessary, and more accurate. A helper shared between a loop over an `Include`d query and a loop over a bare one now reports once, attributed to the query that is actually missing the `Include`, where before it stayed silent for both.

## [5.7.48] - 2026-08-09

### Fixed
- LC045 now reports a navigation read inside a local function that is handed the entity and only reads navigations on it. `void Show(Order o) => Console.WriteLine(o.Customer.Name);` called from a loop over the collection was silenced, because passing the entity was treated as an escape. Such a callee cannot be the loading mechanism the read needs, so its parameter binds to the argument's origin and the read is proven where the caller's own read would be. Any other use of the parameter leaves the argument an escape — passing it on, assigning it, calling through it, and above all `db.Entry(o).Reference(...).Load()`, since a callee that loads before reading is correct code. Two call sites also keep the escape, because each may hand the callee a different entity.

## [5.7.47] - 2026-08-09

### Fixed
- LC045 now reports a navigation read inside a local function that only iterates the materialized collection. `void Print() { foreach (var o in orders) Console.WriteLine(o.Customer.Name); }` followed by `Print();` is the same loop written one level down, but capturing the collection was treated as an escape and silenced it. The callee's reads are now proven at the call site, where the collection's state is already known, and reported on the read itself — so an escape before the call, an `Include`, a fix-up and an explicit load all apply unchanged. The lift requires exactly one call site and a callee whose only use of the collection is iterating it; a callee that also hands the collection out, one invoked twice, one invoked after an escape, a delegate variable, and a callee taking the entity rather than the collection all keep today's behaviour.

## [5.7.46] - 2026-08-09

### Added
- A pinned specification for LC045's interprocedural gap, `MissingIncludeInterproceduralSpecTests`. Two `TestFutureGap_` cases record the shapes an implementation should make report — a local function closing over the collection, and one taking the entity — and five `TestDeliberate_` cases record the boundary it must not cross: a callee that explicitly loads, one invoked twice, one invoked after an escape, one over an already-included query, and a delegate variable. This mirrors 5.7.37, where pinning a gap with its control cases made the fix in 5.7.38 a matter of reading evidence rather than hunting for it. The design note gains the implementation shape found by reading the code: the callback machinery is the pattern to mirror, and the three moves it needs are an origin for the callee's loop variable, an event position separate from the diagnostic location, and suppression of the escape that would otherwise silence the lifted reads.

## [5.7.45] - 2026-08-09

### Added
- `docs/LC045_InterproceduralScope.md`, recording what closing LC045's largest remaining false-negative family — reads reached only through a callee — would require. It documents why the case is quiet today, the narrowest defensible slice, two structural constraints found by investigating the code rather than assumed (attribution can avoid the nested control-flow graph; reporting stays local only because LC045 registers per operation block), the open question that is the real work (which origin the access binds to), and the conditions and existing validation oracles any implementation should use. Nothing is implemented; this is a design record so the work starts from analysis rather than discovery.

## [5.7.44] - 2026-08-09

### Added
- Real-EF detection validation for LC045, recorded in `docs/analyzer-health.md`. The external corpus validation in 5.7.42 showed the rule is silent on correct EF code; this is its complement, checking that the rule actually fires against real Entity Framework Core types rather than only against the analyzer's own mocks. Nine shapes — query syntax, identity projection, collection alias, widened `IEnumerable<T>`, expression conditionals, null-conditional reads, plus the explicit-loading and `Include` cases that must stay quiet — were compiled against the real EF Core 10 packages and all nine behaved correctly. This settles a specific concern: the real `DbSet<T>` implements `IAsyncEnumerable<T>`, and modelling that in a test mock had made `Select` ambiguous and silently stopped query syntax reporting; the ambiguity was an artefact of the mock, not a property of real EF.

## [5.7.43] - 2026-08-09

### Changed
- LC045 rejects a non-materializer invocation by name before doing any symbol work. The materializer proofs resolved well-known symbols and compared containing types before ever looking at the method name, and that runs for every invocation in a file — `Console.WriteLine` included. Most files contain no EF code at all, so the cheapest possible rejection is now the common path. The name set is the union of what the three proofs accept, and mutation isolation confirms it is load-bearing: removing `ToHashSet` fails five tests, removing `ElementAt` fails three. Diagnostics are unchanged — a 160-location differential across every supported materializer form matches exactly.

## [5.7.42] - 2026-08-09

### Added
- External corpus validation for LC045, recorded in `docs/analyzer-health.md`. The rule was run against ten real Entity Framework Core projects from `dotnet/EntityFramework.Docs` — including the canonical eager/explicit/lazy loading guide, which exercises `Include`, `ThenInclude`, filtered includes, split queries, explicit loading and `AutoInclude` — building against the real EF Core 10 packages. Zero diagnostics across all ten, with a self-contained canary firing in every project so the clean result cannot be confused with an analyzer that never ran.

## [5.7.41] - 2026-08-09

### Added
- The LC045 fixer-coverage contract covers async shapes. `await foreach` over an `AsAsyncEnumerable()` bridge, the same with a conditional read, and the same with a nested `ThenInclude` path are now held to the contract that a fix is offered, clears the diagnostic, and emits. The `await foreach (var o in db.Orders)` shape, whose fix must restore the bridge, deliberately stays with its own test: modelling it needs a `DbSet` that is also an `IAsyncEnumerable`, and adding that to the shared mock makes `Select` ambiguous between the queryable and async query patterns, which silently stops unrelated shapes reporting.
- Sync and async paths were verified symmetric: `ToListAsync`, `await foreach`, and query syntax all report the ternary and `?.` reads that 5.7.38 fixed, and explicit loading silences them on both.

## [5.7.40] - 2026-08-09

### Added
- The LC045 fixer-coverage contract covers the shapes made reportable since it was introduced. Its corpus had gone stale for three releases: the widened-`IEnumerable<T>` source of 5.7.32/5.7.33 and the ternary, switch-expression, `?.` and `??` reads of 5.7.38 were reportable but never asked whether the fixer handled them — the same blind spot that let 5.7.28 ship a code fix producing uncompilable code. All seven added shapes pass, so no defect was hiding behind the omission, and the contract's own rule now says plainly that a release making a shape reportable adds it to the corpus in the same change.

## [5.7.39] - 2026-08-09

### Changed
- The LC045 non-EF perf guardrail added in 5.7.34 is sized to run in seconds rather than minutes. It used a 2,000-invocation corpus and took 124s on a CI runner against a 120s budget, so it flaked on an unrelated release commit — a guardrail that fails on a slow machine reports load, not a regression. A 500-invocation corpus still exercises the per-invocation decision it protects, with headroom.

## [5.7.38] - 2026-08-09

### Fixed
- LC045 now reports a navigation read on a loop variable inside an expression-level conditional. `var name = order.Id > 0 ? order.Customer.Name : "";` was silent, as were the switch-expression, `order.Customer?.Name` and `??` spellings, while the equivalent `if`/`else` statement reported and the same read on a single materialized entity reported — the gap 5.7.37 recorded. The loop variable's binding was attached to the block holding the body's earliest-starting operation, which for that shape is the merge block after the branches, so the read was visited with the origin unbound and one unbound visit makes the whole access uncertain. The binding is now attached to the block the body is entered through, which is what "bound on entry" means in control-flow terms.

## [5.7.37] - 2026-08-09

### Added
- An adversarial audit of LC045's reporting surface, with its one finding pinned. Fifteen shapes that must stay quiet — string and nested `Include`, `ThenInclude` chains, split query, projections, `IsLoaded` guards, owned types, `nameof`, explicit loading in its `Collection`/`LoadAsync` forms — were all confirmed silent, and fourteen shapes that must report were confirmed reported, including `List.ForEach`, indexer loops, string interpolation, property patterns, `GroupBy` keys and query-syntax `where`.
- The audit found one false-negative family, now recorded and pinned: a navigation read on a loop variable inside an **expression-level conditional** — a ternary, a switch expression, `?.` on the navigation, or `??` — is not reported, while the equivalent `if`/`else` statement is, and while the same read on a single materialized entity is. It is not branch conservatism: the ternary stays quiet even when both arms read the navigation. The fix belongs in the origin-flow prover's event-to-block mapping, so it is recorded with a reproduction rather than patched at the edges. No analyzer behaviour changes in this release.

## [5.7.36] - 2026-08-09

### Fixed
- LC045 no longer reports a navigation that EF's explicit loading has populated. `foreach (var o in orders) db.Entry(o).Reference(x => x.Customer).Load();` followed by a read of `o.Customer` is the documented explicit-loading pattern, and the rule's own description names explicit loading as a loading mechanism, but it was reported as a missing `Include`. A load is now recorded as the same fact a manual write records, so the relationship fix-up rules apply to it unchanged: a load that reaches every element speaks for the collection, while a conditional one, one over a filtered view, or one for a different navigation still reports. The `Collection`, string-named and `LoadAsync` forms are recognised too.
- A conditional relationship fix-up written as the loop body — `foreach (var o in orders) if (c) o.Customer = x;` — was credited to the whole collection and silenced later reads. The `if` *is* the loop body in that spelling, so walking up to the body accepted a write only some elements receive. A loop body that is not a block or a bare statement is no longer straight-line.

## [5.7.35] - 2026-08-09

### Changed
- LC045 answers "is this an element-preserving in-memory view?" once per operation instead of every time it is asked. The peeling loop, the result-collection test, the callback proof and the materialized-source recursion each asked independently, and every callback-bearing answer re-walked the lambda body to prove it effect-free. Counting the walks: an inline view did 1,800 for 200 loops, a three-operator chain 12,200. The verdict is now memoized weakly by operation, and invocations whose name is not a view operator are rejected before the cache is probed, so the common case — every `Console.WriteLine` and every materializer — stays a single set lookup. Lambda-body walks fall 56% on an inline view, 80% on a chained view and 67% on an alias, with diagnostics unchanged.

## [5.7.34] - 2026-08-09

### Changed
- LC045 resolves the well-known symbols it compares against once per compilation instead of at each comparison. They were looked up with `GetTypeByMetadataName` per operation, so every invocation in a file — `Console.WriteLine` included — paid several metadata name lookups before being rejected, which is the cost paid by files containing no EF code at all. 27 call sites now read from a cache keyed weakly by `Compilation`, so the entry dies with it in an IDE that produces a new compilation on nearly every keystroke. Interleaved A/B measurement over three rounds: the cached build was faster in five of six paired runs, by 14% on an invocation-heavy corpus and 4% on a LINQ-heavy one. Diagnostics are unchanged — a 122-location differential against 5.7.33 matches exactly.

## [5.7.33] - 2026-08-08

### Fixed
- LC045 now reports a `foreach` directly over a query widened to `IEnumerable<T>`. `IEnumerable<Order> source = db.Orders; foreach (var o in source)` runs the query exactly as iterating `db.Orders` does, and the same loop over `source.ToList()` was already reported, so the direct form staying quiet was an inconsistency rather than a deliberate limit. The declared type no longer decides it: the chain proof resolves the local and still has to reach a DbSet root, so a plain `List<T>`, a LINQ-to-objects query, and a reassigned or conditionally bound local all stay quiet. The code fix added in 5.7.32 already covers the shape, so these findings are actionable rather than diagnostic-only.

## [5.7.32] - 2026-08-08

### Added
- The LC045 code fix now handles a query widened to `IEnumerable<T>`. `IEnumerable<Order> source = db.Orders;` was deliberately diagnostic-only, because `Include` is declared on `IQueryable<T>` and cannot go where the widened local is consumed. It can go where the local was given the query, so the fix now lands there: `IEnumerable<Order> source = db.Orders.Include(x => x.Customer);`, which still converts to the declared type because `Include` returns an `IIncludableQueryable<T, P>`. The local must be declared with an initializer that is itself queryable and never reassigned.

## [5.7.31] - 2026-08-08

### Added
- A fixer-coverage contract test for LC045: for every shape the analyzer reports, a fix must be offered, applying it must clear the diagnostic, and the fixed document must **emit**. This is the guard whose absence let 5.7.28 ship a code fix that produced uncompilable code — widening what the analyzer reported silently widened what the fixer had to handle, and no test asked the fixer about the new shapes. The corpus covers 25 shapes, and the test is verified against the 5.7.28 defect: reintroducing it fails three cases.

## [5.7.30] - 2026-08-08

### Fixed
- The LC045 code fix no longer emits code that does not compile for LINQ query syntax. Because query syntax lowers its trailing `select o` to an identity projection, the query source the analyzer reports is a node inside the query expression, and the fix wrapped it — producing `select o.Include(x => x.Customer)`, where the range variable is an entity rather than a queryable (CS0411). Every query-syntax diagnostic was affected, from the moment 5.7.28 began reporting them. The fix now goes on the expression the query draws from: `from o in db.Orders` becomes `from o in db.Orders.Include(x => x.Customer)`, and an existing chain is extended in place. A query with a continuation, or with a clause other than `where`/`orderby`, offers no fix rather than guessing.

## [5.7.29] - 2026-08-08

### Fixed
- LC045 now reads through a local that names the materialized collection. `var active = orders.Where(o => o.Active);` followed by a loop, an element extraction, or a callback over `active` was silent, because the proof was held against one local and an assignment to a second was not tracked — so hoisting a view into a variable, which is how the same read is ordinarily written, hid it. A local assigned exactly once from the collection, from an element-preserving view or copy of it, or from another such alias now stands in for the collection. A reassigned or conditionally bound local still does not.
- LC045 no longer reports a read whose entities escaped through such an alias. Handing `active` to a helper that could load the navigation now discards the proof exactly as handing out the collection itself does; 5.7.28 reported here because the alias was not understood to be the collection.

## [5.7.28] - 2026-08-08

### Fixed
- LC045 now sees through an identity projection `Select(x => x)`, which is what LINQ query syntax lowers a trailing `select x` to. `from o in db.Orders where o.Id > 0 select o` was invisible to the rule — every query-comprehension form was, because the lowered projection bailed the chain proof — so a missing `Include` written in query syntax went unreported. The same proof covers the in-memory view form (`from x in orders ... select x`) and the query-comprehension wrapper is peeled so both spellings share one walk. The selector must be an inline single-parameter lambda whose body is that same parameter and whose return type is the parameter's own type: an upcast, a rewrapping call, a method group, and the indexed `(x, i)` overload all remain real projections and stay out of scope.

## [5.7.27] - 2026-08-08

### Fixed
- LC045 now recognises `AutoInclude()` applied through `modelBuilder.ApplyConfiguration(new TConfiguration())`. A navigation configured as auto-included inside an `IEntityTypeConfiguration<TEntity>.Configure` implementation is loaded by EF on every query, but only a settings chain written directly in `OnModelCreating` counted as proof, so the read was reported as a missing `Include`. The same proof now follows an unconditional `ApplyConfiguration` into the source-visible `Configure` method and applies its top-level `builder.Navigation(...).AutoInclude()` settings in execution order. A query-level `IgnoreAutoIncludes()`, a later disablement, a different navigation, and conditional or runtime configuration each still report.

## [5.7.26] - 2026-08-08

### Fixed
- LC045's manual fix-up handling now covers reads inside a callback. `orders.Sum(o => o.Customer.Id)` after a loop that wrote `Customer` on every element was the one shape 5.7.25 left reporting, because a callback body is analysed in its own control-flow graph which the collection-level write fact never reaches. The outer walk is now asked what the collection has been given by the time the call runs, and the callback's reads are filtered against that answer. A callback reading a different navigation, or following a merely conditional fix-up, still reports.

## [5.7.25] - 2026-08-08

### Fixed
- LC045 no longer reports manual relationship fix-up. A loop over the whole materialized collection that unconditionally writes a navigation on every element leaves no element unwritten, so a later read of that navigation — in a second loop, through an indexer, or on a nested path beneath it — is no longer flagged. The write is credited to the collection rather than to the loop variable, which is what lets it survive a fresh iteration binding. Three requirements keep it sound and each is pinned by its own test: the loop must iterate the collection itself rather than a filtered view, nothing between the loop body and the write may skip it, and a later escape or reassignment of the collection discards the fact. A read inside a callback body still reports, because a callback is analysed in its own control-flow graph which the collection-level fact does not reach.

## [5.7.24] - 2026-08-08

### Fixed
- LC045 now follows an indexer into a copy or view of the materialized collection. `orders.ToList()[0].Customer` was the one spelling 5.7.23 left uncovered, because the indexed-access pre-pass matched an indexer whose receiver was a local reference. It now walks an element-preserving view or copy chain, which must end at the result local — so a query materializer, whose receiver is a `DbSet`, still cannot match.

## [5.7.23] - 2026-08-08

### Fixed
- LC045 now sees through a copy of the materialized collection, completing the copy handling that 5.7.22 added for navigation collections. `foreach (var order in orders.ToList())` and the `ToArray`, extractor and aggregate forms hold the very same entity instances the query produced, but the copy hid every read behind it. The query materializer is itself a `ToList`, so a copy is accepted only where the source is already proven to be the materialized collection — the materializer's own source is a `DbSet`, which can never satisfy that, and an inline `foreach (var o in db.Orders.ToList())` keeps reporting exactly once.

## [5.7.22] - 2026-08-08

### Fixed
- LC045 now sees through a copy of a navigation collection. `foreach (var item in order.Items.ToList())` — the ordinary way to avoid mutating a child collection while enumerating it — holds the very same entity instances, but the copy hid every nested read behind it, as did `order.Items.ToArray()`, `order.Items.ToList()[0]` and `order.Items.ToList().Sum(i => i.Product.Id)`. The copy proof is reached only while resolving something rooted at a navigation property of a tracked entity, so it cannot see a query materializer such as `db.Orders.ToList()`, whose receiver is a `DbSet` rather than a navigation. `List<T>.ToArray()` binds to the instance method rather than to `Enumerable`, and is recognised explicitly.

## [5.7.21] - 2026-08-08

### Fixed
- LC045 now follows indexing into a navigation collection. `order.Items[0].Product` yields one of the instances that collection holds, exactly like `order.Items.ElementAt(0)` which 5.7.20 already followed, but the idiomatic indexer spelling — inline or into a local — was silent.

## [5.7.20] - 2026-08-08

### Fixed
- LC045 now follows element extraction out of a navigation collection. `var item = order.Items.First(i => i.Id > 0);` yields an instance that collection holds, so reading a navigation on it is the same nested read as the `foreach` over `order.Items`, but every extractor spelling was silent — including through a view, `order.Items.Where(...).First()`. Two proofs were needed: the extracted expression resolves to a navigation origin derived from the receiver, and handing the collection to an `Enumerable` extractor or an element-preserving view stops counting as an escape of that navigation. Passing the collection to your own helper is still a real escape, because the helper may load it.

## [5.7.19] - 2026-08-08

### Fixed
- LC045 now reads inline callbacks over a navigation collection. `order.Items.Sum(i => i.Product.Price)` invokes its callback once per item, so a navigation read inside one is a per-item read — an N+1 hidden inside an aggregate — but only a `foreach` over `order.Items` was followed. The `Where`/`Any`/`All`/`Count`/`Sum`/`Average`/`Min`/`Max`/`First`/`Single`/`Last`/`MinBy`/`MaxBy`/`ToDictionary`/`ToLookup`/`GroupBy`/`OrderBy` forms are covered. The callback parameter binds to a navigation origin derived from the receiver's own origin, so an escape of the parent entity makes those nested reads uncertain as well, and the callback must be an inline effect-free lambda.

## [5.7.18] - 2026-08-08

### Fixed
- LC045 now sees through an element-preserving view of a navigation collection. `foreach (var item in order.Items.Where(i => i.Active))` — and the `OrderBy`/`OrderByDescending`/`ThenBy`/`Skip`/`Take`/`Distinct`/`AsEnumerable` forms, chained in any order — iterates the very instances `order.Items` holds, but only a direct `order.Items` reference was recognised, so the nested missing `Include` went unreported. The operator set and its effect-free inline callback requirement are shared with the collection-level view proof, so `Select`, custom extensions and effectful predicates remain boundaries.

## [5.7.17] - 2026-08-08

### Fixed
- LC045 now reads the grouping callbacks over a materialized collection. `orders.ToDictionary(o => o.Customer.Name)` and the `ToLookup`/`GroupBy`/`SelectMany`/`DistinctBy` forms each invoke their callback once per element, so a navigation read inside one is a per-element read that went unreported. Unlike the aggregates, these keep the entities in their result — a dictionary, a lookup, groupings, a flattened sequence — so the call still counts as an escape and a later read of a different navigation stays quiet, whatever the callback returns.

## [5.7.16] - 2026-08-08

### Changed
- LC045's code fix extends an existing `Include` instead of restating its path. A nested finding on a query that already had `Include(o => o.Customer)` produced `.Include(o => o.Customer).Include(x => x.Customer).ThenInclude(x => x.Address)` — valid, but redundant code the user had to clean up by hand. The fix now appends `.ThenInclude(x => x.Address)` to the existing chain, choosing the longest matching prefix and leaving later operators in place. String `Include` overloads return `IQueryable` rather than `IIncludableQueryable`, so nothing can be appended to them and the query source is wrapped as before.

## [5.7.15] - 2026-08-08

### Fixed
- LC045 now follows element extraction beyond the bare overloads. `orders.First(o => o.Id == id)`, the `FirstOrDefault`/`Single`/`SingleOrDefault`/`Last`/`LastOrDefault` filtered forms, `MinBy`/`MaxBy`, and extraction from an element-preserving view such as `orders.Where(...).First()` or `orders.OrderBy(...).First()` all return one of the instances the query materialized, but only the no-argument overloads over the collection itself were followed, so reading a navigation on the extracted entity went unreported. The extraction predicate and key selector are themselves per-element callbacks, so a navigation read inside one now reports too. The default-value overloads stay excluded: their default can be an entity the query never produced. Method-group and effectful callbacks remain boundaries.

## [5.7.14] - 2026-08-08

### Fixed
- LC045 now reads aggregate and partition callbacks over a materialized collection. `orders.Sum(o => o.Customer.Rating)`, `orders.Count(o => o.Customer.Name != null)`, and the `LongCount`/`Average`/`Min`/`Max`/`SkipWhile`/`TakeWhile` forms each invoke their callback once per element, so a navigation read inside one is a per-element read — an N+1 hidden inside an aggregate with lazy-loading proxies, or an aggregate computed over nulls without one. Only `Where`, `Select`, `Any`, `All`, the ordering key selectors and `List<T>.ForEach` were followed before. `SkipWhile` and `TakeWhile` also join the element-preserving views, so iterating their result carries the collection's origin. `Select`, `Min` and `Max` hand their callback's result back to the caller, so an entity-returning callback reports its own read but stays an escape for later ones, and a method-group callback remains a boundary.

## [5.7.13] - 2026-08-08

### Changed
- LC045 no longer walks the whole control-flow graph to decide a single navigation access. The origin-flow probe reaches its verdict only where the analysed access lives, so blocks from which that access is unreachable can never influence it — yet every one of them was queued with its own state set. The probe now walks only the blocks that can reach the access, halving the block visits it performs (410,240 to 205,760 on a 320-materializer method, and ~2x at every size measured). Diagnostics are unchanged.

## [5.7.12] - 2026-08-08

### Fixed
- LC045 now reads ordering key selectors over a materialized collection. `orders.OrderBy(o => o.Customer.Name)` reads the navigation once per element exactly like a `Where` predicate does — with lazy-loading proxies that is an N+1 hidden inside a sort, and without one the whole list sorts by a null — but only predicate and projection callbacks were followed. `OrderBy`, `OrderByDescending`, `ThenBy` and `ThenByDescending` now use the same inline-callback provenance, with the same requirement that the materialized collection origin is proven active at the call.

## [5.7.11] - 2026-08-08

### Fixed
- LC045 now follows a materialized collection through an element-preserving in-memory view. `foreach (var o in orders.Where(o => o.IsActive))` — and the same loop over `OrderBy`/`OrderByDescending`/`ThenBy`/`ThenByDescending`, `Skip`, `Take`, `Distinct`, `Reverse`, `AsEnumerable`, chained in any order — iterates the very entity instances the query produced, but only a direct loop over the collection local was recognized, so the missing `Include` went unreported. The view must be an exact `System.Linq.Enumerable` operator, and callback-taking operators still require an inline effect-free lambda: a predicate that hands the entity to a helper could have loaded the navigation itself. `Select`, custom extensions, and instance methods such as `List<T>.Reverse()` remain boundaries.

## [5.7.10] - 2026-08-08

### Fixed
- LC045 now analyses `await foreach` over an EF Core query. The async spelling materializes the same entities one row at a time, so a navigation the query never asked for has exactly the same failure modes, but the loop was skipped outright and the missing `Include` went unreported. Both EF stream shapes are covered: the exact `AsAsyncEnumerable()` bridge and a source that is still statically `IQueryable<T>` (a `DbSet<T>` is directly awaitable). An arbitrary `IAsyncEnumerable<T>` is not a proven EF stream and stays quiet.
- LC045's code fix restores the async bridge when it wraps the source of an `await foreach`: `Include` alone leaves an `IQueryable<T>` that is no longer an `IAsyncEnumerable<T>`, so the loop would not compile (CS8415). The fix now emits `db.Set.Include(x => x.Nav).AsAsyncEnumerable()`, and withholds itself entirely when the compilation has no `AsAsyncEnumerable` to bridge with.

## [5.7.9] - 2026-08-08

### Changed
- LC045 derives its origin-aware flow analysis once per method instead of once per materializer. The per-materializer walk re-derived the same executable-root partition and re-scanned the whole control-flow graph for every mapped event, so a method holding many materialized queries paid for the whole method on each one. The executable-root partition and a span-indexed block lookup are now cached per compilation. On a 320-materializer method the analyzer examines 1,035,521 operations instead of 10,036,480 — a 9.7x reduction — and no diagnostic changes.

## [5.7.8] - 2026-08-07

### Fixed
- LC008's code fix is withheld when inserting the `await` would leave a ref struct such as `Span<T>` live across the suspension point. The rewrite compiled under binding but failed the build with CS4007, which the async rewriter only raises during emit.
- LC030 no longer treats the defining half of a partial property as backing storage, so a computed partial property is no longer reported as stored `DbContext` state.
- LC032, LC043 and LC045 report diagnostics on a node outside the operation that triggers analysis. They now register per operation block, so Roslyn classifies those reports as local rather than compilation-level. Diagnostic locations are unchanged; live IDE analysis and the code fixes behave reliably.

### Changed
- The analyzer test harness hosts Roslyn 4.14 instead of 4.3, so test sources use the language version consumers compile with. The pin capped test code at C# 11 and hid the LC008 and LC030 defects above.


## [5.7.7] - 2026-08-01

### Fixed
- LC045 now sees through `Reverse()`. It only changes ordering and leaves the materialized entity shape unchanged, but LC045 treated it as an unknown operator and stopped analysing the query, so a missing `Include` went unreported. This was the last operator on which LC045's shape-preserving set disagreed with the equivalent set used by the bulk-delete rule.

## [5.7.6] - 2026-08-01

### Fixed
- LC045 now sees through `AsSplitQuery()` and `AsSingleQuery()`. Both only choose how EF Core emits SQL and leave the materialized entity shape unchanged, but LC045 treated them as unknown operators and stopped analysing the query, so a missing `Include` went unreported. This mattered because `AsSplitQuery()` is the standard remedy for the cartesian explosion this package's own query-shape rule flags, so following that advice silently disabled LC045 on the same query.

## [5.7.5] - 2026-08-01

### Fixed
- LC046 no longer reports operations outside loops whose required arguments provably make them fault before they start. A literal null or blank raw-SQL string, a null `FindAsync` key array, a null required query sequence or callable, a null raw-SQL parameter collection, and a definitely-cancelled token all mean the EF call never begins work, so two such calls cannot overlap. The same proof runs when query construction itself provably faults, such as `FromSqlRaw("")` followed by a terminal.
- LC046 reports `DbContext.Set<TEntity>(name)` operations again when the name comes from a parameter, field, or call. 5.7.4 required the name to be *provably* non-blank on every path, which silently dropped genuine concurrency diagnostics for the common case of a name the analyzer cannot evaluate. Outside loops LC046 now suppresses only on proof that an argument is invalid, never on absence of proof that it is valid. The loop gate keeps the stricter requirement, which it needs to prove an operation starts on every iteration.

## [5.7.4] - 2026-08-01

### Fixed
- LC046 now applies the `DbContext.Set<TEntity>(name)` non-blank-name proof at context-origin resolution as well as inside loops. Two operations rooted at a set name that cannot be proven non-blank are no longer reported as concurrent, because EF Core rejects a null or whitespace name before constructing a query, so neither operation starts. A proven non-blank name still reports.

## [5.7.3] - 2026-08-01

### Fixed
- LC046 now detects direct or safely identity/reference-converted EF Core async tasks accumulated through direct or null-conditional `Add` on a proven non-null, single-assignment, unescaped framework `List<T>` local created with an empty parameterless construction or empty collection expression, either at declaration or by one later assignment, as the sole statement of a synchronous, non-deconstructing `foreach` over a direct inline array with at least two compile-time-constant elements and an identity iteration-variable conversion, closing the loop-built task-list false negative while keeping singleton, asynchronous, deconstructing, throwing-source, and user-defined source or iteration-variable conversion loops, per-iteration contexts, sequential awaits, throwing or unstable receivers, evaluated or non-empty accumulator construction, nullable or constructor-invalidated stored query members and nullable query aliases, retained anonymous or local-function closure escapes, escaped or previously referenced accumulators, loop setup or direct, multiply aliased, captured, and otherwise potentially throwing task arguments or query receivers, invalid query-construction arguments including null required sequence, callable or nullable instance method-group receiver, string, formattable-string, key-array, raw-SQL parameter collection, possibly-empty raw-SQL interpolation, or blank SQL inputs, empty `FindAsync` key arrays or arrays containing an unproven/null key, definitely-cancelled tokens, potentially throwing explicit casts including argument conversions, user-defined task conversions, and custom `Add`-shaped APIs quiet; locally bound local-function or anonymous-function captures are evaluated at reachable direct or delegate invocation positions so a drain invoked only after the loop does not hide the overlap. Metadata-backed EF Core `DbContext.Database` receivers retain relational-command diagnostics, while context parameters must have genuine nullable-flow non-null proof rather than nullable-oblivious annotations or null suppression alone; redundant suppression after a proven null-exit guard retains the diagnostic only when no intervening write invalidates the guard, and overloaded equality is not accepted as null proof.
- LC046 no longer reports a loop-built task list whose EF query root is a named `DbContext.Set<TEntity>(name)` unless the name is *provably* non-blank, because EF Core rejects a null or whitespace name before any query is constructed, so the awaited operations cannot overlap. A name the analyzer cannot prove non-blank is treated conservatively and stays quiet; a proven non-blank name still reports.
- LC046 now reports a loop-built task list whose EF terminal is passed `CancellationToken.None`. Reading a readonly static of a core-library struct cannot throw, so it no longer makes argument evaluation unprovable. A definitely-cancelled token still suppresses the diagnostic, as does any token expression whose evaluation cannot be proven non-throwing.

## [5.7.2] - 2026-07-29

### Fixed
- LC046 follow-up hardening keeps a concurrent-operation diagnostic when a direct or stored `Task.WhenAny` allocated inside a compatible continuing handler's `try` can fail, when a potentially overflowing checked built-in conversion, user-defined conversion/operator, custom event accessor assignment, possibly-null field-like event receiver, or possibly-null instance-field receiver can throw before that await, when a source-defined replacement-exception constructor can fail before a direct `throw`, or when a terminal-looking opposite branch can reach a compatible continuing outer catch through a prefix statement, return expression, explicit `throw` operand, or custom event accessor. It now keeps overflow-safe checked conversions, field-like events with known receivers, null-conditional field reads, and known non-null field receivers quiet, while routing possible field/event receiver faults only to compatible `NullReferenceException` handlers. A terminal opposite branch remains terminal when a prefix fault has no handler path to the later operation. Terminal nested catches now intercept potential user-code conversion/operator failures, and metadata `Task.FromResult` is routed only as an `OutOfMemoryException` allocation failure so mismatched handlers stay quiet. A stored `Task.WhenAny` created before the `try` remains quiet.

- `LC046` now treats an awaited `Task.WhenAny` over either a direct one-element C# collection expression or a single-assignment, one-element `Task[]` whose direct element is the tracked EF task as completing that task, including array-initializer or collection-expression syntax, separately assigned arrays, stored combinator results, exact framework task wrappers, and mixed read-only `WhenAll`/`WhenAny` uses. Array-backed `IEnumerable<Task>` collection expressions retain their `OutOfMemoryException` allocation route, while span-backed singleton shapes preserve direct completion proof. Collection-expression elements participate in non-null `WhenAll` proof and preserve the exact `ArgumentException` path for a known null element, and completion can be established collectively when one branch awaits the original task and another passes an exact `Task.FromResult` wrapper to an unknown consumer. A wrapped-task escape suppresses only when its assignment definitely reaches that consumer, and an opposite nested-`try` branch remains reaching when a return expression or its `finally` can throw to an outer continuing handler. User-defined task-sequence conversions and custom replacement-exception constructors remain conservative. Allocation or wrapper-construction failures that reach a continuing handler remain diagnostic, including through nonconstant filtered catches, nested catch/rethrow routing, and nested `finally` exception replacement, while exact stored framework replacement exceptions and always-throwing `finally` blocks that cannot reach the handler do not invent an overlap; multi-element, mutated including non-lexical control flow, aliased, captured, unawaited, or reassigned shapes remain conservative.

- Final LC046 review hardening preserves completion-bypass diagnostics for direct span-backed `Task.WhenAny([task])` result allocation and exact built-in failure paths: explicit reference/unboxing casts, checked arithmetic and increments, and integral division/remainder. It unwraps parentheses, null-forgiveness, and non-user-defined base casts around singleton span elements, while safe implicit reference/widening numeric conversions and runtime `byte`, `ushort`, or `char` array lengths no longer create false bypasses. Exact exception routing keeps mismatched handlers quiet.

## [5.7.1] - 2026-07-26

### Changed
- Improved NuGet and GitHub discoverability: keyword-rich package Title, Description, and PackageTags for EF Core LINQ performance (N+1, client-side evaluation, AsNoTracking, DbContext, query performance); conversion-funnel README with product-flow visuals and absolute HTTPS image URLs; packs `assets/` for NuGet README rendering; adds discoverability metadata tests and `scripts/verify-packages.sh`. Diagnostic IDs and severities are unchanged.

## [5.7.0] - 2026-07-22

### Added
- `LC046` detects overlapping EF Core async queries, saves, finds, loads, set-based commands, and relational raw commands that are proven to share one `DbContext`, including direct task overlap and `Task.WhenAll(Enumerable.Select(...))` fan-out, while keeping sequential awaits, separate or per-item contexts, branch-exclusive flow, escaped or reassigned state, repository queries, and custom lookalikes quiet.

## [5.6.47] - 2026-07-17

### Fixed
- `LC044` now follows nested property and indexed-receiver chains back to an entity materialized by `AsNoTracking()`, so silently lost graph mutations such as `user.Address.City = value` report before same-context `SaveChanges()` just like direct writes, while source-visible `[NotMapped]` members and unconfigured field-only paths remain excluded. Constant indexer keys use collision-free encodings, so a `null` key remains distinct from the literal `"<null>"`. Persistence, detach, and earlier-save proof is evaluated independently per member path and must hold on every mutation-to-save path, including `foreach`, complementary and nested exhaustive `if`/`else`, guaranteed nested blocks and `do` bodies, `try`/`catch`/`finally`, branch-transfer, and mandatory-first-iteration flow without bypassing transfers. `Update`/`UpdateRange` traverse and persist the targeted graph, while explicit Modified/Added/Detached state affects only the exact entity passed to `Entry`; `Attach`/`AttachRange` suppress only when guaranteed before mutation, and range calls inspect every entity argument. Exception analysis preserves exact and open type channels through ordered narrow/base catches, filters, bare or catch-variable rethrows, and typed replacements, including catch-only persistence followed by a compatible rethrow and nested replacement throws that make saving unreachable. Exact and implicit try-to-catch transfers remain diagnostic, including an optional catch-only pre-reattach, an alternate mutation-reaching handler without matching tracking, a compatible terminal throw-operand constructor/factory, a potentially-null terminal throw operand whose `NullReferenceException` reaches another fall-through handler, user-defined `System.*` exception constructor, nested metadata-construction failure, non-constant static-field type-initializer failure, or a pre- or post-mutation persistence call that can itself throw before tracking, unhandled nested throws, throwing condition or covered-branch evaluations, nullable instance-field reads, and property/indexer getters that can bypass persistence; terminal operand field/array failures are routed only to compatible ordered catches, compile-time constants do not invent type-initializer paths, mutually exclusive sibling operations and detach/tracker-clear invalidations do not contaminate the mutation path, while terminating handlers, nested handlers that consume an implicit transfer and resume before persistence, normal/catch paths that collectively guarantee completed tracking, catch paths that guarantee persistence, and foreach mutation paths remain quiet.

## [5.6.46] - 2026-07-16

### Fixed
- `LC034` no longer offers the `ExecuteSql`/`ExecuteSqlAsync` rewrite when an interpolated hole occupies a structural SQL position, lies inside a bracketed, double-quoted, or backtick-delimited identifier or PostgreSQL dollar-quoted literal, follows a provider-style backslash-escaped quote, is formatted or aligned, is adjacent to another hole, uses `char`, a custom, generic, enum, or framework-type lookalike value, or belongs to provider-commented, batched, or multi-statement SQL, including separator-free non-DML statements. Quote tracking now ignores apostrophes inside delimited identifiers, complete direct scalar `INSERT ... VALUES (...)` rows (including multiple rows) are recognised without treating table, column, or SQL-expression holes as values, and FixAll handles mixed synchronous/asynchronous calls; automatic fixes remain limited to proven core-library scalar values in unambiguous `UPDATE`/`DELETE`/`INSERT` value positions while the security diagnostic stays available for manual allow-listing or redesign.

## [5.6.45] - 2026-07-16

### Fixed
- `LC045` now honours exact top-level `OnModelCreating` configuration that marks the queried entity's navigation with EF Core `AutoInclude()`, including constructed generic contexts, while keeping `IgnoreAutoIncludes()`, fluent, explicit, conditional, or runtime-valued disablement, early-exit or deferred configuration, later unproven model-configuration boundaries, hidden override slots, shadowed methods, and different context/navigation paths diagnostic.

## [5.6.44] - 2026-07-14

### Fixed
- `LC045` now resolves exact static/named Queryable and EF query sources, preserves `AsQueryable`, `IgnoreAutoIncludes`, and `FromSql*` paths, detects supported `ToHashSet*` and query-root `ElementAt*` overloads, and analyses direct property subpatterns plus exact inline materialized-collection callbacks while their source generation remains active. Framework-namespace lookalikes, effectful callback chains, entity-returning projections, multi-source operators, temporal APIs, `Find*`, async streams, and repository-query roots remain conservative boundaries.
- `LC045` now follows materialized entities through intra-procedural control flow, preserving missing-`Include` diagnostics that occur before a later escape or reassignment and allowing navigation writes to satisfy later reads only for the same entity origin when the write occurs on every path to the read.
- `LC045` now follows synchronous `foreach` over inline collection materializers and proven DbSet/IQueryable roots, carries nested collection prefixes such as `Items.Product`, and recognises exact framework element extraction from materialized collections. Its fixer now anchors the exact query source for both materializer and direct-loop diagnostics while preserving widened-`IEnumerable` diagnostic-only behaviour.

## [5.6.43] - 2026-07-08

### Fixed
- `LC010` now reports `SaveChanges` and `SaveChangesAsync` calls hidden behind local delegate variables, aliases, compound or self-combining delegate subscriptions, conditional delegate initializers or invocation, delegate call chains, setup helpers including nested live helper calls and wrapper setup helpers, local invoker callback helpers, loop-carried assignments, or method groups when the delegate is invoked inside a loop, including loop-variant branch-exiting or opposite-branch delegate paths, assignments after invocation inside loop-called wrapper delegates, local functions, or callback helpers, and conditionally assigned delegates that can carry a loop-local context into later iterations, while preserving fresh loop-local contexts, fresh contexts passed directly or through wrapper delegate parameters unless those parameters are reassigned on a path that can reach the save or forwarding call, delegate removals without clearing duplicate subscriptions, branch-exclusive or branch-exiting delegate paths with stable guards, branch-exclusive conditional initializer arms with stable guards, negated-guard delegate paths, called-helper delegate overwrites, return-exiting retries, retry-only loops, switch-local retry breaks, and same-path reassignment boundaries.

## [5.6.42] - 2026-07-08

### Fixed
- `LC030` now resolves concrete singleton implementations returned directly from `AddSingleton<TService>(..., provider => new Implementation(...))` factories, tightens DI-call recognition to real `IServiceCollection` extension methods, and reports multiple stored `DbContext` diagnostics in deterministic source order.

## [5.6.41] - 2026-07-08

### Fixed
- `LC006` now fixes static `EntityFrameworkQueryableExtensions.Include(...)` chains by inserting `AsSplitQuery()` on the real query source argument instead of rewriting the extension type name and producing invalid code.

## [5.6.40] - 2026-07-08

### Fixed
- `LC045` now treats `DbContext.Set<TEntity>()` as a query root when detecting missing includes, including hoisted query locals and entity types without a matching `DbSet` property, and its fixer inserts `.Include(...)` before materialization on those sources.

## [5.6.39] - 2026-07-05

### Fixed
- `LC009` now treats nested member-state writes rooted in a materialized entity, such as `user.Profile.DisplayName = name`, as write paths, so it no longer suggests `AsNoTracking()` when a helper later commits that tracked graph mutation.
- `LC017` now withholds its anonymous-projection fixer when downstream usage includes cast, interface, or conversion-based entity property access such as `((IHasName)e).Name` or `((IHasName)e)?.Name`, preventing partial projections that leave code depending on the original entity shape.
- `LC041` now offers its scalar-projection fixer for non-key chained materializers such as `users.Where(x => x.IsActive).First()` and withholds the fixer for hoisted terminal predicates such as `users.First(active)`, preventing non-compiling rewrites that leave an entity predicate on a scalar projection.
- `LC030` no longer reports computed `DbContext` properties on proven long-lived types when the getter directly creates a fresh context through `IDbContextFactory<TContext>.CreateDbContext()` or `new TContext()`, while stored auto-properties, initialized get-only properties, and root-service-provider lookups still report.
- `LC011` now treats `ApplyConfigurationsFromAssembly(System.Reflection.Assembly.GetExecutingAssembly())`, `global::System.Reflection.Assembly.GetExecutingAssembly()`, `using Assembly = System.Reflection.Assembly`, and local or inherited immutable member aliases of that current assembly like `typeof(LocalType).Assembly`, so visible `IEntityTypeConfiguration<TEntity>` key configuration no longer produces missing-key false positives while shadowed, non-System aliased, or mutable `Assembly` identifiers stay conservative.
- `LC039` now treats different switch-expression arms as mutually exclusive save paths, so repeated `SaveChanges()` calls in separate arms no longer report as if both could run in one invocation.
- `LC013` now treats arbitrary project extension methods as query-origin boundaries, so helpers that materialize and return `IQueryable<T>` no longer receive disposed-context warnings while known LINQ/EF deferred query chains still report.
- `LC030` now reports static `DbContext` fields and properties on proven long-lived types such as hosted/background services, while still requiring long-lived-type evidence before flagging static storage.
- `LC001` now reports local helper calls inside nested query lambdas when the helper depends on an outer query range variable, and it withholds the `AsEnumerable()` fixer for nested correlated subqueries where converting only the inner query boundary would be misleading.
- `LC018` no longer offers its safe-API fixer when an interpolation hole is in a SQL identifier position such as `FROM {tableName}`, preventing rewrites that would parameterize SQL structure instead of preserving a manually reviewed raw-SQL fragment.
- `LC006` now treats reference-only prefixes before collection includes as row-preserving, so sibling collections such as `Address.Orders` and `Profile.Tags` report as a cartesian-explosion risk instead of being split into separate parent groups.
- `LC007` now reports EF query execution used as the source of a nested `foreach` when that inner loop is inside an outer loop, so per-outer-iteration materialization no longer slips past the nearest-loop check.
- `LC040` now treats `DbContext.Set<TEntity>()` as tracked query evidence when comparing mixed tracking modes, so methods that combine tracked `Set<TEntity>()` materialization with no-tracking queries on the same context report consistently.
- `LC031` now treats `ToLookup()` as a collection materializer, so unbounded EF queries that fully group rows client-side are reported like `ToList()`, `ToArray()`, `ToDictionary()`, and `ToHashSet()`.
- `LC024` now analyzes `Queryable.GroupBy(..., (key, group) => ...)` result selectors, so non-translatable grouped projections such as `group.ToList()` report even when they are written without a separate `.Select(...)` call.
- `LC025` now treats EF Core `AsNoTrackingWithIdentityResolution()` as a no-tracking query source, so entities materialized with identity resolution still report when passed back to `Update`/`Remove` or explicit modified/deleted `Entry.State` writes, and it withholds the fixer when a branch-conditional no-tracking reassignment would only remove one of multiple no-tracking origins.
- `LC010` now treats a `DbContext` declared inside the loop body as a fresh per-iteration unit of work, so those saves stay quiet instead of reporting an N+1 write or offering a move fix that would reference the context out of scope.
- `LC036` now reports `DbContext` captures in `Parallel.For(...)`, `Parallel.Invoke(...)`, and delegate-wrapped callbacks, matching the existing threading guards while keeping callbacks that create their own context quiet.
- `LC007` now reports terminal execution after a deferred `AsEnumerable()` boundary when the upstream query is provably EF-backed, while keeping LINQ-to-Objects `AsEnumerable()` aggregates quiet.
- `LC044` no longer reports AsNoTracking silent-write diagnostics when the entity is re-attached on a guaranteed path before the mutation; conditional pre-attach branches, explicit detach, and `ChangeTracker.Clear()` still report because the write can still reach `SaveChanges()` untracked.
- `LC045` no longer offers its `.Include(...)` fixer when the materialized source is statically typed as `IEnumerable<T>` rather than `IQueryable<T>`, so widened query aliases still report the missing include without producing non-compiling `source.Include(...)` output.
- `LC015` now still reports the missing upstream ordering for `Skip(...)` when the only downstream sort is misplaced and further pagination follows, including through simple query and sorted-query aliases, so `Skip(...).OrderBy(...).Take(...)` surfaces both the unordered page boundary and the misplaced sort.
- `LC016` now expands expression-bodied query methods and local functions before extracting `DateTime.Now`/`UtcNow` to a local, so the code action no longer appears to succeed while leaving arrow-bodied queries unchanged; static query lambdas stay diagnostic-only because extracting a local would create an invalid capture.
- `LC035` no longer reports bulk `ExecuteDelete*`/`ExecuteUpdate*` receivers when every ternary or switch-expression arm is filtered, or when a local query is definitely assigned through filtered `if`/`else` branches before the bulk call; any unfiltered arm still reports.
- `LC017` now includes supported null-conditional and indexed entity-property access shapes when its fixer builds an anonymous projection, so mixed downstream usage such as `e.Id` plus `e?.Name` does not leave post-fix code referencing an omitted property.
- `LC027` now uses visible Fluent `HasKey(...)` metadata when its fixer inserts a foreign-key property, so non-conventional principal keys such as `Customer.Code` produce the correct FK type instead of falling back to `int`.
- `LC023` still reports self-referential primary-key predicates such as `x.Id == x.OtherId`, but no longer offers a `Find(...)` fixer that would lift the lambda parameter outside the predicate and generate non-compiling code.

## [5.6.38] - 2026-07-04

### Fixed
- `LC012` now offers its `RemoveRange(query)` to `ExecuteDelete()` fixer when a later `SaveChanges()` is provably irrelevant because it is in a mutually exclusive branch or belongs to a different freshly-created context instance, while still withholding the fixer if the query source belongs to that later-save context, flows through an arbitrary helper, or combines multiple query sources.

## [5.6.37] - 2026-07-04

### Fixed
- `LC021` now handles EF Core named-filter `IgnoreQueryFilters(filterKeys)` calls safely: extension syntax rewrites back to the query receiver instead of the filter-key argument, while static extension syntax reports and rewrites to the explicit `source` query argument even when named arguments are reordered.

## [5.6.36] - 2026-07-04

### Fixed
- `LC002` still reports `Last`/`LastOrDefault` after inline `ToList`/`ToArray`/`AsEnumerable` boundaries, but no longer offers the move-before-materialization fixer for those ordering-sensitive terminals because rewriting them onto `IQueryable` can change runtime behaviour on unordered EF queries.

## [5.6.35] - 2026-07-04

### Fixed
- `LC037` now detects `StringBuilder` SQL assembled through separate `Append(...)` statements before `ToString()` reaches a raw SQL sink, including null-conditional appends, local dynamic and method-call append values, loop-carried and compound-assigned append locals, caught-throw continuations with exact, alias, ordinary base, user-defined base, and framework base exception catches, copied builder expressions, constructor copies from tainted builders, and conditional builder aliases, while keeping constant-only, branch-selected literal, path-dominated constant append-local overwrite, per-iteration constant reset, variable-capacity constructor, constant compound-assignment, terminating-branch local, fluent `Clear()` reset, try/catch-contained branch clear, catch-exiting throw, guaranteed `finally` clear, short-circuit reset, terminating guard, and definitely cleared builder flows precise.

## [5.6.34] - 2026-07-02

### Fixed
- `LC037` now guards raw-SQL local and `StringBuilder` resolution against self-referential assignments that previously caused analyzer StackOverflow failures while preserving the constructed-SQL diagnostic.
- `LC011` now guards malformed self-referential builder locals so incomplete `OnModelCreating` edits no longer crash analyzer execution.
- `LC003`, `LC008`, `LC026`, and `LC032` fixers now preserve semantics for constant-zero count comparisons, awaited receiver continuations, chained async invocations, and unsupported `ExecuteUpdate` receivers.
- `LC014` now reports string case-conversion predicates on EF Core async query terminals such as `AnyAsync` and `FirstOrDefaultAsync`.

## [5.6.33] - 2026-06-26

### Changed
- Added canonical SEO and authenticity surfaces for the official LinqContraband project, including a GitHub Pages-ready docs hub, crawler metadata, backlink kit, security policy, README safe-install guidance, and richer NuGet search metadata.

## [5.6.32] - 2026-06-26

### Changed
- `LC016` docs, README guidance, and executable sample now explain deterministic clock boundaries, injected-clock/testability guidance, `UtcNow` timestamp preference, and provider-specific server-clock alternatives while preserving the narrow local-variable fixer contract.

## [5.6.31] - 2026-06-26

### Changed
- `LC040` docs, README guidance, and executable sample now explain legitimate split workflows, why transactions and transparent query options do not change tracking mode, and why the rule remains manual-only. Test coverage now locks mixed-mode detection through `AsSplitQuery()`/`TagWith(...)` chains and explicit transactions.

## [5.6.30] - 2026-06-26

### Changed
- `LC031` docs, README guidance, and executable sample now explain the manual-only remediation contract for unbounded materialization, including intentional full scans, exports, streaming/batching, reviewed suppressions, and non-bounds such as `Where`, `Skip` without `Take`, `TakeLast`, `Chunk`, and transparent query options. Test coverage now locks query-syntax `DbContext.Set`, bounded query-syntax aliases, `Skip`-only, `TakeLast`, and `AsNoTracking` chains.

## [5.6.29] - 2026-06-26

### Fixed
- `LC029` now recognises statement-bodied interface-enumerable identity projections such as `items.Select(x => { return x; })`, preserves parenthesized/cast/null-forgiving fluent receivers, keeps static, concrete-enumerable, awaited-task, explicit-cast, and type-changing projection forms out of the safe-fixer path, and clarifies that explicit boundaries such as `AsEnumerable()` should be kept directly rather than marked with `Select(x => x)`.

## [5.6.28] - 2026-06-26

### Fixed
- `LC041` now treats null-conditional single-property reads, scalar chains, and method chains such as `user?.Name`, `user?.Name.Length`, and `user?.Name.Trim()` as the same single-scalar over-fetch pattern as direct `user.Name` chains, while keeping those conditional-access diagnostics manual-only so the fixer does not leave stale `?.` syntax behind.

## [5.6.27] - 2026-06-26

### Changed
- `LC022` docs, README guidance, and executable sample now describe the rule as an advisory query-shape review for modern EF Core correlated collection projections, including the direct-projection, split-query, DTO-contract, and narrow safe-fixer boundaries.

## [5.6.26] - 2026-06-26

### Fixed
- `LC043` now treats buffered locals captured by nested lambdas or local functions as additional uses, so the `await foreach` fixer is not offered when removing the buffer would break captured code.

## [5.6.25] - 2026-06-26

### Fixed
- `LC027` now recognises `HasForeignKey(...)` calls made through a single-assignment relationship-builder local, such as `var relationship = builder.HasOne(...).WithMany(...); relationship.HasForeignKey("CustomerShadowId");` and split `HasOne(...).WithOne(...).HasForeignKey(...)` continuations, so explicit shadow-FK configurations no longer receive a missing-FK false positive. Reassigned relationship-builder locals stay conservative and continue to require an explicit property or direct configuration proof.

## [5.6.24] - 2026-06-26

### Fixed
- `LC005` now detects a resetting `OrderBy` after a single-assignment sorted local, such as `var sorted = q.OrderBy(...); sorted.OrderBy(...)`. The existing `ThenBy` fixer is offered when the receiver still has an ordered type, including static `Enumerable`/`Queryable` syntax; widened locals report as manual fixes, and reassigned, deconstruction-written, or `out`/`ref`-written locals stay quiet so ambiguous local state does not produce path-sensitive false positives.

## [5.6.23] - 2026-06-26

### Fixed
- `LC045` now reports the full nested navigation path for parenthesized null-conditional regrouping such as `(order?.Customer)?.Address?.City`, including inline materializer and inherited-navigation forms, so an already-included `Customer` no longer hides the missing `Customer.Address` include. Conditional method-call results such as `(order?.Customer.GetDetached())?.Address` remain outside the queried receiver path.

## [5.6.22] - 2026-06-26

### Fixed
- `LC018` now offers a safe `SqlQueryRaw<T>` → `SqlQuery<T>` fixer for direct interpolated scalar/keyless query SQL, preserving generic type arguments while keeping quoted interpolation, concatenation, and raw-parameter shapes manual.

## [5.6.21] - 2026-06-25

### Changed
- `LC008` docs and sample now explain the mapped EF async counterpart families, no-async-equivalent guidance, query-expression translation boundaries, static-local-function scoping, non-async lambda/local-function fixer limits, cancellation-token non-goals, and scalar terminal sync-over-async examples.

## [5.6.20] - 2026-06-25

### Changed
- `LC002` docs and sample now explain `ToList()`/`ToArray()`/`AsEnumerable()` boundary differences, provider-safe lambda gates, intentional client-side continuation patterns, redundant materialization versus shape-changing materializers, and the narrow fixer contract for premature materialization chains.

## [5.6.19] - 2026-06-25

### Changed
- `LC004` docs now explain when to keep `IQueryable<T>` signatures versus explicitly materializing with `.ToList()`, plus forwarding-chain detection, expression-bodied and query-syntax consumption, safe deferred boundaries, source-body limits, nested local-function/lambda scoping, and the narrow fixer contract for `IQueryable` to `IEnumerable` leaks.

## [5.6.18] - 2026-06-23

### Changed
- `LC021` suppression-path validation now covers type-level `SuppressMessage`, static extension-call pragma suppression, `.editorconfig` severity suppression, and generated-code exclusion, complementing the existing direct diagnostic, EF/lookalike, `IEnumerable`, local pragma, and method-level `SuppressMessage` coverage. The docs now distinguish narrow reviewed suppressions from broader project-policy disablement for intentional `IgnoreQueryFilters` bypasses.

## [5.6.17] - 2026-06-23

### Fixed
- `LC001` code fix now handles static `Queryable` forms, including fully qualified `System.Linq.Queryable`, aliases to `System.Linq.Queryable`, reordered named `source:`/`outer:` arguments for operators such as `Where` and `Join`, ordered static continuations such as `ThenBy`, extension/static ordered source chains, and nested static continuations after the fixed operator, by rewriting safe operators to `Enumerable` and inserting an explicit `AsEnumerable()` source boundary. Bare static and alias fallbacks use `System.Linq.Enumerable` to avoid user-defined `Enumerable` collisions, semantic guards keep extension calls on receivers named `Queryable` on the extension-fixer path, static wrappers without `Enumerable` counterparts such as `Queryable.AsQueryable` stay on `Queryable`, upstream translatable static operators such as `Queryable.Take` remain server-side before the boundary, and complex source expressions such as awaited sources are parenthesized before `.AsEnumerable()`. The docs now clarify the client-evaluation trade-off, preferred SQL-translatable rewrites, mapped-function/projectable alternatives, intentional client-side filtering, reported query positions, and safe non-row-dependent helper cases.

## [5.6.16] - 2026-06-23

### Changed
- `LC003` existence-check validation now locks scalar expression contexts, including boolean assignments, return expressions, and async `LongCountAsync` replacement with `AnyAsync`. The docs now explain provider cost, supported comparison patterns, when `Count()` is still the correct API, and the exact fixer behaviour.

## [5.6.15] - 2026-06-23

### Changed
- `LC026` cancellation-token validation now locks multi-token fixer selection, including `ct` preference when `cancellationToken` is unavailable, readable property tokens, field-token replacement for `CancellationToken.None`, and named-default replacement when multiple tokens exist. The docs now explain the local token-selection contract, field/property handling, ambiguity boundaries, and why the fixer does not synthesize new tokens.

## [5.6.14] - 2026-06-23

### Changed
- `LC035` bulk execute validation now locks deeper filtered-local and reassignment paths, including overwritten earlier assignments, filtered-local conditional reassignments, multiple optional filtered narrowings, and unfiltered catch-path reassignment. The docs now explain every-path filtering, project-local `Where` lookalikes, and why the rule has no automatic fixer.

## [5.6.13] - 2026-06-23

### Changed
- `LC038` excessive eager-loading validation now locks threshold fallback/lowering, transparent EF query options, and non-EF `Include` lookalikes. The docs now explain intentional large-load cases, projection and split-query alternatives, and the LC006 cartesian-explosion boundary.

## [5.6.12] - 2026-06-23

### Changed
- `LC019` conditional `Include` validation now locks `ThenInclude` receiver conditionals, richer filtered Include negatives, and non-EF `ThenInclude` lookalikes. The docs now explain when to split the query, project the conditional shape, or eager-load both branches explicitly.

## [5.6.11] - 2026-06-23

### Changed
- `LC028` deep `ThenInclude` validation now locks sibling include-chain depth resets, per-chain reporting when multiple sibling chains exceed the threshold, and invalid `dotnet_code_quality.LC028.max_depth` fallback to the default threshold.

## [5.6.10] - 2026-06-23

### Changed
- `LC039` repeated `SaveChanges` docs now explain the intended batching shape, explicit EF Core transaction boundaries, branch/try/catch suppression rules, separate-context behaviour, executable-root scoping, and why the advisory remains manual-only.

## [5.6.9] - 2026-06-23

### Changed
- `LC034` and `LC037` raw SQL docs now clarify direct raw-execution interpolation/concatenation versus hidden constructed-SQL flows. The docs include parameterized rewrite guidance and analyzer-backed examples for `string.Format`, `string.Concat`, chained `StringBuilder`, and `SqlQueryRaw<T>` so users can choose the right safe API without assuming unsupported coverage.

## [5.6.8] - 2026-06-13

### Fixed
- `LC044` now detects silent-data-loss patterns where the mutation happens inside a **nested block that falls through to `SaveChanges`**. Previously the rule required the property mutation and `SaveChanges` to be in the same immediate block, so mutations inside `if`/`else`/`using`/`while` bodies before a later `SaveChanges` were missed. The reachability check now accepts ancestor/descendant block relationships and blocks on explicit `return`/`throw` terminators between the mutation and the save, while still excluding sibling branches (e.g., mutation in one `if` branch and save only reachable through the other). Added regression coverage for nested-scope mutations, foreach-mutation on an `AsNoTracking()` queryable source, and nested `if` inside a foreach body.

## [5.6.7] - 2026-06-10

### Fixed
- `LC008` no longer fires on a sync EF call inside a **`static` local function** declared in an `async` method, closing the deferred orphaned-warning item from the 2026-06-04 rerun. A `static` local function cannot capture the enclosing async context and `await` is illegal inside it, so the suggested "use the async counterpart and await it" was impossible to apply — the warning's only resolutions were suppression or removing `static`. Both async-context walks (operation tree and the semantic-model fallback) now treat a non-async `static` local function as a hard synchronous boundary. Capturing (non-static) local functions and lambdas inside async methods still flag — that refactoring debt is the rule's deliberate signal — and an `async static` local function still flags because it can await. This completes the 2026-06-10 Medium shortlist — every planned hardening item from the health-audit batch has now shipped (see the 5.6.2 through 5.6.6 entries above).

## [5.6.6] - 2026-06-10

### Fixed
- `LC009` no longer suggests `AsNoTracking()` for methods that **mutate the materialized entity and commit through a helper**, closing the deferred cross-method residual from the 2026-06-04 rerun. The write detection only saw same-body `SaveChanges`/`Add`/`Update`/`Remove` calls, so the common repository shape — materialize, set a property, call `_repository.Commit()` — was flagged read-only, and applying the suggested `AsNoTracking()` would have silently dropped the save. A property mutation of the materialized result now marks the body as a write path: on the result local (only when the materializer's value is stored directly into a single-assignment local), on `foreach` iteration variables over the result or the inline materializer, and inline on the materializer itself (`db.Users.First(...).Name = x`); compound assignment and `++`/`--` count. Guards keep the rule honest: a DTO populated from entity values, a repointed local mutated while it held a different object, and indexer element replacement (`users[0] = new User()`) all still report. The caller-mutates-the-returned-entity case remains documented as unprovable locally.

## [5.6.5] - 2026-06-10

### Fixed
- `LC025` is now **path-aware** for conditionally reassigned locals, closing a false positive deferred since the 2026-06-04 rerun: `var user = db.Users.First(); if (flag) user = db.Users.AsNoTracking().First(); db.Users.Update(user);` no longer fires — on the `flag=false` path the entity is tracked, so the verdict depends on the path taken. The latest assignment before the write decides alone only when it is unconditional; a conditional latest is compared against the latest *unconditional fallback* (the state if the branch is skipped), with superseded history — e.g. an initial `= null` overwritten before the branch — excluded so it cannot manufacture false ambiguity. A disagreeing fallback or a conditional-only origin set stays quiet (the same ambiguity trade-off the silent-write rule makes for multiply-assigned locals); unconditional latest assignments, agreeing fallbacks, and same-branch reassign+write shapes all keep firing.

## [5.6.4] - 2026-06-10

### Fixed
- `LC012` no longer lets an unrelated `SaveChanges` hide the RemoveRange→`ExecuteDelete` suggestion. Two false negatives are closed: a save on a **provably different context instance** (`db1.Users.RemoveRange(q); db2.SaveChanges();` — proof requires both receivers to resolve, through single-assignment alias chains, to two *different freshly-created* locals) and a save in a **mutually exclusive `if`/`else` or `switch` branch**, which can never run after the `RemoveRange` in the same execution. Precision stays deliberately conservative: aliased contexts (`var db2 = db1;`) still suppress, context parameters/fields/factory results and reassigned locals can never be proven distinct and suppress, a `switch` containing `goto case`/`goto default` keeps suppressing because sections can flow into each other, and a try-block `RemoveRange` with a catch-side save stays quiet because the try may throw *after* the removals were registered. (Closes the LC012 open follow-up from the 2026-06-04 rerun.)

## [5.6.3] - 2026-06-10

### Fixed
- `LC023` no longer suggests `Find`/`FindAsync` for entities with a visible **global query filter**. `Find` checks the change tracker before querying, and a tracker hit bypasses `HasQueryFilter` (verified against EF Core 9's `EntityFinder`: only the database fallback runs through the filtered query root) — so the `FirstOrDefault(x => x.Id == id)` → `Find(id)` rewrite could silently return an already-tracked soft-deleted or other-tenant row the filtered query excluded. The gate keys on the `DbSet`'s entity type rather than the key's declaring type (an `Id` inherited from a `BaseEntity` doesn't dodge it), walks base types because EF declares filters on the hierarchy root and propagates them to derived entities, and recognises `OnModelCreating`, `EntityTypeBuilder<T>` configuration classes, and the non-generic `modelBuilder.Entity(typeof(X)).HasQueryFilter(...)` form. Lookalike `HasQueryFilter` methods on non-EF builder types and filters on unrelated entities do not suppress. A filter configured in another assembly remains invisible — documented as a manual review point. (Closes the hazard deferred from the 2026-06-04 Round-2 rescan.)

## [5.6.2] - 2026-06-10

### Fixed
- `LC045` was silent on the **null-conditional spellings** of shapes it already flags in plain form, contradicting the rule doc's "null-guarded access still fires" contract. Five false negatives are closed: chained inline access on the materializer (`db.Orders.FirstOrDefault()?.Customer?.Name` — the entry-property descent stopped at a nested conditional access), the mixed chain (`FirstOrDefault()?.Customer.Address?.City`), a method call on the navigation (`FirstOrDefault()?.Customer.Clear()` — the `WhenNotNull` arm is an invocation), conditional element access on the result (`orders?[0].Customer.Name`), and a local initialized from a conditional indexer (`var o = orders?[0];`). The fixes descend only strictly-shrinking sides of the operation tree (a conditional access's `Operation` side, an invocation's receiver), so the 5.6.0 recursion-crash class cannot recur — and the same adversarial pass that found these confirmed no surviving crash shapes across deep `?.` chains, `!`/cast mixes, interpolation, and nested conditional access in arguments, all locked in by regression tests. Residual documented polish: a parenthesized regrouping (`(order?.Customer)?.Address?.City`) truncates the reported path to `Customer`.

## [5.6.1] - 2026-06-10

### Fixed
- **Critical:** `LC045` crashed the C# compiler itself — an uncatchable `StackOverflowException`, not a containable AD0001 — whenever a materialized entity's navigation was read through a **chained null-conditional** (`order?.Customer?.Name`). The conditional-access placeholder of the middle link belongs to the *outer* `?.`, but the receiver resolution matched the first conditional access found walking up, which for nested accesses returned the property reference being resolved itself, so `TryGetAccessPath` recursed on its own input until the stack overflowed and the whole `csc` process died (reported against 5.6.0 from a production codebase; the mixed shape `order?.Customer.Address?.City` triggered the same crash via mutual recursion). Placeholders now resolve to the conditional access reached from its `WhenNotNull` side, bounding the walk by expression size. Un-crashing these shapes also unmasked one false positive, fixed here too: `order?.Items?.Add(x)` — the null-guarded spelling of the collection-mutation pattern the rule deliberately ignores — is now recognised by the mutator-receiver check instead of being flagged as an unloaded read. Anyone who disabled the rule with `dotnet_diagnostic.LC045.severity = none` to unblock builds can re-enable it on this version.

## [5.6.0] - 2026-06-09

### Added
- New rule `LC045` **Missing Include: navigation accessed on materialized entity** (Reliability, Warning, code fix). Detects the canonical EF Core read-side bug: a DbSet-rooted query is materialized (`ToList`, `FirstOrDefault`, …) and a navigation property of the result is then read without a matching `Include`/`ThenInclude` — an N+1 query per access under lazy-loading proxies, or a silent `null`/empty collection without them. The code fix inserts `.Include(x => x.Nav)` (with `.ThenInclude` for nested paths) immediately before the materializer and supports FixAll. Detection is deliberately conservative: only shape-preserving operator chains rooted in a `DbSet` property/field qualify; `Select`/`Join`/custom operators, unparseable (dynamic-string) Includes, reassigned locals, and any escape of the result (returned, passed as an argument, lambda-captured, stored non-locally) silence the query. Navigation writes (`o.Customer = c`, deconstruction, collection `Add`/`Remove`) are recognised as relationship fix-up, and an in-memory assignment satisfies later reads of that path. Null-guarded reads (`!= null`, `?.`) flag on purpose — the guard itself triggers the lazy load or hides the always-null bug. Hardened pre-release by adversarial FP/FN hunting and four cross-model review rounds (constructor bodies, `?.`-guarded and indexed access, `nameof`, keyword-named navigations, static LINQ call syntax, DbSet fields).

### Fixed
- `LC006` include-path parsing (now shared with `LC045` via `IncludePathParser`): a mid-path cast or null-forgiving operator in an Include lambda — `Include(o => o.Customer!.Address)`, `Include(o => ((Derived)o.Nav).Child)` — previously parsed as a silently truncated path (`Address`), which could mis-group sibling collections; the full path is now parsed, and an unrecognised lambda shape fails the parse instead of truncating.

## [5.5.13] - 2026-06-04

### Fixed
- Closed an `LC026` false negative: a `CancellationToken` stored in a **field** or surfaced through a readable **property** is now recognised as an available token, so an EF async call (`ToListAsync`, `SaveChangesAsync`, …) that omits it is flagged and the fixer passes it by name. The scope lookup previously accepted only `ILocalSymbol`/`IParameterSymbol`, so the common injected-token (`private CancellationToken _ct;`) and `IHostApplicationLifetime.ApplicationStopping`-style patterns were silently missed even though the token is readily passable. The fixer references the member by bare name, which binds to `this.<member>`; write-only properties are skipped. Added field-token and property-token regression tests plus a fixer test confirming the field reference is inserted. (Found by a second adversarial false-negative rescan.)

## [5.5.12] - 2026-06-04

### Fixed
- Stopped `LC041` from flagging a primary-key lookup written as `users.Where(x => x.Id == id).First()`. The single-entity over-fetch exemption for a key lookup only inspected the **terminal** operator's inline predicate (`First(x => x.Id == id)`), so the equivalent form with the key predicate on an upstream `Where` step — one of the most common EF read patterns — was reported even though it is the same single-row-by-key fetch. The exemption now also walks the receiver chain for a `Where` whose predicate is a primary-key equality. A non-key `Where` (e.g. `Where(x => x.IsActive)`) is not exempt and still reports. Added a `Where`-step PK no-trigger test and a non-key-`Where` still-fires guardrail. (Found by a second adversarial false-positive rescan; the rarer hoisted-`Expression`-predicate form remains a documented follow-up.)

## [5.5.11] - 2026-06-04

### Fixed
- Closed an `LC001` false negative on aggregate selectors. A local (non-translatable) method inside a `Sum`/`Average`/`Min`/`Max` selector — `db.Users.Sum(u => Weight(u.Age))` — was not flagged because those four operators were missing from the rule's translation-critical method set, even though `Queryable.Sum`/`Average`/`Min`/`Max(source, selector)` translate to SQL `SUM`/`AVG`/`MIN`/`MAX(expr)` and a source-defined method in the selector forces client evaluation (or throws) — the same smell LC001 already catches in `Where`/`OrderBy`/`GroupBy`/predicates. The four aggregate operators are now in the set. Added a parameterized regression test across all four. (Found by a second adversarial false-negative rescan.)

## [5.5.10] - 2026-06-04

### Fixed
- Closed two false negatives surfaced by the adversarial rescan. **LC004** (IQueryable passed as IEnumerable) now follows a C# **query expression** back to its source parameter: `int CountUsers(IEnumerable<User> users) { var q = from u in users where u.Id > 5 select u; return q.Count(); }` enumerated the parameter in memory but was silently exempt, because a query expression surfaces as an `ITranslatedQueryOperation` that the parameter-source walk did not unwrap (the fluent equivalent `users.Where(...).Count()` already fired). The walk now unwraps the lowered query, so query-syntax enumeration of an `IEnumerable` parameter is detected too. **LC044** (AsNoTracking entity mutated then SaveChanges) now treats a **compound assignment** (`entity.Prop += 1`) and an **increment/decrement** (`entity.Prop++`) as a mutation, not only a plain `=` assignment — each silently loses on an untracked entity. Added a query-expression leak test (LC004) and compound-assignment + increment tests (LC044). (Found by an adversarial false-negative rescan.)

## [5.5.9] - 2026-06-04

### Fixed
- Stopped `LC035` from reporting the common "base filter + optional extra narrowing" shape. `var q = db.Users.Where(...); if (flag) q = q.Where(...); q.ExecuteDelete();` was flagged because the local-filter check inspected only the **latest** assignment before the bulk call — the conditional `q = q.Where(...)` inside the `if` — and bailed to "no filter" because it sat inside a branch, ignoring that the unconditional base already had a `Where` (a false positive: every path is filtered). The check now resolves the latest **unconditional** base assignment (which every control-flow path passes through) and treats the local as filtered only when that base **and** every later **conditional** reassignment are filtered. A conditional path that reassigns to an unfiltered query (`if (flag) q = db.Set<User>();`) still reports, as does an unfiltered base. Added the base-filter-plus-narrowing no-diagnostic test and an unfiltered-conditional-reassignment guardrail. (Found by an adversarial false-positive rescan; also closes the audit's LC035 filtered-local/reassignment follow-up.)

## [5.5.8] - 2026-06-04

### Fixed
- Closed an `LC007` false negative on the deconstruction `foreach` shape. `foreach (var (a, b) in pairs) { db.Users.Find(a); }` is a `ForEachVariableStatementSyntax` — a distinct syntax node from a regular `foreach` (`ForEachStatementSyntax`) — so the per-iteration check (and the loop-kind label) skipped it, and an N+1 inside a tuple/deconstruction loop was silently missed even though the fluent equivalent fired. The per-iteration check and the loop-kind helper now match the shared `CommonForEachStatementSyntax` base, covering both the regular and deconstruction `foreach` shapes (and their `await` forms). Added a deconstruction-foreach regression test. (Found by an adversarial false-negative rescan.)

## [5.5.7] - 2026-06-04

### Fixed
- Stopped two false positives caused by unrecognized mutually-exclusive branch shapes. `LC040` (mixed tracking modes) now treats the two arms of a ternary (`readOnly ? db.Users.AsNoTracking().ToList() : db.Users.ToList()`) as mutually exclusive, just like `if`/`else` and `switch` — only one arm materializes, so the scope never mixes tracking modes. `LC039` (repeated SaveChanges) now treats a `SaveChanges` in a `try` block and one in a `catch` clause as mutually exclusive: the catch save runs only if the try save threw (and so never completed), making it a compensating/retry save rather than a batchable repeat (two different `catch` clauses are likewise exclusive). A materializer in a ternary's **condition** (LC040) and a `finally` save (LC039) are deliberately still counted, because they always run. Added ternary (LC040), try/catch (LC039), and a try/finally-still-fires guardrail (LC039) regression tests and documented both boundaries. (Found by an adversarial false-positive rescan.)

## [5.5.6] - 2026-06-04

### Fixed
- Stopped `LC025` and `LC044` from firing on a query whose tracking is restored by a trailing `AsTracking()`. Both rules scanned the query chain for `AsNoTracking()` but ignored a later `AsTracking()`, so `db.Users.AsNoTracking().AsTracking().First()` followed by `Update()` (LC025) or a property mutation + `SaveChanges()` (LC044) was wrongly flagged — even though EF Core applies the **last** tracking directive (`AsTracking()` overwrites the earlier `AsNoTracking()`), leaving the entity tracked so the write is correct. Both chain scans now honour the last directive: the first directive encountered walking up the receiver chain (the one applied last) decides the effective mode. `AsNoTracking().AsTracking()` no longer reports; the reverse `AsTracking().AsNoTracking()` (untracked) and a plain `AsNoTracking()` still report. Added override and reverse-order regression tests to both rules and documented the last-directive-wins behavior. (Found by an adversarial false-positive rescan.)

## [5.5.5] - 2026-06-04

### Fixed
- Closed a raw-SQL injection false negative: `LC037` now treats `SqlQueryRaw<T>` (the EF7+ scalar/keyless raw-SQL query on `DbContext.Database`, `db.Database.SqlQueryRaw<T>(sql)`) as a construction sink. A SQL string built with `string.Format(...)`, `string.Concat(...)`, a `StringBuilder`, or an aliased local and passed to `SqlQueryRaw` was invisible to the entire Raw SQL neighborhood — `LC018` covers only its interpolation and `+` concatenation (added in 5.4.13), and `LC037` did not list `SqlQueryRaw` among its sinks (it had only `FromSqlRaw`/`ExecuteSqlRaw`/`ExecuteSqlRawAsync`). `SqlQueryRaw` is now in `LC037`'s target set, and LC037's existing deferral keeps interpolation and `+` concatenation owned by `LC018` (no double-report). Added `string.Format` and `string.Concat` positive tests for the facade `SqlQueryRaw` sink plus interpolation-deferral and constant-SQL guardrails, and documented the new sink and the LC018/LC037 boundary

## [5.5.4] - 2026-06-04

### Fixed
- Stopped `LC002` from reporting a misleading "redundant" materialization when the **source** is a keyed (`ToDictionary`/`ToDictionaryAsync`) or grouped (`ToLookup`) materializer. `db.Users.ToDictionary(u => u.Id).ToList()` and `db.Users.ToLookup(u => u.Age).ToList()` were flagged as "`ToList` is redundant because `ToDictionary`/`ToLookup`", but the trailing call is a genuine shape change — it yields `List<KeyValuePair<,>>` and `List<IGrouping<,>>` respectively, not a redundant re-materialization of the same sequence, and removing the keyed/grouped source would change the result type. These sources are now treated like the existing de-duplicating set sources (`ToHashSet().ToList()`) and left quiet: no diagnostic and no fix are offered. Genuinely redundant non-keyed collapses (`ToArray().ToList()`, `ToList().ToHashSet()`) still report and fix, and the separate premature-materialization diagnostic for a keyed source feeding a query operator or terminal aggregate (`ToDictionary(...).Where(...)`, `ToDictionary(...).Count()`) is unaffected. Added `ToDictionary().ToList()` and `ToLookup().ToList()` no-diagnostic regression tests and documented the keyed/grouped-source exclusion

## [5.5.3] - 2026-06-04

### Fixed
- Closed three `LC015` false negatives by extending the ordering-dependent operator set. `ElementAt`/`ElementAtOrDefault` (EF Core 6+ translates these to `OFFSET … FETCH`, which is non-deterministic without an ordering), their async forms `ElementAtAsync`/`ElementAtOrDefaultAsync`, and the async `LastAsync`/`LastOrDefaultAsync` (the async twins of the already-flagged `Last`/`LastOrDefault`, which EF reverses the ordering for and throws without one) are now reported on an unordered EF `IQueryable`. The code fix also offers `OrderBy(x => x.<key>)` for these operators, subject to the same single-detectable-primary-key safety gate as `Skip`/`Take`/`Last` (it still declines composite-, `[Keyless]`-, and unconventional-key entities). `TakeLast`/`SkipLast` are deliberately **not** flagged: EF Core cannot translate them to SQL at all — they throw "could not be translated" even after an `OrderBy` (dotnet/efcore#25242, #17065) — so "add an ordering" would be wrong advice; the operator itself, not a missing ordering, is the problem. Added analyzer tests for each new operator, an `OrderBy`-upstream guardrail, a `TakeLast`-not-flagged guardrail, and `ElementAt`/`LastAsync` fixer tests, and documented the expanded operator set and the `TakeLast`/`SkipLast` exclusion in the rule doc

## [5.5.2] - 2026-06-04

### Fixed
- Taught `LC020` to flag a `StringComparison` overload whose query column flows through a method **argument**, not only its receiver. The check only inspected the call's receiver, so `db.Users.Where(u => "admin".Contains(u.Name, StringComparison.OrdinalIgnoreCase))` — where the constant is the receiver and the column `u.Name` is the searched-for argument — was missed even though EF Core cannot translate the overload and throws at runtime on the default relational providers (a false negative; the same class as a column reaching the comparison through the receiver). Detection now considers the receiver **and every argument** for query-parameter dependence, so the argument-derived form reports and the existing fixer drops the `StringComparison` argument (`"admin".Contains(u.Name)`). Constant and captured-local arguments stay quiet (the comparison is parameter-independent), as do in-memory/`IEnumerable` calls and custom `IQueryable` helpers that take delegate predicates. Added an argument-derived positive test, a captured-local-argument guardrail, and a fixer test; the rule doc now documents the argument-derived shape and the verified provider behavior (default providers throw; Npgsql maps `OrdinalIgnoreCase` to `ILIKE`; Pomelo MySQL opts in via `EnableStringComparisonTranslations`)

## [5.5.1] - 2026-06-03

### Fixed
- Stopped four code fixers from injecting a lone `LF` line into a `CRLF` file. `LC010` (move `SaveChanges` after a do-while loop), `LC011` (insert a missing `Id` primary-key property), `LC016` (extract `DateTime.Now`/`UtcNow` to a local), and `LC027` (insert an explicit foreign-key property) each terminated the statement or member they add with a hard-coded line feed — `SyntaxFactory.ElasticLineFeed` or `SyntaxFactory.EndOfLine("\n")`. On a CRLF document that produced a single LF line amid CRLF lines (a mixed-line-ending file that surfaces as a spurious source-control diff and can trip formatters/linters), and it made every one of those fixer tests fail on a CRLF (Windows) checkout while passing on LF CI. The fixers now terminate the inserted/moved node with an end-of-line trivia harvested from the document itself (the new `SyntaxTriviaExtensions.GetDocumentEndOfLine`), so the applied fix preserves the file's existing line endings — CRLF or LF — on every platform. The two fixers that emit their newline as *leading* trivia after a warning comment already produce the platform newline through the formatter and are unaffected. Added a cross-platform `LC010` regression test that pins CRLF on both the source and the expected fix regardless of how the repository is checked out

## [5.5.0] - 2026-05-29

### Added
- Added an automatic code fixer for `LC032` (previously report-only). It rewrites a *proven* tracked bulk-update loop — a `foreach` over an EF query that assigns only scalar properties on the iteration variable, immediately followed by `SaveChanges`/`SaveChangesAsync` on the same context — into a single set-based `ExecuteUpdate`/`ExecuteUpdateAsync` call, collapsing N materialized-and-tracked rows and N `UPDATE` statements into one server-side `UPDATE`. The fixer builds one `SetProperty` per assigned property by reusing the loop variable name as the lambda parameter (so each assignment's target and value transplant verbatim) and prepends a `// Warning: ExecuteUpdate runs immediately and bypasses change tracking and entity callbacks.` comment. It mirrors the bulk-delete (`ExecuteDelete`) fixer's safety model: the trailing `SaveChanges` is left in place (it commits nothing for the converted rows but still flushes unrelated pending changes), inside an `async` context it prefers the awaited `ExecuteUpdateAsync` overload and carries the cancellation token from the awaited `SaveChangesAsync(token)` onto it, inline materializers (`ToList`/`ToArray`/`ToListAsync`/`ToArrayAsync`, including the awaited form) are stripped, and duplicate property writes collapse last-write-wins. The fixer declines — leaving the advisory diagnostic to a manual rewrite — for local-variable sources (which would orphan the local or produce a type-invalid receiver), an observed `SaveChanges` result (`return`/assignment, which the rewrite would change), a value that reads a property written earlier in the same iteration (`ExecuteUpdate` evaluates every value against the original row), and an async context with no suitable `ExecuteUpdateAsync` overload, so it never emits a blocking, uncompilable, or behaviour-changing rewrite. Added 23 fixer tests across the rewrite and decline shapes (incl. token propagation, top-level programs, and write-then-read dependencies)

## [5.4.13] - 2026-05-29

### Fixed
- Extended `LC018` to detect `SqlQueryRaw<T>` — the EF7+ scalar/keyless raw-SQL query on `DbContext.Database` (`db.Database.SqlQueryRaw<int>($"… {id}")`). It takes a raw `string sql` and is an equal SQL-injection sink to `FromSqlRaw`, but was invisible to the rule because the name gate only matched `FromSqlRaw` and the receiver gate only accepted `IQueryable`/`DbSet` (never the `DatabaseFacade` receiver). The name gate now also matches `SqlQueryRaw`, the receiver gate accepts a `DatabaseFacade`, and the diagnostic message is method-aware (it points to `SqlQuery` — the safe `FormattableString` sibling — for `SqlQueryRaw`, and `FromSqlInterpolated` for `FromSqlRaw`). The safe `SqlQuery<T>` sibling and constant-only interpolation stay quiet. The auto-fix continues to rewrite `FromSqlRaw` → `FromSqlInterpolated`; the `SqlQueryRaw` diagnostic is report-only (switch to `SqlQuery` by hand). Added interpolation, concatenation, safe-sibling, and constant-interpolation regression tests for the facade form
- Stopped the `LC015` code fix from offering a misleading `OrderBy(x => x.Id)` on a `[Keyless]` entity (a SQL view or query type) that happens to expose an `Id` property. A keyless entity has no primary key, so `Id` is an ordinary column and ordering by it is no more deterministic than not ordering — yet the convention-driven key lookup returned `"Id"` and the fixer inserted a partial fix that masks the very non-deterministic pagination LC015 exists to flag. The fixer now bails when the entity carries `Microsoft.EntityFrameworkCore.KeylessAttribute`; the diagnostic still reports (it is a real ordering smell, just one with no safe single-column fix). Added a `[Keyless]`-entity no-fix regression test. (A composite key configured purely via Fluent `OnModelCreating` remains undetectable from source — the analyzer cannot read the model — so that case stays a documented manual check in the LC015 no-fix guidance.)
- Fixed three `LC024` false positives on group projections that EF Core 9 translates server-side. The rule only accepted an aggregate applied *directly* to the grouping parameter, so `g.Any()`, a filtered aggregate `g.Where(o => o.Amount > 0).Count()`, and an aggregate over a projection `g.Select(o => o.Amount).Sum()` were all flagged as non-translatable even though EF emits `EXISTS`/`COUNT`/`SUM` for them. `Any`/`All` (and their `Async` forms) are now recognised aggregates, and the rule now accepts an aggregate whose receiver chain roots at the grouping parameter through translatable operators (`Where`, `Select`, `OrderBy`/`OrderByDescending`/`ThenBy`/`ThenByDescending`, `Distinct`). A chain that terminates in a non-aggregate still reports: a bare `g.Where(p)`, a materializer `g.Select(s).ToList()`, and an element accessor `g.OrderBy(s).First()` all remain flagged. The exemption is deliberately conservative — it covers only **invocation-free** predicates/selectors (member access, comparisons, arithmetic). Any method call inside a `Where`/`Select` lambda (a local function, a user method, or a non-translatable BCL overload such as `o.Name.Equals(s, StringComparison.OrdinalIgnoreCase)`) keeps the chain reported, so the rule never assumes translatability it cannot prove. Added four false-positive regression tests (incl. a query-syntax variant) and four guardrails (terminal non-aggregate × 2, a user-method selector, and a BCL-method predicate)
- Fixed an `LC006` false positive (and a matching false negative) when an Include chain is split across a single-assignment local. The receiver-chain walk stopped at a local reference, so `var q = db.Users.AsSplitQuery(); q.Include(u => u.Orders).Include(u => u.Roles)` reported a Cartesian explosion even though the split was effective — punishing the exact code a developer writes to fix the warning — while `var q = db.Users.Include(u => u.Orders); q.Include(u => u.Roles)` (one query, two sibling collections) was missed. The walk now resolves a single-assignment local back to its assigned value (via `LocalAssignmentCache`), so a prior-statement `AsSplitQuery()` is honoured and sibling Includes split across the local are detected. Reassigned or ambiguous locals stay conservative. Added two `AsSplitQuery()`-on-local false-positive guardrails and a sibling-split-across-local positive test
- Stopped `LC002` from reporting a redundant materialization — and offering a fix that silently changed de-duplication — when the **source** materializer is a de-duplicating set. The redundant fix removes the *previous* materializer, so `db.Users.ToHashSet().ToList()` warned that `ToList` was "redundant because `ToHashSet`" and rewrote the chain to `db.Users.ToList()`, dropping the `ToHashSet()` and silently returning duplicate rows (`ToHashSet().ToArray()` and `ToImmutableHashSet().ToList()` had the same defect). Even a trailing set was unsafe: `ToHashSet(StringComparer.OrdinalIgnoreCase).ToHashSet()` would collapse to a default `ToHashSet()`, changing which duplicates are removed. A set source is therefore no longer treated as redundant. Genuinely redundant collapses with a non-set source still report and fix, preserving the trailing call's own arguments: `ToArray().ToList()` → `ToList()` and `ToList().ToHashSet()` → `ToHashSet()`. Added four false-positive regression tests (set-then-list/array, immutable-set-then-list, comparer-set-then-set) and a `ToList().ToHashSet()` collapse guardrail
- Fixed an `LC014` false positive introduced with the 5.4.12 method-argument walk. The walk followed *every* argument of a method, so a column reaching a **numeric/positional** argument made a constant-receiver result look column-derived: `db.Users.Where(u => "CONSTANT".PadRight(u.Name.Length).ToLower() == "x")`, `"HELLO".Substring(0, u.Age).ToLower()`, and `"HELLO".Remove(u.Age).ToLower()` all warned even though the lowercased text comes entirely from the constant and the column only controls length/position — casing never touches a column, so there is no sargability impact. The walk now follows only arguments that can carry the column's text into the result — `string` and other reference-typed arguments, plus a `char` argument (which contributes a character, e.g. `string.Concat(u.Name[0]).ToUpper()`, `"x".Replace('x', u.Name[0]).ToLower()`) — and skips value-type arguments that only control position or format (`int`/`bool`/enum such as `StringComparison`). Genuine crimes where a column flows through a **string** argument still fire, including on a constant receiver (`"prefix".Replace("x", u.Name).ToLower()`) and the existing `string.Concat(u.A, u.B)` / `string.Join(...)` / `string.Format(...)` cases. Added three numeric-argument false-positive regression tests, a string-argument positive guardrail, and two `char`-argument positive guardrails
- Stopped `LC005` from crashing the analyzer (`AD0001` / `InvalidCastException`) on query-comprehension syntax. Two separate `orderby` clauses (`from x in xs orderby a orderby b select x`) lower to `OrderBy(...).OrderBy(...)` — the same reset smell as the fluent form — but their operation syntax is an `OrderingSyntax`, not an `InvocationExpressionSyntax`. The analyzer hard-cast that node, so every compilation containing the shape threw and the rule produced no result. The cast is now guarded, and the reset is reported at the offending `orderby` clause instead of being swallowed by the crash (closing a false negative the crash had masked). The code fix is still offered only for the fluent form — query syntax has no method call to rewrite to `ThenBy`, so the query-syntax diagnostic is report-only. Added a crash/regression test for the two-clause shape plus guardrails that a single `orderby` and a multi-key `orderby a, b descending` clause (which lowers to `OrderBy(...).ThenBy(...)`) stay quiet

## [5.4.12] - 2026-05-28

### Fixed
- Taught `LC014` to detect case conversion on a value that depends on the query parameter through a method's **arguments**, not only its receiver. Previously `ReceiverDependsOnParameter` only followed an invocation's instance, so `db.Users.Where(u => string.Concat(u.First, u.Last).ToLower() == "x")` was missed — the `string.Concat(...)` is a static call with no instance, and its column-derived arguments were never inspected (a false negative; the `ToLower` still defeats sargability). The walk now also checks invocation arguments. Constant-only values such as `string.Concat("a", "b").ToLower()` stay quiet because no argument depends on the parameter. Added a positive regression test and a constant-argument guardrail

## [5.4.11] - 2026-05-28

### Fixed
- Stopped `LC031` from treating `Chunk` as a bounding operator. There is no `Queryable.Chunk`, so `db.Users.Chunk(1000).ToList()` binds to `Enumerable.Chunk` and materializes the entire table before partitioning — the `size` argument bounds the chunk size, not the rows fetched. `Chunk` was whitelisted alongside `Take`/`First`, suppressing the diagnostic on exactly the unbounded load LC031 exists to catch (a false negative). Real bounding operators before the chunk (e.g. `Take(100).Chunk(10)`) still suppress correctly. Added a false-negative regression test plus a `Take`-then-`Chunk` guardrail, and refreshed the affected sample's expected diagnostics (a `users.Chunk(5).ToList()` sample now also reports `LC031`, as it should)

## [5.4.10] - 2026-05-28

### Fixed
- Stopped `LC025` from firing on entities that come from a `Select` projecting to a newly-constructed object (e.g. `AsNoTracking().Select(u => new User { ... }).First()` followed by `Update`/`Remove`). EF Core never change-tracks instances constructed in a projection, so they are untracked regardless of `AsNoTracking()` — the anti-pattern does not apply and the suggested "remove `AsNoTracking()`" fix would not have helped. Only the outermost projection (the one that determines the materialized result) is considered, so identity and navigation projections (`Select(u => u)`, `Select(u => u.Manager)`) and a constructed wrapper that is later unwrapped back to the entity (`Select(u => new { E = u }).Select(x => x.E)`) all continue to report. Added regression tests for the constructed-projection false positive, the identity-Select guardrail, and the wrap-then-unwrap shape

## [5.4.9] - 2026-05-28

### Changed
- Taught `LC009` to recognise the generic-repository `context.Set<T>()` read path as an EF source. The chain walker previously stepped past a `DbSet`-returning invocation to the `DbContext` receiver, so `db.Set<User>().ToList()` (and `Set<T>().Where(...).ToList()`) never got the AsNoTracking suggestion — a false negative on one of the most common EF read patterns. The code fix now finds the EF source by its semantic type instead of by syntax, so `AsNoTracking()` is placed on the `Set<User>()` call rather than mis-placed onto the `DbContext` (which would not compile). Added analyzer regression tests for the `Set<T>()` source (with and without `Where`) plus guardrails that `Set<T>()` with `AsNoTracking()`/`Select(...)` stays quiet, a fixer test for the `Set<T>()` placement, and expanded the LC009 doc and README to cover the recognised sources and when `AsNoTracking()` is unsafe (identity resolution, deferred/cross-method mutation, re-attach)

## [5.4.8] - 2026-05-28

### Changed
- Made the `LC012` code fix async-aware: inside an `async` method, lambda, or local function it now rewrites `RemoveRange(query)` to `await query.ExecuteDeleteAsync()` instead of the synchronous `query.ExecuteDelete()`, which would have injected a blocking sync-over-async database call — the exact smell `LC008` flags. The synchronous rewrite is unchanged when the nearest enclosing function is synchronous (including a sync local function nested inside an async method), and in an async context where no `ExecuteDeleteAsync` overload is available the fix is withheld rather than emit a blocking call. Added regression tests for the async-await rewrite, the sync-local-function-inside-async boundary, and the no-async-overload refusal, and documented the code-fix behaviour and `ExecuteDelete` safety contract in the LC012 doc and README

## [5.4.7] - 2026-05-14

### Changed
- Hardened the `LC015` code fix so it no longer registers on composite-keyed entities, including the EF Core 7+ class-level `[PrimaryKey(...)]` attribute form. `TryFindPrimaryKey` returns the first `[Key]`-annotated property and never sees siblings, so without the new composite-key gate the fixer would offer a partial-key `OrderBy(x => x.<firstKey>)` that does not guarantee deterministic pagination — the very behaviour LC015 exists to surface. Added regression tests for the two-`[Key]`-property shape and the `[PrimaryKey]` class-level shape, and widened the LC015 doc to enumerate when the fixer registers, when it does not, and how to pick a stable key in the no-fix case (composite keys, time-series tiebreakers, floating-point/text-collation anti-patterns)

## [5.4.6] - 2026-05-14

### Changed
- Widened the `LC006` doc (~95 lines) to spell out the `AsSplitQuery()` tradeoff (extra roundtrips, per-statement plan cost, snapshot consistency, transaction scope), when Cartesian is legitimately the right call, and the rule boundary against LC028 (depth) and LC038 (count); added a lock-in test that two sibling reference navigations stay quiet because reference navigations cannot Cartesian-explode

## [5.4.5] - 2026-05-14

### Changed
- Locked in `LC018` constant-only interpolation FP coverage with regression tests for `const` locals, numeric literals, multi-hole constant interpolations, and `nameof(...)` staying quiet, plus boundary positives for mixed-constant-and-runtime interpolation holes and `static readonly` field references still triggering; tightened the LC018 doc to spell out the `IOperation.ConstantValue` safe-shape gate and the upstream-construction LC037 boundary

## [5.4.4] - 2026-05-14

### Changed
- Locked in `LC034` provider/API variant coverage with regression tests for the static-extension `RelationalDatabaseFacadeExtensions.ExecuteSqlRaw(...)` and `ExecuteSqlRawAsync(...)` forms firing on unsafe interpolation while the safe siblings `ExecuteSql`/`ExecuteSqlAsync` stay quiet on the same static-extension shapes

## [5.4.3] - 2026-05-14

### Changed
- Locked in `LC018` provider/API variant coverage with regression tests for the `DbSet<T>` instance call, the `DbContext.Set<T>()` chain, and the static-extension `RelationalQueryableExtensions.FromSqlRaw(...)` form firing on unsafe interpolation while the safe `FromSqlInterpolated` sibling stays quiet on the same receiver shapes

## [5.4.2] - 2026-05-14

### Changed
- Hardened the `LC010` `do`-loop fixer so it no longer offers to move `SaveChanges`/`SaveChangesAsync` out of a `do` loop that is itself nested inside another loop, because the rewrite would leave the save inside the outer loop and still trigger `LC010`; locked in async-`SaveChangesAsync`, multiple-save, non-final-statement, and only-statement edge cases as fixer regression tests

## [5.4.1] - 2026-05-14

### Changed
- Hardened `LC039` transaction-scope analysis so repeated saves inside C# 8+ `using` and `await using` local declarations of an EF Core transaction stay quiet, while non-transaction `using` declarations and saves preceding the declaration continue to report
- Raised the `AnalyzerPerformanceTests` per-test budget from 10s to 30s so cold-JIT CI Linux runners no longer cancel stress-source analyzer runs mid-compilation; local M-class hardware still completes each stress source in well under a second

## [5.4.0] - 2026-05-04

### Changed
- Hardened `LC039` repeated-save analysis so mutually exclusive `if`/`else` branches no longer produce false repeated-save diagnostics
- Expanded `LC039` branch regression coverage and refreshed docs/analyzer-health guidance for the advisory rule boundary
- Hardened `LC040` mixed tracking analysis so mutually exclusive branch choices do not warn while later shared materialization is still compared against every reachable earlier mode
- Expanded `LC031` unbounded materialization analysis to follow query-syntax expressions and query-syntax aliases while preserving bounded and LINQ-to-Objects negatives
- Hardened `LC010` SaveChanges-in-loop analysis to report local functions that are invoked from loops, with async-foreach/do-loop coverage and conservative no-fix regression coverage
- Hardened `LC035` bulk execute filtering so query-syntax `where` clauses and filtered query-syntax locals suppress full-table warnings while unfiltered query syntax still reports
- Hardened `LC012` `RemoveRange(...)` analysis so mixed or multiple arguments no longer produce misleading `ExecuteDelete()` diagnostics or fixes
- Hardened `LC036` thread-work analysis to inspect directly passed local-function callbacks while preserving fresh-context and direct-call negatives
- Expanded `LC024` GroupBy regression coverage for query-syntax grouping, LINQ-to-Objects query-syntax negatives, and static `Enumerable` aggregate exemptions
- Hardened `LC038` excessive eager-loading analysis to count include chains after transparent query-shaping calls such as filters, ordering, split-query, tracking, and tags
- Hardened `LC015` deterministic pagination analysis to follow ordered and paginated query aliases when suppressing redundant warnings or reporting misplaced sorting
- Hardened `LC014` string case-conversion analysis so `Join`/`GroupJoin` key-selector diagnostics are tied to the actual EF-backed source and in-memory inner/projection selectors stay quiet
- Hardened `LC018` and `LC034` raw-SQL namespace checks so EF Core lookalike namespaces do not produce false security diagnostics
- Hardened `LC025` no-tracking write analysis so project-local `AsNoTracking` lookalikes do not produce false update/remove diagnostics
- Hardened shared primary-key detection for `LC023` so fake same-name `[Key]` attributes no longer drive unsafe `Find(...)` suggestions
- Hardened `LC043` async-buffering analysis so custom non-`IAsyncEnumerable<T>` `ToListAsync`/`ToArrayAsync` methods stay quiet
- Expanded `LC021` intentional-bypass coverage for reviewed `SuppressMessage` suppressions alongside narrow pragma suppression guidance
- Hardened `LC012` ExecuteDelete availability checks so EF Core lookalike namespaces do not enable misleading `RemoveRange(...)` diagnostics
- Hardened `LC010` SaveChanges-in-loop analysis so catch-guarded retry loops that exit after a successful save do not produce N+1 write diagnostics
- Hardened `LC035` bulk execute filtering so EF Core lookalike namespaces do not produce full-table operation diagnostics
- Hardened `LC004` deferred-execution leak analysis to treat known BCL collection constructors as proven `IEnumerable<T>` consumption while preserving custom-constructor negatives
- Hardened `LC031` unbounded materialization analysis to treat `DbContext.Set<TEntity>()` chains and aliases as DbSet-backed query sources
- Hardened `LC025` no-tracking write analysis to report explicit `Entry(entity).State = Modified` or `Deleted` write paths while leaving non-write states quiet
- Hardened `LC039` repeated-save analysis so mutually exclusive `switch` sections do not produce false repeated-save diagnostics
- Hardened `LC040` mixed tracking analysis so mutually exclusive `switch` sections do not produce false mixed-mode diagnostics
- Hardened `LC018` and `LC034` raw-SQL interpolation checks so no-hole and constant-only interpolated strings no longer produce security diagnostics
- Hardened the `LC021` fixer so static `EntityFrameworkQueryableExtensions.IgnoreQueryFilters(query)` calls are reduced back to the query expression instead of the extension type name
- Hardened `LC035` bulk execute filtering so project-local `Where` lookalikes do not hide unfiltered `ExecuteDelete` or `ExecuteUpdate` calls
- Hardened `LC039` repeated-save analysis so repeated saves inside the same explicit transaction `using` block stay quiet while unrelated `using` blocks still report
- Hardened `LC040` mixed tracking analysis so reassigned local query aliases resolve by assignment-before-use, catching same-context mode changes without conflating different contexts
- Hardened `LC018` and `LC034` raw-SQL checks so EF-namespace helpers on unrelated receiver types do not produce security diagnostics
- Hardened the `LC012` fixer so a later `SaveChanges()` outside the immediate block still suppresses the automatic `ExecuteDelete()` rewrite
- Hardened `LC010` retry-loop handling so catch-guarded save attempts that `return` immediately after success stay quiet while conditional returns still report
- Hardened `LC035` bulk execute filtering so straight-line filtered local reassignments suppress full-table warnings while conditional reassignments still report
- Hardened `LC012` so `RemoveRange(...)` calls followed by `SaveChanges()` in the same executable body no longer produce timing-sensitive `ExecuteDelete()` diagnostics

## [5.3.1] - 2026-04-27

### Changed
- Hardened `LC021` regression coverage for non-EF lookalikes, local suppression, and fixer query-chain preservation to prevent false-positive and unsafe-fix regressions
- Clarified `LC021` intentional-bypass documentation and refreshed analyzer-health priority after the noise-boundary coverage

## [5.3.0] - 2026-04-27

### Changed
- Hardened `LC001`, `LC002`, `LC007`, `LC008`, `LC016`, and `LC022` against production false positives from in-memory LINQ, translated query subqueries, and captured-value helpers
- Changed `LC022` to an advisory `Info` diagnostic with modern EF Core wording for nested collection projection materialization
- Coalesced repeated `LC016` clock diagnostics within one query lambda and expanded the fixer to replace matching repeated clock accesses together
- Updated docs, analyzer health, and regression coverage for production feedback patterns

## [5.2.21] - 2026-04-27

### Changed
- Suppressed `LC008` code fixes when adding `await` would produce invalid C# in query clauses or non-async scopes
- Kept `LC008` fixes enabled for legal initial `from` collection expressions while preserving diagnostics in unsupported contexts
- Added fixer regression coverage for query `let`, query `where`, initial `from`, and non-async lambda contexts

## [5.2.20] - 2026-04-27

### Changed
- Cached shared local assignment scans for `LC002` and `LC031` query provenance resolution to reduce repeated full-method operation walks
- Cached `LC044` SaveChanges analysis inputs per executable root so local declarations, foreach loops, mutations, reattach calls, and prior SaveChanges calls are scanned once
- Updated package release notes for the analyzer scan-cache performance pass

## [5.2.19] - 2026-04-27

### Changed
- Cached `LC015` local query-source resolution per operation block and added a self-referential local guard to prevent pathological query provenance loops
- Cached `LC007` local write scans and threaded analyzer cancellation through query provenance analysis to reduce repeated full-method traversal
- Collapsed `LC017` whole-entity usage scans and syntax fallback scans into bounded single passes with cancellation checks
- Added analyzer performance coverage for `LC007`, `LC015`, and `LC017` hot paths

## [5.2.18] - 2026-04-27

### Changed
- Limited `LC023` Fluent `HasKey` discovery to analyzer-observed invocations and the current syntax tree instead of scanning every syntax tree in the compilation
- Indexed `LC011` and `LC027` model type lookups so repeated Fluent API/configuration resolution no longer walks every source type for each lookup
- Added multi-syntax-tree performance coverage for `LC023`

## [5.2.17] - 2026-04-27

### Changed
- Cached `LC023` primary-key metadata per compilation so primary-key query detection no longer rescans every syntax tree for every matching query
- Cached `LC011` and `LC027` schema/model configuration scans and added cancellation checks to prevent pathological build-time analyzer work in large projects
- Fixed `LC028` and `LC038` option-cache access under concurrent analyzer execution

## [5.2.16] - 2026-04-27

### Changed
- Hardened `LC011` primary-key detection so fake same-name attributes no longer suppress diagnostics, ignored `Id` properties are not treated as mapped keys, and unapplied `IEntityTypeConfiguration<T>` classes no longer leak across contexts
- Expanded `LC011` Fluent API coverage for scoped builder variables, chained builder calls, local applied configuration instances, current-assembly configuration scanning, and inferred `OwnsOne`/`OwnsMany` owned types
- Restricted the `LC011` fixer so it does not generate duplicate `Id` members when an invalid `Id` already exists

## [5.2.15] - 2026-04-27

### Changed
- Hardened `LC010`, `LC012`, `LC014`, `LC015`, `LC016`, `LC018`, `LC020`, `LC021`, `LC022`, `LC023`, `LC024`, `LC031`, `LC034`, `LC037`, `LC039`, and `LC040` analyzer/fixer safety to reduce false positives, false negatives, and unsafe automated rewrites
- Removed the unsafe `LC014` code fix and documented manual remediation where database collation, provider translation, and index design determine the correct fix
- Added sample and architecture governance for safe sample coverage, catalog metadata, package release-note drift, and editorconfig severity coverage

## [5.2.14] - 2026-04-26

### Changed
- Hardened `LC020` string comparison overload analysis so diagnostics require a `System.Linq.Queryable` expression lambda and a direct or nested string receiver that depends on a query parameter
- Suppressed false positives for captured local and constant string comparisons inside query predicates, and for custom `IQueryable` helpers that execute delegate predicates outside expression-tree translation
- Hardened the `LC020` fixer to remove the semantically bound `StringComparison` argument and expanded analyzer/fixer coverage for `Contains`, `StartsWith`, and `EndsWith`

## [5.2.13] - 2026-04-26

### Changed
- Hardened `LC028` deep `ThenInclude` reporting so each over-threshold chain reports once at the first threshold breach instead of repeating on later links
- Added `dotnet_code_quality.LC028.max_depth` for teams with reviewed deep eager-loading graphs
- Expanded `LC028` default, configured-threshold, and non-EF boundary coverage, and refreshed docs/analyzer-health status to describe the manual-only review contract

## [5.2.12] - 2026-04-26

### Changed
- Hardened `LC019` conditional Include analysis so ternary and null-coalescing receivers inside longer Include paths are reported
- Preserved safe filtered Include predicate and non-EF `Include` extension boundaries to avoid broad false positives
- Expanded `LC019` Include/ThenInclude coverage and refreshed docs/analyzer-health status to describe the manual-only query-shape guidance

## [5.2.11] - 2026-04-26

### Changed
- Hardened `LC027` Fluent API configuration analysis so `HasOne(...).WithMany(...).HasForeignKey(...)` suppresses diagnostics for the dependent reference navigation instead of the inverse collection
- Hardened the `LC027` fixer so optional nullable navigations generate nullable FK properties and non-`int` primary key types are preserved
- Expanded `LC027` fixer and model-configuration coverage and refreshed docs/analyzer-health status to describe the safer schema guidance

## [5.2.10] - 2026-04-26

### Changed
- Added rule quality governance for package metadata, code-fix exports, documentation drift, and sample diagnostic expectations
- Moved sample diagnostic expectations into `samples/LinqContraband.Sample/sample-diagnostics.json` so cross-rule sample coverage is versioned with the samples
- Corrected package repository metadata and analyzer help links to point to the public `georgepwall1991/LinqContraband` repository

## [5.2.9] - 2026-04-26

### Changed
- Hardened `LC041` so entity property writes and entity escape patterns are not treated as safe single-scalar consumption
- Narrowed the `LC041` fixer to `First`/`Single` materializers, avoiding unsafe `*OrDefault` rewrites that can change no-row/null behavior
- Expanded `LC041` analyzer and fixer coverage and refreshed docs/analyzer-health status to describe the safer projection contract

## [5.2.8] - 2026-04-26

### Changed
- Hardened the `LC023` fixer so awaited async primary-key lookups with explicit cancellation tokens rewrite to the token-preserving `FindAsync(object[] keyValues, CancellationToken)` overload
- Suppressed unsafe `LC023` async fixes when the original call is not awaited, avoiding `Task<T>` to `ValueTask<T>` return-shape changes
- Refreshed `LC023` docs and analyzer-health status to describe the safer fixer contract

## [5.2.7] - 2026-04-24

### Changed
- Hardened the `LC026` fixer so explicit `default`, named default, and `CancellationToken.None` arguments are replaced with the available token instead of appending a duplicate argument
- Added `LC026` fixer coverage for omitted, local, preferred-name, default-token, and named-token argument shapes
- Refreshed `LC026` docs and analyzer-health status to describe the safer fixer contract

## [5.2.6] - 2026-04-24

### Changed
- Hardened the `LC005` fixer so explicit generic `OrderBy<TSource, TKey>(...)` calls keep their type arguments when rewritten to `ThenBy<TSource, TKey>(...)`
- Added dedicated `LC005` fixer coverage for explicit generic calls and descending sort chains
- Refreshed `LC005` docs and analyzer-health status to reflect the tighter fixer contract

## [5.2.5] - 2026-04-24

### Changed
- Hardened `LC025` local-origin analysis so diagnostics follow the nearest previous assignment or declaration instead of treating later no-tracking assignments as write-path evidence
- Expanded `LC025` coverage for query aliases, `UpdateRange`/`RemoveRange` collection locals, assignment-based fixes, foreach collection fixes, and tracked-reassignment false-positive boundaries
- Refreshed `LC025` docs/sample guidance and analyzer-health status to reflect the safer analyzer and fixer contract

## [5.2.4] - 2026-04-24

### Changed
- Hardened `LC024` GroupBy projection analysis around EF translation boundaries, including local helpers over grouped keys, client-only string comparison calls, direct group object construction, and nested non-aggregate group projections
- Expanded `LC024` safe coverage for aggregate-only projections and LINQ-to-Objects grouping boundaries
- Expanded `LC036` thread-work detection to cover `Task.Factory.StartNew(...)`, `Thread`, timer callbacks, async lambdas, and captured `DbContext` members
- Added `LC036` safe-pattern coverage for factory-created contexts, scoped context creation inside callbacks, scalar-only capture, and work scheduled after materialization without context capture
- Refreshed LC024/LC036 docs and analyzer-health status to mark both rules as reference-quality examples

## [5.2.3] - 2026-04-24

### Changed
- Hardened `LC018` `FromSqlRaw(...)` security analysis with named `sql:` argument handling, nested direct concatenation coverage, and LC037 boundary tests for alias-owned constructed SQL
- Narrowed the `LC018` fixer so it only rewrites direct interpolated-string calls with no additional raw SQL parameters
- Narrowed `LC012` to query-shaped `RemoveRange(...)` sources and guarded its fixer from materialized lists, arrays, tracked collections, and params-style entity arguments
- Expanded `LC030` lifetime review coverage for singleton service/implementation registrations, configured long-lived base/interface types, and factory/scope-safe patterns
- Added `LC035` coverage for async bulk execute calls, chained query filters, and simple filtered local query initializers
- Hardened `LC043` so cancellation-token buffer calls and reused buffers are not rewritten to `await foreach`
- Refreshed analyzer-health and per-rule docs to distinguish shipped behavior from remaining roadmap items

## [5.2.2] - 2026-04-24

### Changed
- Reworked `LC006` cartesian explosion analysis around EF query-chain navigation paths so diagnostics now focus on distinct sibling collection includes instead of every later include call
- Added `LC006` coverage for nested sibling `ThenInclude` collections, filtered includes, resolvable string include paths, duplicate include suppression, and final `AsSplitQuery()` / `AsSingleQuery()` ordering
- Hardened the `LC006` fixer so it inserts `AsSplitQuery()` at the stable query root and replaces an effective downstream `AsSingleQuery()` when needed
- Updated `LC006` docs, README guidance, and sample wording to describe sibling collection risk and the preferred split-query placement

## [5.2.1] - 2026-04-24

### Changed
- Hardened `LC002` continuation reporting with a conservative provider-safety classifier for lambda-based operators, suppressing client-only continuations such as delegated predicates, local/source methods, `Regex`, and `StringComparison` string calls
- Expanded `LC002` analyzer and fixer coverage for safe lambda continuations, no-fix boundaries, and mixed fix-all behavior
- Updated `LC002` docs and README reliability notes to describe the new precision-first continuation gate

## [5.2.0] - 2026-04-24

### Changed
- Upgraded `LC030` to strict-by-default lifetime review: it now reports only when a `DbContext` member or constructor injection is paired with proven long-lived evidence such as hosted services, conventional middleware, `AddHostedService<T>()`, `AddSingleton(...)`, or explicit singleton `DbContext` registrations
- Added `LC030` `.editorconfig` knobs for expanded name-based review and project-specific long-lived base/interface types
- Marked `LC030` as manual-only in the catalog/docs and removed its stale architecture-changing fixer surface
- Hardened `LC034` so `ExecuteSqlRaw` / `ExecuteSqlRawAsync` diagnostics resolve the `sql` parameter by symbol binding, including named/reordered arguments, and report the correct safe replacement API for sync vs async calls
- Tightened the `LC034` fixer contract so it only rewrites direct interpolated-string calls with no additional raw SQL parameters
- Expanded `LC034` analyzer/fixer coverage around nested concatenation, named arguments, parameterized raw SQL, safe `ExecuteSql*` calls, and `LC037`-owned constructed SQL flows
- Updated `LC034` docs, README guidance, sample code, and analyzer-health status to match the hardened behavior

## [5.1.0] - 2026-04-20

### Added
- Added `LC044` — AsNoTracking query mutated then SaveChanges. Detects silent data-loss bugs where an entity loaded with `AsNoTracking()` is mutated and `SaveChanges` is called on the same context without any re-attach (`Update`/`Attach`/`Entry(entity).State = Modified|Added`). The chain is provable intra-procedurally; the analyzer uses single-assignment dataflow, same-context linkage, block-ancestor reachability, and explicit re-attach gating to keep false positives at zero across the 43 existing sample files
- Added docs, sample, and test coverage (18 tests: 7 positive, 11 FP-exclusion scenarios) for `LC044`

### Changed
- Grouped `LC044` under the `Change Tracking & Context Lifetime` domain in `RuleCatalog`, the rule-catalog documentation, and the README

## [5.0.4] - 2026-04-01

### Changed
- Grouped analyzer source folders by domain under `src/LinqContraband/Analyzers/` while preserving analyzer ids, namespaces, tests, samples, and docs layout
- Extended `RuleCatalog` metadata with analyzer source paths so architecture tests validate the grouped source layout through the catalog
- Refreshed contributor guidance to explain the grouped source layout and catalog-driven placement rules for future analyzers
- Refreshed `.complexity-log.md` path references to match the new grouped analyzer source folders

## [5.0.3] - 2026-04-01

### Added
- Added a central `RuleCatalog` / `RuleCatalogEntry` metadata registry for all 43 rules, including explicit domain taxonomy, docs/sample paths, fixer metadata, and no-fix rationales
- Added architecture governance tests that verify analyzer, test, sample, docs, and fixer layout consistency across the repository
- Added `docs/rule-catalog.md` and filled the previously missing docs for `LC019`, `LC022`, `LC024`, `LC027`, `LC028`, and `LC031`

### Changed
- Split the shared `AnalysisExtensions` chokepoint into concern-specific partial files for invocation, traversal, reference, and symbol analysis helpers
- Moved cross-rule suite tests into `tests/LinqContraband.Tests/Architecture/` to give governance/integration coverage an explicit home
- Updated `README.md`, `CONTRIBUTING.md`, and `docs/adding_new_analyzer.md` to document the rule neighborhoods, repository contract, and catalog-driven workflow
- Added descriptor-alignment tests so catalog metadata is checked against analyzer descriptors instead of drifting as a parallel registry

## [5.0.2] - 2026-03-29

### Changed
- Upgraded `Microsoft.CodeAnalysis.Analyzers` from `3.11.0` to `5.3.0` in the analyzer and test projects while keeping `Microsoft.CodeAnalysis.CSharp` and `Microsoft.CodeAnalysis.CSharp.Workspaces` pinned at `4.3.0` to preserve host compatibility

### Fixed
- Removed the sample-project `NU1903` vulnerability warning by overriding the `net8.0` transitive `Microsoft.Extensions.Caching.Memory` dependency from `8.0.0` to `8.0.1`
- Kept the sample diagnostic contract stable after the sample dependency override and analyzer-package refresh

## [5.0.1] - 2026-03-29

### Changed
- Tightened raw-SQL analyzer ownership so `LC018` and `LC034` own direct interpolated-string and direct non-constant `+` call-site patterns, while `LC037` stays focused on broader constructed-SQL flows such as aliases, `string.Format(...)`, `string.Concat(...)`, and `StringBuilder`
- Tightened projection analyzer ownership so grouped `GroupBy(...).Select(...)` materializers are owned by `LC024`, while `LC022` remains focused on ordinary `IQueryable.Select(...)` collection materializers
- Updated the sample diagnostics verifier and rule documentation to enforce and describe the exact post-dedup diagnostic contract

### Fixed
- Reduced duplicate diagnostics on direct raw-SQL interpolation/concatenation call sites without weakening the broader constructed-SQL coverage
- Reduced duplicate diagnostics for grouped projection materializers and kept the more specific `GroupBy` guidance as the only emitted rule for that shape

## [5.0.0] - 2026-03-29

### Added
- Added `LC034` through `LC043`, expanding the shipped analyzer set from 33 rules to 43 rules
- Added per-rule docs and sample-project coverage for `LC034`, `LC035`, `LC036`, `LC037`, `LC038`, `LC039`, `LC040`, `LC041`, `LC042`, and `LC043`
- Added targeted analyzer and fixer coverage for the new rule set, including guarded no-fix scenarios where the fixer contract is intentionally narrow

### Changed
- `LC001` now caches `DbFunctionAttribute` / `ProjectableAttribute` symbol lookups once per compilation instead of resolving them per invocation
- `LC003` now covers `Count()` / `LongCount()` / async variants compared against `0`, including `== 0` and reversed-operand forms, and the fixer rewrites those cases to `!Any()` / `!AnyAsync()`
- `LC009` now caches write-operation detection per executable root instead of rescanning the same method body for each materializer
- `LC025` now walks the operation tree without materializing `Descendants().ToList()` for the whole root
- `LC026` now uses a single-pass in-scope `CancellationToken` search and prefers `cancellationToken`, then `ct`, before falling back to the first available token
- `LC027` now respects `HasForeignKey(...)`, `OwnsOne(...)`, `OwnsMany(...)`, and `IEntityTypeConfiguration<T>` / `OnModelCreating(...)` Fluent API patterns when deciding whether a navigation is missing an explicit FK
- Updated README, `.editorconfig`, and sample-project coverage to reflect the 43-rule surface, new advisory defaults, and tunable thresholds for `LC038` and `LC042`

### Fixed
- `LC023` continues to suppress `Find(...)` suggestions when the query chain already contains `AsNoTracking()`, preventing an impossible “fix” that would force tracking
- Expanded edge-case and fixer coverage for the newly hardened foundation rules, including regression cases for `LC009`, `LC025`, `LC026`, and `LC027`

## [4.7.1] - 2026-03-18

### Changed
- `LC001` now trusts methods explicitly marked with `Microsoft.EntityFrameworkCore.DbFunctionAttribute` or `EntityFrameworkCore.Projectables.ProjectableAttribute`, so known translatable helpers no longer trigger client-evaluation warnings
- Updated the LC001 README and rule documentation to document the explicit translation-marker exemptions and their intended scope

### Fixed
- `LC001` no longer flags `DbFunction`-mapped methods or `Projectable` methods, including reduced extension-method calls that should translate through EF Core or Projectables
- Expanded LC001 regression coverage with should-not-report tests for official translation markers and should-report guards for unannotated helpers and lookalike third-party `ProjectableAttribute` types

## [4.7.0] - 2026-03-18

### Added
- Added `LC033`, an advisory analyzer and fixer that upgrades provably read-only `private static readonly HashSet<T>` membership caches to `FrozenSet<T>` and `ToFrozenSet(...)` on supported target frameworks

### Changed
- `LC033` reports only when the cache initializer is fixer-safe and every source reference in the compilation is a direct `Contains(...)` use outside expression-tree contexts
- Updated the README, rule documentation, and sample project to publish the new analyzer/fixer surface and raise the documented rule count from 32 to 33

### Fixed
- Hardened the `LC033` fixer to preserve semantic type binding under aliases and colliding imports by generating rewritten type syntax from Roslyn symbols instead of minimally qualified text
- Hardened `LC033` initializer classification to reject static `Enumerable.ToHashSet(...)`-style receivers semantically rather than relying on syntax-string comparison
- Expanded `LC033` regression coverage with should-report, should-not-report, fix, no-fix, Fix All, alias, and colliding-type-name scenarios

## [4.6.0] - 2026-03-18

### Added
- Added `LC032`, an advisory analyzer that flags provable EF bulk scalar update loops and recommends `ExecuteUpdate` or `ExecuteUpdateAsync` when the loop source, scalar assignments, and trailing `SaveChanges` call are all proven within the same executable root

### Changed
- Expanded `LC032` query-shape support to cover modern EF query steps such as `IgnoreAutoIncludes` and `DbContext.Set<T>()`, while keeping the rule silent for ambiguous provenance and behavior-changing loop bodies
- Updated the README, rule documentation, and sample project to publish the new analyzer surface and raise the documented rule count from 31 to 32

### Fixed
- Expanded `LC032` regression coverage for synchronous and asynchronous save paths, intervening statements, enum assignments, and non-reporting cases where `ExecuteUpdate` is unavailable or the loop semantics are not provably safe to suggest

## [4.5.1] - 2026-03-18

### Changed
- `LC013` now traces returned `IQueryable` and `IAsyncEnumerable` values back through single-assignment local aliases within the same executable root before deciding whether a disposed-context leak is proven
- `LC013` now evaluates conditional, coalesce, and switch-expression returns branch by branch, so alias-based unsafe arms are reported without broadening the rule beyond its deferred-query contract
- Updated the LC013 README and rule documentation to describe alias-aware provenance tracking, `IAsyncEnumerable` coverage, and the analyzer-only remediation guidance

### Fixed
- `LC013` no longer treats arbitrary disposed locals as query origins; it now reports only when the deferred return is rooted in a disposed EF `DbContext`
- `LC013` now ignores nested local-function and lambda returns, avoiding false positives when the outer method still materializes the query before exiting
- Expanded LC013 regression coverage with should-report and should-not-report tests for aliases, composed aliases, async escapes, mixed branch returns, materialized locals, nested-return suppression, and non-`DbContext` disposed origins

## [4.5.0] - 2026-03-18

### Added
- `LC004` now has a guarded fixer that materializes proven generic query sources with `.ToList()` at the call site

### Changed
- `LC004` now uses compilation-cached same-compilation analysis to prove whether an `IEnumerable` parameter is actually consumed before reporting
- `LC004` only reports when the callee body is inspectable and the parameter is proven hazardous through direct enumeration, terminal/materializing `Enumerable` usage, or forwarding into another proven sink
- Updated the LC004 README and rule documentation to describe the proof-based reporting model and explicit caller-side materialization fix

### Fixed
- `LC004` no longer flags framework sinks, delegate invocations, methods without source bodies, pure pass-through helpers, or already materialized arguments
- Expanded LC004 regression coverage with should-report, should-not-report, fix, and no-fix scenarios for the new analyzer and fixer contract

## [4.4.0] - 2026-03-14

### Added
- `LC007` now has a conservative fixer for unconditional strongly-typed explicit-loading loops, rewriting `Reference(...).Load/LoadAsync` and `Collection(...).Load/LoadAsync` to eager loading with `Include(...)`

### Changed
- `LC007` now models loop-time database execution explicitly, classifying direct `Find`, explicit loading, navigation-query materialization, EF query materialization, and EF set-based executors
- `LC007` now reports only when both the EF-backed origin and the per-iteration execution are provable, including `DbContext.Set<T>()`, navigation `Query()`, single-assignment local hops, and set-based executors such as `ExecuteDelete` and `ExecuteUpdate`
- Updated the LC007 README and rule documentation to describe the execution-focused scope, intentional ignore cases, and the narrow fixer contract

### Fixed
- `LC007` no longer treats plain `IQueryable` shapes, `AsQueryable()`-backed LINQ-to-Objects queries, fields/properties/parameters with ambiguous provenance, or multi-assignment locals as definite N+1 database execution
- `LC007` no longer flags loop-source materialization that happens once before iteration, such as the `ToList()` in `foreach (var item in query.ToList())`
- Expanded LC007 regression coverage with should-report, should-not-report, fix, and no-fix scenarios across sync, async, navigation, and set-based execution paths

## [4.3.1] - 2026-03-13

### Fixed
- `LC002` now reports only approved post-materialization continuations with clear `IQueryable`-safe equivalents instead of broadly treating later `Enumerable` usage as suspicious
- `LC002` follows single-assignment locals and collection constructors when the `IQueryable` origin is provable, and stays silent for ambiguous local, field, and property provenance
- `LC002` redundant-materialization detection is now a first-class path with safe fixes only for analyzer-proven inline rewrites or direct redundant materializer pairs
- `LC002` no longer treats `Distinct` as reorder-safe, avoiding result-shape changes between LINQ-to-Objects equality and provider-side distinct semantics
- Expanded LC002 regression coverage for should-report, should-not-report, fix, no-fix, and fix-all scenarios, and aligned README/rule docs with the shipped contract

## [4.3.0] - 2026-03-13

### Changed
- `LC006` now evaluates `Include` chains from a single root query, respects `AsSplitQuery()` and explicit `AsSingleQuery()` overrides, and reports clearer navigation names in diagnostics
- `LC006` fixer now inserts `AsSplitQuery()` at a stable root-query location instead of patching only the flagged include segment
- `LC007` now distinguishes accessor-only explicit-loading APIs from real database work, so `Entry(...).Reference(...)` and `Entry(...).Collection(...)` alone are no longer treated as N+1 execution
- `LC010` still reports `SaveChanges()` and `SaveChangesAsync()` inside loops, but the fixer now appears only when the loop structure makes hoisting the save safely semantics-preserving
- `LC017` now uses cached body analysis instead of repeated whole-method scans and tracks downstream member usage more accurately, including conditional-access and indexer-driven access
- `LC022` now requires collection materializers inside `Select` to actually derive from the projection parameter or a query-built subexpression before reporting

### Fixed
- `LC002` now uses a stricter provenance model: it reports only approved post-materialization continuations with a clear `IQueryable`-safe equivalent, follows single-assignment locals and collection constructors, and stays silent on ambiguous multi-assignment or unsupported provenance shapes
- `LC002` redundant-materialization reporting is now first-class, and the fixer only appears for analyzer-proven inline rewrites or direct redundant materializer pairs
- `LC006` include-chain analysis now validates EF extension methods semantically, reducing false positives from lookalike method names
- `LC007` no longer flags pure query construction inside loops unless that chain definitely materializes or loads from the database
- `LC017` fixer now stays disabled for compile-risky cases such as explicit entity collection types or usages that escape simple property reads
- `LC022` fixer now stays disabled when removing the materializer would break object-initializer or DTO member type expectations
- Expanded regression coverage for LC002, LC006, LC007, LC010, LC017, and LC022, including new should-report, should-not-report, and safe/no-fix scenarios

## [4.2.0] - 2026-03-13

### Changed
- `LC015` now reports a single primary unordered-pagination diagnostic per fluent chain instead of stacking duplicate warnings on both `Skip(...)` and `Take(...)`
- `LC015` now prefers the more specific misplaced-ordering diagnostic when the chain already contains `Skip(...).OrderBy(...)` or `Take(...).OrderBy(...)`
- `LC017` now offers only the safe anonymous-type projection fixer; the compile-breaking direct projection action has been removed
- `LC030` now targets likely long-lived service shapes such as hosted services and conventional middleware patterns instead of treating every stored `DbContext` as suspicious
- Updated `LC030` docs and README guidance to frame the diagnostic as an advisory lifetime review for long-lived types

### Fixed
- Reduced `LC015` false-positive noise in pagination chains that previously produced redundant diagnostics for the same query
- Added `LC030` guardrails so generic service classes and scoped `IMiddleware` implementations are no longer flagged by default
- Hardened `LC030` review coverage with positive tests for hosted services and conventional middleware plus negative tests for obvious scoped or generic cases
- Removed the last `LC017` fixer path that intentionally produced uncompilable code and deleted the corresponding permissive test coverage
- Expanded targeted analyzer/fixer tests so the tightened heuristics are covered by both should-report and should-not-report scenarios

## [4.1.0] - 2026-03-13

### Changed
- Rebalanced advisory diagnostics `LC009`, `LC017`, `LC023`, `LC026`, `LC029`, and `LC030` to `Info` severity by default
- Updated README and rule docs to distinguish advisory hints from higher-confidence warnings
- `LC030` messaging now frames stored `DbContext` members as a lifetime review hint rather than a proven singleton bug

### Fixed
- `LC009` now suppresses diagnostics for ambiguous externally supplied query sources and avoids aggregate-only materialization noise
- `LC023` is limited to direct `DbSet` primary-key lookups with safer fixer registration for supported invocation shapes only
- `LC026` now reports only when a usable `CancellationToken` is actually in scope and only offers a fix in those cases
- Disabled the `LC030` architecture-changing fixer for heuristic lifetime diagnostics
- Standardized `using` insertion across several fixers to avoid root-replacement edits clobbering queued syntax changes

## [4.0.0] - 2026-02-05

### Added
- **LC019**: Conditional Include Expression — detects ternary/null-coalescing inside Include/ThenInclude (always throws at runtime)
- **LC022**: ToList/ToArray Inside Select Projection — detects collection materializers inside Select on IQueryable (forces client evaluation)
- **LC022 Fixer**: Removes the redundant materializer call inside the projection
- **LC024**: GroupBy Non-Translatable Projection — detects non-aggregate access to group elements in GroupBy().Select()
- **LC027**: Missing Explicit Foreign Key Property — detects navigation properties without corresponding FK properties (Info severity)
- **LC027 Fixer**: Inserts an explicit FK property above the navigation, inferring type from the entity's PK
- **LC028**: Deep ThenInclude Chain — detects ThenInclude chains deeper than 3 levels (over-fetching indicator)
- **LC031**: Unbounded Query Materialization — detects ToList/ToArray on DbSet chains without Take/First/Single bounds (Info severity)
- Sample projects for all 6 new analyzers

## [3.1.0] - 2026-02-05

### Fixed
- LC030 fixer: rewrites method/property usages from stored `DbContext` member access to short-lived contexts created via `IDbContextFactory<T>.CreateDbContext()`
- LC030 fixer: converts expression-bodied methods that use the flagged member into block bodies with scoped context creation
- LC030 fixer: targets the exact flagged field declarator when multiple variables share one field declaration
- LC030 fixer: ensures `using Microsoft.EntityFrameworkCore;` is added even when the file previously had no `using` directives

### Added
- LC030 fixer tests for end-to-end usage rewrites in block-bodied methods, expression-bodied methods, and property-based usage scenarios

## [3.0.0] - 2026-02-05

### Added
- **LC010 Fixer**: Moves `SaveChanges()`/`SaveChangesAsync()` to after the enclosing loop
- **LC021 Fixer**: Removes `.IgnoreQueryFilters()` from query chains
- **LC029 Fixer**: Removes redundant `.Select(x => x)` from query chains
- **LC030 Fixer**: Changes DbContext fields/properties to `IDbContextFactory<T>`, renames fields/params, updates constructor assignments (block-bodied and expression-bodied)
- Sync-async mappings for `ExecuteUpdate`/`ExecuteUpdateAsync` and `ExecuteDelete`/`ExecuteDeleteAsync`
- Materializer recognition for `AsEnumerable`, `Load`, `LoadAsync`, `ForEachAsync`, `ExecuteDelete`, `ExecuteDeleteAsync`, `ExecuteUpdate`, `ExecuteUpdateAsync`
- Edge case tests for LC001 (nested lambdas, method groups, expression-bodied members)
- Edge case tests for LC008 (nested async/sync contexts, ConfigureAwait, ValueTask)
- Edge case tests for LC011 (inheritance keys, composite keys, owned types)
- Async variant tests for LC002, LC003, LC005, LC009, LC015
- Cross-analyzer interaction tests (LC010+LC008, LC009+LC025)
- `.editorconfig` entries for LC017–LC030
- `CHANGELOG.md` with Keep a Changelog format
- README note about reserved rule IDs (LC019, LC022, LC024, LC027, LC028)
- CI: format verification (`dotnet format --verify-no-changes`)
- CI: NuGet package caching
- CI: coverage threshold check (75% minimum)

### Fixed
- `UnwrapConversions` null suppression bug — now falls back to original operation instead of returning null
- LC016 DateTime fixer: collision-avoiding variable names instead of hardcoded `"now"`
- LC030 fixer: handles block-bodied constructors (not just expression-bodied)
- LC030 fixer: preserves all variable declarators in multi-variable field declarations
- LC030 fixer: adds `using Microsoft.EntityFrameworkCore;` when inserting `IDbContextFactory<T>`
- README: broken LC030 section structure

### Changed
- **BREAKING**: CI workflow permissions scoped from `contents: write` to `contents: read` (write only on badge step)
- LC011 `EntityMissingPrimaryKeyAnalyzer`: scans source assembly only (not all referenced assemblies) for better performance
- LC002 `PrematureMaterializationAnalyzer`: refactored with extracted helper methods and early returns
- LC011 `EntityMissingPrimaryKeyAnalyzer`: refactored with `TryAddResolvedType` helper and flattened conditionals
- LC017 `WholeEntityProjectionAnalyzer`: refactored with extracted `TryExtractDbSetInfo` helper

## [2.21.0] - Initial Changelog Entry

### Analyzers

#### Performance
- LC002: Premature Materialization - early ToList/AsEnumerable before filtering
- LC003: Prefer Any() over Count() - using Count() > 0 instead of Any()
- LC005: Multiple OrderBy Calls - chained OrderBy() that cancel each other
- LC006: Cartesian Explosion Risk - multiple Include() without AsSplitQuery
- LC007: N+1 Looper - database queries inside loops
- LC010: SaveChanges Loop Tax - SaveChanges() inside a loop
- LC012: Optimize Bulk Delete - RemoveRange() instead of ExecuteDelete()
- LC015: Missing OrderBy Before Skip/Last - non-deterministic results
- LC017: Whole Entity Projection - loading entire entity when few properties accessed
- LC029: Redundant Identity Select - pointless Select(x => x) projection

#### Safety
- LC001: Local Method Smuggler - client-side evaluation from local methods
- LC004: Deferred Execution Leak - IQueryable passed to IEnumerable parameter
- LC008: Sync-over-Async - sync methods in async context
- LC013: Disposed Context Query - returning IQueryable from using-scoped context
- LC016: Avoid DateTime.Now in Queries - breaks query plan caching
- LC018: Avoid FromSqlRaw with Interpolation - SQL injection risk
- LC026: Missing CancellationToken - async operations without cancellation

#### Design
- LC009: The Tracking Tax - missing AsNoTracking() on read-only queries
- LC011: Entity Missing Primary Key - no Id, {Name}Id, [Key], or HasKey()
- LC014: Avoid String Case Conversion - ToLower()/ToUpper() prevents index usage
- LC020: String Contains with Comparison - missing StringComparison argument
- LC023: Find Instead of FirstOrDefault - using FirstOrDefault when Find is more efficient
- LC025: AsNoTracking with Update - conflicting tracking/update intent

#### Security
- LC021: Avoid IgnoreQueryFilters - bypassing critical global filters

#### Architecture
- LC030: DbContext in Singleton - potential lifetime mismatch

### Code Fixes
- LC001: Local Method Smuggler
- LC002: Premature Materialization
- LC003: Any Over Count
- LC005: Multiple OrderBy (ThenBy conversion)
- LC006: Cartesian Explosion (AsSplitQuery)
- LC008: Sync Blocker (async conversion)
- LC009: Missing AsNoTracking
- LC010: SaveChanges Loop Tax
- LC011: Entity Missing Primary Key
- LC012: Optimize RemoveRange
- LC014: Avoid String Case Conversion
- LC015: Missing OrderBy
- LC016: Avoid DateTime.Now (extract to variable)
- LC017: Whole Entity Projection (add Select)
- LC018: Avoid FromSqlRaw (use FromSqlInterpolated)
- LC020: String Contains with Comparison
- LC021: Avoid IgnoreQueryFilters
- LC023: Find Instead of FirstOrDefault
- LC025: AsNoTracking with Update
- LC026: Missing CancellationToken
- LC029: Redundant Identity Select
