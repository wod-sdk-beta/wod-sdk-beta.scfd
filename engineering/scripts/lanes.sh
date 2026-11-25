#!/usr/bin/env bash
# lanes.sh <build|up|rebuild|status|down|logs|instagram> - the two local SCFD lanes, ocharo and haven, run from ONE
# image, harvest:master-local, built from this working tree. Runs from anywhere; macOS bash 3.2 safe.
#
#   build            builds the console on the host (pnpm), then docker build into harvest:master-local (BuildKit)
#   up               both lanes: `up -d --wait` recreates the harvest container from the current image, keeps the volumes
#   rebuild          build, then up, then status: the one command to run after any change
#   status           per lane: container health, URL, and the version and sourceRevision its console reports
#   down             stops and removes both lanes' containers and network; the named volumes stay
#   logs <lane> [..] the lane's harvest logs (default: the last 200 lines; pass -f to follow)
#   instagram <lane> asks (token and account ID hidden, Graph version shown, default v24.0), writes the three
#                    HARVEST_INSTAGRAM_* keys into the lane's .env, recreates only that lane's harvest container
#
# A lane is the Compose project scfd-lane-<lane> with local-lanes/<lane>/.env (ignored; generated, never printed).
# See engineering/deployment/local-lanes/local-lanes.md.
#
# Test seam, for `instagram` only (any other subcommand refuses it): LANES_ENV_DIR=<dir> reads and writes
# <dir>/<lane>/.env instead of the real lanes' files, and LANES_NO_DOCKER=1 skips every docker call, so the write logic
# runs with fake values and no container; LANES_ENV_DIR is accepted only together with LANES_NO_DOCKER=1.
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo_root="$(cd "$script_dir/../.." && pwd)"
lanes_dir="$repo_root/engineering/deployment/local-lanes"
env_dir="${LANES_ENV_DIR:-$lanes_dir}"
frontend="$repo_root/engineering/codebase/harvest.frontend-services"
console_dist="$frontend/apps/web/dist"
image="harvest:master-local"
lanes="ocharo haven"

die() { printf 'lanes.sh: %s\n' "$*" >&2; exit 1; }

usage() {
  sed -n '2,14p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//' >&2
  exit 2
}

need_docker() { docker info >/dev/null 2>&1 || die "Docker is not running"; }

env_file() { printf '%s/%s/.env' "$env_dir" "$1"; }

check_lane() {
  case "$1" in ocharo|haven) ;; *) die "unknown lane '$1' (ocharo or haven)" ;; esac
  [ -f "$(env_file "$1")" ] || die "missing $(env_file "$1") (see local-lanes.md, § Env files)"
}

# One non-secret value of a lane's env file (the port, the worker flag); callers never ask for a key or a password.
env_value() { sed -n "s/^$2=//p" "$(env_file "$1")" | head -n 1; }

compose() {
  local lane="$1"; shift
  docker compose -p "scfd-lane-$lane" -f "$lanes_dir/compose.yml" --env-file "$(env_file "$lane")" "$@"
}

# The newest engineering/planning/version-track/v{X.Y}/ folder, read at run time, without the leading v.
newest_track() {
  local dir
  for dir in "$repo_root"/engineering/planning/version-track/v*/; do
    [ -d "$dir" ] && basename "$dir"
  done | sed 's/^v//' | sort -t. -k1,1n -k2,2n | tail -n 1
}

cmd_build() {
  need_docker
  local track short sha version
  track="$(newest_track)"
  [ -n "$track" ] || die "no engineering/planning/version-track/v{X.Y}/ folder"
  short="$(git -C "$repo_root" rev-parse --short HEAD)"
  sha="$(git -C "$repo_root" rev-parse HEAD)"
  version="$track-local.$short"
  printf 'building %s  APP_VERSION=%s  VCS_REF=%s\n' "$image" "$version" "$sha"
  # The console is built on the host, from the working tree's own node_modules: the pinned @wow-two-beta/fe lacks
  # exports the tree uses, so the main Dockerfile's console stage cannot build it. Typecheck, then vite, which reads
  # APP_VERSION and VCS_REF into harvest-console.json. Nothing is installed; a failure stops here.
  command -v pnpm >/dev/null 2>&1 || die "pnpm is not on PATH (the console is built on the host)"
  [ -d "$frontend/node_modules" ] || die "no node_modules in $frontend; install them first (pnpm install there)"
  printf 'building the console on the host (%s)\n' "$frontend"
  (cd "$frontend" && APP_VERSION="$version" VCS_REF="$sha" pnpm --filter "@harvest/web..." build) \
    || die "the host console build failed; no image was built"
  grep -q "\"version\":\"$version\"" "$console_dist/harvest-console.json" \
    || die "$console_dist/harvest-console.json does not carry version $version"
  DOCKER_BUILDKIT=1 docker build \
    --file "$lanes_dir/Dockerfile.local" \
    --build-context "console=$console_dist" \
    --build-arg "APP_VERSION=$version" \
    --build-arg "VCS_REF=$sha" \
    --tag "$image" \
    "$repo_root/engineering/codebase"
}

