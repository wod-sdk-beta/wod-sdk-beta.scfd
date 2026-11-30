#!/usr/bin/env bash
# Tests the env file writer behind `lanes.sh instagram` through its test seam (LANES_ENV_DIR, LANES_NO_DOCKER=1), in
# throwaway folders with fake values: keys replaced in place, a repeated key dropped, missing keys appended, every other
# line kept, mode 600, no temp file left and no value printed; a bad answer, a bad lane and a misused seam leave the file
# untouched. A docker stub first on PATH fails the run if lanes.sh ever calls docker. macOS bash 3.2 safe.
set -euo pipefail

lanes="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/lanes.sh"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
failures=0

mkdir -p "$work/bin"
printf '#!/bin/sh\necho "docker $*" >> "%s/docker-calls"\nexit 1\n' "$work" > "$work/bin/docker"
chmod +x "$work/bin/docker"

ok() { echo "ok   $1"; }
fail() { echo "FAIL $1: $2"; failures=$((failures + 1)); }

setup() { # setup <case> <content>: <work>/<case>/ocharo/.env with this content, mode 644
  mkdir -p "$work/$1/ocharo"
  printf '%s' "$2" > "$work/$1/ocharo/.env"
  chmod 644 "$work/$1/ocharo/.env"
  cp "$work/$1/ocharo/.env" "$work/$1.before"
}

run_lanes() { # run_lanes <case> <stdin> <lanes.sh args...>: runs lanes.sh with the seam set; output in <case>.out
  local name=$1 answers=$2
  shift 2
  printf '%s' "$answers" > "$work/$name.in"
  PATH="$work/bin:$PATH" LANES_ENV_DIR="$work/$name" LANES_NO_DOCKER=1 bash "$lanes" "$@" \
    < "$work/$name.in" > "$work/$name.out" 2>&1
}

no_temp_left() { [ -z "$(find "$work/$1/ocharo" -name '.env.*')" ]; }

expect_written() { # expect_written <case> <description> <expected file content> <secret>...
  local name=$1 description=$2 expected=$3 secret
  shift 3
  printf '%s' "$expected" > "$work/$name.expected"
  if ! cmp -s "$work/$name.expected" "$work/$name/ocharo/.env"; then
    fail "$description" "the file differs from the expected lines"
    diff "$work/$name.expected" "$work/$name/ocharo/.env" || true
  elif [ -z "$(find "$work/$name/ocharo/.env" -perm 600)" ]; then
    fail "$description" "the file is not mode 600"
  elif ! no_temp_left "$name"; then
    fail "$description" "a temp file was left next to the env file"
  else
    for secret in "$@"; do
      if grep -qF -- "$secret" "$work/$name.out"; then
        fail "$description" "the output printed a value"
        return
      fi
    done
    ok "$description"
  fi
}

expect_refused() { # expect_refused <case> <description> <message part> <stdin> <lanes.sh args...>
  local name=$1 description=$2 message=$3 answers=$4
  shift 4
  if run_lanes "$name" "$answers" "$@"; then
    fail "$description" "lanes.sh succeeded"
  elif ! grep -qF -- "$message" "$work/$name.out"; then
    fail "$description" "expected '$message', got: $(tail -n 1 "$work/$name.out")"
  elif [ -f "$work/$name.before" ] && ! cmp -s "$work/$name.before" "$work/$name/ocharo/.env"; then
    fail "$description" "the env file changed"
  elif [ -f "$work/$name.before" ] && [ -z "$(find "$work/$name/ocharo/.env" -perm 644)" ]; then
    fail "$description" "the env file's mode changed"
  elif [ -d "$work/$name/ocharo" ] && ! no_temp_left "$name"; then
    fail "$description" "a temp file was left next to the env file"
  else
    ok "$description"
  fi
}

lane_file=$'# ocharo lane\nSCFD_HTTP_PORT=18451\nSCFD_INSTAGRAM_ACCESS_TOKEN=old-token\nSCFD_WORKER_ENABLED=true\n'
lane_file+=$'SCFD_INSTAGRAM_ACCESS_TOKEN=older-token\n'

