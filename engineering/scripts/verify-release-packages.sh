#!/usr/bin/env bash
# Verifies the packed NuGet families before anything is tagged or pushed: one nupkg and snupkg per project
# packable-projects.sh prints (Harvest.* and Sources.*), each at the release version, MIT, README, the release commit,
# its assembly; family dependencies (Harvest and Sources, one be line) at the same version; every dependency on the be
# sdk at the core pin; the pure Domain package on the BCL; Sources.Abstractions on the kernel alone and
# Harvest.Abstractions on the kernel, the shared Domain package and Sources.Abstractions, neither with a framework
# reference; no Sources package on any Harvest package; test frameworks only in the Testing packages.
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

  # Implementation and contract packages reach the SDK directly or through the Harvest or Sources family.
  sdk=$(grep -oE 'dependency id="WoW2\.Sdk\.Beta\.Be(\.Abstractions|\.Testing[A-Za-z.]*)?" version="[^"]+"' <<< "$nuspec" || true)
  family=$(grep -oE 'dependency id="WoW2\.Sdk\.Beta\.Be\.(Harvest|Sources)\.[A-Za-z.]+" version="[^"]+"' <<< "$nuspec" || true)
  if [[ "$id" == *.Domain ]]; then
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
  # The Sources family is registry-neutral: it never depends on SCFD (engineering/development/sources-family.md).
  if [[ "$id" == WoW2.Sdk.Beta.Be.Sources.* ]] && grep -Eq 'dependency id="WoW2\.Sdk\.Beta\.Be\.Harvest[A-Za-z.]*"' <<< "$nuspec"; then
    fail "$id: a Sources package depends on a Harvest package"
  fi
  if [[ "$id" == *.Abstractions ]]; then
    if [[ "$id" == WoW2.Sdk.Beta.Be.Sources.* ]]; then
      allowed='^dependency id="WoW2\.Sdk\.Beta\.Be\.Abstractions"$'
    else
      allowed='^dependency id="WoW2\.Sdk\.Beta\.Be\.(Abstractions|Harvest\.Domain|Sources\.Abstractions)"$'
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
