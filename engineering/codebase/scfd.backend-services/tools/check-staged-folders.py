"""Check that each staged folder under to-extract/ builds with nothing but itself and the repository-wide build files.

A folder is copied alone to a temporary folder beside those files, restored from the local NuGet cache and built. A
project reference into another staged folder brings that folder along and is listed. Any other file or project outside
the folder fails it.
"""

import argparse
from concurrent.futures import ThreadPoolExecutor
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import time


ROOT = Path(__file__).resolve().parents[1]
STAGED = "to-extract"
SHARED = ("Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props", "NuGet.config",
          "global.json", ".editorconfig", "SuffixFoldAllowed.txt", "tests.runsettings")
ITEMS = "ProjectReference,Compile,Content,None,EmbeddedResource,AdditionalFiles"
CACHE = Path(os.getenv("NUGET_PACKAGES") or Path.home() / ".nuget" / "packages").resolve()


class Outside(Exception):
    """The folder asked for something it does not hold, or did not build."""


def dotnet(copy, *arguments):
    result = subprocess.run(["dotnet", *arguments], cwd=copy, capture_output=True, text=True,
                            env={**os.environ, "MSBUILDDISABLENODEREUSE": "1"})
    if result.returncode:
        lines = (result.stdout + result.stderr).replace(f"{copy}/", "").splitlines()
        errors = list(dict.fromkeys(line.strip() for line in lines if "error" in line.lower()))
        raise Outside("\n    ".join([f"dotnet {arguments[0]} failed", *(errors or lines)[:8]]))
    return result.stdout


def bring(copy, folder):
    target = copy / STAGED / folder
    if not target.exists():
        shutil.copytree(ROOT / STAGED / folder, target, ignore=shutil.ignore_patterns("bin", "obj", "TestResults", ".idea"))


def closure(copy, folder):
    """Evaluate the folder's projects and every project they reach; return them and the other folders they need."""
    pending = sorted((copy / STAGED / folder).rglob("*.csproj"))
    projects, needs = set(), {}
    while pending:
        project = pending.pop()
        if project in projects:
            continue
        projects.add(project)
        name = project.relative_to(copy).as_posix()
        items = json.loads(dotnet(copy, "msbuild", name, "-nologo", f"-getItem:{ITEMS}"))["Items"]
        for kind, found in items.items():
            for item in found:
                path = Path(item["FullPath"]).resolve()
                if path.is_relative_to(CACHE):
                    continue
                if not path.is_relative_to(copy):
                    raise Outside(f"{name} takes {path}")
                parts = path.relative_to(copy).parts
                if len(parts) == 1 and parts[0] in SHARED:
                    continue
                owner = parts[1] if len(parts) > 2 and parts[0] == STAGED else None
                is_project = kind == "ProjectReference"
                if owner is None or (owner != Path(name).parts[1] and not is_project):
                    raise Outside(f"{name} takes {'/'.join(parts)}")
                if not is_project:
                    continue
                if owner != folder:
                    bring(copy, owner)
                    needs.setdefault(owner, set()).add(path.parent.relative_to(copy / STAGED / owner).as_posix())
                if not path.is_file():
                    raise Outside(f"{name} references the missing project {'/'.join(parts)}")
                pending.append(path)
    return sorted(projects), needs


def check(folder, workspace):
    started = time.monotonic()
    copy = workspace / folder
    (copy / STAGED).mkdir(parents=True)
    for file in SHARED:
        shutil.copy2(ROOT / file, copy / file)
    bring(copy, folder)
    try:
        projects, needs = closure(copy, folder)
        listing = "".join(f'  <Project Path="{project.relative_to(copy).as_posix()}" />\n' for project in projects)
        (copy / "staged.slnx").write_text(f"<Solution>\n{listing}</Solution>\n", encoding="utf-8")
        dotnet(copy, "restore", "staged.slnx", "--source", str(CACHE), "-p:NuGetAudit=false", "-v:q")
        dotnet(copy, "build", "staged.slnx", "--no-restore", "-v:q")
    except Outside as failure:
        return False, f"- {folder}: FAILED, {failure}"
    taken = "; ".join(f"{owner} ({', '.join(sorted(paths))})" for owner, paths in sorted(needs.items()))
    return True, f"- {folder}: builds in {time.monotonic() - started:.0f}s; needs {taken or 'no other staged folder'}"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folders", nargs="*", help="staged folders to check; all of them without one")
    args = parser.parse_args()
    staged = sorted(path.name for path in (ROOT / STAGED).iterdir() if path.is_dir())
    if unknown := set(args.folders) - set(staged):
        parser.error(f"not a staged folder: {', '.join(sorted(unknown))}")

    started = time.monotonic()
    folders = args.folders or staged
    with tempfile.TemporaryDirectory(prefix="staged-") as workspace, ThreadPoolExecutor(max_workers=3) as pool:
        results = list(pool.map(lambda folder: check(folder, Path(workspace).resolve()), folders))
    for _, line in results:
        print(line)
    failed = sum(not ok for ok, _ in results)
    print(f"{len(results) - failed} of {len(results)} staged folders build alone, {time.monotonic() - started:.0f}s")
    return 1 if failed else 0


if __name__ == "__main__":
    raise SystemExit(main())
