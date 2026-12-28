# AI operations

Operator controls over SCFD's AI passes — `post-tags` (`post-tags.md`), `extract-event` and `extract-listing`
(`extraction.md`) — so a prompt can change and its answers be re-run and re-evaluated safely: a model-processing mode
per source, re-runs over named posts, listed sources or every source, and eval sets built from stored posts.
Code: `packages/Module/Reprocessing/` (lead doc `reprocessing.md`) and the spend guard in `packages/Module/Budget/` (lead doc
`budget.md`) over `to-extract/ai/`; routes and verb in `service/Scfd.Api/Processing/`; the `sources processing` verb in
`service/Scfd.Api/Sources/`.

## Model processing per source

A source's **Model processing** is a mode (`ModelProcessingModeType`, migration `016`) stored in its settings. Content package
sync gives a new source `Scfd:ContentSources:DefaultModelProcessingMode` (default `off`):

| Mode | Queues on its own | Re-runs naming posts or listing sources · eval items | Scheduled Post Content Processing stage · Post Content Processing stage started by hand |
|---|---|---|---|
| `off` | no | refused | refused · refused |
| `manual` | no | yes | refused · yes |
| `auto` | yes, on every write | yes | yes · yes |

- A post takes the strictest mode of the sources supplying its title and text.
- Every worker reads the mode when it claims a row, not when the row was queued: a row nobody named needs `auto`; a
  row an operator named — by post, or by listing its source — needs any mode but `off`. Switching a source to `manual` or `off` stops its queued automatic
  work; a call already in flight may finish.
- `post-tags run --post` and `extract run --post` name the post: they run under `manual`, and the extraction or subject
  resolution that follows them does too.
- The OLX `rental-terms@2` processor follows the same mode: `manual` keeps **Run now** and refuses a scheduled Process
  run, enabling an automatic Post Content Processing schedule, and a scheduled run queued before the switch.
- Migration `016` maps the old switch: `isAiAllowed` `true` became `auto`, `false` became `off`; the column has no default, so
  every insert states a mode. The wire keeps `isAiAllowed` (true unless `off`); one that carries only `isAiAllowed` reads as
  `auto` or `off`, and `modelProcessingModeType` wins when both are present; no verb or route changes a stored mode. Only the
  mode is stored.

### Reading the mode from the host

`sources processing --list` reads the mode on the deployed host through Wheelhouse Run, with no listener and no
operator token, for any source of any tenant.

```sh
dotnet Scfd.Api.dll sources processing --list
dotnet Scfd.Api.dll sources processing --list --source <id|key> [--source …]
dotnet Scfd.Api.dll sources processing --list --publisher "Afisha Uzbekistan"
```

- A **source** is its id or `key` (`afisha_website`; case ignored); a **publisher** is a content publisher's name
  (`Afisha Uzbekistan`, case ignored; quote a name with spaces). Both repeat and combine; a source named twice is listed once.
- `--list` prints `<id> <key> <mode>` for the sources selected, or for every source with no selector, and
  writes nothing.
- Every selector resolves before anything prints: an unknown source or an unknown or empty publisher
  refuses the call (exit `1`); bad usage exits `2`.

## Shared AI on the host

- The internal host always composes the AI module's inference log, so each model pass's cost and latency read from it
  whatever `Scfd:Processing:Ai:Enabled`; behind the switch it also composes the providers and the runner every model pass
  calls.
- With the switch off the host keeps only the module's store, its migration set and `IInferencesBroker`: no provider,
  runner, prompt registry, price book or evals, so every gate that asks for them still finds AI off.
- The log is the module's registrations less the call side: no AI contract beyond the inference log (the runner,
  prompts, prices, evals) and no module type beyond its store (the runner, the eval queue, the image loader); the runner
  needs a provider, so the host could not build with it left in.
- The processed read prices each model pass from the log's row with shared AI off, as on a lane that keeps the answers
  of an earlier run.
- The module's migration set applies with the host's own either way: at a local boot, in the `migrate` deploy step on a
  deployed host, so the log's tables exist wherever the log is read.
- A lane database first migrated under a former host name holds an `ai` schema marker that names the old instance. A
  local boot first moves the claim to its own through the SDK's `claim` verb, then prices the pass from the log; former
  names are `HarvestSources.Api` before the SCFD rename, then `SCFD.Api` from 2026-11-28 to 2026-11-30. Only a marker
  for the same set and owner kind, held by a former instance in this host's environment, moves; a marker held by any
  other instance still stops the boot. The SDK logs the move itself (Warning 3021).
- The SDK's `RenamedFrom` carries a set's former name, never an instance's, so a deployed database claimed under a
  former name takes the `migrate claim` verb once before its `migrate` step.

## Re-runs

