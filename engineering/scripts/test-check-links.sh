#!/usr/bin/env bash
# Tests check-links.sh on throwaway trees: each kind of dead link with its file:line, what is not one, and that in a
# git repository an ignored local file is no link target.
set -euo pipefail

script="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/check-links.sh"
fixture=$(mktemp -d)
trap 'rm -rf "$fixture"' EXIT
failures=0
trees=0

tree() { # a fresh tree in $repo: a document with repeated headings, a script and a plan with a dead link
  trees=$((trees + 1))
  repo="$fixture/$trees"
  mkdir -p "$repo/engineering/planning" "$repo/engineering/scripts" "$repo/product"
  # shellcheck disable=SC2016 # the backticks are markdown
  printf '# Guide\n\n## Releases — `be-v*` tags\n\n## Twice\n\n## Twice\n' > "$repo/engineering/guide.md"
  touch "$repo/engineering/scripts/run.sh"
  printf '[gone](nowhere.md)\n' > "$repo/engineering/planning/plan.md"
}

check() { # check <description> <dead link lines, or nothing>: runs the script on $repo
  local actual status=0 expected_status=0
  [ -z "$2" ] || expected_status=1
  actual=$(bash "$script" "$repo" 2>&1) || status=$?
  if [ "$status" -eq "$expected_status" ] && [ "$(grep -v '^check-links:' <<< "$actual" || true)" = "$2" ]; then
    echo "ok   $1"
  else
    echo "FAIL $1: expected exit $expected_status with '$2', got exit $status with '$actual'"
    failures=$((failures + 1))
  fi
}

expect() { # expect <description> <dead link lines, or nothing> <line of product/page.md>...
  tree
  printf '%s\n' "${@:3}" > "$repo/product/page.md"
  check "$1" "$2"
}

dead() { # dead <line> <target> <reason>
  echo "product/page.md:$1: dead link: $2 ($3)"
}

# shellcheck disable=SC2016 # the backticks are markdown
{
  expect "relative and root links" "" '[guide](../engineering/guide.md) [root](/engineering/guide.md) [dir](../engineering)'
  expect "anchor of a heading with code and punctuation" "" '[tags](../engineering/guide.md#releases--be-v-tags)'
  expect "anchor of a repeated heading" "" '[second](../engineering/guide.md#twice-1)'
  expect "anchor in the same document" "" '# My title' '' '[up](#my-title)'
  expect "external links are left alone" "" '[web](https://example.test/x.md) [mail](mailto:a@example.test)'
  expect "backticked paths, line numbers, placeholders and globs" "" \
    '`engineering/scripts/run.sh:3` `engineering/scripts/{name}.sh` `engineering/{guide.md,scripts}`' \
    '`engineering/scripts/*.sh <dir>` `packages/Elsewhere`'
  expect "code and comments hold no links" "" '```' '[gone](nowhere.md)' '```' '`[gone](nowhere.md)`' \
    '<!-- [gone](nowhere.md) -->'
  expect "missing file" "$(dead 2 nowhere.md 'no such file')" 'text' '[gone](nowhere.md)'
  expect "wrong case" "$(dead 1 ../engineering/Guide.md 'no such file')" '[guide](../engineering/Guide.md)'
  expect "missing heading" "$(dead 1 '../engineering/guide.md#thrice' 'no such heading')" \
    '[guide](../engineering/guide.md#thrice)'
  expect "link out of the repository" "$(dead 1 ../../other/x.md 'leaves the repository')" '[x](../../other/x.md)'
  expect "link wrapped over two lines" "$(dead 2 nowhere.md 'no such file')" '[a long' 'name](nowhere.md)'
  expect "reference definition" "$(dead 1 nowhere.md 'no such file')" '[name]: nowhere.md'
  expect "dead backticked path" "$(dead 1 engineering/gone.sh 'no such path')" 'see `engineering/gone.sh`.'
  expect "one missing brace alternative" "$(dead 1 'engineering/{guide.md,gone}' 'no such path')" \
    '`engineering/{guide.md,gone}`'

  tree
  git -C "$repo" init -q
  printf 'local.env\n' > "$repo/.gitignore"
  touch "$repo/product/local.env"
  printf '[env](local.env) `product/local.env` [new](../engineering/guide.md)\n' > "$repo/product/page.md"
  check "in git, an ignored file is named but not linked" "$(dead 1 local.env 'no such file')"
}

[ "$failures" -eq 0 ] || { echo "$failures failing case(s)"; exit 1; }
echo "all check-links cases pass"
