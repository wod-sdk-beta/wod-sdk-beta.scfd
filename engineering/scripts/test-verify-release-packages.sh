#!/usr/bin/env bash
# Exercises dependency-family boundaries with throwaway packages and repositories; no restore or publish occurs.
set -euo pipefail

script="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/verify-release-packages.sh"
fixture=$(mktemp -d)
trap 'rm -rf "$fixture"' EXIT
version=11.0.1-beta
core=11.0.1-beta
commit=0123456789012345678901234567890123456789

setup() { # setup <folder> <assembly>: a throwaway repository whose one packable project is <folder>/<assembly>.csproj
  assembly=$2
  id=${assembly/WoW.Two.Sdk./WoW2.Sdk.}
  repo="$fixture/$assembly/repo"
  artifacts="$fixture/$assembly/artifacts"
  content="$fixture/$assembly/content"
  mkdir -p "$repo/engineering/codebase/harvest.backend-services/$1" "$artifacts" "$content/lib/net11.0"
  git -C "$repo" init -q
  touch "$repo/engineering/codebase/harvest.backend-services/$1/$assembly.csproj"
  printf '<Project><BackendSdkVersion>%s</BackendSdkVersion></Project>\n' "$core" \
    > "$repo/engineering/codebase/harvest.backend-services/Directory.Packages.props"
  touch "$content/README.md" "$content/lib/net11.0/$assembly.dll" "$artifacts/$id.$version.snupkg"
}

pack() { # pack <id>=<version>...: the project's one nupkg, depending on exactly these packages
  local dependencies='' pair
  for pair in "$@"; do
    dependencies+="    <dependency id=\"${pair%%=*}\" version=\"${pair#*=}\" />"$'\n'
  done
  cat > "$content/$id.nuspec" <<XML
<?xml version="1.0"?>
<package><metadata>
  <id>$id</id><version>$version</version>
  <license type="expression">MIT</license>
  <repository type="git" commit="$commit" />
  <dependencies><group targetFramework="net11.0">
$dependencies  </group></dependencies>
</metadata></package>
XML
  (cd "$content" && zip -qr "$artifacts/$id.$version.nupkg" .)
}

verify() {
  (cd "$repo" && bash "$script" "$artifacts" "$version" "$commit")
}

accepts() { # accepts <label>: the packed fixture passes
  verify > "$fixture/result" 2>&1 || { cat "$fixture/result"; echo "FAIL $1" >&2; exit 1; }
  echo "ok   $1"
}

rejects() { # rejects <expected error> <label>: the packed fixture fails with the expected error
  if verify > "$fixture/result" 2>&1; then
    echo "FAIL $2 (accepted)" >&2
    exit 1
  fi
  grep -Fq "$1" "$fixture/result" || { cat "$fixture/result"; echo "FAIL $2 (wrong error)" >&2; exit 1; }
  echo "ok   $2"
}

setup packages/Module WoW.Two.Sdk.Beta.Be.Harvest.Module
pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Harvest.Abstractions=$version" \
  "WoW2.Sdk.Beta.Be.Sources.Abstractions=$version" "WoW2.Sdk.Beta.Be.Identity.Auth=11.0.0-beta"
accepts 'independent Identity.Auth version is not a Harvest family dependency'

pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Harvest.Abstractions=11.0.0-beta"
rejects "a family dependency is not at $version" 'mismatched Harvest family dependency is rejected'

pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Harvest.Abstractions=$version" \
  "WoW2.Sdk.Beta.Be.Sources.Abstractions=11.0.0-beta"
rejects "a family dependency is not at $version" 'mismatched Sources family dependency is rejected'

pack "WoW2.Sdk.Beta.Be=11.0.0-beta" "WoW2.Sdk.Beta.Be.Harvest.Abstractions=$version"
rejects "be sdk floor is not the pin $core" 'mismatched core dependency is rejected'

setup sources/Collection WoW.Two.Sdk.Beta.Be.Sources.Collection
pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Sources.Abstractions=$version"
accepts 'a Sources package on the core and its own family is accepted'

pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Sources.Abstractions=$version" \
  "WoW2.Sdk.Beta.Be.Harvest.Abstractions=$version"
rejects 'a Sources package depends on a Harvest package' 'a Sources package on a Harvest package is rejected'

setup sources/Abstractions WoW.Two.Sdk.Beta.Be.Sources.Abstractions
pack "WoW2.Sdk.Beta.Be.Abstractions=$core"
accepts 'the Sources contract on the kernel alone is accepted'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "Microsoft.Extensions.Options=10.0.0"
rejects 'the contract depends on more than its allowed contracts' 'the Sources contract on a third-party package is rejected'

setup packages/Abstractions WoW.Two.Sdk.Beta.Be.Harvest.Abstractions
pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Harvest.Domain=$version" \
  "WoW2.Sdk.Beta.Be.Sources.Abstractions=$version"
accepts 'the Harvest contract on the kernel, its Domain and the Sources contract is accepted'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Harvest.Domain=$version" \
  "WoW2.Sdk.Beta.Be.Sources.Collection=$version"
rejects 'the contract depends on more than its allowed contracts' 'the Harvest contract on a Sources implementation is rejected'