A re-run queues posts through the passes' own work queue (`scfd.post_work`), so the workers, the retries and the source modes
apply as to any queued post; the passes' own workers (`AddScfdPostTagsWorker`, `AddScfdPostExtractionWorker`,
`AddScfdSubjectsWorker`) drain the rows. It needs shared AI (`Scfd:Processing:Ai:Enabled`); one that covers `post-tags`, as one
naming no use case does, needs `Scfd:Processing:Tags:Enabled` as well.

```sh
dotnet Scfd.Api.dll processing rerun --sources <id>,<id> --use-case post-tags --prompt-before 3 --dry-run
dotnet Scfd.Api.dll processing rerun --posts <id>,<id> --by operator
dotnet Scfd.Api.dll processing rerun --all-sources --use-case extract-event --since 2026-11-01
dotnet Scfd.Api.dll processing status --run <run-id>
dotnet Scfd.Api.dll processing status
```

| Route | Verb | Does |
|---|---|---|
| `POST api/processing/reruns` | `processing rerun` | queues a re-run (`202`, with `runId` and its status route), or counts and prices it (`isDryRun`, `200`) |
| `GET api/processing/reruns/{runId}` | `processing status --run` | the counts the run queued with, and per work kind the rows still waiting, running or retrying with their last errors, and the parked posts, which a new run that selects them tries again |
| `GET api/processing/status` | `processing status` | the parked posts of each use case, whether or not a re-run ever queued them |

Both are operator only (`harvest:manage-storage`: operator only, no scope), as is every `api/processing` control: they
spend on model calls and rewrite stored answers that every tenant shares; a tenant key gets `403`. Each route is mirrored by a
`processing` verb, and tests answer every provider with a scripted caller.

- **Scope**, exactly one: `postIds` (`--posts`, at most 1,000), `contentSourceIds` (`--sources`, at most 100) or `shouldIncludeAllContentSources`
  (`--all-sources`).
- **Filters**: `sinceUtc` (`--since`) keeps posts whose last change is that late; `promptBefore` (`--prompt-before`)
  keeps posts whose done answer for the current title and text came from an older prompt version; `useCases`
  (`--use-case a,b`) names `post-tags`, `extract-event`, `extract-listing` — none re-runs all three.
- **Which posts**: current posts with a title or text; for extraction, posts whose done tags name the use case's subject type,
  and, over listed or all sources, a pair the demand wants (`extraction.md`) — named posts extract whatever the demand. An
  extraction in the same run leaves out the posts it re-tags: theirs follows the tags.
- **Modes**: named posts and listed sources are explicit operator choices and run under `manual`; only a run over all
  sources skips a `manual` source's posts (`manual`). A post with an `off` source is refused in every scope, and
  `refused` counts it. A row a worker holds is skipped (`inFlight`); a named post the
  use case cannot take — missing, merged, empty, untagged — is skipped (`notEligible`).
- **Dry run**: the same queueing in a transaction that is rolled back, so the counts are what a run would queue;
  nothing is written. Each use case is priced from the inference log: the newest production calls of the last 30 days
  on the use case's first configured route, summed per post and averaged (`costPerPostMicroUsd`, `costBasis`), times
  the queued posts. An answer the AI module already holds for the same prompt and input costs nothing, so the estimate
  is an upper bound.
- **Answers**: a done answer for the same content is replaced in place (`scfd.post_tags` per post and content,
  `scfd.post_extractions` per post, content and use case); a failed or unavailable one never replaces it. The AI
  module's inference log keeps every answer (`KeepOutputs`), the history of each re-run.
- **Downstream**: new tags raise a revision with `post.changed` (`post-tags.md`). When the tags extraction reads (subject type,
  domains, about, timeframe, English title) changed and the demand wants the pair, or the run asked for the tagged type's use
  case (over listed or all sources, only for a wanted pair), extraction queues over its done answer, carrying the run. A done
  extraction resolves the post's kind and estimated dates, then queues subject resolution (`subjects.md`) with the run. `status`
  follows all three kinds until the queues hold nothing of the run (`done`).
- **Records**: `scfd.processing_runs` (`017`) keeps each run's scope, filters, who asked and its counts; never post
  text.

## Evals from stored posts

The source host mounts the AI module's own API (`MapAiApi`, routes under `api/ai/`) while shared AI is on: use cases,
prompts, labels, prices, the inference log, eval sets, items, runs (models × prompt versions, queued as a matrix),
ratings and reports. Each route keeps its `ai.*` scope (`ai.read`, `ai.run`, `ai.prompts-manage`, `ai.evals-manage`);
an SCFD operator holds them all, a tenant key none. Without shared AI the routes are not mapped.

- The `api/ai` group needs a live SCFD operator (`AccessPolicies.Operator`) and every route keeps its own `ai.*` scope
  (`AiApiPolicies`); both must pass.
