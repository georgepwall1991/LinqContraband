# Testing LinqContraband rules with Blood

This standalone experiment compares the [managed SQL scanner](../../src/LinqContraband/Analyzers/MaterializationAndProjection/LC031_UnboundedQueryMaterialization/UnboundedQueryMaterializationRawSql.cs) with [Blood 0.0.28](https://github.com/anomalyco/blood/releases/tag/v0.0.28) and checks five other rules against EF Core 10.0.15 on SQLite. The NuGet package has no native dependency.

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
| `2+3` | 5 | 5 | No | No | Yes |

SQLite treats a negative count as unlimited. The comma form puts the offset first. The driver also compares the C# helper with SQLite on 100 generated additions and subtractions using both forms. These handpicked cases cannot estimate production error rates. A plain SQL parameter still counts as bounded even though its runtime value could be negative.

The [Blood scanner](native/rowlimit.blood) agrees with the original 39 fixtures. Two dynamic inputs stop before the SQL helper. Of the 21 added fixtures, Blood differs from the expected C# decision on four. It flags `LIMIT 2+3`, `LIMIT 8-3` and `LIMIT (10) FOR UPDATE`, and misses `TOP 100.0 PERCENT`. Only SQLite queries were executed. Other dialects rely on fixture expectations.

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

`--samples` compiles the sample Data and Samples directories with Roslyn and EF Core 10. It checks that all 63 catalog IDs fire on the original inputs. It then escapes member names, adds parentheses around chained calls and wraps value-returning simple lambda bodies in parentheses in separate runs. [Blood](native/samples.blood) compares sorted observations by rule, file and line including duplicate warnings. These checks can detect syntax sensitivity but cannot prove that a warning present or absent across all versions is correct. They do not port the remaining analyzers to Blood. Review changes in diagnostic locations and overload resolution before classifying a difference as a bug.

After the LC011 correction for escaped configuration names, all four compilations reported the same 153 observations. This comparison uses line numbers, so it cannot distinguish two warnings of the same rule that trade places on one line.

## LC062 timeout experiment

`--waits` compares the C# analyzer with [Blood's whole-millisecond model](native/wait.blood) for two TimeSpan spellings at six tick values. It also times 50 waits per duration on a pending task. On .NET 10.0.16 and 11.0.1, 50 waits at 9,999 ticks took under 0.1 ms total, while 50 at 10,000 ticks took over 50 ms. Timings are illustrative and never used as assertions.

LC062 reported both `new TimeSpan(ticks)` and `TimeSpan.FromTicks(ticks)` at 1 and 9,999 ticks, where the model predicts polling. The existing `NonZeroTimeoutWait_Reports` test explicitly expects a warning at one tick. This experiment leaves that policy intact. The model covers only nonnegative tick values within the tested range.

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
dotnet bin/Release/net10.0/BloodRowLimit.dll --queries
dotnet bin/Release/net10.0/BloodRowLimit.dll --samples
dotnet bin/Release/net10.0/BloodRowLimit.dll --waits
DOTNET_TieredCompilation=0 dotnet bin/Release/net10.0/BloodRowLimit.dll
dotnet test ../../tests/LinqContraband.Tests -c Release -f net10.0 --filter FullyQualifiedName~LC031_UnboundedQueryMaterialization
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

## Verification

All 60 LC031 raw SQL fixtures, 100 generated arithmetic checks and eight targeted SQLite cases passed in C#. Blood passed eight native tests, type checking and lint. The .NET 10 suite passed 7,090 of 7,094 tests in the initial run. The remaining documentation test passed after correcting the release verification heading. The remaining three scanner tests passed with a separate temporary directory and shared compilation disabled. The sandbox had exposed a Git marker at the root of the default temporary directory.

The rule catalog check passed. Sample verification passed on .NET 8, 9 and 10. The standard Release build succeeded. An additional analyzer build with `-p:ContinuousIntegrationBuild=true` returned the exact same 146 diagnostics on the unchanged and updated source after normalizing checkout paths.
