# Post tags (Layer 1)

The `post-tags` pass tags each post revision whose title or text changed and whose sources allow it: subject type, IAB
domain and subdomain, open English topics, and routing fields. A model's done tags become a new post revision that
subscriptions receive as `post.changed`.
Whether a post is relevant is each subscriber's call from the tags and its own filters; SCFD stores and delivers no
relevance verdict (§ No relevance verdict).
Design: wod-ws `ideas/scfd-entity-model.md` #4, #6, #9 and build plan step A; fields: `ideas/scfd-ai-layers.md` #6.
Code: `packages/Module/Tagging/` (lead doc `tagging.md`).

Taxonomy: IAB Tech Lab Content Taxonomy 3.1, licensed CC BY 3.0, keyed by our own slugs with English labels.

## Host settings

Tagging needs the shared AI module (`Scfd:Processing:Ai:Enabled`, internal audience only, see `olx-ai.md`), then:

| Setting | Default | Meaning |
|---|---|---|
| `Scfd__Processing__Tags__Enabled` | `false` | post writes queue tagging and the worker drains it |
| `Scfd__Processing__Tags__Models__0` | `anthropic/claude-haiku-5-5` | routes tried in order; a provider without a key leaves the list |
| `Scfd__Processing__Tags__MaxTextChars` | `4000` | characters of text the prompt receives |
| `Scfd__Processing__Tags__PromptVersion` | none | pins a version; none takes the `production` label, else the newest |
| `Scfd__Processing__Tags__BatchSize` · `PollInterval` · `RetryDelay` · `LeaseDuration` | `10` · `5s` · `15m` · `10m` | worker pace; a failure retries after `RetryDelay` × attempts, at most a day, and one that may have been charged parks the row at its 12th attempt; the host refuses to start with a lease shorter than one route's longest call |
| `Scfd__Processing__Tags__MaxInvalidAnswers` | `3` | invalid, empty or refused answers to one text per prompt version, over all routes; from there on only a route with none of them is asked, and with none left nothing asks again until the text, the prompt or the model changes or an operator re-runs it |

- **Model processing** is a mode per source (`ai-operations.md`): post writes and `backfill` queue only posts whose every
  source supplying the title and text is `auto`; `run --post` and a re-run naming posts or listing sources also serve `manual`; `off`
  sends nothing. The worker reads the mode again when it claims a row.
- `Scfd:Worker:Enabled=false` stops this worker with the engine's.
- A host that filters routes adds its own post-configuration of `PostTagsOptions` after `AddScfdPostTags`.

## Which posts skip it

A source section may declare the tags every ad in it already carries (`ContentSourceSectionDefinition.ImpliedTags`: a subject
type and one taxonomy node). Every OLX section declares `listing` with `real-estate/apartments` (apartments for rent and sale),
`real-estate/houses` (houses for rent and sale), `real-estate/real-estate-renting-and-leasing` (daily and commercial rent) or
`real-estate/real-estate-buying-and-selling` (commercial sale). Realting declares its deal node the same way. The apartment
sections of BirBir (collected rentals), Etagi, HATA, Immo (new-build complexes too), Joymee, Realt24, SalomUy and Uybor declare
`listing` with `real-estate/apartments`; no other reader declares any.

- The rule: every source supplying the post's title and text comes from such a section, all of them name the same subject
  type, and each node exists and is active in the taxonomy. A post that fails any part, a post of any other section and a
  post with one plain source among its suppliers keep the model path above, untouched.
- What the post write does instead: it stores those tags in the same write (tier `Rules`, version `section-implied@1`, no
  `titleEn`, `timeframeType` `evergreen`, no model, no inference row) and queues no `post-tags` call. There is no extra revision
  and no `post.changed`: `post.new` already carries the tags. A later content change writes them again for the new text.
- It needs `Tags:Enabled`; with tagging off nothing is written. The source's mode does not gate the tags, only the
  extraction that follows (`extraction.md` § When it runs).
- A `post-tags backfill`, or a re-run no operator named a post or source for, may still queue such a post; the worker
  writes the rule tags when it claims the row and drops it without a model call, raising one revision with `post.changed`
  when the stored post gained them; a `marketplace-listing-v1` subscription is sent no `post.changed` for it, as for any
  revision that only moved the tags (`../architecture/contract.md` § Marketplace sources). An operator naming the post
  (`run --post`) still gets the model's answer, which replaces the rule row.
- `report` counts model answers only; rule rows are in `scfd.post_tags` (marker `prompt_hash` `rule:section-implied@1`)
  but not in its answers, subject types or domains.
- A selector subscription's tag clauses read `SmallModel` and `Rules` tags alike (`SelectorRules.IsAnswerTag`;
  `subscription-selectors.md`), so a rule-tagged ad is judged, not pending: `subjectTypes: [listing]` matches it. The
  post's `tags` on `wod.post.v1` carry them too.