- An SCFD operator holds every `ai.*` scope, as it holds every registry scope: the operator key, an operator's console
  session or an operator service grant. A tenant caller (key, session or service token) gets `403` even when its token
  lists an `ai.*` scope; `Ai:Api:AllowAnonymousInDevelopment` lifts only the route scopes, never the operator.
- Data scopes stay the AI package's default: the unscoped bucket, where the passes' calls and eval sets live.
- The AI eval worker (settings section `Ai:EvalWorker`: poll interval, orphan threshold, concurrency) runs queued eval
  matrices beside the engine; `Scfd:Worker:Enabled=false` stops it too.

`scfd:post:{id}@{revision}` subjects resolve the inputs of all three use cases exactly as the passes build them:
`post-tags` its variables and taxonomy, `extract-event` and `extract-listing` the post fields with prices and the done
tags for that revision's title and text. A subject whose tags name another subject type, or whose source is `off`,
resolves to nothing.

- The input is resolved once, when the item is added: the current post answers its own revision, or a subject with no revision;
  an older revision answers from a delivered snapshot when one exists.
- `post-tags` takes its variables as the pass builds them (title and text phone-scrubbed and cut, category hint, language,
  dates, place, publication date, taxonomy); `extract-listing` also takes the post's `attributes`, `section` and `seller`.
- A post whose sources are `manual` resolves, as an operator adding an item names the post.
- The AI module's eval bench resolves the items through the `scfd:post:` subject source `AddScfdPostTags` registers.

```sh
dotnet Scfd.Api.dll processing eval-set --set afisha-tags --use-case post-tags --sources <id> --sample 50 --seed 7 --expected current
```

| Route | Verb | Does |
|---|---|---|
| `POST api/processing/eval-sets` | `processing eval-set` | adds a seeded sample of stored posts to an eval set, creating it when missing |

- `sources` at most 100; `sample` 1–500 and `seed`: the same seed over the same posts draws the same sample; posts already in the set are
  skipped, so a second call adds only new ones.
- `expected` `empty` starts each item at `{}`; `current` takes the post's current done answer (posts without one are
  not drawn), labelled by `scfd:current-answer`. Both are tagged `unreviewed` until someone relabels them through
  `PUT api/ai/evals/items/{id}/expected`.
- A new set takes `scoreFields` and `note`; an existing set of another use case is refused.
- Then run models × prompt versions and read the report through `api/ai/evals/…` as for any set.

## Spend guard

One Anthropic credit (about $200) pays every AI call this host makes — Ocharo's `post-tags` and `extract-event`, event matching
(`resolve-event-match`), OLX's `extract-listing` and `rental-terms@2`, eval runs — so the host slows down, then stops, before
the credit runs out. The guard sums the AI module's inference log over a window and compares it with a limit; it adds no table
and no migration.

| Setting (`Scfd:Processing:Budget:`) | Default | Meaning |
|---|---|---|
| `LimitUsd` | none | the hard cap for the window; none turns the guard off (`off`, nothing changes) |
| `SoftShare` | `0.8` | the soft threshold is `LimitUsd × SoftShare`; above 0, at most 1 |
| `CycleStartDay` | `1` | the monthly window starts on this day of the month at 00:00 UTC; 1 to 28 |
| `SinceUtc` | none | ISO 8601 with `Z`: the window is `[SinceUtc, now)` and never resets (a one-off credit); it wins over `CycleStartDay` |
| `RefreshInterval` | `00:01:00` | how long a computed reading is reused; the workers poll every few seconds and never sum per claim |

A value outside its range fails `config check` and a deployed boot (`ValidateOnStart`). `deploy.yml` declares `LimitUsd`,
`SoftShare`, `CycleStartDay` and `SinceUtc`.

Worked example (`SpendGuardTests`): a $0.10 limit with its soft threshold at $0.05 and Haiku priced at $0.10 per million
input tokens make 600,000 input tokens (about $0.06) soft and a second such call hard.

| State | When | Workers (`post-tags`, extraction) | Route list for a call | Operator single runs |
|---|---|---|---|---|
| `off` | no `LimitUsd`, or shared AI is off | as today | configured `Models` in order | as today |
| `open` | spent under the soft threshold | as today | configured `Models` in order | as today |
| `soft` | spent at or over the soft threshold | as today | only the last configured route (one route: unchanged) | last route |
| `hard` | spent at or over the limit | claim nothing and return `0`: rows stay queued, leases untouched | no model call | refused with `Conflict` |

- The guard is `off` without a `LimitUsd`, and while shared AI is off: with no model runner nothing calls a model, and the
  reading shows a spend of 0 (§ Shared AI on the host).
