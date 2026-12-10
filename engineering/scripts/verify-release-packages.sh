#!/usr/bin/env bash
# Verifies the packed NuGet families before anything is tagged or pushed: one nupkg and snupkg per project
# packable-projects.sh prints (Scfd.*, Scfd.Sources.*, Scfd.Collection[.*], Scfd.Delivery.* and the to-extract SocialMedia.* and Validation.*), each at the release version, MIT, README, the
# release commit, its assembly; family dependencies (SCFD, Sources and Collection, one be line) at the same version; every
# dependency on the be sdk at the core pin; the pure Scfd.Domain package on the BCL; Scfd.Sources.Abstractions on the
# kernel, Files.Abstractions and SocialMedia.Abstractions, Scfd.Sources.Aggregates on Scfd.Sources.Abstractions, the kernel and the be data abstractions,
# Scfd.Collection.Abstractions on the kernel and Scfd.Sources.Abstractions, and Scfd.Abstractions on the kernel, Scfd.Domain,
# Scfd.Sources.Abstractions, Scfd.Collection.Abstractions and the AI contract, none with a framework
# reference; no Scfd.Sources or Scfd.Collection[.*] package on an SCFD engine package or on Scfd.Delivery (the family after
# them); a Scfd.Delivery package on the SDK, the earlier families and its own packages, never an SCFD engine package,
# and Scfd.Delivery.Abstractions on the kernel and Scfd.Sources.Abstractions; a SocialMedia package on the kernel and
# its own packages alone, never on an SCFD package, and its dependents at the release version -- SocialMedia.Validation
# on FluentValidation as well; a Validation package on FluentValidation, the kernel and its own packages alone, never on
# an SCFD package, and its dependents at the release version; test frameworks only in the Testing packages.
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
nupkgs=("$artifacts"/*.nupkg)
snupkgs=("$artifacts"/*.snupkg)
[ "${#projects[@]}" -gt 0 ] || fail "no packable project found"
[ "${#nupkgs[@]}" -eq "${#projects[@]}" ] || fail "expected ${#projects[@]} nupkgs, found ${#nupkgs[@]}"
[ "${#snupkgs[@]}" -eq "${#projects[@]}" ] || fail "expected ${#projects[@]} snupkgs, found ${#snupkgs[@]}"

for project in "${projects[@]}"; do
  assembly=$(basename "$project" .csproj)
  id=${assembly/WoW.Two.Sdk./WoW2.Sdk.}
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

  # Implementation and contract packages reach the SDK directly or through the SCFD or Sources family.
  sdk=$(grep -oE 'dependency id="WoW2\.Sdk\.Beta\.Be(\.Abstractions|\.Data\.Abstractions|\.Testing[A-Za-z.]*)?" version="[^"]+"' <<< "$nuspec" || true)
  family=$(grep -oE 'dependency id="WoW2\.Sdk\.Beta\.Be\.Scfd\.[A-Za-z.]+" version="[^"]+"' <<< "$nuspec" || true)
  social=$(grep -oE 'dependency id="WoW2\.Sdk\.Beta\.Be\.SocialMedia\.[A-Za-z.]+" version="[^"]+"' <<< "$nuspec" || true)
  validation=$(grep -oE 'dependency id="WoW2\.Sdk\.Beta\.Be\.Validation\.[A-Za-z.]+" version="[^"]+"' <<< "$nuspec" || true)
  if [[ "$id" == WoW2.Sdk.Beta.Be.SocialMedia.Validation ]]; then
    # The social media rules take FluentValidation beside the kernel and their own target's packages, never an SCFD
    # package (domain-structure.md § To extract); the contract they check stays free of FluentValidation.
    others=$(grep -oE 'dependency id="[^"]+"' <<< "$nuspec" \
      | grep -vE '^dependency id="(FluentValidation|WoW2\.Sdk\.Beta\.Be(\.Abstractions|\.SocialMedia\.[A-Za-z.]+))"$' || true)
    [ -z "$others" ] || fail "$id: a social media validation package depends on more than FluentValidation, the kernel and its own packages: $others"
    if grep -q 'frameworkReference' <<< "$nuspec"; then fail "$id: a social media validation package carries a framework reference"; fi
  elif [[ "$id" == WoW2.Sdk.Beta.Be.SocialMedia.* ]]; then
    # A to-extract package is free of the host: the kernel and its own target's packages, never an SCFD package
    # (domain-structure.md § To extract). The constants-only start depends on nothing, so no dependency is required.
    others=$(grep -oE 'dependency id="[^"]+"' <<< "$nuspec" \
      | grep -vE '^dependency id="WoW2\.Sdk\.Beta\.Be(\.Abstractions|\.SocialMedia\.[A-Za-z.]+)"$' || true)
    [ -z "$others" ] || fail "$id: a social media package depends on more than the kernel and its own packages: $others"
    if grep -q 'frameworkReference' <<< "$nuspec"; then fail "$id: a social media package carries a framework reference"; fi
  elif [[ "$id" == WoW2.Sdk.Beta.Be.Validation.* ]]; then
    # A to-extract package is free of the host: FluentValidation, the kernel and its own target's packages, never an
    # SCFD package (domain-structure.md § To extract).
    others=$(grep -oE 'dependency id="[^"]+"' <<< "$nuspec" \
      | grep -vE '^dependency id="(FluentValidation|WoW2\.Sdk\.Beta\.Be(\.Abstractions|\.Validation\.[A-Za-z.]+))"$' || true)
    [ -z "$others" ] || fail "$id: a validation package depends on more than FluentValidation, the kernel and its own packages: $others"
    if grep -q 'frameworkReference' <<< "$nuspec"; then fail "$id: a validation package carries a framework reference"; fi
  elif [[ "$id" == WoW2.Sdk.Beta.Be.Scfd.Delivery.* ]]; then
    # The Delivery family comes after Sources and Collection: it depends on the SDK, those families and its own packages,
    # never on an SCFD engine package (sources-family.md). The constants-only start depends on nothing, so no dependency
    # is required.
    engine=$(grep -oE 'dependency id="WoW2\.Sdk\.Beta\.Be\.Scfd[A-Za-z.]*"' <<< "$nuspec" \
      | grep -vE '^dependency id="WoW2\.Sdk\.Beta\.Be\.Scfd\.(Sources\.[A-Za-z.]+|Collection(\.[A-Za-z.]+)?|Delivery\.[A-Za-z.]+)"$' || true)
    [ -z "$engine" ] || fail "$id: a Delivery package depends on an SCFD engine package: $engine"
  elif [[ "$id" == WoW2.Sdk.Beta.Be.Scfd.Sources.Aggregates ]]; then
    # The Sources entities implement the sdk's keyed contract: the kernel and the data abstractions, both BCL-only,
    # beside the Sources contract.
    others=$(grep -oE 'dependency id="[^"]+"' <<< "$nuspec" \
      | grep -vE '^dependency id="WoW2\.Sdk\.Beta\.Be(\.Data|\.Scfd\.Sources)?\.Abstractions"$' || true)
    [ -z "$others" ] || fail "$id: the Sources aggregates depend on more than their allowed packages: $others"
    [ -n "$sdk" ] || fail "$id: no be sdk dependency"
    if grep -q 'frameworkReference' <<< "$nuspec"; then fail "$id: the Sources aggregates carry a framework reference"; fi
  elif [[ "$id" == *.Domain ]]; then
    if grep -Eq 'dependency id=|frameworkReference' <<< "$nuspec"; then
      fail "$id: the pure domain package must use the BCL alone"
    fi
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
  if [ -n "$validation" ] && grep -v "version=\"$version\"" <<< "$validation" | grep -q .; then
    fail "$id: a validation dependency is not at $version"
  fi
  # The Sources and Collection families are registry-neutral: they never depend on the SCFD engine, only on Scfd.Sources.*
  # and Scfd.Collection[.*] (engineering/development/sources-family.md); Scfd.Delivery, the family after them, is an engine
  # package to them.
  if [[ "$id" == WoW2.Sdk.Beta.Be.Scfd.Sources.* || "$id" == WoW2.Sdk.Beta.Be.Scfd.Collection || "$id" == WoW2.Sdk.Beta.Be.Scfd.Collection.* ]] \
    && grep -oE 'dependency id="WoW2\.Sdk\.Beta\.Be\.Scfd[A-Za-z.]*"' <<< "$nuspec" \
      | grep -vE '^dependency id="WoW2\.Sdk\.Beta\.Be\.Scfd\.(Sources\.[A-Za-z.]+|Collection(\.[A-Za-z.]+)?)"$' | grep -q .; then
    fail "$id: a Sources or Collection package depends on an SCFD engine package"
  fi
  if [[ "$id" == *.Abstractions ]]; then
    if [[ "$id" == WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions ]]; then
      allowed='^dependency id="WoW2\.Sdk\.Beta\.Be\.((Files\.)?Abstractions|SocialMedia\.Abstractions)"$'
    elif [[ "$id" == WoW2.Sdk.Beta.Be.Scfd.Collection.Abstractions ]]; then
      allowed='^dependency id="WoW2\.Sdk\.Beta\.Be\.(Abstractions|Scfd\.Sources\.Abstractions)"$'
    elif [[ "$id" == WoW2.Sdk.Beta.Be.Scfd.Delivery.Abstractions ]]; then
      allowed='^dependency id="WoW2\.Sdk\.Beta\.Be\.(Abstractions|Scfd\.Sources\.Abstractions)"$'
    elif [[ "$id" == WoW2.Sdk.Beta.Be.SocialMedia.Abstractions ]]; then
      allowed='^dependency id="WoW2\.Sdk\.Beta\.Be\.Abstractions"$'
    else
      allowed='^dependency id="WoW2\.Sdk\.Beta\.Be\.(Abstractions|Ai\.Abstractions|Scfd\.Domain|Scfd\.Sources\.Abstractions|Scfd\.Collection\.Abstractions|Scfd\.Delivery\.Abstractions)"$'
    fi
    others=$(grep -oE 'dependency id="[^"]+"' <<< "$nuspec" | grep -vE "$allowed" || true)
    [ -z "$others" ] || fail "$id: the contract depends on more than its allowed contracts: $others"
    if grep -q 'frameworkReference' <<< "$nuspec"; then fail "$id: the contract carries a framework reference"; fi
  fi
  if [[ "$id" != *.Testing ]] && grep -Eq 'dependency id="(xunit|Microsoft.NET.Test.Sdk|AwesomeAssertions)' <<< "$nuspec"; then
    fail "$id: a production package depends on a test framework"
  fi
  echo "verified $id $version (core $core)"
done
