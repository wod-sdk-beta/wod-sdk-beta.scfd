# Contract/

Golden pages of SCFD's pull wire. `wod.post.v1/` holds the plain post's (§ `wod.post.v1/`).
`wod.event.v1/` holds `GET api/subscriptions/{id}/events` answers exactly as `Scfd.Api` serves them, one page per
file, plus `subscription.json` (the subscription's own `GET`) and `manifest.json` (`sha256` and case names per file).
Events replays them to pin the wire it reads.

- Writer and check: `Scfd.Tests.E2E/Contract/EventContractPagesTests` runs the real host over a fresh database;
  without the switch it fails on the first byte that differs from these files.
- Regenerate, only for a deliberate wire change:
  `SCFD_WRITE_CONTRACT=1 dotnet test tests/Scfd.Tests.E2E --filter FullyQualifiedName~EventContractPagesTests`,
  run from `scfd.backend-services/`
- The subscription is Ocharo's: `wod.event.v1`, filter `ocharo-fashion-v1`, context `catalog=ocharo-fashion`;
  `ocharo setup` also sets `contentPublisher`, `contentSourceChannel` and, for some channels, `eventFamily`.
  `subscription.json` carries the `filterKey` Events requires. Every post on a page has passed the filter, and a concert
  saved before `01` shows a rejected post never appears.
- Pages chain: each pull sends the previous page's `next`; `04-empty` returns the cursor it was sent. No `02` exists.
- Stable values: a fixed clock (`2026-11-10T09:00Z`, one minute per write), set through `CreateHost(startAt:)` before the
  host starts, since a jump from the fake clock's 2000 start replays every periodic timer tick of a started host
  (the run feed's 500 ms window is 1.7 billion ticks); every Guid becomes
  `00000000-0000-7000-8000-0000000000NN` by first appearance, one numbering across the folder in file order;
  `itemId` is recomputed by the writer's rule `sha256("{postId:N}:{revision}:{type}")`; a cursor keeps
  `base64("{subscription:N}:{tx}:{row}")` with the transaction id as its ordinal, its row id as served, and equal cursors
  stay equal. Nothing else is touched: everything else stays byte for byte, and replacement strings are encoded with the
  host's own JSON options (`ContractNormalizer`, `tests/Shared`).
- `05-lifecycle` carries the post and link lifecycle a step emits; `post.relisted`, `pipeline.run` and
  `pipeline.health` have no producer yet. `08-purged` is a reserved type inserted with the writer's columns, no
  payload, revision + 1. `09-deadline` is a Craftfair-shaped call whose `deadlines` lists its closed application
  deadline. `10-unmatched` is a delivered post whose next revision the filter rejects: `post.new`, then
  `post.unmatched` at revision 2 carrying that revision. `11-estimated` is an undated show through the AI passes,
  answered by the scripted caller: `post.new` without `starts`, the tags' revision (no `kind` yet), the `extract-event`
  revision with `starts.certaintyType=estimated` at month precision (kind `runway`, the answer's format), and a later
  capture stating the day as `starts.certaintyType=stated`. Every `starts` and `ends` carries `certaintyType`.
- `06-event-kind` carries the top-level `kind`: four posts whose kind the test sets, `runway` twice and none twice, each
  title passing the filter; case 11 has the `extract-event` pass write one. No page carries `classification`, and a
  tags-only revision has `kind: null` (`11`, `12`). Events reads the record's own `kind` and its filter, never a verdict.
- `07-afisha-place` plays an afisha place before and after the city fix, through the real `RulesPostExtractor`.
- `09-deadline`: the extractor types the reader namespace's closed application deadline, and the event carries it in
  `deadlines` beside the untouched `craftfair` namespace; `CraftfairCaptureReader` writes the event span, the call's
  deadline, the printed deadline and the status badge in that namespace.
- `10-unmatched`: Events holds the event the delivered post made.
- `12-english-title`: a Russian post arrives untitled in English; its tags pass writes a title and a domain off the wanted
  pair, so `titles` appears with the tags' revision; a later capture changes the Russian title and the English one stays,
  because the tags stay on the post until a new answer replaces them.
- `13-image-copied` is a `post.new` whose post carries two images, the first already copied into Files: `media[0].fileRef` is
  the copy's file id and `media[1].fileRef` stays `null`; each `url` stays the source link. Every other page's media shows
  `fileRef: null`, since no copy exists for it.
- The host runs with the shared AI module on and Ocharo's wanted pair, tagging off; only cases 11 and 12 run a pass, each
  for its one post (11 the tags and `extract-event` passes, 12 the tags pass), so no other case carries an answer.
- Events copies `wod.event.v1/` unchanged and records the tag and commit it copied from (§ Copying the pages).

## Copying the pages

Events holds its copy in `tests/Events.Tests.Unit/Intake/Contract/wod.event.v1/`. To re-copy, from the Events repo root,
with `SCFD` the path of this repo and `TAG` the first tag that holds the pages to pin:

```sh
rm -rf engineering/codebase/events.backend-services/tests/Events.Tests.Unit/Intake/Contract/wod.event.v1
git -C "$SCFD" archive "$TAG" engineering/codebase/scfd.backend-services/tests/Contract/wod.event.v1 \
  | tar -x --strip-components=5 -C engineering/codebase/events.backend-services/tests/Events.Tests.Unit/Intake/Contract
```

- The `rm` first: a page renamed or removed here must not linger in the copy.
- Then set the copy's `source.json`: `repository` `wod-sdk-beta/wod-sdk-beta.scfd`, `path`
  `engineering/codebase/scfd.backend-services/tests/Contract/wod.event.v1`, `tag`, `commit` (`git -C "$SCFD" rev-parse
  "$TAG^{commit}"`) and `copiedOn`.
- Point Events' page and replay tests at any renamed case file in the same pass.

## Wire changes

The rule for `wod.post.v1` and `wod.event.v1`, the schemas these pages pin:

- An added field keeps the schema id. Consumers ignore fields they do not read.
- A removed field, a renamed field or a changed meaning (a value a consumer reads differently) is a `refactor!`. The
  same pass regenerates these pages, adds a dated line to § Change log and names every consumer to move: the Events
  golden copy (§ Copying the pages), Haven's `HarvestOlxClient`, the Ocharo events smoke and the `fe-scfd`
  `./contracts` mirror.
- A change that regenerates pages without changing the wire (a new case, a renumbered Guid) is no `refactor!`, but
  still gets a change-log line so a consumer knows to re-copy.

## Change log

`wod.event.v1` (the pages' git history before 2026-11-30 lives under `harvest.backend-services/tests/Contract`):

- 2026-12-29: a subscription's `GET` says how far its log was read: `pending`, `hasMorePending`, and, when there is one,
  `lastReadAtUtc` and `oldestPendingAtUtc`. `subscription.json`, `selector/subscription.json` and both manifests regenerated;
  no pull page changed. Additive. Move: the Events golden copy; the `fe-scfd` `./contracts` mirror moved with it.
- 2026-12-24: `language` follows the post's own words, not the page's locale: `code` can differ from the page's claim,
  `isMixed` means two languages with several words each (a name alone no longer counts) and `confidence` is `0.4` when
  only the page claims. Same keys; `06-event-kind`, `09-deadline` and `11-estimated` regenerated.
- 2026-12-14: `refactor!`: `postSourceId` became `contentSourceId` in every delivered link (`data.links[]`), and the post-source
  routes and fields became content-source ones (`api/post-sources` is `api/content-sources`, `postSource*` is `contentSource*`;
  the list: the SCFD API breaks of 2026-12-14). Breaking. Move: the Events golden copy and every reader of `links[].contentSourceId`
  (Haven's `HarvestOlxClient`, the Ocharo events smoke); the `fe-scfd` `./contracts` mirror moved with it.
- 2026-12-09: enum-valued keys take the name of their enum member. On the pages: a subscription's `kind` is `type`, `mode` is
  `modeType`, `backfill` is `backfillModeType` and `state` is `status`; a link's `kind` is `type`, `role` is `roleType`, `state` is
  `status` and `lastCheckOutcome` is `lastCheckOutcomeType`; a media item's, mention's and similar nested `kind` is `type`;
  `starts`/`ends` `precision` is `precisionLevel` and `certainty` is `certaintyType`; a selector match's `verdict` is `verdictType`.
  The event record's own `kind` (the event kind, a string) stays. Breaking. Move: the Events golden copy and every reader of
  these keys; the `fe-scfd` `./contracts` mirror moved with it.
- 2026-12-06: `isAiWanted` is gone from the subscription: nothing ever stored or read it, so every answer held `false`.
  `subscription.json` and `selector/subscription.json` drop it. Breaking. Move: the Events golden copy. No other consumer
  code reads the key, and the `fe-scfd` `./contracts` mirror never had it.
- 2026-12-06: stored booleans are predicates. In a post's envelope `language.mixed` is `isMixed`, `prices[].negotiable`
  is `isNegotiable` and `dates[].yearInferred` is `isYearInferred`; in `extras.listing` `offers[].negotiable` is
  `isNegotiable`, `features[].present` is `isPresent` and `publisher.verified` is `isVerified`. `post.changed`,
  `offers[].free` and `titles[].machine` stay. Breaking. Move: the Events golden copy and the `fe-scfd` `./contracts`
  mirror, which moved with it; Haven's `HarvestOlxClient` reads none of these keys.
- 2026-12-06: `PostPublisherModel` moved from `Sources.Abstractions` to `Scfd.Abstractions`, namespace
  `WoD.Sdk.Beta.Be.Scfd.PostPublishers`; fields and wire are unchanged. Breaking for C#. The pages did not change.
  Move: a consumer that names the type adds that `using`.
- 2026-12-05: a source is a post source. A link's `sourceId` is `postSourceId`; in `selector/` the selector's `sources`
  is `postSources`, the match clause `sources` is `postSources` (`no-source` is `no-post-source`), and the context key
  `sourceChannel` is `postSourceChannel`; the route `api/sources` is `api/post-sources`. `sourceName`, `fieldSources` and
  `sourceTags` stay. Breaking. Move: the Events golden copy and every reader of `links[].sourceId`; the `fe-scfd`
  `./contracts` mirror moved with it.
- 2026-12-05: every post publisher has a unique `key` (`PostPublisherModel.key`; optional on a declaration), and the
  Ocharo selector binds publishers by it. The pages did not change. Move: the `fe-scfd` `./contracts` mirror moved with
  it; a host's own `IRegistrationBroker` or `PostPublisherModel` construction states the key.
- 2026-12-05: a source group is a post publisher. A selector ref's `groupId` is `postPublisherId` in
  `selector/subscription.json`, and the context key `sourceGroup` is `postPublisher`. Breaking. Move: the Events golden
  copy and its `sourceGroup` name fallback; the `fe-scfd` `./contracts` mirror moved with it.
- 2026-11-30: the relevance verdict left SCFD (`b6a68dc`). `classification` is gone from every page; a tags-only
  revision reads `kind: null` where it read the subject type; `06-classification` became `06-event-kind`. Breaking.
- 2026-11-30: the code path became `scfd.backend-services` (`7bcf762`); the bytes did not change.
- 2026-11-20: `media[].fileRef`, `null` on every page until then, carries a copied image's file id;
  `13-image-copied` added (`7145e76`). Additive.
- 2026-11-20: the `selector/` pages added (`4527cd8`). Additive.
- 2026-11-19: `titles[]` carries the machine `en` title; `12-english-title` added and `11-estimated` regenerated with
  it (`dd66b28`). Additive.
- 2026-11-19: `starts.certainty` and `ends.certainty` added and `11-estimated` added (`174d3cd`). Additive.
- 2026-11-17: typed application `deadlines` (`[]` on every other page) and `09-deadline` added; `mapping.rules` moved
  from `rules@4` to `rules@5` (`89fe25d`). Additive.
- 2026-11-17: `post.unmatched` delivered when a held post stops matching; `10-unmatched` added (`5bbdabc`).
- 2026-11-17: the pages became Ocharo's subscription: `subscription.json` carries the `filterKey`
  `ocharo-fashion-v1`, the context `catalog` moved from `events` to `ocharo-fashion` and the sample posts became fashion
  posts (`6fde53b`).
- 2026-11-10: the pages added, `data.classification` in every post payload among them (`882b652`).

`wod.post.v1` (the complete post, § `wod.post.v1/`); a change that moves these pages is logged here by the same rule:

- 2026-12-29: the pages added. The wire did not change.

## `wod.post.v1/`

Golden pages of a channel subscription with the schema `wod.post.v1`, which reads the complete stored post.

- Writer and check: `Scfd.Tests.E2E/Contract/PostContractPagesTests` runs the real host over a fresh database. It fails on
  the first byte that differs, so a renamed, added or dropped member shows, and names each member of `DeliveryEvent`,
  `PostModel` and `ListingProjection` that no page gives a value, so a new optional one cannot arrive unnoticed.
- Record the pages again, only for a deliberate wire change, from `scfd.backend-services/`:
  `SCFD_WRITE_CONTRACT=1 dotnet test tests/Scfd.Tests.E2E --filter FullyQualifiedName~PostContractPagesTests`. A new member
  gets a value in the test's posts first. Then add a line to § Change log.
- `01-plain`: a post of a title and a text, `post.new`. `02-gone`: a check run found its page gone, `link.state`.
  `03-links-and-media`: one notice on two sites, `post.new` and `post.changed`, with two media, its own links, an author and
  counters. `04-priced-ad`: a listing with a price, a contact, `sourceFields` and `extras.listing`. `05-tagged-event`: an
  event with a model's tags, dates, a place and the model's stamp. `06-merged`: another notice merged into that event,
  `post.new`, `post.merged` and the survivor's `post.changed`.
- The posts are written by the test, not read from a site. `extras.listing` is built from the contract type; what each reader
  puts in it is the readers' own tests' to check.
- Stable values: the event pages' rule, its own clock (`2026-12-01T09:00Z`, one minute per write) and Guid numbering.
- No page shows `match`, which only a selector's events carry, nor `post.extracted` (`contract.md` § Listing delivery).

## `wod.event.v1/selector/`

Golden pages of a selector subscription, the same `GET api/subscriptions/{id}/events` wire with `match` on each event and the
payload's top-level `context`. Files: `subscription.json` (the subscription's own `GET`: `type`, `name`, `selector`,
`selectorVersion`), `01-match.json`, `02-change.json` and `manifest.json` (`sha256` and case names per file, names relative
to the folder). The existing channel files keep their bytes; Events copies the folder with them.

- Writer and check: `Scfd.Tests.E2E/Contract/SelectorContractPagesTests`, run beside the channel pages by
  `SCFD_WRITE_CONTRACT=1 dotnet test tests/Scfd.Tests.E2E --filter FullyQualifiedName~ContractPages`, from
  `scfd.backend-services/`; it runs the real host over its own fresh database and writes only this folder. The filter also
  matches `ConsoleContractPagesTests`, which rewrites `fe-scfd`'s `tests/fixtures/api` under the same switch.
- The subscription: `ocharo-events`, schema `wod.event.v1`, context `catalog=ocharo-fashion`, selector `subjectTypes [event]`,
  `domains [style-fashion]`, one include ref to the content publisher with context `{"defaultKind":"exhibition"}`;
  one publisher, one source. It is live from now on and matches `ocharo setup --selector` in the clauses
  that matter to the wire.
- `01-match`: an event post the model tagged `type:event` and `domain:style-fashion/high-fashion` (with its ancestor, as
  the tags overlay writes it) arrives as `post.new`, reason `ingest`, `match {selectorVersion 1, verdictType match, clauses
  [type:event, domain:style-fashion]}`, and `data.context` is `{catalog, defaultKind}`.
- `02-change`: the selector is replaced by one that adds `excludeDomains [style-fashion/high-fashion]`; the change re-judges the
  post the log holds on the same cursor, so it arrives as `post.unmatched`, reason `resync`, `match {2, noMatch,
  [exclude-domain:style-fashion/high-fashion]}`. The test runs the change in-process on the host's `IDeliveryBroker`, so the
  page never depends on an HTTP route.
- Stable values: the channel pages' rule with its own clock (`2026-11-20T09:00Z`, one minute per write) and its own Guid
  numbering from `…01`, and the item id of a change by the writer's selector rule,
  `sha256("{postId:N}:{revision}:{type}:s{selectorVersion}")`; `01` keeps the ingest rule
  `sha256("{postId:N}:{revision}:{type}")`. The folder keeps its own numbering, in its own `ContractNormalizer` instance: the
  channel pages' normalizer takes only the ingest `itemId` form, and a served `itemId` that follows neither the ingest form
  nor the `:s{selectorVersion}` form fails the run.
