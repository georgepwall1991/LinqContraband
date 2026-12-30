# Testing LinqContraband rules with Blood

The production change is confined to [LC031](../../docs/LC031_UnboundedQueryMaterialization.md). This standalone experiment compares the [managed SQL scanner](../../src/LinqContraband/Analyzers/MaterializationAndProjection/LC031_UnboundedQueryMaterialization/UnboundedQueryMaterializationRawSql.cs) with [Blood 0.0.28](https://github.com/anomalyco/blood/releases/tag/v0.0.28) and checks five other rules against EF Core 10.0.15 on SQLite. The NuGet package has no native dependency.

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

| Rule | Cases | C# decisions to review | Evidence |
|---|---:|---:|---|
| LC015 | 19 | 8 | An earlier sort disappears before Take. EF emits no outer ORDER BY. |
| LC056 | 40 | 10 | EF rejects composition after a comment adjacent to EXEC or a same-type Cast. |
| LC005 | 19 | 6 | A second OrderBy replaces the first through an intervening operator. |
| LC050 | 19 | 2 | Distinct drops a sort across AsQueryable or Reverse. |
| LC003 | 144 | 16 | Four comparisons per Count variant have the same truth table as !Any. |

Blood matched the provider checks in this corpus. All 42 differences were cases where the corresponding C# diagnostic was absent at the target operation. Many are variants of the same pattern. No behavior changes to these five rules are included.

### Priority and boundaries

1. **LC015 is the strongest correctness lead.** `Users.OrderBy(x => x.Age).Distinct().Take(2)` translates to `SELECT DISTINCT ... LIMIT @p` with no outer ordering. The same gap occurs with a filter after Distinct, Take or Skip before Distinct, and after Union, Intersect, Except or Concat. The upstream sort and earlier pagination should both stop counting once a set operation discards order. Another rule can still report on an earlier call.
2. **LC056 missed 10 translation failures.** `Users.FromSqlRaw("EXEC dbo.GetUsers").Cast<User>().Where(x => x.Id > 0)` still composes over the procedure. A same-type Cast leaves the source unchanged, but the analyzer stops there. A comment right after EXEC or EXECUTE also prevents recognition because the current check expects whitespace. Eight cases involved an adjacent comment and four a same-type Cast, with two overlaps. The driver calls EF Core’s `ToQueryString()` and checks for the non-composable SQL exception. No stored procedure is executed.
3. **LC003 could recommend fewer counts.** `Count() < 1`, `1 > Count()`, `Count() <= 0` and `0 >= Count()` all mean `!Any()`. The 16 cases span Count, LongCount and their async forms. A future fixer needs to negate the result in all four comparisons. Thresholds that distinguish one row from two should stay quiet.
4. **LC005 and LC050 have narrower scopes by design.** LC005 misses resets after Where, identity Select, AsNoTracking, TagWith, AsQueryable and Reverse. Changing the later OrderBy to ThenBy can fail to compile or change the primary sort. LC050 stops at AsQueryable and Reverse. Extending it would require proving the provider survives, especially for in-memory AsQueryable calls.

For ordering, the driver checks the final method name span, compares SQL before and after the last call and executes each query. In these fixtures Age is the first key and Id is the replacement. A nested ORDER BY still matters when it determines a page. The SQL checks depend on the pinned provider's formatting. They do not establish a general SQL parser or uniqueness of sort keys. For count comparisons, six operators, both operand orientations and thresholds 0–2 are tested against 0–3 matching rows. The experiment checks diagnostics only. Automatic fixes need separate validation.

## Reproduce on Linux x86-64

Install the .NET 10 SDK and Blood 0.0.28 with its Clang toolchain. Run from this directory. The native library stays in the ignored build folder.

```sh
dotnet restore --locked-mode
dotnet build -c Release --no-restore
(
  cd native &&
  blood check && blood lint && blood test --release &&
  BLOOD_CPU=haswell blood build --release --emit cdylib -o ../bin/Release/net10.0/librowlimit.so
)
dotnet bin/Release/net10.0/BloodRowLimit.dll --queries
DOTNET_TieredCompilation=0 dotnet bin/Release/net10.0/BloodRowLimit.dll
dotnet test ../../tests/LinqContraband.Tests -c Release -f net10.0 --filter FullyQualifiedName~LC031_UnboundedQueryMaterialization
```

For a three-way benchmark, build the original analyzer in a separate checkout and supply its trusted assembly. The baseline is loaded in an isolated assembly load context. The two private method names in the driver must track the production implementation.

```sh
git worktree add --detach ../../../lc031-before 64ce439
dotnet build ../../../lc031-before/src/LinqContraband -c Release
DOTNET_TieredCompilation=0 dotnet bin/Release/net10.0/BloodRowLimit.dll \
  --baseline ../../../lc031-before/src/LinqContraband/bin/Release/netstandard2.0/LinqContraband.dll
```

## Performance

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
