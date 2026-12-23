#!/usr/bin/env bash
# Verifies the packed NuGet families before anything is tagged or pushed: one nupkg and snupkg per project
# packable-projects.sh prints, each at the release version, MIT, README, the
# release commit, its assembly; family dependencies (SCFD, Sources, Collection and ECA, one be line) at the same version; every
# dependency on the be sdk at the core pin; the pure Scfd.Domain and Eca.Domain packages on the BCL; Eca.Abstractions (WoD.Sdk.Beta.Be.Eca.*) on the
# kernel, Files.Abstractions, Eca.Domain and Eca.SocialMedia.Abstractions,
# Scfd.Collection.Abstractions on the kernel and Eca.Abstractions, and Scfd.Abstractions on the kernel, Scfd.Domain,
# Eca.Abstractions, Scfd.Collection.Abstractions and the AI contract, none with a framework
# reference; no ECA package on SCFD, EF Core or the SDK's data packages; no
# Scfd.Sources or Scfd.Collection[.*] package on an SCFD engine package or on Scfd.Delivery (the family after
# them); a Scfd.Delivery package on the SDK, the earlier families and its own packages, never an SCFD engine package,
# and Scfd.Delivery.Abstractions on the kernel and Eca.Abstractions; an Eca.SocialMedia package on the kernel and
# its own packages alone, never on an SCFD package, and its dependents at the release version -- Eca.SocialMedia.Validation
# on FluentValidation as well; test frameworks only in the Testing packages; no packed package
# on a project that does not pack (a *.ToExtract id or a csproj with IsPackable false).
#
#   verify-release-packages.sh <artifact-dir> <version> <commit>
set -euo pipefail

artifacts=${1:?usage: verify-release-packages.sh <artifact-dir> <version> <commit>}
version=${2:?pass the release version}
commit=${3:?pass the release commit}

