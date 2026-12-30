# Testing LinqContraband rules with Blood

This standalone experiment compares the [managed SQL scanner](../../src/LinqContraband/Analyzers/MaterializationAndProjection/LC031_UnboundedQueryMaterialization/UnboundedQueryMaterializationRawSql.cs) with [Blood 0.0.28](https://github.com/anomalyco/blood/releases/tag/v0.0.28) and tests additional rules with EF Core 10.0.15 and 11.0.1 on SQLite. The NuGet package has no native dependency.

## Run the automated review

From the repository root on Linux x86-64 with Python 3.10+, the .NET 11 SDK, runtimes 8–11 and Blood 0.0.28 with its linker installed, run

```sh
python3 tools/BloodRowLimit/validate.py
```

The default run restores locked packages, builds the isolated driver and Blood library, and runs the following checks.

- Discover the catalog and analyze the samples on EF 10 and 11. Compare the original diagnostics with four fixed syntax changes and two seeded combinations. Blood checks the expected diagnostic owner and a separate safe control for every rule after each rewrite. Check [behavioral pairs for each rule](Review.md).
- Generate 64 distinct chains of two to six LINQ operators per target. Compile a query loop and a save loop per chain. Compare predicted iterations in Blood, actual SQLite commands and Roslyn diagnostics. Also run the fixed workload, SQL, ordering, terminal and wait probes.
- Time the analyzers and record managed allocation estimates. Apply each offered sample action independently, compile the result and require fewer matching diagnostics in the document and project.
- Check generated docs, the SQLite N+1 corpus, scanner output and package contents. Verify the sample manifest and run the test project for every declared framework.

Each run creates a directory under `artifacts/validation/` with a replay command, `summary.md`, `results.json`, logs and, when the audit and runtime checks complete, `review.csv`. Full runs also save TRX results. Independent steps continue after failures. A failed check returns a nonzero exit code. Pass a new directory name to `--output` to choose the destination. Use `--no-restore` to skip initial restores after setup. The sample verifier still restores its temporary copy.

Use `--runs` to repeat the generated checks with distinct seeds in one process. For example, to run ten seeds on each EF target, use

```sh
python3 tools/BloodRowLimit/validate.py --mode explore --runs 10 --chains 160 --rounds 2
```

The runner builds once, then runs the sample and workload probes for each seed. The four fixed sample changes run once per EF target after a successful check. Each new seed still tests the original and mixed variants, and all fixed workload probes. With zero mixed rounds the runner skips duplicate sample checks. Review and full mode run the other checks once. The first seed is random unless supplied. Each subsequent seed advances by 104729 modulo 2147483548. The report records every seed in `results.json` and names the logs by seed. A failed probe leaves the remaining runs enabled and makes the final exit code nonzero. To replay one failure, keep the same chain count and rounds and pass its log's seed with `--runs 1`. Runs are bounded to 1–1000. No background service is installed.

For shorter iterations, run either command below. Omit the seed to explore new combinations. Reproduce with the same checkout and SDK.

```sh
python3 tools/BloodRowLimit/validate.py --mode explore --seed 1729 --chains 128 --rounds 2
python3 tools/BloodRowLimit/validate.py --mode review --seed 1729
```

Explore runs only the sample transformations and loop workloads after setup. Review skips the framework tests and sample builds. Seed 1729 with 128 chains exposed 22 erroneous LC007 and LC010 warnings when one item was added to an empty sequence. The driver prints the C# body and plan on a mismatch.

Generated syntax checks test consistency. Only the loop generator creates new runtime workloads. Extending provider coverage to new rules requires an independent expected behavior and a control. A mismatch needs review before changing a rule or accepting new expectations. The runner leaves production source and expectations unchanged. Timings include Roslyn and depend on machine load. Code action checks cannot prove semantic equivalence for every application.

## Compare two C# analyzer builds

Keep a Release copy of the previous `LinqContraband.dll` outside the output directory. Build the new driver and run the comparison on an idle machine. Use a trusted local baseline because Roslyn runs its analyzers in the benchmark process.

```sh
dotnet build tools/BloodRowLimit -c Release
python3 -B tools/BloodRowLimit/compare.py /absolute/path/to/previous/LinqContraband.dll artifacts/paired --pairs 6
```

The driver loads both versions into separate assembly contexts with the same Roslyn dependencies. On each EF target it times all rules together, then each rule alone, using the same compiled sample project. Analysis runs serially with tiered JIT disabled and two logical processors visible. It discards one warmup per version and alternates order. A mismatch in reported IDs, locations, severity, messages or properties fails the run. A deliberate behavior change on a sample needs independent review. The EF 11 LC051 measurement covers deferral to EF1004.

The target CSVs contain raw measurements. In `comparison.csv`, negative changes mean lower medians. `ElapsedMs` includes the Roslyn driver. `AnalyzerMs` sums Roslyn's analyzer execution telemetry. `Bytes` measures managed allocations for the full analysis including Roslyn, across all threads. `DescriptorBytesPer1000` is a separate same-thread measurement of 1,000 reads of the supported diagnostic list per analyzer. Use the `All` row for combined costs because isolated runs repeat Roslyn setup. Small timing differences can reflect scheduling, GC or JIT effects. This comparison does not invoke Blood, apply fixes or execute SQL.

## LC031 row limits

The old scanner at `64ce439` built a list of uppercase strings. It accepted the start of a count without checking what followed. The new C# scanner reads tokens directly from the original string and checks the complete count. It also handles a single addition or subtraction of integer literals when the result is nonnegative and fits in a signed 64-bit integer.

[The driver](Program.cs) runs the analyzer against all 60 raw SQL fixtures and eight probes. Roslyn still identifies EF calls and extracts constant SQL. The table shows actual row counts on two database sizes. “Yes” means the analyzer reports unbounded materialization. Blood predicts what would happen if only the SQL helper were replaced.

| LIMIT clause | 100 rows | 1,000 rows | Old C# | New C# | Blood |
|---|---:|---:|---|---|---|
| `0-1` | 100 | 1,000 | No | Yes | Yes |
| `5, 0 /* count */ - 1` | 95 | 995 | No | Yes | Yes |
| `(10)` | 10 | 10 | Yes | No | No |
| `5, (2)` | 2 | 2 | Yes | No | No |
| `10` | 10 | 10 | No | No | No |
| `10 OFFSET 3` | 10 | 10 | No | No | No |
| `-1` | 100 | 1,000 | Yes | Yes | Yes |
| `2+3` | 5 | 5 | No | No | No |

SQLite treats a negative count as unlimited. The comma form puts the offset first. The driver also compares both scanners with SQLite on 100 generated additions and subtractions using both forms. These handpicked cases cannot estimate production error rates. A plain SQL parameter still counts as bounded even though its runtime value could be negative.

The [Blood scanner](native/rowlimit.blood) checks one literal addition or subtraction, rejects overflow and negative counts, accepts a trailing FOR clause and conservatively rejects decimal TOP. The driver now fails on differences in all 60 fixtures, the eight SQLite cases and 100 generated arithmetic checks. Two dynamic fixtures stop at C# constant extraction. Only SQLite queries were executed. Other dialects rely on fixture expectations.

## Five more rules

[QueryProbes.cs](QueryProbes.cs) compiles the same C# used for both Roslyn analysis and EF execution. It checks 241 individual decisions. The [ordering model](native/ordering.blood) tracks whether a sort exists and whether a page has already used it. The [count model](native/counts.blood) classifies comparisons as equivalent to Any, equivalent to !Any, or requiring another predicate. For LC056, the SQL lexer also checks the leading keyword. Blood receives normalized operations. It does not parse C# or resolve symbols.

| Rule | Cases | Original misses | Evidence |
|---|---:|---:|---|
| LC015 | 19 | 8 | An earlier sort disappears before Take. EF emits no outer ORDER BY. |
| LC056 | 40 | 10 | EF rejects composition after a comment adjacent to EXEC or a same-type Cast. |
| LC005 | 19 | 6 | A second OrderBy replaces the first through an intervening operator. |
| LC050 | 19 | 2 | Distinct drops a sort across AsQueryable or Reverse. |
| LC003 | 144 | 16 | Four comparisons per Count variant have the same truth table as !Any. |

Blood matched the provider checks in this corpus. All 42 differences were cases where the corresponding C# diagnostic was absent at the target operation. Many are variants of the same pattern. The revised C# rules match all 241 decisions. The driver fails on a discrepancy. LC005 leaves indirect resets for manual review because replacing OrderBy with ThenBy can change intent or fail to compile. LC056 checks translation with ToQueryString without executing a stored procedure.

For ordering, the driver checks the final method name span, compares SQL before and after the last call and executes each query. In these fixtures Age is the first key and Id is the replacement. A nested ORDER BY still matters when it determines a page. The SQL checks depend on the pinned provider's formatting. They do not establish a general SQL parser or uniqueness of sort keys. For count comparisons, six operators, both operand orientations and thresholds 0–2 are tested against 0–3 matching rows. The experiment checks diagnostics only. Automatic fixes need separate validation.

## Catalog comparison

`--samples` compiles the sample Data and Samples directories with Roslyn. The baseline must cover the 63 catalog IDs on EF Core 10. On EF Core 11 the baseline must cover 62 because LC051 defers to EF1004, which is checked separately by SampleDiagnosticsVerifier. Four independent rewrites escape identifiers outside attributes, parenthesize local and parameter receivers, parenthesize chained calls and parenthesize value-returning simple lambda bodies. [Blood](native/samples.blood) compares sorted observations by rule, file and line including duplicate warnings. These checks can detect syntax sensitivity but cannot prove that a warning present or absent across all versions is correct. They do not port the remaining analyzers to Blood. Review changes in diagnostic locations and overload resolution before classifying a difference as a bug.

All five compilations produced 153 observations on EF Core 10 and 152 on EF Core 11. The driver fails if any rewrite changes the observations. This comparison uses line numbers, so it cannot distinguish two warnings of the same rule that trade places on one line.

## LC057 and LC060 terminal checks

`--terminals` generates 57 C# methods, analyzes them and runs the compiled methods against the selected EF Core version. [Blood](native/terminal.blood) predicts the outcome from the provider and the order of filters, defaults, guards and projections. The driver fails on an unexpected exception, a provider disagreement or a diagnostic mismatch.

- 33 LINQ to Objects cases apply ToListAsync, CountAsync or MaxAsync after AsQueryable. The initial ten source shapes exposed 21 missed LC060 reports. SkipWhile adds three further probes.
- 24 SQLite cases apply MinAsync, MaxAsync, AverageAsync or SumAsync to a table containing one row. A filter removes it. Checking before the filter missed three failures. Supplying a default after the filter gave three unnecessary warnings. The probes also check nullable projections, a guard after the filter and filtering again after DefaultIfEmpty.

## LC062 timeout experiment

`--waits` compares two TimeSpan spellings at nine tick counts with [Blood's whole-millisecond model](native/wait.blood). Task.Wait truncates the timeout to whole milliseconds. The analyzer now treats 1 and 9,999 ticks as polls, while -10,000 ticks is the infinite sentinel. The driver checks all 18 decisions and times 50 waits per nonnegative duration on a pending task. It never executes negative waits. Timings are illustrative and never used as assertions.

## Repeated work, navigation loading and concurrency

`--workloads` compiles [173 fixed methods](WorkloadChecks.cs) against EF Core, runs the four Roslyn analyzers, then executes the same methods in isolated SQLite databases. [Blood](native/workload.blood) receives a sequence of operations for each method. The driver checks the runtime result first, then the number of diagnostics on the method.

- LC007 and LC010 each have 46 foreach inputs and four Select callbacks. A reader interceptor counts the SELECTs and SQLite INSERTs with RETURNING. Each save adds one new row. The original analyzers reported 20 loops and four callbacks with at most one command. The append and two-element controls check that genuine repetition still reports. A further 32 input shapes per rule combine Take or TakeLast with Skip, SkipLast, DefaultIfEmpty and additions. These exposed 36 false positives. The driver copies one seeded SQLite database into private connections for each case and indexes diagnostics by method and rule.
- LC045 has 65 cases. A row has a known owner whose key is 1. The driver checks whether the materialized navigation yields that key. It tests explicit and automatic includes, clearing tracked state and 49 combinations of tracking switches on the preload and subsequent query. Nine original decisions disagreed with EF.
- LC046 has eight cases. An interceptor suspends the first read until the generated method yields to the driver. A second read started on that same context before awaiting the first triggers EF's concurrency exception. Sequential awaits and separate contexts complete successfully. The original rule missed the overlap through a property returning `Set<Row>()`.

These are bounded models. They do not infer arbitrary loop sizes, evaluate arbitrary getters or simulate a database scheduler.

## Reproduce on Linux x86-64

Install the .NET 11 SDK, .NET 10 runtime and Blood 0.0.28 with its Clang toolchain. Run from this directory. The native library stays in the ignored build folder.

```sh
dotnet restore --locked-mode
dotnet build -c Release --no-restore
(
  cd native &&
  blood check && blood lint && blood test --release &&
  BLOOD_CPU=haswell blood build --release --emit cdylib -o ../bin/Release/net10.0/librowlimit.so
)
cp bin/Release/net10.0/librowlimit.so bin/Release/net11.0/
for framework in net10.0 net11.0; do
  dll="bin/Release/$framework/BloodRowLimit.dll"
  for check in --workloads --queries --terminals --samples --waits --evidence --controls --audit; do
    dotnet "$dll" "$check" || exit 1
  done
  DOTNET_TieredCompilation=0 dotnet "$dll" || exit 1
done
dotnet test ../../tests/LinqContraband.Tests -c Release -f net11.0 --filter 'FullyQualifiedName~LC031_|FullyQualifiedName~LC057_|FullyQualifiedName~LC060_|FullyQualifiedName~LC062_'
```

For a three-way benchmark, build the original analyzer in a separate checkout and supply its trusted assembly. The baseline is loaded in an isolated assembly load context. The reflected method names in the driver must track the production implementation.

```sh
git worktree add --detach ../../../lc031-before 64ce439
dotnet build ../../../lc031-before/src/LinqContraband -c Release
DOTNET_TieredCompilation=0 dotnet bin/Release/net10.0/BloodRowLimit.dll \
  --baseline ../../../lc031-before/src/LinqContraband/bin/Release/netstandard2.0/LinqContraband.dll
```

## LC056 performance

The baseline command also times the managed `StartsWithExec` helper on eight unchanged SQL prefixes using the same warmup and rotation policy. With SDK 11.0.101 and runtime 10.0.16, the original and updated pairs were 86.0 → 83.2, 134.1 → 68.2 and 48.6 → 47.9 median ns per call. Both implementations recorded zero managed heap bytes per call on this runtime. The old source builds a keyword array, but removing it produced no measured heap savings. Concurrent tests and the short corpus make the timing too noisy to claim a reliable speedup.

## LC031 performance

Each fresh process times the same 37 original constant SQL strings in fixture order. Each of two warmups and nine timed rounds visits every input 2,000 times per implementation. The order rotates, and the driver checks the number of matches after each round. Results are median nanoseconds per call.

| Run | Original C# | Updated C# | Blood with UTF-8 and interop | C# speedup |
|---|---:|---:|---:|---:|
| 1 | 870.0 | 437.2 | 311.0 | 1.99× |
| 2 | 624.9 | 371.2 | 273.7 | 1.68× |
| 3 | 672.0 | 381.5 | 302.2 | 1.76× |

The median of the three paired speedups was 1.76×. Managed allocations fell from 470.3 bytes per call to zero for the C# scanner. The Blood bridge also allocated zero managed bytes on this short corpus. It uses a heap buffer for longer strings. The measurement excludes native allocations, Roslyn, SQL execution and build time. The timing applies to this helper only.

The host was a shared Linux x86-64 AMD EPYC 9V74 VM, SDK 10.0.405, runtime 10.0.16. The final three processes ran after the full suite. The first overlapped the end of a scanner test rerun. This machine lacked standalone Clang, so a local `BLOOD_CC` adapter used Zig 0.15.2's Clang for compilation and GCC for linking. Blood targeted Haswell. The compiler is pre-alpha.

## Initial LC031 verification

All 60 LC031 raw SQL fixtures, 100 generated arithmetic checks and eight targeted SQLite cases passed in C#. Blood passed eight native tests, type checking and lint. The .NET 10 suite passed 7,090 of 7,094 tests in the initial run. The remaining documentation test passed after correcting the release verification heading. The remaining three scanner tests passed with a separate temporary directory and shared compilation disabled. The sandbox had exposed a Git marker at the root of the default temporary directory.

The rule catalog check passed. Sample verification passed on .NET 8, 9 and 10. The standard Release build succeeded. An additional analyzer build with `-p:ContinuousIntegrationBuild=true` returned the exact same 146 diagnostics on the unchanged and updated source after normalizing checkout paths.

## N+1 checks

Run the benchmark with `--check` and scan its project from the repository root. From this directory run `dotnet run -c Release -f net10.0 -- --nplus /absolute/path/to/scan.sarif` with the native library built. The optional driver checks the scanner against all 154 measured cases. For the 17 original differences it also compares both SQLite counts against [Blood's cardinality model](native/roundtrips.blood). The inputs describe the seed and the query plan by hand. Roslyn resolves calls in the C# analyzer. Blood does not parse C# or infer database cardinalities from source.

## Independent checks across the catalog

[Rule-by-rule observations and limits](Review.md)

Run each check from this directory on the two frameworks shown above. The production assembly and NuGet package have no dependency on this project or its native library.

- `--controls` compiles [63 hand-written controls](SafeControls.cs) against the actual EF references. Each is a case where one rule should stay quiet. The test fails on any matching warning or analyzer crash. Other rules may legitimately have advice for that method.
- `--samples` checks coverage on the original catalog examples and uses Blood to compare diagnostics after four syntax-preserving rewrites. EF 11 delegates LC051 to EF1004.
- `--evidence` measures [query behavior](ProviderEvidence.cs), [query shapes and writes](ProviderEvidence.Queries.cs) and [context lifetime and model behavior](ProviderEvidence.Lifetime.cs). The [Blood checks](native/evidence.blood) compare each pair against a separately specified expectation. Each output row gives the rule, unit, original observation, control observation and verdict. An observation of 1 for a failure means the expected exception occurred.
- `--audit` runs one analyzer at a time on the sample workspace. It also exercises [eligible fix examples](FixProbes.cs). The host excludes EF's analyzers and explicitly disables overlap deferral for LC018 and LC034. LC022 uses an additional core-only EF project because modern relational EF translates nested ToList. A space-separated set of rule IDs after `--audit` limits the run. Each offered action, including each nested alternative, starts from the original solution. The edited project must compile and produce fewer diagnostics from that rule both overall and in the edited document. A missing action for a fixable rule fails the run, except for EF 11's delegated LC051.

The TSV audit output includes median elapsed milliseconds and process-wide managed bytes allocated per analysis. Each measurement follows one warm-up and takes the median of three runs against the same compilation. Timings include Roslyn scheduling and analyzer infrastructure. Compilation setup and code actions are outside the timed region. Shared-machine timings are unsuitable for attributing small speed differences. Allocations include Roslyn's work and exclude native memory. The LC022 core-only project is smaller than the other inputs.

### Evidence boundaries

The controls, published samples and runtime observations are separate programs. The Blood checks validate measured effects and expected relations. They do not implement Roslyn binding. Provider observations cover SQLite on EF Core 10 and 11. DI lifetime validation, frozen membership and ambient transaction flow are CLR checks. Equality of counts or membership checks the represented inputs only. SQL shape and row counts do not establish a faster execution plan. The execution-strategy and concurrency probes deliberately force the relevant conditions. LC056 checks composability without executing a stored procedure. LC054 also checks strict warnings and a retrying strategy on a real migration in a fresh in-memory SQLite database.

The code action audit checks compilation and diagnostic removal on sampled sites. With Blood available, the runner uses `--audit-blood` to compare sorted document IDs for every action. It rejects a rise in the target rule's count in any document, even if the overall count falls. Counts cannot identify a warning moved within the same file. The standalone `--audit` option retains its managed checks. The evidence driver also reverses each directional pair or breaks equality and checks that Blood rejects the contradictory observation. The repository's fixture suite separately checks expected edits, refusal cases and Fix All where covered. Neither establishes semantic equivalence on arbitrary applications. Cache key cardinality, global tracking, model conventions, implicit lazy loading and provider-specific translations can all change a result. The scanner needs the other project's build facts to recognize cross-project calls.
