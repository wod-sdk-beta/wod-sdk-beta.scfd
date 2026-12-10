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
  mkdir -p "$repo/engineering/codebase/scfd.backend-services/$1" "$artifacts" "$content/lib/net11.0"
  git -C "$repo" init -q
  touch "$repo/engineering/codebase/scfd.backend-services/$1/$assembly.csproj"
  printf '<Project><BackendSdkVersion>%s</BackendSdkVersion></Project>\n' "$core" \
    > "$repo/engineering/codebase/scfd.backend-services/Directory.Packages.props"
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

setup packages/Module WoW.Two.Sdk.Beta.Be.Scfd.Module
pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Scfd.Abstractions=$version" \
  "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version" "WoW2.Sdk.Beta.Be.Identity.Auth=11.0.0-beta"
accepts 'independent Identity.Auth version is not an SCFD family dependency'

pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Scfd.Abstractions=11.0.0-beta"
rejects "a family dependency is not at $version" 'mismatched SCFD family dependency is rejected'

pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Scfd.Abstractions=$version" \
  "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=11.0.0-beta"
rejects "a family dependency is not at $version" 'mismatched Sources family dependency is rejected'

pack "WoW2.Sdk.Beta.Be=11.0.0-beta" "WoW2.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects "be sdk floor is not the pin $core" 'mismatched core dependency is rejected'

setup sources/Collection WoW.Two.Sdk.Beta.Be.Scfd.Collection
pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version"
accepts 'a Sources package on the core and its own family is accepted'

pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version" \
  "WoW2.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'a Sources or Collection package depends on an SCFD engine package' 'a Sources or Collection package on an SCFD engine package is rejected'

pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version" \
  "WoW2.Sdk.Beta.Be.Scfd.Delivery.Abstractions=$version"
rejects 'a Sources or Collection package depends on an SCFD engine package' 'a Sources or Collection package on the Delivery family is rejected'

setup sources/Collection.Abstractions WoW.Two.Sdk.Beta.Be.Scfd.Collection.Abstractions
pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version"
accepts 'the Collection contract on the kernel and the Sources contract is accepted'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Files.Abstractions=11.0.2-beta"
rejects 'the contract depends on more than its allowed contracts' 'the Collection contract on the Files abstractions is rejected'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version" \
  "WoW2.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'a Sources or Collection package depends on an SCFD engine package' 'the Collection contract on an SCFD engine package is rejected'

setup sources/Collection.Testing WoW.Two.Sdk.Beta.Be.Scfd.Collection.Testing
pack "WoW2.Sdk.Beta.Be.Testing=$core" "WoW2.Sdk.Beta.Be.Scfd.Collection.Abstractions=$version" \
  "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version"
accepts 'the Collection test kit on the SDK test kit and the Collection and Sources contracts is accepted'

setup sources/Abstractions WoW.Two.Sdk.Beta.Be.Scfd.Sources.Abstractions
pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Files.Abstractions=11.0.2-beta"
accepts 'the Sources contract on the kernel and Files abstractions is accepted'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Files.Client=11.0.2-beta"
rejects 'the contract depends on more than its allowed contracts' 'the Sources contract on the Files client is rejected'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "Microsoft.Extensions.Options=10.0.0"
rejects 'the contract depends on more than its allowed contracts' 'the Sources contract on a third-party package is rejected'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Sources.Aggregates=$version"
rejects 'the contract depends on more than its allowed contracts' 'the Sources contract on the Sources aggregates is rejected'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Collection.Abstractions=$version"
rejects 'the contract depends on more than its allowed contracts' 'the Sources contract on the Collection contract is rejected'

setup sources/Aggregates WoW.Two.Sdk.Beta.Be.Scfd.Sources.Aggregates
pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Data.Abstractions=$core" \
  "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version"
accepts 'the Sources aggregates on the contract, the kernel and the data abstractions are accepted'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Collection=$version"
rejects 'the Sources aggregates depend on more than their allowed packages' 'the Sources aggregates on a Sources implementation are rejected'

setup packages/Abstractions WoW.Two.Sdk.Beta.Be.Scfd.Abstractions
pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Domain=$version" \
  "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version"
accepts 'the SCFD contract on the kernel, its Domain and the Sources contract is accepted'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Domain=$version" \
  "WoW2.Sdk.Beta.Be.Scfd.Collection=$version"
rejects 'the contract depends on more than its allowed contracts' 'the SCFD contract on a Sources implementation is rejected'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Domain=$version" \
  "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version" "WoW2.Sdk.Beta.Be.Scfd.Collection.Abstractions=$version"
accepts 'the SCFD contract on the kernel, its Domain, the Sources contract and the Collection contract is accepted'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Domain=$version" \
  "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version" "WoW2.Sdk.Beta.Be.Scfd.Delivery.Abstractions=$version"
