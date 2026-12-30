# Rule review

Each row describes a separate behavioral check for the corresponding Roslyn diagnostic. See [the reproduction steps](README.md#independent-checks-across-the-catalog) and [the safe controls](SafeControls.cs). The check on a provider or runtime observation is independent of whether the analyzer fired. The controls and catalog samples test the analyzer itself. The measurements do not establish completeness outside the tested shapes.

| Rule | What the pair tests | What still depends on the application |
| --- | --- | --- |
| LC001 | A local predicate fails translation. An inline comparison runs. | Provider functions and explicit client evaluation can be intentional. |
| LC002 | Filtering first transfers fewer rows. | A subsequent reuse of the original list may require all rows. |
| LC003 | Count greater than zero and Any agree. | Threshold comparisons need the actual count. |
| LC004 | An IEnumerable helper materializes tracked rows to count them. Queryable Count does not. | Opaque callees may preserve queryability. |
| LC005 | A second OrderBy replaces the original key in SQL. ThenBy preserves it. | Replacing the original ordering can be intentional. |
| LC006 | Two sibling collections with three children each produce 27 joined rows versus 21 across the three result sets. | Extra commands and consistency matter for split queries. |
| LC007 | Per-key reads issue more commands than bulk loading. A cache indexed by each row's primary key still misses. | Other key domains can grow too. An Include and Find match assumes conventional keys and tracking. |
| LC008 | A command interceptor distinguishes synchronous reads from asynchronous reads. | SQLite completion time does not predict network latency. |
| LC009 | Tracking materializes change-tracker entries. A read-only query avoids them. | A later write can require identity resolution. |
| LC010 | Saving per element invokes SaveChanges more often than one flush. | Separate commits can have intended durability semantics. |
| LC011 | A mapped type lacking a key fails model creation. | Keyless models and external mappings need separate consideration. |
| LC012 | RemoveRange tracks deleted entities. ExecuteDelete avoids that work. | Set-based deletes bypass tracked behavior. |
| LC013 | Enumerating an escaped query after disposal fails. A snapshot survives. | Ownership transfer across calls can extend context lifetime. |
| LC014 | Lowercasing the column introduces a SQL function. | Index use and case semantics depend on collation and provider. |
| LC015 | Last without ordering fails. Ordering by key succeeds. | A non-unique sort still permits unstable pagination. |
| LC016 | DateTime.Now in a predicate uses the provider clock. A captured cutoff is a parameter. | Database time may be the desired clock. |
| LC017 | Selecting one property reduces the reader's field count. | Partial projections cannot replace a tracked entity for every consumer. |
| LC018 | A bound read carries a database parameter. A literal command does not. | Parameter binding does not cover identifiers or SQL structure. |
| LC019 | A conditional inside Include fails translation. Selecting the branch outside the expression works. | Dynamic expression builders can behave differently. |
| LC020 | SQLite rejects the StringComparison overload in a predicate. | Translation varies by provider and comparison mode. |
| LC021 | Ignoring the model filter makes another row visible. | Administrative queries may explicitly require that row. |
| LC022 | A nested dictionary fails translation. Building it after projecting a list succeeds. | Modern relational ToList projections are valid. The fixer probe uses a core-only compilation. |
| LC023 | Repeating a tracked key lookup via Find avoids another command. | Filters, tracking settings and the identity map affect results. |
| LC024 | Passing a grouping to a local aggregator fails. A supported SQL aggregate works. | Translation support depends on the projection. |
| LC025 | Updating an entire detached entity marks more columns than a tracked change. | Full replacement may be intended. |
| LC026 | Passing an already canceled token stops the read. Omitting it lets the read finish. | Mid-command cancellation depends on provider support. |
| LC027 | A missing CLR foreign key creates a shadow property. | Shadow foreign keys can be intentional. |
| LC028 | Four ThenInclude calls increase the number of joins over one reference. | A threshold signals when to review a query. Actual cost requires measurement. |
| LC029 | Identity projection preserves ordered IDs. | Some expression-tree consumers inspect the explicit Select. |
| LC030 | Scope validation rejects a singleton that consumes a scoped context. | Custom service factories have their own lifetime contracts. |
| LC031 | Take bounds materialization on a growing table. | A filtered or fixed lookup can already be small. See the raw SQL probes. |
| LC032 | A set-based update avoids populating the change tracker. | Concurrency handling and interceptors can differ. |
| LC033 | A frozen set with the original comparer preserves membership. | Construction costs and lookup frequency determine the benefit. |
| LC034 | The parameterized write carries a bound parameter. | Raw SQL commands with dynamic structure need manual review. |
| LC035 | A filtered delete affects fewer rows than a whole-set delete. | Some maintenance operations intentionally target all rows. |
| LC036 | A held reader exposes a concurrent worker on the same context. A separate context succeeds. | Scheduling and synchronization affect whether operations overlap. |
| LC037 | Concatenated literal SQL carries no bound value. A placeholder does. | This is a parameterization check using benign constants. |
| LC038 | Projecting a key removes five joins from an eager-loading chain. | Join count alone does not measure execution cost. |
| LC039 | Consecutive save invocations cross the save pipeline twice. | Empty saves may issue no SQL. Separate transaction boundaries can be required. |
| LC040 | Tracking and no-tracking reads produce separate objects for one key. | Separate snapshots may be intended. |
| LC041 | A scalar projection reads fewer fields for the same single row. | Null and missing-row behavior must be preserved. |
| LC042 | TagWith adds the tag to generated SQL. | A tag is a tracing aid. It does not imply a faster query. |
| LC043 | Buffering reads the entire sequence before the first result. Streaming allows early exit. | Repeated enumeration can justify a buffer. |
| LC044 | A detached change is lost. An explicit same-property IsModified flag after Attach persists it. | The additional proof covers adjacent operations on the same entity and context. |
| LC045 | An included reference is populated on detached rows. The unrequested reference is empty. | Lazy proxies, fixup, model configuration and earlier loads can change this. |
| LC046 | A second EF operation fails while a reader is held on the same context. | A completed task is no longer concurrent. |
| LC047 | ExecuteDelete bypasses a SaveChanges override. A tracked delete invokes it. | Direct database triggers still run. |
| LC048 | A stale value overwrites a concurrent update. A conditional update declines it. | The application must check affected rows and define conflict handling. |
| LC049 | A scalar projection loses the Include join. Entity materialization keeps it. | An entity carried inside a projection can retain the Include. |
| LC050 | Distinct drops earlier ordering. Ordering the distinct result preserves it. | Ordering before a row limit can still affect which rows survive. |
| LC051 | Synchronous adaptation and EF async enumeration see the same rows. | EF 11 owns EF1004. Equal rows do not imply equal I/O behavior. |
| LC052 | Generating the seed ID again changes the model. Reusing the key is stable. | Time-dependent seed generators outside the source may be opaque. |
| LC053 | An additional unnamed filter replaces a base-context predicate. | Unrelated direct context overrides are independent. Shared configuration classes can still be ambiguous. |
| LC054 | Both SQLite versions emit the migration warning. Strict warning configuration and a retrying strategy reject the operation. | The outcome depends on configuration. A warning alone does not imply startup failure. |
| LC055 | Omitting the base model callback removes the filter from SQL. | Some overrides intentionally replace the base model. |
| LC056 | The relational SQL generator rejects composition over an EXEC command. | This does not execute a procedure on SQL Server. |
| LC057 | Maximum on an empty non-nullable projection fails. A nullable result represents absence. | Choosing a default value is a domain decision. |
| LC058 | A worker thread sees the transaction only with async flow enabled. | Same-thread continuations can hide the problem. |
| LC059 | Disposing the borrowed connection closes a context-owned in-memory database. | Ownership differs for caller-supplied connections. |
| LC060 | A list wrapped as IQueryable lacks EF async support. The EF query succeeds. | Custom query providers can implement asynchronous execution. |
| LC061 | Cached and freshly compiled delegates return the same count. | Compilation reuse depends on the model and delegate lifetime. |
| LC062 | Blocking and awaiting yield the same scalar result. Separate timeout probes check wait behavior. | Result parity does not demonstrate responsiveness or exception equivalence. |
| LC063 | A user transaction fails under a retrying strategy unless the strategy owns the entire unit. | Retry safety also depends on idempotence and side effects. |