- `SectionImpliedTagsTests` fixture adapter: serves `olx.uz` and declares four sections, two that imply tags, one that
  implies none and one that names a taxonomy node that does not exist; its `marketplace-listing-v1` stand-in passes
  listings and asks to go without tag-only revisions.

## Register the prompt

Prompt text lives in the shared AI database; keep drafts outside the repository. The draft is a JSON `PromptDraft` with
`useCase: "post-tags"`, `systemTemplate`, `userTemplate`, optional `modelMatch`, `parameters` and `note`.

- Variables: `{{title}}`, `{{text}}`, `{{sourceCategory}}`, `{{language}}`, `{{dates}}`, `{{place}}`, `{{postedAt}}`
  and `{{taxonomy}}`; any other placeholder is refused. `{{taxonomy}}` belongs in `systemTemplate`, so the provider's
  prompt cache holds it; `{{text}}` in `userTemplate`.
- `{{title}}` and `{{text}}` are phone-scrubbed (§ Phone scrub); the text is cut after the scrub, so the cut and the window a
  quote must fall in agree.
- An absent variable reads `unknown`, `none` or, for `{{language}}`, `und`; an absent title or text is empty. `{{dates}}` lists
  the post's stated dates, one `role: value[ – end]` each; a date extraction estimated stays out, so no prompt reads a model's
  own estimate as the post's. `{{place}}` is where the post is about, from its location mentions.
- `postedAt` is the publisher's own calendar date as `yyyy-MM-dd`; with no publisher date it reads `unknown; first seen yyyy-MM-dd`,
  the post's first capture, since the post was out by then and a model can still place its dates before or after it, else
  `unknown`. The prompt judges `timeframeType` against it.
- The answer schema is code-owned (`PostTagsDefinition.OutputSchema`): `subjectType` (`event` · `listing` · `none` ·
  `unsure`), `domains` (`[{node, primary}]`, taxonomy keys), `topics`, `about`, `timeframeType` (`upcoming` · `ongoing` ·
  `past` · `evergreen` · `unsure`), `items`, `language`, `confidence` (0–1), `titleEn`, `flags`
  (`[{field, reason, proposed}]`).

```sh
dotnet Scfd.Api.dll post-tags prompt --file /private/path/post-tags-draft.json --by operator
```

The verb creates the versioned use case with the code schema and `KeepOutputs=true`, then saves an immutable version,
printing only use case, version, content hash and ID. It refuses an existing incompatible use case.

## Phone scrub

Before any prompt is built, `PhoneScrub` replaces a phone number in the title and text with `[phone]`: for `post-tags`,
`extract-event` and `extract-listing` alike (`PostTagsContent.Title` / `.Text`, shared with the extraction content), and in an
OLX, Joymee or HATA ad's `{{attributes}}` lines. The extraction evidence check reads the same scrubbed text, so a quote can
never hold a number the prompt did not.

- It takes a number with a `+` and 7 to 15 digits (a `+998` number is its first 12 digits), and a run of 9 to 12 digits
  with at most two separators (space, dot, hyphen, brackets) between digits. A run goes when a cue word (`тел`, `tel`,
  `phone`, `call`, `whatsapp`, `viber`, `telegram`, `звон`, `связ`, `aloqa`, `номер`, `контакт`, `wa`, `ws`) stands before
  it, within 24 characters and with only spaces and punctuation between. With no cue word it stays when a currency or unit
  follows. Else an unbroken run goes when it has 9 digits and starts with an Uzbek operator or city code, 11 and starts
  with `7` or `8`, or 12 and starts with `998`; a grouped one (`90 123 45 67`, `8 (900) 123-45-67`) goes unless it is
  grouped in thousands (an Uzbek number apart), reads as a date or as four-digit groups, ends in a single digit, starts
  with more than four digits or has more than six groups.
- A bare Uzbek mobile goes with no cue word: a 9-digit number whose first two digits are an operator code (20, 33, 50, 55,
  61, 62, 65, 66, 67, 69, 70 to 79, 88, 90, 91, 93, 94, 95, 97, 98, 99), plain or grouped (`901234567`, `90 123 45 67`,
  `(90) 123-45-67`, `901 234 567`, `90.123.45.67`), unless a currency or unit follows within 3 characters (`сум`, `so'm`,
  `sum`, `uzs`, `у.е.`, `$`, `usd`, `м2`, `m²`, `кв`).
- It keeps prices (`1 500 000`, `1.200.000.000`, `500000000` and any bare price with six or more trailing zeros, `650 000 000 сум`,
  `150,000,000`), a run followed by a currency or unit, years, ranges, areas, floors (`3/9`), room
  counts (`2+1`), dates and times (`2026-12-20 18:00` too), and a lone number that follows a phone
  (`90 123 45 67 2 комнаты` keeps its `2`).
- It covers phones only: not emails, handles or messenger links. A 9-digit number outside the operator list that is unbroken or grouped in thousands, and
  one in a round-price shape (`650 000 000` with no unit), stays unless a cue word precedes it.
