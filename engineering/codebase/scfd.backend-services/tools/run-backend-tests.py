"""Build one SCFD CI job and run each selected test project, retaining all failures."""

import argparse
from collections import Counter
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile
import time
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
SOLUTION = ROOT / "Scfd.BackendServices.slnx"


def report(line):
    print(line, flush=True)
    if summary := os.getenv("GITHUB_STEP_SUMMARY"):
        with open(summary, "a", encoding="utf-8") as stream:
            print(line, file=stream)


def build_target(projects, whole_solution, folder):
    if whole_solution:
        return SOLUTION
    if len(projects) == 1:
        return projects[0]
    # A solution filter builds the selected dependency graphs in one invocation.
    target = folder / "checks.slnf"
    target.write_text(json.dumps({"solution": {
        "path": str(SOLUTION),
        "projects": [project.relative_to(ROOT).as_posix() for project in projects],
    }}), encoding="utf-8")
    return target


def test_name(test):
    # Theory arguments can include arbitrary input. Keep only the method name.
    return re.sub(r"[^a-zA-Z0-9_.+]", "_", test.get("testName", "").partition("(")[0])[:240]


def run_suite(project, results, configuration="Debug"):
    started = time.monotonic()
    result = subprocess.run([
        "dotnet", "test", str(project), "--no-build", "--configuration", configuration, "--blame-hang-timeout", "5m",
        "--results-directory", str(results), "--logger", "trx;LogFileName=tests.trx",
    ], cwd=ROOT)
    elapsed = time.monotonic() - started
    try:
        root = ET.parse(results / "tests.trx")
        summary = root.find("{*}ResultSummary")
        counters = root.find("{*}ResultSummary/{*}Counters")
        if summary is None or counters is None:
            raise ValueError("incomplete TRX")
        passed, failed, total = (int(counters.attrib[key]) for key in ("passed", "failed", "total"))
        errors = any(int(counters.get(key, "0")) for key in ("error", "timeout", "aborted", "passedButRunAborted"))
    except (OSError, ET.ParseError, KeyError, ValueError):
        report(f"- `{project.stem}` failed after {elapsed:.1f}s (exit {result.returncode}, missing or invalid TRX)")
        return False

    records = root.findall("{*}Results/{*}UnitTestResult")
    outcomes = Counter(record.get("outcome") for record in records)
    # The TRX counters leave a skipped test out of notExecuted, so only its result says it was skipped.
    skipped = outcomes["NotExecuted"]
    completed = (summary.get("outcome") == "Completed" and not errors
                 and len(records) == total == passed + failed + skipped and outcomes["Passed"] == passed)
    ok = result.returncode == 0 and completed and passed > 0 and failed == 0 and skipped == 0
    report(f"- `{project.stem}` {'passed' if ok else 'failed'} in {elapsed:.1f}s "
           f"({passed} passed, {failed} failed, {skipped} skipped, exit {result.returncode}"
           f"{'' if completed else ', run incomplete or failed'})")
    if not ok:
        failures = {test_name(test) for test in records if test.get("outcome") not in ("Passed", "NotExecuted")}
        for name in sorted(failures):
            report(f"  - Failed `{name}`")
        for name in sorted({test_name(test) for test in records if test.get("outcome") == "NotExecuted"}):
            report(f"  - Skipped `{name}`")
    if records:
        slowest = max(records, key=lambda test: test.get("duration", ""))
        duration = slowest.get("duration", "")
        if re.fullmatch(r"[0-9:.]+", duration):
            report(f"  - Slowest `{test_name(slowest)}` ({duration})")
    return ok


def unit_projects(solution):
    """Select the solution's unit and architecture tiers, including projects awaiting SDK extraction."""
    return sorted(ROOT / path for project in ET.parse(solution).iter("Project")
                  if (path := project.attrib["Path"].replace("\\", "/")).endswith(
                      (".Tests.Unit.csproj", ".Tests.Architecture.csproj")))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    build = parser.add_mutually_exclusive_group()
    build.add_argument("--solution", action="store_true", help="also compile all hosts and tools")
    build.add_argument("--prebuilt", choices=("Debug", "Release"), help="reuse an existing build")
    parser.add_argument("--unit", action="store_true", help="include all unit and architecture projects")
    parser.add_argument("directories", nargs="*")
    args = parser.parse_args()
    projects = unit_projects(SOLUTION) if args.unit else []
    if args.unit and not projects:
        parser.error("no unit or architecture projects in the solution")
    for directory in args.directories:
        matches = list((ROOT / directory).glob("*.csproj"))
        if len(matches) != 1 or matches[0] in projects:
            parser.error(f"expected one distinct test project in {directory}")
        projects.append(matches[0])
    if not projects or len({project.stem for project in projects}) != len(projects):
        parser.error("expected at least one test project with a distinct name per suite")

    # Keep this invocation's TRX files and hang diagnostics apart from stale local results.
    results = ROOT / "TestResults"
    results.mkdir(exist_ok=True)
    run = Path(tempfile.mkdtemp(dir=results))
    if not args.prebuilt:
        target = build_target(projects, args.solution, run)
        for step, flags in (("restore", []), ("build", ["--no-restore"])):
            started = time.monotonic()
            result = subprocess.run(["dotnet", step, str(target), *flags], cwd=ROOT)
            report(f"- `dotnet {step}` took {time.monotonic() - started:.1f}s (exit {result.returncode})")
            if result.returncode:
                return result.returncode

    outcomes = [run_suite(project, run / project.stem, args.prebuilt or "Debug") for project in projects]
    return 0 if all(outcomes) else 1


if __name__ == "__main__":
    raise SystemExit(main())
