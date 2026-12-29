# Subscription selectors

A selector subscription follows Layer 1 tags and sources over the pool instead of one pipeline: subject types, taxonomy
domains, topics, timeframes and post publishers, as data a client edits. The `subscriptions` host verb lists, changes,
previews, diffs, explains and adopts them from the deployed host, so the shadow period and the consumer's cutover run
through Wheelhouse Run with no operator token.
Contract: `../architecture/contract.md` § Subscription selectors (wire, limits, evaluation, deliverability, operations).
Code: `packages/Abstractions/Delivery/` (selector, rules, matcher), `packages/Module/Delivery/` (delivery, preview,
operations), `service/Scfd.Api/Subscriptions/SubscriptionsVerb.cs` (the verb).

A source ref names a publisher, a source or a pipeline. A pipeline ref takes the posts whose link that pipeline found, as
a channel subscription of the pipeline does, wherever the addresses lie: of two pipelines over one source each names its
own posts and gives them its own context. An imported post belongs to every pipeline of its source. Delivery, `preview`,
`diff`, `explain` and `adopt` all judge a ref this way. A pipeline ref under `exclude` only takes posts away: a stored post
the subscription never held is not delivered because that pipeline finds it.

## What the selector needs

A selector judges the Layer 1 tags a post revision carries (`type:`, `domain:`, `topic:`, `timeframe:`; the model's, tier
`SmallModel`, and the rule tags a source section implies, tier `Rules`, such as an OLX rental ad's `listing` and its
`real-estate` node), so a post is **pending**, delivered nowhere, until those tags exist:

- `Scfd__Processing__Ai__Enabled` and `Scfd__Processing__Tags__Enabled` are on (`post-tags.md` § Host settings).
- The sources it follows are Model processing `auto` (`ai-operations.md`): `sources processing --list`
  shows the mode, which each source's package declaration sets. Ocharo's selector follows every registry publisher
  the instance provisions (`followRegistry`), so each provisioned source needs it, not only the four its file lists.
- `post-tags backfill` has queued the posts stored before tagging was on, and `post-tags report` shows the queue empty.
- Extraction is the operators' alone: `Scfd__Processing__Extraction__Wanted__N__*` lists the (subject type, domain) pairs a host
  extracts for the whole pool (`extraction.md`). A selector adds no pair, and creating, changing, suspending or resuming one
  queues nothing, so no edit of a tenant starts a paid call. A selector on a topic outside the list is valid: its posts
  arrive without extracted fields, and `preview` and `diff` count them (`unextracted`). To extract them an operator adds the
  pair to the host's settings and runs `extract backfill` for the posts already stored.
- The host composes the operations broker behind the `subscriptions` verb (diff, explain, adopt) with
  `AddScfdSubscriptionOperations`.

## Running the verb

`dotnet Scfd.Api.dll subscriptions …` runs on the target's own settings through Wheelhouse Run, with no listener
and no operator token. stderr carries the report; the last stdout line is one JSON object. Exit `0` done, `1` refused or not
found, `2` usage (a malformed option, a `--set` that is not a selector document, a date that is not a date included).

```sh
dotnet Scfd.Api.dll subscriptions list --tenant ocharo
dotnet Scfd.Api.dll subscriptions diff --subscription ocharo-events --tenant ocharo --against ocharo-fashion-v1 --since 2026-09-01 --limit 40 --pending
```

- `--subscription` takes an id or a name. A name takes the one non-archived holder, so a retired subscription never
  shadows its successor; a name two tenants hold needs `--tenant <slug>`, and an id from another tenant than `--tenant`
  is refused.
- Wheelhouse keeps a last output line whole only up to 16 KiB. The verb says so on stderr when a result line is longer;
  lower `--limit` or `--samples` then. A diff item runs from about 350 bytes to well over 600 with full-length titles, so
  the default 50 can overflow; the shadow procedure below uses 30 and 40.
- The verb's diff compares against the host's own `ocharo-fashion-v1` filter. Its tests seed posts through `IPostBroker`
  with their Layer 1 tags in the envelope: Ocharo's selector in miniature (`style-fashion` without `beauty`, the apparel
  industry, the topics `fashion-show` and `textile`) over one post publisher. The eight posts: a fashion week and a
  textile fair the selector passes; CAEx Build and Co and a beauty expo the rules pass and the selector holds back; a
  beauty expo with a fashion-show topic the selector passes and the rules miss; a marathon both refuse; an untagged post
  it cannot judge yet; and a fashion week of a source outside its publisher.

