#!/usr/bin/env python3
"""Reproducible catalog review. Run from any directory with Python 3.10+."""
import argparse
import csv
import json
import os
from pathlib import Path
import random
import shlex
import shutil
import subprocess
import sys
import tempfile
import time
import xml.etree.ElementTree as ET
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
TESTS = ROOT / "tests/LinqContraband.Tests/LinqContraband.Tests.csproj"
DRIVER = HERE / "BloodRowLimit.csproj"


def frameworks(project):
    targets = ET.parse(project).findtext(".//TargetFrameworks")
    if not targets:
        raise ValueError(f"No frameworks declared in {project}")
    return sorted(targets.split(";"), key=lambda tfm: int(tfm[3:].split(".")[0]))


def options():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mode", choices=["full", "review", "explore"], default="full",
                        help="full includes all framework tests, review skips the matrix, explore runs generated probes only")
    parser.add_argument("--seed", type=int, default=random.randrange(1 << 30))
    parser.add_argument("--runs", type=int, default=1, help="number of distinct seeds, sharing setup and fixed checks")
    parser.add_argument("--rounds", type=int, default=2, help="mixed Roslyn mutation rounds per EF target")
    parser.add_argument("--chains", type=int, default=64, help="generated LINQ chains per EF target")
    parser.add_argument("--no-restore", action="store_true", help="reuse already restored packages")
    parser.add_argument("--output", type=Path, help="new output directory, defaults to artifacts/validation/<run>")
    args = parser.parse_args()
    if not (0 <= args.rounds <= 100 and 0 <= args.chains <= 1000 and 0 <= args.seed < 2**31 - 100):
        parser.error("Use 0–100 rounds, 0–1000 chains and a nonnegative 31-bit seed below 2147483548")
    if not 1 <= args.runs <= 1000:
        parser.error("Use 1–1000 runs")
    return args


def check_package(path):
    packages = list(path.glob("*.nupkg"))
    if len(packages) != 1:
        raise ValueError(f"Expected one analyzer package, got {packages}")
    with zipfile.ZipFile(packages[0]) as archive:
        for member in archive.namelist():
            name = member.lower()
            if ("blood" in name or "rowlimit" in name or name.endswith((".so", ".dylib"))
                    or (name.endswith(".dll") and b"rowlimit\0" in archive.read(member))):
                raise ValueError(f"Unexpected experimental dependency in {member}")
        if "analyzers/dotnet/cs/LinqContraband.dll" not in archive.namelist():
            raise ValueError("Analyzer assembly absent")


