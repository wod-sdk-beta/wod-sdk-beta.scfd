#!/usr/bin/env bash
# Prints the packable projects of the be line, one absolute path per line, sorted: the Harvest family
# (packages/*/*.csproj) and the registry-neutral Sources family (sources/*/WoW.Two.Sdk.Beta.Be.Sources.*.csproj).
# Directory.Build.props marks the same set packable; publish-packages.yml packs it, verify-release-packages.sh checks it.
#
#   packable-projects.sh
set -euo pipefail

root=$(git rev-parse --show-toplevel)
backend=("$root"/engineering/codebase/*.backend-services)

shopt -s nullglob
projects=("${backend[0]}"/packages/*/*.csproj "${backend[0]}"/sources/*/WoW.Two.Sdk.Beta.Be.Sources.*.csproj)
[ "${#projects[@]}" -gt 0 ] || { echo "::error::no packable project under ${backend[0]}" >&2; exit 1; }
printf '%s\n' "${projects[@]}" | LC_ALL=C sort
