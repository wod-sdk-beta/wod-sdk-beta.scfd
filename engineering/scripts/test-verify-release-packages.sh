#!/usr/bin/env bash
# Exercises dependency-family boundaries with throwaway packages and repositories, then verifies a real local pack
# of a restored backend; no restore or publish occurs.
set -euo pipefail

script="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/verify-release-packages.sh"
fixture=$(mktemp -d)
trap 'rm -rf "$fixture"' EXIT
version=11.0.1-beta
core=11.0.1-beta
commit=0123456789012345678901234567890123456789

setup() { # setup <folder> <assembly>: a throwaway repository whose one packable project is <folder>/<assembly>.csproj
  assembly=$2
  id=${assembly}
  repo="$fixture/$assembly/repo"
  artifacts="$fixture/$assembly/artifacts"
  content="$fixture/$assembly/content"
  mkdir -p "$repo/engineering/codebase/scfd.backend-services/$1" "$artifacts" "$content/lib/net11.0"
  git -C "$repo" init -q
  touch "$repo/engineering/codebase/scfd.backend-services/$1/$assembly.csproj"
  cat > "$repo/engineering/codebase/scfd.backend-services/Directory.Packages.props" <<XML
<Project>
  <PropertyGroup><BackendSdkVersion>$core</BackendSdkVersion></PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="Cronos" Version="0.10.0" />
    <PackageVersion Include="Microsoft.AspNetCore.SignalR.StackExchangeRedis" Version="11.0.0" />
    <PackageVersion Include="Microsoft.Extensions.AI.Abstractions" Version="10.8.3" />
    <PackageVersion Include="YamlDotNet" Version="18.1.2" />
  </ItemGroup>
</Project>
XML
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

setup packages/Module WoD.Sdk.Beta.Be.Scfd.Module
backend="$repo/engineering/codebase/scfd.backend-services"
mkdir -p "$backend/to-extract/be/packages/Core" "$backend/packages/Staged" "$backend/packages/Private"
touch "$backend/to-extract/be/packages/Core/WoD.Sdk.Beta.Be.ToExtract.csproj" \
  "$backend/to-extract/be/packages/Core/Inherited.csproj" "$backend/packages/Staged/Example.ToExtract.csproj"
printf '<Project><PropertyGroup><IsPackable> False </IsPackable></PropertyGroup></Project>\n' \
  > "$backend/packages/Private/WoD.Sdk.Beta.Be.Scfd.Private.csproj"
pack "WoD.Sdk.Beta.Be=$core"
accepts 'only release candidates pack, excluding staged and explicitly unlisted projects'
pack "WoD.Sdk.Beta.Be=$core" "Inherited=$version"
rejects 'depends on a project that does not pack' 'staged dependencies are rejected even without a suffix'
pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.Private=$version"
rejects 'depends on a project that does not pack' 'private dependencies are rejected regardless of property spacing'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.Abstractions=$version" \
  "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" "WoD.Sdk.Beta.Be.Identity.Auth=11.0.0-beta"
accepts 'independent Identity.Auth version is not an SCFD family dependency'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.Abstractions=11.0.0-beta"
rejects "a family dependency is not at $version" 'mismatched SCFD family dependency is rejected'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.Abstractions=$version" \
  "WoD.Sdk.Beta.Be.Eca.Abstractions=11.0.0-beta"
rejects "a family dependency is not at $version" 'mismatched ECA family dependency is rejected'

pack "WoD.Sdk.Beta.Be=11.0.0-beta" "WoD.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects "be sdk floor is not the pin $core" 'mismatched core dependency is rejected'

setup sources/Collection WoD.Sdk.Beta.Be.Scfd.Collection
pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=$version"
accepts 'a Collection package on the core and the ECA contract is accepted'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" \
  "WoD.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'a Sources or Collection package depends on an SCFD engine package' 'a Collection package on an SCFD engine package is rejected'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" \
  "WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions=$version"
rejects 'a Sources or Collection package depends on an SCFD engine package' 'a Collection package on the Delivery family is rejected'

setup sources/Collection.Abstractions WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions
pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=$version"
accepts 'the Collection contract on the kernel and the ECA contract is accepted'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Files.Abstractions=11.0.2-beta"
rejects 'the contract depends on more than its allowed contracts' 'the Collection contract on the Files abstractions is rejected'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" \
  "WoD.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'a Sources or Collection package depends on an SCFD engine package' 'the Collection contract on an SCFD engine package is rejected'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=11.0.0-beta"
rejects "a family dependency is not at $version" 'the Collection contract on a mismatched ECA contract is rejected'

setup sources/Collection.Testing WoD.Sdk.Beta.Be.Scfd.Collection.Testing
pack "WoD.Sdk.Beta.Be.Testing=$core" "WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions=$version" \
  "WoD.Sdk.Beta.Be.Eca.Abstractions=$version"
accepts 'the Collection test kit on the SDK test kit and the Collection and ECA contracts is accepted'

# Use a release folder for synthetic future ECA packages. The current to-extract tree cannot ship.
setup packages/Eca.Abstractions WoD.Sdk.Beta.Be.Eca.Abstractions
pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Files.Abstractions=11.0.2-beta"
accepts 'the ECA contract on the kernel and Files abstractions is accepted'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Files.Client=11.0.2-beta"
rejects 'the contract depends on more than its allowed contracts' 'the ECA contract on the Files client is rejected'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "Microsoft.Extensions.Options=10.0.0"
rejects 'the contract depends on more than its allowed contracts' 'the ECA contract on a third-party package is rejected'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Eca.Testing=$version"
rejects 'the contract depends on more than its allowed contracts' 'the ECA contract on its test kit is rejected'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Data.Abstractions=$core"
rejects 'an ECA package depends on persistence' 'the ECA contract on SDK data abstractions is rejected'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "Microsoft.EntityFrameworkCore=11.0.0"
rejects 'an ECA package depends on persistence' 'the ECA contract on EF Core is rejected'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions=$version"
rejects 'an ECA package depends on an SCFD package' 'the ECA contract on the Collection contract is rejected'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Eca.Domain=$version"
accepts 'the ECA contract on the kernel and the ECA domain is accepted'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Eca.Domain=11.0.0-beta"
rejects "a family dependency is not at $version" 'the ECA contract on a mismatched ECA domain is rejected'

setup packages/Eca.Domain WoD.Sdk.Beta.Be.Eca.Domain
pack
accepts 'the ECA domain on the BCL alone is accepted'

pack "WoD.Sdk.Beta.Be.Abstractions=$core"
rejects 'the pure domain package must use the BCL alone' 'the ECA domain on the kernel is rejected'

pack "WoD.Sdk.Beta.Be.Platforms.Abstractions=$version"
rejects 'the pure domain package must use the BCL alone' 'the ECA domain on the Platforms contract is rejected'

setup packages/Abstractions WoD.Sdk.Beta.Be.Scfd.Abstractions
pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions=$version"
accepts 'the SCFD contract can use the source models'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Scfd.Domain=$version" \
  "WoD.Sdk.Beta.Be.Eca.Abstractions=$version"
accepts 'the SCFD contract on the kernel, its Domain and the ECA contract is accepted'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Scfd.Domain=$version" \
  "WoD.Sdk.Beta.Be.Scfd.Collection=$version"
rejects 'the contract depends on more than its allowed contracts' 'the SCFD contract on a Collection implementation is rejected'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Scfd.Domain=$version" \
  "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" "WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions=$version"
accepts 'the SCFD contract on the kernel, its Domain, the ECA contract and the Collection contract is accepted'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Scfd.Domain=$version" \
  "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" "WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions=$version"
accepts 'the SCFD contract on the kernel, its Domain, the ECA contract and the Delivery contract is accepted'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Scfd.Domain=$version" \
  "WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions=11.0.0-beta"
rejects "a family dependency is not at $version" 'a mismatched Delivery dependency is rejected'

setup packages/SourceCollection.Abstractions WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions
pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" \
  "WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions=$version"
accepts 'the source contract can use portable declarations and collection policies'

pack "WoD.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'the contract depends on more than its allowed contracts' 'the source contract cannot depend on SCFD wiring'

setup packages/SourceCollection.Aggregates WoD.Sdk.Beta.Be.Scfd.SourceCollection.Aggregates
pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions=$version"
accepts 'source aggregates may use the SDK and source contract'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions=$version" \
  "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Data.Abstractions=$core" \
  "Cronos=0.10.0" "Microsoft.AspNetCore.SignalR.StackExchangeRedis=11.0.0" "Microsoft.Extensions.AI.Abstractions=10.8.3" \
  "YamlDotNet=18.1.2"
accepts 'source aggregates accept centrally pinned dependencies promoted by NuGet'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions=$version" "YamlDotNet=16.3.0"
rejects 'YamlDotNet does not match its central pin' 'a stale promoted dependency is rejected'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions=$version" \
  "WoD.Sdk.Beta.Be.Data.Abstractions=11.0.0-beta"
rejects "be sdk floor is not the pin $core" 'a promoted data contract must match the SDK pin'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions=11.0.0-beta"
rejects "a family dependency is not at $version" 'source aggregates must match the source contract release'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions=$version" \
  "WoD.Sdk.Beta.Be.Data.Abstractions.ToExtract=$version"
rejects 'depends on a project that does not pack' 'staged data contracts still block an aggregate release'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions=$version" \
  "WoD.Sdk.Beta.Be.Scfd.Module=$version"
rejects 'unexpected source aggregate dependency' 'source aggregates must stay independent of the host module'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions=$version" "Microsoft.EntityFrameworkCore=11.0.0"
rejects 'unexpected source aggregate dependency' 'an unrelated package cannot pose as a promoted pin'

setup delivery/Abstractions WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions
pack
accepts 'the Delivery contract with no dependency is accepted'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=$version"
accepts 'the Delivery contract on the kernel and the ECA contract is accepted'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'a Delivery package depends on an SCFD engine package' 'the Delivery contract on an SCFD engine package is rejected'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Scfd.Collection=$version"
rejects 'the contract depends on more than its allowed contracts' 'the Delivery contract on the Collection edge is rejected'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=11.0.0-beta"
rejects "a family dependency is not at $version" 'a mismatched ECA dependency on the Delivery contract is rejected'

setup packages/SocialMedia.Abstractions WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions
pack
accepts 'the social media constants package with no dependency is accepted'

pack "WoD.Sdk.Beta.Be.Abstractions=$core"
accepts 'a social media package on the kernel is accepted'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=$version"
rejects 'a social media package depends on more than the kernel and its own packages' 'a social media package on an ECA package is rejected'

pack "WoD.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'a social media package depends on more than the kernel and its own packages' 'a social media package on an SCFD package is rejected'

pack "FluentValidation=12.2.0"
rejects 'a social media package depends on more than the kernel and its own packages' 'a social media contract on FluentValidation is rejected'

setup packages/Module WoD.Sdk.Beta.Be.Scfd.Module
pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.Abstractions=$version" "WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions=$version"
accepts 'an SCFD package on the social media package at the release version is accepted'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.Abstractions=$version" "WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions=11.0.0-beta"
rejects "a social media dependency is not at $version" 'a mismatched social media dependency is rejected'

setup packages/SocialMedia.Validation WoD.Sdk.Beta.Be.Eca.SocialMedia.Validation
pack "FluentValidation=12.2.0" "WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions=$version"
accepts 'the social media validation package on FluentValidation and the social media contract is accepted'

pack "FluentValidation=12.2.0" "WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions=11.0.0-beta"
rejects "a social media dependency is not at $version" 'a mismatched social media contract dependency is rejected'

pack "FluentValidation=12.2.0" "WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions=$version" "WoD.Sdk.Beta.Be.Eca.Abstractions=$version"
rejects 'a social media validation package depends on more than FluentValidation, the kernel and its own packages' 'a social media validation package on an ECA package is rejected'

pack "FluentValidation=12.2.0" "WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions=$version" "WoD.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'a social media validation package depends on more than FluentValidation, the kernel and its own packages' 'a social media validation package on an SCFD package is rejected'

pack "FluentValidation=12.2.0" "WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions=$version" "Microsoft.Extensions.Options=10.0.0"
rejects 'a social media validation package depends on more than FluentValidation, the kernel and its own packages' 'a social media validation package on another third-party package is rejected'

setup packages/Eca.Abstractions WoD.Sdk.Beta.Be.Eca.Abstractions
pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions=$version"
accepts 'the ECA contract on the kernel and the social media contract is accepted'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions=11.0.0-beta"
rejects "a social media dependency is not at $version" 'a mismatched social media dependency on the ECA contract is rejected'

pack "WoD.Sdk.Beta.Be.Abstractions=$core" "WoD.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'an ECA package depends on an SCFD package' 'the ECA contract on an SCFD package is rejected'

setup packages/Eca.Testing WoD.Sdk.Beta.Be.Eca.Testing
pack "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" "xunit=2.9.2"
accepts 'the ECA test kit on the ECA contract and xunit is accepted'

pack "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" "WoD.Sdk.Beta.Be=$core"
rejects 'an ECA package depends on persistence' 'the ECA test kit on the full SDK is rejected'

pack "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" "WoD.Sdk.Beta.Be.Testing.Data=$core"
rejects 'an ECA package depends on persistence' 'the ECA test kit on SDK data testing is rejected'

pack "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" "Npgsql.EntityFrameworkCore.PostgreSQL=11.0.0"
rejects 'an ECA package depends on persistence' 'the ECA test kit on the PostgreSQL EF provider is rejected'

pack "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" "WoD.Sdk.Beta.Be.Scfd.Module=$version"
rejects 'an ECA package depends on an SCFD package' 'the ECA test kit on the SCFD registry is rejected'

pack "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" "WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions=$version"
rejects 'an ECA package depends on an SCFD package' 'the ECA test kit on the Collection contract is rejected'

pack "WoD.Sdk.Beta.Be.Eca.Abstractions=11.0.0-beta" "xunit=2.9.2"
rejects "a family dependency is not at $version" 'a mismatched ECA contract dependency on the ECA test kit is rejected'

setup sources/Olx WoD.Sdk.Beta.Be.Scfd.Sources.Olx
pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" "WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions=$version" \
  "WoD.Sdk.Beta.Be.Scfd.Collection=$version"
accepts 'the OLX source on the ECA contract and the Collection packages is accepted'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" "WoD.Sdk.Beta.Be.Scfd.Collection=$version" \
  "WoD.Sdk.Beta.Be.Scfd.Abstractions=$version"
rejects 'a Sources or Collection package depends on an SCFD engine package' 'the OLX source on an SCFD engine package is rejected'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=11.0.0-beta" "WoD.Sdk.Beta.Be.Scfd.Collection=$version"
rejects "a family dependency is not at $version" 'a mismatched ECA dependency on the OLX source is rejected'

setup packages/Module WoD.Sdk.Beta.Be.Scfd.Module
pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions=$version" "Microsoft.EntityFrameworkCore=11.0.0"
accepts 'the SCFD module can combine the ECA contract with persistence'

pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract=$version"
rejects 'depends on a project that does not pack' 'a packed package on a to-extract project is rejected'

mkdir -p "$repo/engineering/codebase/scfd.backend-services/packages/Internal"
printf '<Project><PropertyGroup><IsPackable>false</IsPackable></PropertyGroup></Project>\n' \
  > "$repo/engineering/codebase/scfd.backend-services/packages/Internal/WoD.Sdk.Beta.Be.Scfd.Internal.csproj"
pack "WoD.Sdk.Beta.Be=$core" "WoD.Sdk.Beta.Be.Scfd.Internal=$version"
rejects 'depends on a project that does not pack' 'a packed package on a project with IsPackable false is rejected'

# The invented packages above say nothing about what dotnet pack writes, so a restored checkout also packs the release
# projects and verifies them. A checkout with no restore, as CI's release-scripts check has, skips this.
root=$(cd "$(dirname "$script")/../.." && pwd)
git init -q "$fixture/real"
export GIT_DIR="$fixture/real/.git" GIT_WORK_TREE="$root" # a copy of the tree with no .git still has a root
projects=$(bash "$(dirname "$script")/packable-projects.sh")
while IFS= read -r project; do
  [ -f "$(dirname "$project")/obj/project.assets.json" ] || { echo "skip the real pack: restore the backend first"; exit 0; }
done <<< "$projects"
while IFS= read -r project; do
  dotnet pack "$project" -c Release --no-restore -v quiet -o "$fixture/real/packages" \
    -p:Version="$version" -p:RepositoryCommit="$commit" > "$fixture/result" 2>&1 \
    || { cat "$fixture/result"; echo "FAIL real pack of $project" >&2; exit 1; }
done <<< "$projects"

# A dependency on a to-extract project stops a release today. Each is listed and dropped from the copy, so that every
# other rule still judges the real packages.
for package in "$fixture/real/packages"/*.nupkg; do
  nuspec="$(basename "${package%".$version.nupkg"}").nuspec"
  unzip -p "$package" "$nuspec" > "$fixture/real/$nuspec"
  staged=$(sed -n 's|.*dependency id="\([^"]*\.ToExtract\)".*|\1|p' "$fixture/real/$nuspec")
  [ -n "$staged" ] || continue
  echo "note no release passes while ${nuspec%.nuspec} depends on ${staged//$'\n'/ and }"
  sed '/dependency id="[^"]*\.ToExtract"/d' "$fixture/real/$nuspec" > "$fixture/real/stripped"
  mv "$fixture/real/stripped" "$fixture/real/$nuspec"
  (cd "$fixture/real" && zip -q "$package" "$nuspec")
done
bash "$script" "$fixture/real/packages" "$version" "$commit" > "$fixture/result" 2>&1 \
  || { cat "$fixture/result"; echo "FAIL the real packages" >&2; exit 1; }
echo "ok   the real packages pass every other rule ($(grep -c '^verified' "$fixture/result") packed)"
