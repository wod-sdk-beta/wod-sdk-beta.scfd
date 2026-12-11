#!/usr/bin/env bash
# Polls GitHub Packages until every package of the family shows at <version>; one deadline for the whole family. The family
# is what packable-projects.sh prints (Scfd.*, Sources, Collection, Delivery and the to-extract Eca.*, Eca.SocialMedia.* and
# Validation.* packages); --list prints its ids and calls nothing.
#
#   verify-published-packages.sh <version> [timeout-seconds] [poll-seconds]
#   verify-published-packages.sh --list
#
# Env: GH_TOKEN   a token that reads the organization's packages (the workflow's, with packages: read)
set -euo pipefail

version=${1:?usage: verify-published-packages.sh <version> [timeout-seconds] [poll-seconds] | --list}
timeout=${2:-300}
poll=${3:-15}
org=${GITHUB_REPOSITORY_OWNER:-wod-sdk-beta}

here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
pending=()
while IFS= read -r project; do
  pending+=("$(basename "$project" .csproj)")
done < <(cd "$here" && bash packable-projects.sh)
[ "${#pending[@]}" -gt 0 ] || { echo "::error::packable-projects.sh printed no project" >&2; exit 1; }

if [ "$version" = --list ]; then
  printf '%s\n' "${pending[@]}"
  exit 0
fi

deadline=$((SECONDS + timeout))

while [ "${#pending[@]}" -gt 0 ] && [ "$SECONDS" -lt "$deadline" ]; do
  missing=()
  for id in "${pending[@]}"; do
    # A package with no version yet answers 404: that counts as missing, not as a failure.
    names=$(gh api "/orgs/$org/packages/nuget/$id/versions?per_page=100" --jq '.[].name' 2> /dev/null || true)
    if grep -qxF "$version" <<< "$names"; then echo "available: $id $version"; else missing+=("$id"); fi
  done
  [ "${#missing[@]}" -eq 0 ] && { echo "every package is published at $version"; exit 0; }
  pending=("${missing[@]}")
  echo "pending: ${pending[*]}"
  sleep "$poll"
done

echo "::error::not published after ${timeout}s: ${pending[*]}; rerun this check before another release" >&2
exit 1
