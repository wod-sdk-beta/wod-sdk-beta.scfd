# Tagging/

The `post-tags` host verb (`PostTagsVerb`): operates the Layer 1 post-tags pass from the deployed host. The pass's prompt,
verbs and rollout: `engineering/development/post-tags.md`.

## Sub-commands

- `prompt --file <draft.json | -> [--by <actor>]` creates the versioned use case with the code-owned schema (`KeepOutputs`
  true) and saves an immutable version; no prompt text lives in code; `-` reads the draft from standard input
- `run --post <id> [--dry-run]` tags one post and prints the answer; a dry run writes nothing
- `backfill [--since <date>] [--limit N] [--source <id>]` queues stored posts without a done answer
- `report [--since <date>]` prints counts, flags, cost in all and per model, and p95 latency as one JSON line, no post text

## Rules

- exit codes: `0` success, `1` a refusal or a failed answer, `2` invalid arguments
- comparing the tags with a delivery filter is `subscriptions diff`, not this verb