# Padded answers are trimmed; the version defaults to v24.0.
setup append "$lane_file"
if run_lanes append $'  EAAGfake.token_1+/=|~-  \n 17841400000000001 \n\n' instagram ocharo; then
  expect_written append "replaces a key in place, drops its repeat, appends the missing keys" \
    $'# ocharo lane\nSCFD_HTTP_PORT=18451\nSCFD_INSTAGRAM_ACCESS_TOKEN=EAAGfake.token_1+/=|~-\n'$'SCFD_WORKER_ENABLED=true\nSCFD_INSTAGRAM_PROFESSIONAL_ACCOUNT_ID=17841400000000001\nSCFD_INSTAGRAM_API_VERSION=v24.0\n' \
    'EAAGfake.token_1+/=|~-' 17841400000000001
else
  fail "replaces a key in place, drops its repeat, appends the missing keys" "lanes.sh failed: $(tail -n 1 "$work/append.out")"
fi

# Every key already there, the last line without a newline, a version given.
setup replace $'SCFD_INSTAGRAM_API_VERSION=v23.0\nSCFD_INSTAGRAM_PROFESSIONAL_ACCOUNT_ID=1\nSCFD_HTTP_PORT=18451\nSCFD_INSTAGRAM_ACCESS_TOKEN=old'
if run_lanes replace $'fake-token-2\n42\nv25.0\n' instagram ocharo; then
  expect_written replace "replaces every key where it stands and keeps a last line without a newline" \
    $'SCFD_INSTAGRAM_API_VERSION=v25.0\nSCFD_INSTAGRAM_PROFESSIONAL_ACCOUNT_ID=42\nSCFD_HTTP_PORT=18451\nSCFD_INSTAGRAM_ACCESS_TOKEN=fake-token-2\n' \
    fake-token-2
else
  fail "replaces every key where it stands and keeps a last line without a newline" "lanes.sh failed: $(tail -n 1 "$work/replace.out")"
fi

# Bad answers: nothing is written.
bad=0
refuse_answer() { # refuse_answer <description> <message part> <stdin>
  bad=$((bad + 1))
  setup "bad$bad" "$lane_file"
  expect_refused "bad$bad" "$1" "$2" "$3" instagram ocharo
}
refuse_answer "refuses an empty token" "access token is empty" $'\n42\n\n'
refuse_answer "refuses a token with a dollar sign" "character an env file cannot carry" $'fake$token\n42\n\n'
refuse_answer "refuses a token with a blank inside" "character an env file cannot carry" $'fake token\n42\n\n'
refuse_answer "refuses a token with a hash" "character an env file cannot carry" $'fake#token\n42\n\n'
refuse_answer "refuses an account ID with a letter" "digits only" $'fake-token\n12a\n\n'
refuse_answer "refuses an empty account ID" "digits only" $'fake-token\n\n\n'
refuse_answer "refuses a version without the v" "Graph version must look like v24.0" $'fake-token\n42\n24.0\n'
refuse_answer "refuses a minor version" "Graph version must look like v24.0" $'fake-token\n42\nv24.1\n'

# Bad lanes and a misused seam: refused before anything is asked.
setup lanes "$lane_file"
expect_refused lanes "refuses an unknown lane" "unknown lane" $'fake-token\n42\n\n' instagram ocharo2
expect_refused lanes "refuses a lane without an env file" "missing $work/lanes/haven/.env" $'fake-token\n42\n\n' \
  instagram haven
expect_refused lanes "refuses the seam for another subcommand" "test seams for the instagram subcommand only" '' status
if PATH="$work/bin:$PATH" LANES_ENV_DIR="$work/lanes" bash "$lanes" instagram ocharo < /dev/null > "$work/seam.out" 2>&1; then
  fail "refuses LANES_ENV_DIR without LANES_NO_DOCKER=1" "lanes.sh succeeded"
elif ! grep -qF "LANES_ENV_DIR needs LANES_NO_DOCKER=1" "$work/seam.out"; then
  fail "refuses LANES_ENV_DIR without LANES_NO_DOCKER=1" "got: $(tail -n 1 "$work/seam.out")"
elif ! cmp -s "$work/lanes.before" "$work/lanes/ocharo/.env"; then
  fail "refuses LANES_ENV_DIR without LANES_NO_DOCKER=1" "the env file changed"
else
  ok "refuses LANES_ENV_DIR without LANES_NO_DOCKER=1"
fi

if [ -f "$work/docker-calls" ]; then
  fail "never calls docker" "$(head -n 1 "$work/docker-calls")"
else
  ok "never calls docker"
fi

[ "$failures" -eq 0 ] || { echo "$failures failing case(s)"; exit 1; }
echo "all lanes instagram cases pass"
