# Subscriptions/

The `subscriptions` host verb (`SubscriptionsVerb`): a platform job lists, changes, previews, diffs, explains and adopts
selector subscriptions from the deployed host with no operator token, so it runs a consumer's shadow period and switch
(`dotnet Scfd.Api.dll subscriptions …`). The shadow procedure: `engineering/development/subscription-selectors.md`.

## Rules

- stderr carries the report; the last stdout line is one JSON object
- Wheelhouse keeps a last line whole only up to 16 KiB: a longer one is reported on stderr and wants a lower `--limit` or
  `--samples`
- exit codes: `0` done, `1` refused or not found, `2` usage (a malformed option or `--set` document included)
- `--subscription` takes an id or a name; a name takes the non-archived holder, so a retired subscription never shadows its
  successor; a name held by two tenants needs `--tenant`
- `--set` is a selector exactly as the wire spells it: a property the selector does not have is refused, never dropped, so a
  typo cannot pass for a change

## Sub-commands

- `subscriptions list [--tenant <slug>]` and `show --subscription <id|name> [--tenant <slug>]` read subscriptions
  and how far behind each reader is: `12 waiting, read 2026-12-29T10:00Z`, `at least 1000 waiting, never read`
- `selector --subscription … [--set '<selector json>'] [--since <date>] [--by <who>]` prints the stored selector, or with
  `--set` changes it through `IDeliveryBroker.SetSelectorAsync`
  - `--by` defaults to `operator`; `--since` is the change window's start; both belong to `--set`
  - a selector equal to the stored one keeps the version
- `state --subscription … --state active|suspended|archived` moves any subscription; `archived` is final
- `preview --subscription … [--since <date>] [--samples N]` judges the saved selector over the shared pool's live and
  suspect posts (`ISubscriptionPreviewBroker`), 10 samples by default
  - titles carry no contacts and stop at 140 characters: emails, messenger links, handles and phone numbers of nine or more
    digits are replaced, as the diff does, and the cut never splits a surrogate pair
- `diff --subscription … --against <filter key> [--since <date>] [--limit N] [--counts-only] [--pending]` compares the
  selector with a registered filter (`ISubscriptionOperationsBroker.DiffAsync`), 50 listed posts by default
  - `--counts-only` lists no posts and excludes `--limit` and `--pending`
- `explain --subscription … --post <id>` judges one post's current revision
- `adopt --into <id|name> --from <id>[,<id>…] [--dry-run]` writes the posts the older subscriptions hold into the selector's
  log