## Verbs

| Verb | Does |
|---|---|
| `list [--tenant <slug>]` | one stderr row per subscription, `<id> <type> <name\|-> <filterKey\|selector vN> <status>`; `{ subscriptions: [...] }` with tenant slug, type, name, filter key, selector version, pipeline, schema, status |
| `show --subscription <id\|name>` | the subscription as the broker reads it, selector included: `{ tenant, subscription }` |
| `selector --subscription … [--set '<selector json>'] [--since <yyyy-mm-dd>] [--by <who>]` | without `--set` prints the stored selector and version; with it, changes the selector on the same cursor -> § Changing a selector |
| `state --subscription … --state active\|suspended\|archived` | moves any subscription, a channel included; `active` and `suspended` swap, `archived` is final and a later `active` is refused. No state change queues an extraction |
| `preview --subscription … [--since <date>] [--samples N]` | judges the saved selector over the pool's live and suspect posts and writes nothing -> § Preview |
| `diff --subscription … --against <filter key> [--since <date>] [--limit N] [--counts-only] [--pending]` | compares the selector with a registered filter and writes nothing -> § Diff |
| `explain --subscription … --post <id>` | judges one post's current revision: verdict, clauses, merged context, and what the log holds of it |
| `adopt --into <id\|name> --from <id>[,<id>…] [--dry-run]` | writes the posts older subscriptions hold into the selector's log -> § Adopt |

- Every verdict is `SubscriptionSelectorMatcher.Evaluate` over the stored revision's own envelope, the function the delivery
  writer, the change window and the preview use. `preview`, `diff` and `explain` read in one repeatable-read transaction and
  write nothing; `adopt` writes under the posts lock through the same `PostgresSubscriptionRepository.AppendEventRangeAsync`
  a selector change uses.
- `explain` is not found for a missing subscription or post, and refuses a subscription that is not
  a selector.

### Changing a selector

`--set` takes the selector as the wire spells it (camelCase, `contract.md` § The selector's wire), not the whole
subscription; a property the selector does not have is refused, so a typo cannot pass for a change. The usual way is to
read the stored selector with `selector`, edit it and send it back.

- The module normalizes and validates it: limits, taxonomy keys the active taxonomy holds, refs that exist.
  A selector that parses and fails these is refused (exit 1), nothing written.
- A selector equal to the stored one keeps the version and writes nothing: `isUpdated` is `false`.
- Otherwise the version rises and one window re-judges on the same cursor: every post the subscription has an event of,
  plus live and suspect posts it has none of, changed since `--since` (default 30 days back, at most 365). More than 10,000
  posts it does not hold are refused; the posts it holds never count. Held posts that no longer match arrive as
  `post.unmatched` (reason `resync`), unmatched ones that match again as `post.changed` (`resync`), new matches as
  `post.new` (`backfill`).
- Captures go on while the window is judged and wait only while the events are written; a subscribe with a backfill works
  the same way.
- The window judges stored posts of the one shared pool, as § Preview does.
- stdout: `{ subscriptionId, name, selectorVersion, isUpdated, windowSinceUtc, considered, newMatches, unmatched, rematched, pending }`.
  `--by` (default `operator`) lands in the version's history row, `scfd.subscription_selectors.updated_by`.
- An archived subscription keeps its selector: the change is refused.

### Preview

Counts what the saved selector would deliver over the pool's live and suspect posts that changed since `--since` (default 30
days, at most 365; at most 5,000 posts, `isTruncated` past it), before or after a change. It refuses a subscription whose
tenant is not active and judges each post of the shared pool as delivery does.

- stdout: `{ subscription, selectorVersion, sinceUtc, considered, tagged, matched, unextracted, noMatch, pending, isTruncated, contentSources, clauses, samples, nearMisses }`.
  `tagged` over `considered` is the coverage; `contentSources` counts per source of each post's context link, so a post no
  source clause admits is in `considered` and in no source row.
- `unextracted`: the matched events and listings a tenant gets without extracted fields because no operator asked for them. Such
  a post has no done extraction of its current content, and either no wanted pair names its topic or a source of its text is
  not `auto`. Above zero, stderr says so in a line of its own; at zero every match is extracted or waits for the worker or for
  `extract backfill`.