- **Spent** is the cost of every use case and data scope in the window, evals included.
- **Parallel calls hold their cost first.** Tags, extraction, `rental-terms@2` and search reserve a call's expected cost before it
  runs and count what it cost as soon as it ends, so the limit is passed by about one call at most. Near the limit a call waits
  for the ones in flight. A failed or cancelled call gives its hold back. A worker whose row was taken over during such a
  wait asks nothing. The holds live in one host: two hosts over one database see each other's calls only when they sum the
  log again, so together they can pass the limit by what the others spend in one `RefreshInterval`.
- **A model without a price costs nothing**, so its calls never move the spend toward the limit. The reading's `unpricedCalls`
  counts the window's attempts on models with no price in effect, and the host logs one warning per such model and process: add
  the model's price in the AI module. Calls made before a price took effect stay at cost 0, and in the count, until the window ends.
- **Operator single runs** are `post-tags run`, `extract run` and the `rental-terms@2` stage run. At `hard` the first two
  answer `Conflict` — "The AI spend limit for this window is reached (… of … USD); raise
  Scfd:Processing:Budget:LimitUsd or wait for the next window." — and the stage reports its unavailable outcome with
  `budget-exhausted` in its message, the model not called. `rental-terms@2` takes one pinned route per stage, so `soft` leaves it as it is.
- A batch claimed while the guard was `open` or `soft` and finished after it turned `hard` stores `unavailable` with reason
  `budget-exhausted` and retries after its delay.
- `processing rerun` queues at any state; the workers hold the spend back. Its dry run adds a `budget` object (the reading) to its output.
- A reading the log cannot give (a database error) keeps the last good one; with none, a host that has a `LimitUsd` fails
  closed at `hard` (`hasReadFailed: true`) until a read succeeds. A host with no limit stays `off` and shows a spend of 0.
  Either way the log holds one warning when the reads start to fail and one line when they work again.
- Each change of state is logged once, as a warning for `soft` and `hard`.

```sh
dotnet Scfd.Api.dll processing budget
```

| Route | Verb | Does |
|---|---|---|
| `GET api/processing/budget` | `processing budget` | reads the window's spend against the limit; `ApiResponse` envelope on the route, one JSON line from the verb |

Operator only, as the re-run routes (`harvest:manage-storage`); a tenant key gets `403`. The verb writes nothing, exits `0`
for every state including `off`, and works through Wheelhouse Run (no listener, no operator token). The reading holds `status`,
`windowStartUtc`, `windowEndUtc` (monthly windows only), `limitMicroUsd`, `softMicroUsd`, `spentMicroUsd`,
`projectedMicroUsd` (spent ÷ elapsed × the window's length; monthly windows only), `readAtUtc`, the same amounts in USD with
four places (`limitUsd`, `softUsd`, `spentUsd`, `projectedUsd`), `unpricedCalls` (no value when the host composes no price list
or could not read it) and `rows`: `{ useCase, model, attempts, costMicroUsd }` per use case and model. The route reuses a reading for `RefreshInterval`; `readAtUtc` says when it was summed, and `spentMicroUsd` also holds the calls that ended since.

- **Event matching follows the guard and the modes.** The match advisor (`resolve-event-match`) logs each call; at `hard`
  it is not asked and the resolver decides alone (`subjects.md` § Model assistance).
- **Evals are outside the guard.** Eval runs execute inside the AI module (`ModuleEvalsBroker`, the AI API's run routes
  and the eval worker), which the guard does not stop; their cost still counts toward `spent` and can push the host to
  `soft` or `hard`.
- **Escalation.** The code has no flagged-answer escalation to a larger model. When it is added it runs only in `open`.
- **Two targets, one key.** One host has one inference log. Two SCFD targets that share a provider key each count only their
  own, so their `LimitUsd` values must add up to the credit.
- **At `hard`.** Read `processing budget` for the spend and the `rows` that cost it. Then raise `LimitUsd` (the credit has
  room, or was topped up) or wait for the next window: a monthly window resets at `CycleStartDay`, a `SinceUtc` window
  never does, so move `SinceUtc` forward once the credit is renewed. Queued rows resume on the workers' next poll after
  the reading refreshes (within `RefreshInterval`).

## Rollout

1. Deploy: migrations `016-model-processing` and `017-processing-reruns`; every source keeps its old switch as `auto` or `off`.
2. After a prompt change, run `processing rerun … --prompt-before <new version> --dry-run`, read the counts and the
   estimate, then run it without `--dry-run` and follow `processing status`.
3. Build an eval set from stored posts, label its expected answers, and compare prompt versions with the AI API's eval
   runs and report.
4. Before a credit-funded rollout, set `Scfd:Processing:Budget:LimitUsd` (and `SinceUtc` for a one-off credit), then read
   `processing budget`: `open`, the limit and a zero spend.
