# LC031 row limits in Blood

This experiment ports the SQL decision in [LC031](../../docs/LC031_UnboundedQueryMaterialization.md) to [Blood 0.0.28](https://github.com/anomalyco/blood/releases/tag/v0.0.28). It runs beside LinqContraband at `64ce439`. Roslyn still identifies EF calls, extracts SQL and reports diagnostics. The production analyzer and its NuGet package have no dependency on Blood.

## What changed

The [C# helper](../../src/LinqContraband/Analyzers/MaterializationAndProjection/LC031_UnboundedQueryMaterialization/UnboundedQueryMaterializationRawSql.cs) builds an uppercased token list. Its LIMIT rule accepts the start of a count without checking what follows. The [Blood implementation](native/rowlimit.blood) scans UTF-8 bytes with a cursor, looks ahead a few tokens and accepts a single count followed by the end of the statement or OFFSET. A parenthesized count can contain one literal or parameter. A top-level set operation still invalidates the bound.

[The driver](Program.cs) compiles the 39 existing raw SQL fixture bodies and eight additional examples against EF Core 10.0.15. It runs the real analyzer and compares the helper results with the diagnostics. All 39 fixtures matched. Roslyn rejected two dynamic queries before either helper ran. The focused .NET suite passed 157 tests and the native suite passed three.

## SQLite results

The table shows actual rows returned at two table sizes. A warning means LC031 considers materialization potentially unbounded. The Blood column predicts the warning if only the helper were replaced.

| LIMIT clause | 100 rows | 1,000 rows | C# warning | Blood warning |
|---|---:|---:|---|---|
| `0-1` | 100 | 1,000 | Missed | Yes |
| `5, 0 /* count */ - 1` | 95 | 995 | Missed | Yes |
| `(10)` | 10 | 10 | Extra | No |
| `5, (2)` | 2 | 2 | Extra | No |
| `10` | 10 | 10 | No | No |
| `10 OFFSET 3` | 10 | 10 | No | No |
| `-1` | 100 | 1,000 | Yes | Yes |
| `2+3` | 5 | 5 | No | Extra |

SQLite treats a negative count as unlimited. The comma form puts the offset first. These eight handpicked cases expose two failure modes in C# and one trade-off in Blood. They cannot estimate error rates in application code. Blood declines to evaluate arithmetic, so a positive expression such as `2+3` adds a warning. Both implementations assume a parameter represents a bound even though its runtime value could be negative. Only SQLite was executed. Other dialects are covered by fixture expectations.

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
DOTNET_TieredCompilation=0 dotnet bin/Release/net10.0/BloodRowLimit.dll
dotnet test ../../tests/LinqContraband.Tests -c Release -f net10.0 --filter FullyQualifiedName~LC031_UnboundedQueryMaterialization
```

The driver binds two private methods by name so it can measure the exact baseline without modifying the analyzer. If either method changes signature, update the driver. Failures in fixtures, SQL row counts, expected Blood decisions or native calls stop the run. Known differences from SQLite are printed.

## Performance

Each run starts a fresh process. Both paths receive the same 37 constant SQL strings in fixture order. Each of two warmups and nine timed rounds visits every input 2,000 times per implementation. The order alternates, and the driver checks the number of matches after each round. Measurements are medians in nanoseconds per call.

| Run | Original C# | Blood including UTF-8 encoding, P/Invoke and trap check | Speedup |
|---|---:|---:|---:|
| 1 | 801.8 | 290.5 | 2.76× |
| 2 | 510.5 | 257.3 | 1.98× |
| 3 | 571.3 | 237.3 | 2.41× |

The original allocated 470.3 managed bytes per call on average. The Blood bridge allocated zero managed bytes on these short inputs. It uses a heap buffer when the maximum encoded length exceeds 1,024 bytes. The measurement excludes native allocations, SQL execution, Roslyn and build time. The algorithm changed along with the language, so the speedup cannot be attributed to Blood alone.

The host was a shared Linux x86-64 AMD EPYC 9V74 VM with SDK 10.0.405 and runtime 10.0.16. This machine lacked standalone Clang. A local `BLOOD_CC` adapter used Zig 0.15.2's Clang for compilation and GCC for linking, with Blood targeting Haswell. Timing varied across runs.

## Recommendation

Keep this as an experiment. First test the same streaming scan in managed C# and profile LC031's share of a representative solution build. Review the arithmetic policy before changing diagnostics. Shipping a native library would also require platform-specific builds, IDE loading tests and a fallback when the library is unavailable. Blood is pre-alpha.