cmd_up() {
  need_docker
  docker image inspect "$image" >/dev/null 2>&1 || die "no image $image; run: lanes.sh build"
  local lane
  for lane in $lanes; do check_lane "$lane"; done
  # The Haven lane carries a snapshot with live schedules for OLX, Joymee and BirBir: its worker stays off.
  [ "$(env_value haven HARVEST_WORKER_ENABLED)" = "false" ] \
    || die "haven lane: HARVEST_WORKER_ENABLED must be false (the snapshot's live schedules would harvest from this machine)"
  for lane in $lanes; do
    printf 'up %s (scfd-lane-%s)\n' "$lane" "$lane"
    compose "$lane" up -d --wait --wait-timeout 240
  done
}

cmd_status() {
  need_docker
  local lane port url cid state health db_health body version revision worker rc=0
  for lane in $lanes; do
    check_lane "$lane"
    port="$(env_value "$lane" HARVEST_HTTP_PORT)"
    url="http://127.0.0.1:$port/"
    worker="off"; [ "$(env_value "$lane" HARVEST_WORKER_ENABLED)" = "true" ] && worker="on"
    cid="$(compose "$lane" ps -q harvest 2>/dev/null || true)"
    state="absent"; health="-"; db_health="-"
    if [ -n "$cid" ]; then
      state="$(docker inspect -f '{{.State.Status}}' "$cid")"
      health="$(docker inspect -f '{{if .State.Health}}{{.State.Health.Status}}{{else}}none{{end}}' "$cid")"
      cid="$(compose "$lane" ps -q database 2>/dev/null || true)"
      [ -n "$cid" ] && db_health="$(docker inspect -f '{{if .State.Health}}{{.State.Health.Status}}{{else}}none{{end}}' "$cid")"
    fi
    version="-"; revision="-"
    if body="$(curl --silent --fail --max-time 5 "${url}harvest-console.json" 2>/dev/null)"; then
      version="$(printf '%s' "$body" | sed -n 's/.*"version":"\([^"]*\)".*/\1/p')"
      revision="$(printf '%s' "$body" | sed -n 's/.*"sourceRevision":"\([^"]*\)".*/\1/p')"
      [ -n "$version" ] || version="-"
      [ -n "$revision" ] || revision="-"
    fi
    printf '%-7s host=%s/%s database=%s worker=%s  %s  version=%s sourceRevision=%s\n' \
      "$lane" "$state" "$health" "$db_health" "$worker" "$url" "$version" "$revision"
    { [ "$health" = "healthy" ] && [ "$version" != "-" ]; } || rc=1
  done
  return "$rc"
}

cmd_down() {
  need_docker
  local lane
  for lane in $lanes; do
    check_lane "$lane"
    printf 'down %s (volumes kept)\n' "$lane"
    compose "$lane" down
  done
}

cmd_logs() {
  [ $# -ge 1 ] || usage
  need_docker
  local lane="$1"; shift
  check_lane "$lane"
  if [ $# -eq 0 ]; then set -- --tail 200; fi
  compose "$lane" logs "$@" harvest
}

# Sets the three Instagram keys in a lane's env file. Every other line stays as it is and where it is; a key already
# there is replaced in place (a repeated one is dropped), a missing one is appended. The values only pass through shell
# builtins, never an argument list. The new file is made next to the old one (mode 600) and moved over it, so the swap
# is atomic.
set_instagram_env() {
  local file="$1" token="$2" account="$3" version="$4" tmp line key val seen=" "
  [ -r "$file" ] || die "cannot read $file; nothing was written"
  tmp="$(umask 077 && mktemp "$file.XXXXXX")" || die "cannot create a temp file next to $file"
  trap 'rm -f "$tmp"' EXIT
  {
    while IFS= read -r line || [ -n "$line" ]; do
      case "$line" in
        HARVEST_INSTAGRAM_ACCESS_TOKEN=*)            key=HARVEST_INSTAGRAM_ACCESS_TOKEN; val="$token" ;;
        HARVEST_INSTAGRAM_PROFESSIONAL_ACCOUNT_ID=*) key=HARVEST_INSTAGRAM_PROFESSIONAL_ACCOUNT_ID; val="$account" ;;
        HARVEST_INSTAGRAM_API_VERSION=*)             key=HARVEST_INSTAGRAM_API_VERSION; val="$version" ;;
        *) printf '%s\n' "$line"; continue ;;
      esac
      case "$seen" in *" $key "*) continue ;; esac
      seen="$seen$key "
      printf '%s=%s\n' "$key" "$val"
    done < "$file" || die "cannot read $file; nothing was written"
    [[ "$seen" == *" HARVEST_INSTAGRAM_ACCESS_TOKEN "* ]] \
      || printf 'HARVEST_INSTAGRAM_ACCESS_TOKEN=%s\n' "$token"
    [[ "$seen" == *" HARVEST_INSTAGRAM_PROFESSIONAL_ACCOUNT_ID "* ]] \
      || printf 'HARVEST_INSTAGRAM_PROFESSIONAL_ACCOUNT_ID=%s\n' "$account"
    [[ "$seen" == *" HARVEST_INSTAGRAM_API_VERSION "* ]] \
      || printf 'HARVEST_INSTAGRAM_API_VERSION=%s\n' "$version"
  } > "$tmp" || die "cannot write $tmp; nothing was written"
  chmod 600 "$tmp"
  mv -f "$tmp" "$file"
  trap - EXIT
}

# Trims the blanks a paste carries around a value.
trim() {
  local s="$1"
  s="${s#"${s%%[![:space:]]*}"}"
  printf '%s' "${s%"${s##*[![:space:]]}"}"
}

cmd_instagram() {
  [ $# -eq 1 ] || usage
  local lane="$1" token account version file token_chars='^[A-Za-z0-9_.~+/=|-]+$'
  check_lane "$lane"
  file="$(env_file "$lane")"
  { [ -r "$file" ] && [ -w "${file%/*}" ]; } || die "cannot read $file or write next to it; nothing was asked"
  if [ "${LANES_NO_DOCKER:-}" != 1 ]; then
    need_docker
    docker image inspect "$image" >/dev/null 2>&1 || die "no image $image; run: lanes.sh build"
  fi
  printf 'Instagram connection for the %s lane; the token and the account ID are hidden, never printed.\n' "$lane" >&2
  printf 'Access token (Meta Graph): ' >&2
  IFS= read -rs token || true; printf '\n' >&2
  token="$(trim "$token")"
  [ -n "$token" ] || die "the access token is empty; nothing was written"
  # What a token holds, and nothing an env file or Compose would read as syntax (quote, $, #, blank).
  [[ "$token" =~ $token_chars ]] \
    || die "the access token holds a character an env file cannot carry; nothing was written"
  printf 'Instagram PROFESSIONAL account ID, digits (not a Facebook Page ID): ' >&2
  IFS= read -rs account || true; printf '\n' >&2
  account="$(trim "$account")"
  [[ "$account" =~ ^[0-9]+$ ]] \
    || die "the account ID must be digits only (the Instagram professional account ID); nothing was written"
  printf 'Graph API version [v24.0]: ' >&2
  IFS= read -r version || true
  version="$(trim "$version")"
  version="${version:-v24.0}"
  [[ "$version" =~ ^v[0-9]+\.0$ ]] || die "the Graph version must look like v24.0; nothing was written"

  set_instagram_env "$file" "$token" "$account" "$version"
  printf 'set in %s (mode 600):\n' "$file"
  printf '  HARVEST_INSTAGRAM_ACCESS_TOKEN             %s chars\n' "${#token}"
  printf '  HARVEST_INSTAGRAM_PROFESSIONAL_ACCOUNT_ID  %s chars\n' "${#account}"
  printf '  HARVEST_INSTAGRAM_API_VERSION              %s\n' "$version"
  if [ "${LANES_NO_DOCKER:-}" = 1 ]; then
    printf 'restart skipped (LANES_NO_DOCKER=1)\n'
    return 0
  fi
  # Only this lane's harvest container: Compose sees the changed environment and recreates it; the image is not built.
  printf 'restart %s (scfd-lane-%s, harvest only)\n' "$lane" "$lane"
  compose "$lane" up -d --no-build --wait --wait-timeout 240 harvest \
    || die "the restart failed; the values are saved, run: lanes.sh up"
  printf 'restart done\n'
}

[ $# -ge 1 ] || usage
sub="$1"; shift
if [ "$sub" != instagram ] && { [ -n "${LANES_ENV_DIR:-}" ] || [ "${LANES_NO_DOCKER:-}" = 1 ]; }; then
  die "LANES_ENV_DIR and LANES_NO_DOCKER are test seams for the instagram subcommand only"
fi
if [ -n "${LANES_ENV_DIR:-}" ] && [ "${LANES_NO_DOCKER:-}" != 1 ]; then
  die "LANES_ENV_DIR needs LANES_NO_DOCKER=1, so a test never reaches a real lane's container"
fi
case "$sub" in
  build)     cmd_build ;;
  up)        cmd_up ;;
  rebuild)   cmd_build; cmd_up; cmd_status ;;
  status)    cmd_status ;;
  down)      cmd_down ;;
  logs)      cmd_logs "$@" ;;
  instagram) cmd_instagram "$@" ;;
  *)         usage ;;
esac