class Run:
    def __init__(self, args):
        self.args = args
        self.dir = (args.output or ROOT / "artifacts/validation" /
                    f"{time.strftime('%Y%m%d-%H%M%S')}-{args.seed}").resolve()
        self.dir.mkdir(parents=True, exist_ok=False)
        # Each sample round consumes the next seed. Space runs to avoid overlapping rounds.
        self.seeds = [(args.seed + i * 104729) % (2**31 - 100) for i in range(args.runs)]
        self.results = []
        self.rows = []
        self.replay = shlex.join(["python3", "tools/BloodRowLimit/validate.py", "--mode", args.mode,
                                  "--seed", str(args.seed), "--runs", str(args.runs), "--rounds", str(args.rounds), "--chains", str(args.chains)])
        if args.no_restore:
            self.replay += " --no-restore"
        print(self.dir, self.replay, sep="\n", flush=True)
        self.save("running")

    def save(self, status):
        data = {"status": status, "seed": self.args.seed, "seeds": self.seeds, "replay": self.replay, "steps": self.results}
        (self.dir / "results.json").write_text(json.dumps(data, indent=2) + "\n")
        lines = ["# Analyzer validation", "", f"Status **{status}**", "", f"Replay from the repository root with `{self.replay}`.", ""]
        if self.rows:
            lines.extend(["[Per-rule observations, actions, time and allocations](review.csv)", ""])
            with (self.dir / "review.csv").open("w", newline="") as file:
                writer = csv.writer(file)
                writer.writerow(["Framework", "Rule", "Findings", "Median ms", "Managed bytes", "Actions",
                                 "Verified", "Metric", "Observed", "Control", "Blood"])
                writer.writerows(self.rows)
        lines.extend(["| Check | Status | Seconds |", "|---|---|---:|"])
        for r in self.results:
            lines.append(f"| [{r['name']}]({r['name']}.log) | {r['status']} | {r['seconds']:.2f} |")
        for r in self.results:
            if r["status"] != "passed":
                lines.extend(["", "## " + r["name"], "", "~~~text", r["detail"], "~~~"])
        (self.dir / "summary.md").write_text("\n".join(lines) + "\n")

    def step(self, name, command, cwd=ROOT, validate=None, env=None):
        path = self.dir / (name + ".log")
        print(f"Running {name}", flush=True)
        start = time.monotonic()
        command = list(map(str, command))
        code = -1
        try:
            with path.open("w") as log:
                code = subprocess.run(command, cwd=cwd, stdout=log, stderr=subprocess.STDOUT, check=False, env=env).returncode
            if code == 0 and validate:
                validate(path)
        except (OSError, ValueError, KeyError, zipfile.BadZipFile) as error:
            with path.open("a") as log:
                print(error, file=log)
            code = -1
        result = dict(name=name, command=command, cwd=str(cwd.relative_to(ROOT)), exit=code,
                      status="passed" if code == 0 else "failed", seconds=round(time.monotonic() - start, 3))
        if code:
            lines = path.read_text(errors="replace").splitlines()
            evidence = [s for s in lines if any(tag in s for tag in
                        ("lost LC", "added LC", "seed=", "Failed ", ": error ", "FAIL", "AD0001", "warning LC"))]
            result["detail"] = "\n".join(evidence[:20] + lines[-8:])[:8000]
            print(f"Failed {name}, see {path}", flush=True)
        self.results.append(result)
        self.save("running")
        return code == 0

    def collect(self, framework):
        def rows(check, size):
            log = self.dir / f"{framework}-{check}.log"
            result = {}
            for line in log.read_text().splitlines():
                fields = line.split("\t")
                if line.startswith("LC") and len(fields) == size:
                    if fields[0] in result:
                        raise ValueError(f"Duplicate rule in {log}")
                    result[fields[0]] = fields[1:]
            return result

        audit = rows("audit", 6)
        evidence = rows("evidence", 5)
        if not audit or audit.keys() != evidence.keys():
            raise ValueError(f"Audit and evidence disagree for {framework}")
        for rule in sorted(audit):
            self.rows.append([framework, rule, *audit[rule], *evidence[rule]])

    def native(self):
        path = HERE / "native"
        library = self.dir / "librowlimit.so"
        for name, args in (("check", []), ("lint", []), ("test", ["--release"]),
                           ("build", ["--release", "--emit", "cdylib", "-o", library])):
            if not self.step("blood-" + name, ["blood", name, *args], path):
                return False
        return True

    def driver(self, targets, native):
        for tfm in targets:
            dll = HERE / "bin/Release" / tfm / "BloodRowLimit.dll"
            if native:
                # Replace atomically so a second process cannot truncate a mapped library.
                with tempfile.TemporaryDirectory(dir=dll.parent) as staging:
                    staged = Path(staging) / "librowlimit.so"
                    shutil.copyfile(self.dir / "librowlimit.so", staged)
                    staged.replace(dll.parent / staged.name)

            def check(key, *args, validate=None):
                flag = "--audit-blood" if native and key == "audit" else "--" + key
                return self.step(tfm + "-" + key, ["dotnet", dll, flag, *args], HERE, validate)
            if native:
                fixed_passed = False
                for seed in self.seeds:
                    # Only the randomized rewrites change between seeds. Retry the
                    # full sample check if its fixed baseline never succeeded.
                    for key, size in (("samples", self.args.rounds), ("workloads", self.args.chains)):
                        if key == "samples" and fixed_passed and not size:
                            continue
                        name = f"{tfm}-{key}" if len(self.seeds) == 1 else f"{tfm}-{key}-{seed}"
                        flag = "--mixed" if key == "samples" and fixed_passed else "--" + key
                        passed = self.step(name, ["dotnet", dll, flag, size, seed], HERE)
                        if key == "samples" and passed:
                            fixed_passed = True
            if self.args.mode == "explore":
                continue
            check("controls")
            if native:
                self.step(tfm + "-rowlimit", ["dotnet", dll], HERE,
                          env={**os.environ, "DOTNET_TieredCompilation": "0"})
                for key in ("queries", "terminals", "waits", "evidence"):
                    check(key)
            check("audit", validate=(lambda _: self.collect(tfm)) if native else None)

    def solution(self, targets, can_compare):
        run = ["dotnet", "run", "--no-restore", "-c", "Release", "--project"]
        self.step("catalog", [*run, "tools/RuleCatalogDocGenerator", "--", "--check"])
        benchmark = "tools/NPlusOneBenchmark/NPlusOneBenchmark.csproj"
        current = self.step("sqlite", [*run, benchmark, "--", "--check"])
        sarif = self.dir / "nplus.sarif"
        scanned = self.step("scan", [*run, "src/LinqContraband.Scan", "--", benchmark, "--no-restore", "-o", sarif])
        if current and scanned and can_compare:
            self.step("nplus", ["dotnet", HERE / "bin/Release" / targets[0] / "BloodRowLimit.dll", "--nplus", sarif], HERE)
        self.step("package", ["dotnet", "pack", "--no-restore", "-c", "Release", "src/LinqContraband", "-o", self.dir],
                  validate=lambda _: check_package(self.dir))
        if self.args.mode == "full":
            matrix = frameworks(TESTS)
            self.step("sample-builds", [*run, "tools/SampleDiagnosticsVerifier", "--", "--frameworks", *matrix])
            for tfm in matrix:
                self.step("tests-" + tfm, ["dotnet", "test", TESTS, "-c", "Release", "-f", tfm, "--no-restore",
                                          "--results-directory", self.dir, "--logger", f"trx;LogFileName={tfm}.trx"])

    def execute(self):
        os.environ.setdefault("BLOOD_CPU", "haswell")
        targets = frameworks(DRIVER)
        if not self.args.no_restore:
            self.step("restore-driver", ["dotnet", "restore", DRIVER, "--locked-mode"])
            if self.args.mode != "explore":
                self.step("restore-solution", ["dotnet", "restore", "LinqContraband.sln", "--locked-mode"])
        built = self.step("build-driver", ["dotnet", "build", DRIVER, "--no-restore", "-c", "Release"])
        native = self.native()
        if built:
            self.driver(targets, native)
        if self.args.mode != "explore":
            self.solution(targets, built and native)
        failed = any(r["exit"] for r in self.results)
        self.save("failed" if failed else "passed")
        print(self.dir / "summary.md")
        return int(failed)


if __name__ == "__main__":
    sys.exit(Run(options()).execute())
