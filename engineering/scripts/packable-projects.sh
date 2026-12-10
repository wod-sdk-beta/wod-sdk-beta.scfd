#!/usr/bin/env bash
# Prints the packable projects of the be line, one absolute path per line, sorted: the SCFD family
# (packages/*/*.csproj), the registry-neutral Sources family (sources/*/WoW.Two.Sdk.Beta.Be.Scfd.Sources.*.csproj) and the
# Collection family (sources/*/WoW.Two.Sdk.Beta.Be.Scfd.Collection.csproj and WoW.Two.Sdk.Beta.Be.Scfd.Collection.*.csproj), the Delivery family
# (delivery/*/WoW.Two.Sdk.Beta.Be.Scfd.Delivery.*.csproj) and the to-extract packages bound for repos that
# do not exist yet (to-extract/*/packages/*/*.csproj, named for the target repo, packed on the same line).
# Directory.Build.props marks the same set packable; publish-packages.yml packs it, verify-release-packages.sh checks it.
#
#   packable-projects.sh
set -euo pipefail

root=$(git rev-parse --show-toplevel)
backend=("$root"/engineering/codebase/*.backend-services)

shopt -s nullglob
projects=("${backend[0]}"/packages/*/*.csproj "${backend[0]}"/sources/*/WoW.Two.Sdk.Beta.Be.Scfd.Sources.*.csproj
  "${backend[0]}"/sources/*/WoW.Two.Sdk.Beta.Be.Scfd.Collection.csproj "${backend[0]}"/sources/*/WoW.Two.Sdk.Beta.Be.Scfd.Collection.*.csproj
  "${backend[0]}"/delivery/*/WoW.Two.Sdk.Beta.Be.Scfd.Delivery.*.csproj
  "${backend[0]}"/to-extract/*/packages/*/*.csproj)
[ "${#projects[@]}" -gt 0 ] || { echo "::error::no packable project under ${backend[0]}" >&2; exit 1; }
printf '%s\n' "${projects[@]}" | LC_ALL=C sort