- `clauses`: per subject term (`domain:…`, `topic:…`) the matched posts that stop matching without it (`adds`), per
  exclusion (`except:…`, `exclude-domain:…`, `exclude-topic:…`, `exclude-timeframe:…`, `type`) the posts that would match
  without it (`removes`).
- `samples` (default 10, 0 to 50) are the newest matches and `nearMisses` up to 10 refused posts one relaxation admits.
- `SubscriptionPreviewRules` (`packages/Abstractions/Delivery/`) reads the request and counts the window, for the module
  broker and the test kit's fake alike.
- `ModuleSubscriptionPreviewBroker` judges the live and suspect posts newest first, posts and links in two batches, never one post at
  a time. Every preview reads the whole pool, as delivery does; the saved selector alone decides what a post counts as.
- Each post is judged once with `SubscriptionSelectorMatcher.Evaluate`: a clause's `adds` read off the matched posts'
  clauses, and its `removes` judge only the refused posts whose own clauses name that exclusion, again with the matcher,
  against the selector with that exclusion alone removed.
- A post's context link is the title's link when the selector's sources admit it, else the first admitted link; admission
  is asked of the matcher itself, one link at a time, over the selector's sources alone, so a post none admits joins no
  source row.
  Their titles are an operator review: phone numbers (9 or more digits), emails, handles and messenger links are replaced
  by `…` and a title stops at 140 characters, as in the diff.

### Diff

Judges every post of the pool that changed since `--since` (default 7 days back, at most 365, at most
10,000 posts) with the selector as it stands and with the named filter. `--against` takes any registered filter key
(`ocharo-fashion-v1`) or a tag filter key (`tag:concert`); an unregistered key is refused. Nothing is written.

- Each post falls in one count, in this order: `outOfScope` (no link of the post is admitted by the selector's sources,
  so neither side delivers it), `pending` (the selector cannot judge it yet), `filterUndecided` (the filter threw), then
  `both`, `filterOnly`, `selectorOnly` or `neither`; `posts` is their sum. `unextracted` counts, beside that sum, the posts the
  selector passes that no operator asks to extract, as in § Preview.
- stdout: `{ subscription, selectorVersion, filterKey, sinceUtc, posts, outOfScope, both, filterOnly, selectorOnly, unextracted, neither, pending, filterUndecided, items }`.
- `items` list the disagreements, filter-only first, then selector-only, then the pending posts with `--pending`, each in
  post id order, together at most `--limit` (default 50, 1 to 1,000); the counts always cover every post.
  `--counts-only` lists none and excludes `--limit` and `--pending`.
- A bad window or limit, an unregistered filter, a subscription that is not a selector and a window of more than 10,000
  posts are refused (validation); a missing subscription is not found. The window is bounded by `SelectorRules.MaxWindowDays`.
- An item carries `postId`, `contentSource` (the source key of the context link), `title` and `titleEn` (scrubbed and cut to
  140 characters as in § Preview), `filter` (`yes` · `no` · `undecided`), `selectorVerdictType`
  (`match` · `noMatch` · `pending`), the `clauses` behind it, `subjectType`, the most specific `domains`, `topics` and the
  `timeframe` of the Layer 1 answer. stderr lists the same disagreements without titles.
- A fashion-event report with `timeframe: past` that the selector's `excludeTimeframes` holds back shows as `filterOnly`
  while the filter still passes it; the `timeframe` on each item is what decides whether to keep the clause.

### Adopt

Carries the posts the older subscriptions of the same tenant delivered into the selector's log, so a
consumer that switches to the selector keeps what it holds and drops what the selector refuses. `--into` is an active
selector subscription; `--from` lists ids of other subscriptions of that tenant, of any type and status, as `list`
shows them, and never the adopter.

- Considered: live and suspect posts whose newest content record in some `--from` subscription is not `post.unmatched`. A
  gone, merged or purged post was withdrawn from the older subscription already, so the selector never learns it as new.
  A selector that changes while the adoption judges is a conflict and nothing is written. An empty `--from` set, one
  naming the adopter or a subscription of another tenant is a validation failure, an adopter that is not active a
  conflict, a missing subscription not found.