- It is a heuristic: a run that fits none of these stays. The extraction check still drops a stored value that holds a
  contact (`extraction.md` § Evidence).
- What the model writes back is scrubbed before it is stored (`PostTagsValidation`): `titleEn`, `about`, an unknown
  node and each flag's texts lose phones by these rules, and emails, handles and messenger links as `…`. A topic that
  holds a contact is dropped.

## Verbs

| Verb | Does |
|---|---|
| `post-tags run --post <id> [--dry-run]` | tags one post now and prints the answer; a dry run stores nothing and raises no revision |
| `post-tags backfill [--since <date>] [--limit N] [--source <id>]` | queues stored posts whose current title and text have no done answer (default limit 1000) |
| `post-tags report [--since <date>]` | one JSON line: answers by status, subject type and primary domain, flags by proposed value, queue depth, attempts, cost (in all and per model, `models`) and p95 latency from the inference log; no post text |

The `post-tags` and `extract` verbs register prompts per use case, run, backfill and report; a report carries no post
text, and tests answer with a scripted caller, never a live model.

Comparing the tags with a delivery filter is not a `post-tags` verb:
`subscriptions diff --subscription <id|name> --against <filter key>` judges every post of its window (`--since`, the last 7 days
by default) with the selector and with the named filter, counts where they differ and lists those posts for an operator review
(`subscription-selectors.md` § Diff and § Shadow procedure). Cost and latency stay in `post-tags report`.

Re-runs over named posts, listed sources or every source, with `--prompt-before`, `--since` and `--dry-run`, and eval sets
from stored posts: the `processing` verb and `api/processing` routes (`ai-operations.md`).

## Results

- `scfd.post_tags`, keyed by `(post_id, content_hash)`: prompt version and hash, inference id, model, the validated
  fields and flags, `status` `done` · `failed` · `unavailable`. A failed or unavailable answer never replaces a done one.
- The post carries the newest done answer: tags tier `SmallModel` with keys `type:{subjectType}` (none for `unsure`),
  `domain:{node}` and each ancestor node, `topic:{slug}`, `timeframe:{value}` (every value, `unsure` included);
  `extras.postTags.titleEn`. A subscription filter `tag:domain:style-fashion` therefore matches a post tagged
  `style-fashion/womens-fashion`.
- `wod.event.v1` projects `extras.postTags.titleEn` as `titles` (`machine: true`, English), right after the source
  `title` and absent when the post has none, so a subscriber reads it beside the source title:
  `../architecture/contract.md` § Source host.
- `PostEventKindTests` capture fixture: the capture envelope states the event start when given and the projection
  carries it, so a new date is a new capture while the title and text, and so the answers, stay.
- The taxonomy seed holds 34 domains and their descendants, none of the three excluded tier-1 entries (Events,
  Genres, Sensitive Topics); every key is a slug path under an existing parent.
- Unsure values and unknown nodes gather as flags; `report` counts them by proposed value for the prompt or taxonomy fix
  (scfd-entity-model #9).
- A re-run's done answer replaces the done one for the same content in place; the inference log keeps both. That includes
  a rule row (`## Which posts skip it`) when the re-run names the post or its source: the model's answer replaces it.
- Eval subjects: `scfd:post:{id}@{revision}` resolves to the same variables for the AI eval bench, for `post-tags` and
  both extraction use cases (`ai-operations.md` § Evals from stored posts).

## No relevance verdict

Decided 2026-11-30: SCFD writes no relevance verdict. Whether a post is relevant depends on the tags and filters each
subscriber uses and changes with them, so it is the subscriber's call, made when it reads. The post-tags pass writes the
tags and nothing that judges them; `wod.post.v1` and `wod.event.v1` carry no `classification`, and the processed views
show the tags alone.

- A selector subscription (`subscription-selectors.md`) decides delivery from the tags themselves (`type:`, `domain:`,
  `topic:`, `timeframe:`), and a post it cannot judge yet is pending.
- A registered filter that wants the AI's view reads the tags too: `ocharo-relevance-v1` passes what `ocharo-fashion-v1`
  passes plus a post the model tagged `type:event` and `domain:style-fashion` with a score of 0.5 or above.
  `OcharoRelevanceFilterTests` keeps a table of tags as the overlay writes them and checks which of them the filter passes.
  The Ocharo rule filters, `ocharo-fashion-v1` and `ocharo-relevance-v1`, retire once
  Ocharo's cutover to its selector is done (SL9). Until then `ocharo setup` still creates a per-pipeline subscription for
  `ocharo-fashion-v1`; `ocharo-relevance-v1` is registered but has no subscription.
- The event kind (`runway`, `trade-fair`, …) is not a verdict and stays: the `formatType` of a done `extract-event` answer
  about the same title and text, written as the post's `formatType` and carried as `wod.event.v1`'s top-level `kind`
  (`extraction.md`). An extraction answer that changes it raises its own revision.
- Tagging off (the default) writes no tags, and a selector subscription with a tag clause holds every untagged post
  pending.