accepts 'the SCFD contract on the kernel, its Domain, the Sources contract and the Delivery contract is accepted'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Domain=$version" \
  "WoW2.Sdk.Beta.Be.Scfd.Delivery.Abstractions=11.0.0-beta"
rejects "a family dependency is not at $version" 'a mismatched Delivery dependency is rejected'

setup delivery/Abstractions WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Abstractions
pack
accepts 'the Delivery contract with no dependency is accepted'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version"
accepts 'the Delivery contract on the kernel and the Sources contract is accepted'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'a Delivery package depends on an SCFD engine package' 'the Delivery contract on an SCFD engine package is rejected'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Collection=$version"
rejects 'the contract depends on more than its allowed contracts' 'the Delivery contract on the Collection edge is rejected'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=11.0.0-beta"
rejects "a family dependency is not at $version" 'a mismatched Sources dependency on the Delivery contract is rejected'

setup to-extract/social-media/packages/Abstractions WoW.Two.Sdk.Beta.Be.SocialMedia.Abstractions
pack
accepts 'the social media constants package with no dependency is accepted'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core"
accepts 'a social media package on the kernel is accepted'

pack "WoW2.Sdk.Beta.Be.Abstractions=$core" "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version"
rejects 'a social media package depends on more than the kernel and its own packages' 'a social media package on a Sources package is rejected'

pack "WoW2.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'a social media package depends on more than the kernel and its own packages' 'a social media package on an SCFD package is rejected'

pack "FluentValidation=12.2.0"
rejects 'a social media package depends on more than the kernel and its own packages' 'a social media contract on FluentValidation is rejected'

setup packages/Module WoW.Two.Sdk.Beta.Be.Scfd.Module
pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Scfd.Abstractions=$version" "WoW2.Sdk.Beta.Be.SocialMedia.Abstractions=$version"
accepts 'an SCFD package on the social media package at the release version is accepted'

pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Scfd.Abstractions=$version" "WoW2.Sdk.Beta.Be.SocialMedia.Abstractions=11.0.0-beta"
rejects "a social media dependency is not at $version" 'a mismatched social media dependency is rejected'

pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Scfd.Abstractions=$version" "WoW2.Sdk.Beta.Be.Validation.Formats=$version"
accepts 'an SCFD package on the validation package at the release version is accepted'

pack "WoW2.Sdk.Beta.Be=$core" "WoW2.Sdk.Beta.Be.Scfd.Abstractions=$version" "WoW2.Sdk.Beta.Be.Validation.Formats=11.0.0-beta"
rejects "a validation dependency is not at $version" 'a mismatched validation dependency is rejected'

setup to-extract/validation/packages/Formats WoW.Two.Sdk.Beta.Be.Validation.Formats
pack "FluentValidation=12.2.0"
accepts 'the validation package on FluentValidation alone is accepted'

pack "FluentValidation=12.2.0" "WoW2.Sdk.Beta.Be.Abstractions=$core"
accepts 'a validation package on FluentValidation and the kernel is accepted'

pack "FluentValidation=12.2.0" "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version"
rejects 'a validation package depends on more than FluentValidation, the kernel and its own packages' 'a validation package on a Sources package is rejected'

pack "FluentValidation=12.2.0" "WoW2.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'a validation package depends on more than FluentValidation, the kernel and its own packages' 'a validation package on an SCFD package is rejected'

pack "FluentValidation=12.2.0" "Microsoft.Extensions.Options=10.0.0"
rejects 'a validation package depends on more than FluentValidation, the kernel and its own packages' 'a validation package on another third-party package is rejected'

setup to-extract/social-media/packages/Validation WoW.Two.Sdk.Beta.Be.SocialMedia.Validation
pack "FluentValidation=12.2.0" "WoW2.Sdk.Beta.Be.SocialMedia.Abstractions=$version"
accepts 'the social media validation package on FluentValidation and the social media contract is accepted'

pack "FluentValidation=12.2.0" "WoW2.Sdk.Beta.Be.SocialMedia.Abstractions=11.0.0-beta"
rejects "a social media dependency is not at $version" 'a mismatched social media contract dependency is rejected'

pack "FluentValidation=12.2.0" "WoW2.Sdk.Beta.Be.SocialMedia.Abstractions=$version" "WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions=$version"
rejects 'a social media validation package depends on more than FluentValidation, the kernel and its own packages' 'a social media validation package on a Sources package is rejected'

pack "FluentValidation=12.2.0" "WoW2.Sdk.Beta.Be.SocialMedia.Abstractions=$version" "WoW2.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'a social media validation package depends on more than FluentValidation, the kernel and its own packages' 'a social media validation package on an SCFD package is rejected'

pack "FluentValidation=12.2.0" "WoW2.Sdk.Beta.Be.SocialMedia.Abstractions=$version" "Microsoft.Extensions.Options=10.0.0"
rejects 'a social media validation package depends on more than FluentValidation, the kernel and its own packages' 'a social media validation package on another third-party package is rejected'