- A post the selector subscription has any record of is `alreadyHeld` and left as it is. Of the rest, the selector
  judges the current revision of the shared pool's post (§ Preview): refused → `post.unmatched` (reason `resync`), so the
  consumer drops the post it never learned from the selector; passes → `post.new` (`backfill`); pending → counted and given
  nothing until its tags arrive.
- Item ids carry `:s{version}` (`contract.md` § Event additions). `--dry-run` counts what would be written and rolls back;
  a second run writes nothing (everything it wrote is `alreadyHeld`; pending posts are counted again).
- stdout: `{ into, intoId, from, considered, alreadyHeld, unmatched, new, pending, isDryRun }`.

Test fixtures:

- `SelectorDeliveryTests`: posts carry their Layer 1 tags in the capture's envelope, which a post without a stored
  answer keeps as resolved; `TagsHost` runs the real answer path. The window, rule, ref, changer, channel, unknown and
  archived refusals run in `SelectorDeliveryConformance`; taxonomy existence is the module's alone.
- `SubscriptionOperationsTests`: a test filter keyed `test-fashion-v1` stands in for Ocharo's relevance filter; the
  selector is Ocharo's in miniature: events under `style-fashion` except `beauty`, or under the apparel industry, or on a
  clothing topic.
  - Adoption fixture: `A` a fashion week the selector passes, `B` a marathon it refuses, `C` an untagged post it cannot
    judge yet, `E` an expo revised into a marathon.
  - The unfiltered channel `Old` holds all four; the filtered one holds every post whose title has "fashion" until its
    revision. The selector subscribes, without a backfill, before `D`, a second fashion week that it holds already.
- `RoundTripCounter` counts the commands and batches a call sends, so a window or an adoption of 400 posts proves it reads
  and writes in chunks; `StoredPostCloner` copies one stored post in SQL for the cases that need thousands.
- That a selector switches no extraction on: `ListingRouteTests` on the deployed host, and `ExtractionDemandTests` over the
  compiled code.

## Provisioning and switching a consumer

Ocharo's selector is `ocharo setup … --selector` (`deployment.md` § Provisioning Ocharo on a target); `--selector-reset`
puts the shipped file back after a client's edit. The file, `ocharo-selector.json` (format `ocharo-selector@1`), sets
`followRegistry: true` (optional, false by default): setup binds the post publisher of every registry publisher the
instance provisions, matched by its `key` (the registry's publisher id), in registry rank order, each with `contentPublisher` and `sourceName` in its context. Its `contentSources[]`
entries then only override a publisher's context (CAEx and Uzexpocentre keep `defaultKind`), and a listed publisher that
is not provisioned is skipped; an instance with no registry publisher refuses, and `contentSources` may be empty only with the
flag. Without it the file lists the publishers it binds and refuses one that is missing. `ocharo-selector.json` lists CAEx's calendar, a selected channel the default setup lacks. A consumer's cutover to
a selector subscription runs in this order:

1. Provision the selector once the sources are `auto` and tagged (§ What the selector needs); a second `ocharo setup …
   --selector` prints the same id and version.
2. `preview` it over the window the tags cover and read coverage, counts, clause counts, near misses and `unextracted`: above
   zero, an operator adds the missing pairs (§ What the selector needs) before the cutover.
3. `explain` a few posts that must match and a few that must not.
4. Run the shadow procedure for at least three days.
5. When the shadow rows are clean and the product owner gives the go: `adopt --dry-run`, then `adopt`, naming the
   subscriptions the consumer's intake sources hold now.
6. Point the consumer at the selector subscription (its intake source binds `selector:{name}`) and check its intake.
7. `state --state archived` for each older channel subscription that `list` shows; the filters retire after.

## Shadow procedure

The diff is stateless: it compares current verdicts, so nothing accumulates on the host and each run stands alone.

- Day 0: `subscriptions diff --subscription ocharo-events --tenant ocharo --against ocharo-fashion-v1 --since 2026-09-01 --limit 40 --pending`.
- Each later day: the same with `--since <yesterday> --limit 30`.
- Record each run outside this repository, since titles stay out of it: one row per run with the date, `since`, `posts`,
  `both`, `filterOnly`, `selectorOnly`, `pending` and `outOfScope`, then each listed item's `titleEn`, verdicts, clauses
  and `timeframe`.
- The cutover wants at least three daily rows and `pending` at 0 or explained, such as posts of a source still `off`.
