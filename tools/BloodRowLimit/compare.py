"""Benchmark two local analyzer assemblies on the same Roslyn samples."""
import argparse
import csv
import os
from pathlib import Path
from statistics import median
import subprocess

from validate import DRIVER, HERE, frameworks


def summarize(rows, pairs, ef):
    grouped = {}
    for row in rows:
        rule, version = row["Rule"], row["Version"]
        if row["EF"] != ef or version not in ("before", "after"):
            raise ValueError(row)
        grouped.setdefault(rule, {}).setdefault(version, []).append(row)
    if set(grouped) != {"All", *(f"LC{i:03}" for i in range(1, 64))}:
        raise ValueError("Incomplete rule set")
    for rule, group in grouped.items():
        record = {"EF": ef, "Rule": rule, "Pairs": pairs}
        findings = set()
        for side in ("before", "after"):
            results = group[side]
            if sorted(int(r["Pair"]) for r in results) != list(range(pairs)):
                raise ValueError(f"Missing or duplicate {rule} measurements")
            findings.update(r["Findings"] for r in results)
        if len(findings) != 1:
            raise ValueError(f"Unstable {rule} findings")
        record["Findings"] = findings.pop()
        for metric in ("ElapsedMs", "AnalyzerMs", "Bytes", "DescriptorBytesPer1000"):
            before, after = (median(float(r[metric]) for r in group[side]) for side in ("before", "after"))
            record["Before" + metric] = round(before, 5)
            record["After" + metric] = round(after, 5)
            record[metric + "ChangePct"] = round(100 * (after - before) / before, 2) if before else ""
        yield record


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--pairs", type=int, default=6)
    args = parser.parse_args()
    if not args.baseline.is_file() or not 3 <= args.pairs <= 100:
        parser.error("Provide a baseline DLL and 3–100 pairs")
    args.output.mkdir(parents=True, exist_ok=False)
    results = []
    for target in frameworks(DRIVER):
        dll = HERE / "bin/Release" / target / "BloodRowLimit.dll"
        path = args.output / (target + ".csv")
        print("Benchmarking", target, flush=True)
        with path.open("w") as log:
            subprocess.run(["dotnet", dll, "--compare", args.baseline.resolve(), str(args.pairs)],
                           cwd=HERE, stdout=log, check=True,
                           env={**os.environ, "DOTNET_TieredCompilation": "0", "DOTNET_PROCESSOR_COUNT": "2"})
        with path.open() as log:
            results.extend(summarize(csv.DictReader(log), args.pairs, target[3:].split(".")[0]))
    with (args.output / "comparison.csv").open("w", newline="") as file:
        writer = csv.DictWriter(file, fieldnames=list(results[0]))
        writer.writeheader()
        writer.writerows(results)


if __name__ == "__main__":
    main()
