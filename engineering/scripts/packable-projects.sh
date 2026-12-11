#!/usr/bin/env bash
# Prints the packable projects of the be line, one absolute path per line, sorted: the SCFD family
# (packages/*/*.csproj), the registry-neutral Sources family (sources/*/WoD.Sdk.Beta.Be.Scfd.Sources.*.csproj, the OLX source) and the
# Collection family (sources/*/WoD.Sdk.Beta.Be.Scfd.Collection.csproj and WoD.Sdk.Beta.Be.Scfd.Collection.*.csproj), the Delivery family
# (delivery/*/WoD.Sdk.Beta.Be.Scfd.Delivery.*.csproj) and the to-extract packages bound for repos that
# do not exist yet (to-extract/*/packages/*/*.csproj, named for the target repo, packed on the same line: the
# ECA packages to-extract/eca/packages/*/WoD.Sdk.Beta.Be.Eca.*.csproj among them, and the shared social media packages
# to-extract/eca/packages/SocialMedia/{Abstractions,Validation}; the per-network projects below them are not listed).
# A project whose csproj sets <IsPackable>false</IsPackable> (a to-extract contract SCFD references as a class library
# until it ships as a package) is left out. Directory.Build.props marks the same set packable; publish-packages.yml
# packs it, verify-release-packages.sh checks it.
#
#   packable-projects.sh
set -euo pipefail

root=$(git rev-parse --show-toplevel)
backend=("$root"/engineering/codebase/*.backend-services)

shopt -s nullglob
projects=("${backend[0]}"/packages/*/*.csproj "${backend[0]}"/sources/*/WoD.Sdk.Beta.Be.Scfd.Sources.*.csproj
  "${backend[0]}"/sources/*/WoD.Sdk.Beta.Be.Scfd.Collection.csproj "${backend[0]}"/sources/*/WoD.Sdk.Beta.Be.Scfd.Collection.*.csproj
  "${backend[0]}"/delivery/*/WoD.Sdk.Beta.Be.Scfd.Delivery.*.csproj
  "${backend[0]}"/to-extract/*/packages/*/*.csproj "${backend[0]}"/to-extract/eca/packages/SocialMedia/*/*.csproj)
packable=()
for project in "${projects[@]}"; do
  grep -q '<IsPackable>false</IsPackable>' "$project" || packable+=("$project")
done
[ "${#packable[@]}" -gt 0 ] || { echo "::error::no packable project under ${backend[0]}" >&2; exit 1; }
printf '%s\n' "${packable[@]}" | LC_ALL=C sort
