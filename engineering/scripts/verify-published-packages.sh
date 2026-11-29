#!/usr/bin/env bash
# Polls nuget.org until every package of the family shows at <version>; one deadline for the whole family. The family
# is what packable-projects.sh prints (Harvest.* and Sources.*); --list prints its ids and calls nothing.
#
#   verify-published-packages.sh <version> [timeout-seconds] [poll-seconds]
#   verify-published-packages.sh --list
set -euo pipefail

version=${1:?usage: verify-published-packages.sh <version> [timeout-seconds] [poll-seconds] | --list}
timeout=${2:-900}
poll=${3:-15}

here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
pending=()
while IFS= read -r project; do
  assembly=$(basename "$project" .csproj)
  pending+=("$(tr '[:upper:]' '[:lower:]' <<< "${assembly/WoW.Two.Sdk./WoW2.Sdk.}")")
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
    url="https://api.nuget.org/v3-flatcontainer/$id/$version/$id.$version.nupkg"
    status=$(curl --silent --head --output /dev/null --write-out '%{http_code}' --max-time 20 "$url" || true)
    if [ "$status" = 200 ]; then echo "available: $id $version"; else missing+=("$id"); fi
  done
  [ "${#missing[@]}" -eq 0 ] && { echo "every package is published at $version"; exit 0; }
  pending=("${missing[@]}")
  echo "pending: ${pending[*]}"
  sleep "$poll"
done

echo "::error::not published after ${timeout}s: ${pending[*]}; rerun this check before another release" >&2
exit 1