root=$(git rev-parse --show-toplevel)
backend=("$root"/engineering/codebase/*.backend-services)
core=$(sed -n 's|.*<BackendSdkVersion>\(.*\)</BackendSdkVersion>.*|\1|p' "${backend[0]}/Directory.Packages.props")
[ -n "$core" ] || { echo "BackendSdkVersion not found in Directory.Packages.props" >&2; exit 1; }

fail() { echo "::error::$*" >&2; exit 1; }

shopt -s nullglob
projects=()
while IFS= read -r project; do projects+=("$project"); done \
  < <(bash "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/packable-projects.sh")
# Staged projects inherit IsPackable=false, including any without the usual .ToExtract suffix.
unpackable=()
for folder in "${backend[0]}"/to-extract/*/packages; do
  while IFS= read -r skipped; do unpackable+=("$(basename "$skipped" .csproj)"); done \
    < <(find "$folder" -name '*.csproj' ! -name '*.ToExtract.csproj')
done
while IFS= read -r skipped; do unpackable+=("$(basename "$skipped" .csproj)"); done \
  < <(grep -Eil '<IsPackable>[[:space:]]*false[[:space:]]*</IsPackable>' "${backend[0]}"/packages/*/*.csproj "${backend[0]}"/sources/*/WoD.Sdk.Beta.Be.Scfd.*.csproj \
    "${backend[0]}"/delivery/*/WoD.Sdk.Beta.Be.Scfd.Delivery.*.csproj 2>/dev/null || true)
nupkgs=("$artifacts"/*.nupkg)
snupkgs=("$artifacts"/*.snupkg)
[ "${#projects[@]}" -gt 0 ] || fail "no packable project found"
[ "${#nupkgs[@]}" -eq "${#projects[@]}" ] || fail "expected ${#projects[@]} nupkgs, found ${#nupkgs[@]}"
[ "${#snupkgs[@]}" -eq "${#projects[@]}" ] || fail "expected ${#projects[@]} snupkgs, found ${#snupkgs[@]}"

for project in "${projects[@]}"; do
  assembly=$(basename "$project" .csproj)
  id=${assembly}
  nupkg="$artifacts/$id.$version.nupkg"
  [ -f "$nupkg" ] || fail "missing $id.$version.nupkg"
  [ -f "$artifacts/$id.$version.snupkg" ] || fail "missing $id.$version.snupkg"

  nuspec=$(unzip -p "$nupkg" '*.nuspec')
  files=$(unzip -Z1 "$nupkg")
  grep -Fq "<id>$id</id>" <<< "$nuspec" || fail "$id: wrong id"
  grep -Fq "<version>$version</version>" <<< "$nuspec" || fail "$id: not at $version"
  grep -Fq '<license type="expression">MIT</license>' <<< "$nuspec" || fail "$id: license is not MIT"
  grep -Fq "commit=\"$commit\"" <<< "$nuspec" || fail "$id: repository commit is not $commit"
  grep -Fxq 'README.md' <<< "$files" || fail "$id: README.md not packed"
  grep -Fxq "lib/net11.0/$assembly.dll" <<< "$files" || fail "$id: lib/net11.0/$assembly.dll not packed"

  # A packed package never depends on a project that does not pack: a to-extract project (WoD.Sdk.Beta.Be.*.ToExtract, named for
  # the package it becomes plus .ToExtract, never packed until the repo is refined) or any project whose csproj sets
  # <IsPackable>false</IsPackable>; the dependency would resolve to nothing on the feed.
  unpacked=$(grep -oE 'dependency id="[^"]+\.ToExtract"' <<< "$nuspec" || true)
  for skipped in ${unpackable[@]+"${unpackable[@]}"}; do
    if grep -Fq "dependency id=\"$skipped\"" <<< "$nuspec"; then unpacked+=" $skipped"; fi
  done
  [ -z "$unpacked" ] || fail "$id: depends on a project that does not pack: ${unpacked//$'\n'/ }"

  # Implementation and contract packages reach the SDK directly or through the ECA, SCFD, Sources or Collection family.
  sdk=$(grep -oE 'dependency id="WoD\.Sdk\.Beta\.Be(\.Abstractions|\.Data\.Abstractions|\.Testing[A-Za-z.]*)?" version="[^"]+"' <<< "$nuspec" || true)
  family=$(grep -oE 'dependency id="(WoD\.Sdk\.Beta\.Be\.Scfd|WoD\.Sdk\.Beta\.Be\.Eca)\.[A-Za-z.]+" version="[^"]+"' <<< "$nuspec" \
    | grep -vE 'dependency id="WoD\.Sdk\.Beta\.Be\.Eca\.SocialMedia\.' || true)
  social=$(grep -oE 'dependency id="WoD\.Sdk\.Beta\.Be\.Eca\.SocialMedia\.[A-Za-z.]+" version="[^"]+"' <<< "$nuspec" || true)
  if [[ "$id" == WoD.Sdk.Beta.Be.Eca.SocialMedia.Validation ]]; then
    # The social media rules take FluentValidation beside the kernel and their own target's packages, never an SCFD
    # package (domain-structure.md § To extract); the contract they check stays free of FluentValidation.
    others=$(grep -oE 'dependency id="[^"]+"' <<< "$nuspec" \
      | grep -vE '^dependency id="(FluentValidation|WoD\.Sdk\.Beta\.Be(\.Abstractions|\.Eca\.SocialMedia\.[A-Za-z.]+))"$' || true)
    [ -z "$others" ] || fail "$id: a social media validation package depends on more than FluentValidation, the kernel and its own packages: $others"
    if grep -q 'frameworkReference' <<< "$nuspec"; then fail "$id: a social media validation package carries a framework reference"; fi
  elif [[ "$id" == WoD.Sdk.Beta.Be.Eca.SocialMedia.* ]]; then
    # A to-extract package is free of the host: the kernel and its own target's packages, never an SCFD package
    # (domain-structure.md § To extract). The constants-only start depends on nothing, so no dependency is required.
    others=$(grep -oE 'dependency id="[^"]+"' <<< "$nuspec" \
      | grep -vE '^dependency id="WoD\.Sdk\.Beta\.Be(\.Abstractions|\.Eca\.SocialMedia\.[A-Za-z.]+)"$' || true)
    [ -z "$others" ] || fail "$id: a social media package depends on more than the kernel and its own packages: $others"
    if grep -q 'frameworkReference' <<< "$nuspec"; then fail "$id: a social media package carries a framework reference"; fi
  elif [[ "$id" == WoD.Sdk.Beta.Be.Scfd.Delivery.* ]]; then
    # The Delivery family comes after Sources and Collection: it depends on the SDK, those families and its own packages,
    # never on an SCFD engine package (sources-family.md). The constants-only start depends on nothing, so no dependency
    # is required.
    engine=$(grep -oE 'dependency id="WoD\.Sdk\.Beta\.Be\.Scfd[A-Za-z.]*"' <<< "$nuspec" \
      | grep -vE '^dependency id="WoD\.Sdk\.Beta\.Be\.Scfd\.(Sources\.[A-Za-z.]+|Collection(\.[A-Za-z.]+)?|Delivery\.[A-Za-z.]+)"$' || true)
    [ -z "$engine" ] || fail "$id: a Delivery package depends on an SCFD engine package: $engine"
  elif [[ "$id" == *.Domain ]]; then
    # A pure domain package -- Scfd.Domain, and Eca.Domain below the ECA contract -- uses the BCL alone.
    if grep -Eq 'dependency id=|frameworkReference' <<< "$nuspec"; then
      fail "$id: the pure domain package must use the BCL alone"
    fi
  elif [[ "$id" == WoD.Sdk.Beta.Be.Eca.* ]]; then
    # Keep ECA declarations and test helpers independent of SCFD's source store.
    engine=$(grep -oiE 'dependency id="(WoD\.Sdk\.Beta\.Be\.)?Scfd[^"]*"' <<< "$nuspec" || true)
    [ -z "$engine" ] || fail "$id: an ECA package depends on an SCFD package: $engine"
    storage=$(grep -oiE 'dependency id="(WoD\.Sdk\.Beta\.Be(\.(Testing\.)?Data(\.[^"]+)?)?|Microsoft\.EntityFrameworkCore(\.[^"]+)?|Npgsql(\.[^"]+)?)"' <<< "$nuspec" || true)
    [ -z "$storage" ] || fail "$id: an ECA package depends on persistence: $storage"
    [ -n "$sdk" ] || [ -n "$family" ] || fail "$id: no be sdk or family dependency"
  else
    [ -n "$sdk" ] || [ -n "$family" ] || fail "$id: no be sdk or family dependency"
  fi
  if [ -n "$sdk" ] && grep -v "version=\"$core\"" <<< "$sdk" | grep -q .; then fail "$id: be sdk floor is not the pin $core"; fi
  if [ -n "$family" ] && grep -v "version=\"$version\"" <<< "$family" | grep -q .; then
    fail "$id: a family dependency is not at $version"
  fi
  if [ -n "$social" ] && grep -v "version=\"$version\"" <<< "$social" | grep -q .; then
    fail "$id: a social media dependency is not at $version"
  fi
  # The Sources and Collection families are registry-neutral: they never depend on the SCFD engine, only on Scfd.Sources.*,
  # Scfd.Collection[.*] and ECA (engineering/development/sources-family.md); Scfd.Delivery, the family after them, is an
  # engine package to them.
  if [[ "$id" == WoD.Sdk.Beta.Be.Scfd.Sources.* || "$id" == WoD.Sdk.Beta.Be.Scfd.Collection || "$id" == WoD.Sdk.Beta.Be.Scfd.Collection.* ]] \
    && grep -oE 'dependency id="WoD\.Sdk\.Beta\.Be\.Scfd[A-Za-z.]*"' <<< "$nuspec" \
      | grep -vE '^dependency id="WoD\.Sdk\.Beta\.Be\.Scfd\.(Sources\.[A-Za-z.]+|Collection(\.[A-Za-z.]+)?)"$' | grep -q .; then
    fail "$id: a Sources or Collection package depends on an SCFD engine package"
  fi
  if [[ "$id" == *.Abstractions ]]; then
    if [[ "$id" == WoD.Sdk.Beta.Be.Eca.Abstractions ]]; then
      allowed='^dependency id="WoD\.Sdk\.Beta\.Be\.((Files\.)?Abstractions|Eca\.(Domain|SocialMedia\.Abstractions))"$'
    elif [[ "$id" == WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions ]]; then
      allowed='^dependency id="(WoD\.Sdk\.Beta\.Be\.Abstractions|WoD\.Sdk\.Beta\.Be\.Eca\.Abstractions)"$'
    elif [[ "$id" == WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions ]]; then
      allowed='^dependency id="(WoD\.Sdk\.Beta\.Be\.Abstractions|WoD\.Sdk\.Beta\.Be\.Eca\.Abstractions)"$'
    elif [[ "$id" == WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions ]]; then
      allowed='^dependency id="WoD\.Sdk\.Beta\.Be\.(Abstractions|Eca\.Abstractions|Scfd\.Collection\.Abstractions)"$'
    elif [[ "$id" == WoD.Sdk.Beta.Be.Scfd.Abstractions ]]; then
      allowed='^dependency id="WoD\.Sdk\.Beta\.Be\.(Abstractions|Ai\.Abstractions|Scfd\.Domain|Scfd\.(SourceCollection|Collection|Delivery)\.Abstractions|Eca\.Abstractions)"$'
    elif [[ "$id" == WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions ]]; then
      allowed='^dependency id="WoD\.Sdk\.Beta\.Be\.Abstractions"$'
    else
      allowed='^dependency id="(WoD\.Sdk\.Beta\.Be\.(Abstractions|Ai\.Abstractions|Scfd\.Domain|Scfd\.Collection\.Abstractions|Scfd\.Delivery\.Abstractions)|WoD\.Sdk\.Beta\.Be\.Eca\.Abstractions)"$'
    fi
    others=$(grep -oE 'dependency id="[^"]+"' <<< "$nuspec" | grep -vE "$allowed" || true)
    [ -z "$others" ] || fail "$id: the contract depends on more than its allowed contracts: $others"
    if grep -q 'frameworkReference' <<< "$nuspec"; then fail "$id: the contract carries a framework reference"; fi
  fi
  if [[ "$id" == WoD.Sdk.Beta.Be.Scfd.SourceCollection.Aggregates ]]; then
    # CheckSourceCollectionAggregateReferences restricts direct references. NuGet also promotes centrally
    # pinned dependencies into this nuspec. The shared checks above enforce SDK and family versions.
    others=$(grep -oE 'dependency id="[^"]+"' <<< "$nuspec" \
      | grep -vE '^dependency id="WoD\.Sdk\.Beta\.Be(\.Scfd\.SourceCollection\.Abstractions|\.Abstractions|\.Data\.Abstractions)?"$' \
      | grep -vE '^dependency id="(Cronos|Microsoft\.AspNetCore\.SignalR\.StackExchangeRedis|Microsoft\.Extensions\.AI\.Abstractions|YamlDotNet)"$' || true)
    [ -z "$others" ] || fail "$id: unexpected source aggregate dependency: $others"
    for dependency in Cronos Microsoft.AspNetCore.SignalR.StackExchangeRedis Microsoft.Extensions.AI.Abstractions YamlDotNet; do
      grep -Fq "dependency id=\"$dependency\"" <<< "$nuspec" || continue
      pin=$(awk -F'"' -v name="$dependency" '/<PackageVersion Include=/ && $2 == name {print $4}' "${backend[0]}/Directory.Packages.props")
      if [ -z "$pin" ] || ! grep -Fq "dependency id=\"$dependency\" version=\"$pin\"" <<< "$nuspec"; then
        fail "$id: $dependency does not match its central pin"
      fi
    done
  fi
  if [[ "$id" != *.Testing ]] && grep -Eq 'dependency id="(xunit|Microsoft.NET.Test.Sdk|AwesomeAssertions)' <<< "$nuspec"; then
    fail "$id: a production package depends on a test framework"
  fi
  echo "verified $id $version (core $core)"
done
