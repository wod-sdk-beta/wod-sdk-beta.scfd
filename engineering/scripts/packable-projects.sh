#!/usr/bin/env bash
# List the SCFD, Sources, Collection and Delivery release projects without requiring the SDK.
# Directory.Build.props disables packing for the entire to-extract tree, including projects
# which inherit IsPackable. The release verifier separately rejects references to staged code.
set -euo pipefail

# The repository named by the argument, else the current one; a copy without .git is the one holding this script.
root=${1:-$(git rev-parse --show-toplevel 2> /dev/null || (cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd))}
backend=("$root"/engineering/codebase/*.backend-services)

shopt -s nullglob
projects=("${backend[0]}"/packages/*/*.csproj "${backend[0]}"/sources/*/WoD.Sdk.Beta.Be.Scfd.Sources.*.csproj
  "${backend[0]}"/sources/*/WoD.Sdk.Beta.Be.Scfd.Collection.csproj "${backend[0]}"/sources/*/WoD.Sdk.Beta.Be.Scfd.Collection.*.csproj
  "${backend[0]}"/delivery/*/WoD.Sdk.Beta.Be.Scfd.Delivery.*.csproj)
packable=()
for project in "${projects[@]}"; do
  [[ "$project" == *.ToExtract.csproj ]] && continue
  grep -Eiq '<IsPackable>[[:space:]]*false[[:space:]]*</IsPackable>' "$project" || packable+=("$project")
done
[ "${#packable[@]}" -gt 0 ] || { echo "::error::no packable project under ${backend[0]}" >&2; exit 1; }
printf '%s\n' "${packable[@]}" | LC_ALL=C sort
