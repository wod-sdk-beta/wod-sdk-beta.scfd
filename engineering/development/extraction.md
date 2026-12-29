# Extraction (Layer 2)

Layer 2 extraction parses a tagged post's fields into one canonical shape per subject type: `extract-event` for events,
`extract-listing` for listings. On its own it runs only for the (subject type, domain) pairs an operator lists, keeps a
verbatim quote behind every date, price and rental term, and stores each answer beside the post. The post takes three
things from an `extract-event` answer: its format as the post's `formatType` (`wod.event.v1`'s top-level `kind`), an
estimated date when the post states none, and the `event` post type when it has none and the answer announces, updates
or reports a named, dated event.
The subject layer (build plan step C) turns the answers into event and listing subjects.
Design: wod-ws `ideas/scfd-entity-model.md` #3.1, #4, #9 and build plan step B; tags: `post-tags.md`.
Code: `packages/Module/PostExtraction/` (lead doc `post-extraction.md`).

## Host settings

Extraction needs the shared AI module (`Scfd:Processing:Ai:Enabled`, internal audience only, see `olx-ai.md`) and done
`post-tags` answers (`Scfd:Processing:Tags:Enabled`), then:

| Setting | Default | Meaning |
|---|---|---|
| `Scfd__Processing__Extraction__Wanted__0__SubjectType` · `__Domain` | none | a wanted pair: `event` or `listing`, and a taxonomy key; empty queues nothing |
| `Scfd__Processing__Extraction__Models__0` | `anthropic/claude-haiku-5-5` | routes tried in order; a provider without a key leaves the list. Haiku matched Sonnet on the extraction evals at about 1/20 of the cost |
| `Scfd__Processing__Extraction__PromptVersions__extract-event` · `__extract-listing` | none | pins a version; none takes the `production` label, else the newest |
| `Scfd__Processing__Extraction__MaxTextChars` | `6000` | characters of text the prompt receives, and the window quotes must fall in |
| `Scfd__Processing__Extraction__BatchSize` · `PollInterval` · `RetryDelay` · `LeaseDuration` | `10` · `5s` · `15m` · `10m` | worker pace; a failure retries after `RetryDelay` × attempts, at most a day, and one that may have been charged parks the row at its 12th attempt; the host refuses to start with a lease shorter than one route's longest call |
| `Scfd__Processing__Extraction__MaxInvalidAnswers` | `3` | invalid, empty or refused answers to one text per prompt version, over all routes; from there on only a route with none of them is asked, and with none left nothing asks again until the text, a listing's price, the prompt or the model changes or an operator re-runs it |

- Ocharo's pairs: `event` + `style-fashion` and `event` + `business-and-finance/industries/apparel-industry`. Haven's:
  `listing` + `real-estate`.
- A post qualifies when its done tags have the pair's subject type and any taxonomy node at or under the key, and the
  pair applies to every post.
- The list is the operators' alone: a subscription's selector adds no pair to it and queues nothing. A tenant whose selector names
  a topic outside the list receives its posts without extracted fields, and `subscriptions preview` and `diff` count them as
  `unextracted` (`subscription-selectors.md` § Preview).
- **Model processing** is a mode per source (`ai-operations.md`): automatic extraction needs every source supplying the
  title and text to be `auto`; `run --post`, a re-run naming posts or listing sources and the extraction that follows them serve `manual`
  too; `off` sends nothing. The worker reads the mode again when it claims a row.
- `Scfd:Worker:Enabled=false` stops this worker with the engine's.

## When it runs

- After tagging: a done `post-tags` answer about the post's current title and text queues the use case of its subject
  type, in the same transaction, when a wanted pair matches and that content has no done answer.
- Section-implied (the listing route): when every source supplying the post's title and text comes from a section that declares
  implied tags (`ContentSourceSectionDefinition.ImpliedTags`; `post-tags.md` § Which posts skip it lists them), the post write
  stores those tags itself (tier `Rules`, version `section-implied@1`, row `prompt_hash` `rule:section-implied@1`, no `titleEn`)
  and queues no `post-tags` call. It then queues the use case of the subject type, in the same transaction, when a wanted pair
  matches (`Wanted:1` is Haven's `listing` + `real-estate`) and the source mode allows it: `auto` queues on write, `manual` only
  a named re-run or `run --post`, `off` nothing. The tags land in the write that stores the post, so there is no extra revision.
  A stored tag naming a taxonomy node that is missing or inactive is never written; the post then takes the model path. Posts of
  any other section keep the rule above, untouched.
- On a content change: a new title or text queues tagging first; once its tags are done, extraction queues for the new
  content. The tag-only revision keeps its content hash and queues nothing.
- On a new wanted pair: `extract backfill` queues the stored posts whose current tags match it; nothing else looks back.
- On a re-run (`ai-operations.md`): a re-run of `extract-event` or `extract-listing` queues over the done answer; a
  re-run of `post-tags` queues extraction when the demand wants the pair and the content has no done answer, the tags
  extraction reads changed, or the run asked for the tagged type's use case; a run that named posts and asked for that use
  case needs no wanted pair. The done answer for the same content is replaced in place.
- A seller number a post holds in its author name, contacts, source fields, title or text never reaches the model:
  contacts and the author name are stored as plain text, but no listing prompt renders them.
- A phone a seller published in the display name, the listing attributes or a `tel:` link reaches the post's contacts
  as plain E.164 text, with nothing removed from the author, the title or the text; the tests' captures mirror what the
  OLX reader writes.

## Register the prompts

Prompt text lives in the shared AI database; keep drafts outside the repository. Each draft is a JSON `PromptDraft` with
`useCase` `extract-event` or `extract-listing`, `systemTemplate`, `userTemplate`, optional `modelMatch`, `parameters` and
`note`.

- Variables, both use cases: `{{title}}`, `{{text}}`, `{{sourceCategory}}`, `{{language}}`, `{{dates}}`, `{{place}}`,
  `{{prices}}`, `{{postedAt}}`, and the post's tags `{{subjectType}}`, `{{domains}}` (nodes, primary first), `{{about}}`,
  `{{timeframe}}`, `{{titleEn}}`. `extract-event` also takes `{{eventFormats}}` (each `formatType` value and its
  definition). Any other placeholder is refused; `{{text}}` belongs in `userTemplate`.
- `extract-listing` only: `{{attributes}}`, `{{section}}`, `{{seller}}` (an `extract-event` prompt naming one is refused).
  `{{attributes}}` comes from OLX (`olx.ad.v1`, `olx.md`), Joymee (`joymee.ad.v1`) and HATA (`hata.ad.v1`) ads only,
  `{{seller}}` from OLX and Joymee ads only; `{{section}}` serves every source. They render:
  - `{{attributes}}`: the ad's attribute lines as `label: value`, a badge such as `Бизнес` (no value, or a value that
    repeats the label) as the label alone, in the stored order, at most 40 lines, each label and value cut at 200
    characters, phones scrubbed.
  - `{{section}}`: for any source, the section key (for example `apartments-rent` or `commercial-sale`) when the pipeline's
    scope address is one of the adapter's sections (`IContentSourceSectionCatalog`), else the pipeline's name.
  - `{{seller}}`: the site's own account type. OLX: `business` or `private` from the ad's own flag, else its `Бизнес` /
    `Частное лицо` (`Biznes` / `Jismoniy shaxs`) badge, else `unknown`. Joymee: `owner` for `advertiserType` 1, `agent`
    for 2, else `unknown`; its attributes are never scanned for a badge and its seller name never reaches the prompt.
  A post from any other source (an Afisha one among them) renders `{{attributes}}` and `{{seller}}` empty, and
  `{{section}}` still names its section or pipeline. Eval subjects resolve all three the same way.
- Every prompt's `{{title}}` and `{{text}}` (and the attribute lines) carry no phone: a number becomes `[phone]` before
  the prompt is built (`post-tags.md` § Phone scrub). A name or a contact is never an input; the answer has no field for one.
- `{{postedAt}}` renders as for tagging (`post-tags.md`): an unknown publication date reads the post's first capture.
- The prompt asks for quotes copied exactly from the title, the text or the attribute lines: the check is verbatim, on
  whole tokens, and on the same scrubbed text.
- Quote the calendar date for each stated event occurrence. For minute precision, ask for a contiguous quote that also
  contains the time (the check reads only the date). If those cues cannot fit in one exact quote of up to 300 characters,
  ask for day precision.

```sh
dotnet Scfd.Api.dll extract prompt --use-case event --file /private/path/extract-event-draft.json --by operator
dotnet Scfd.Api.dll extract prompt --use-case listing --file /private/path/extract-listing-draft.json --by operator
```

The verb creates the versioned use case with the code schema and `KeepOutputs=true`, then saves an immutable version,
printing only use case, version, content hash and ID. It refuses a draft for the other use case, a draft naming a
variable the use case does not take, and an existing use case in another prompt mode or without `KeepOutputs`. A stored
use case whose schema is an older code schema is brought to the current one in place (route and description kept), so a
schema change such as `extract-listing@2` needs no new use case key: the SQL checks of `scfd.post_extractions`
and the subject tables name `extract-listing`, and earlier versions of the prompt keep their stored outputs.

## Answers

The schemas are code-owned (`PostExtractionDefinitions.EventSchema`, `.ListingSchema`), generated from the answer
records: fields required unless said here, no extra properties, the agreed enums and, for a listing, the terms of
`rental-terms@2` plus `commission`. Event `languages` and `fieldEvidence` may be omitted. Unknown enum picks use `unsure` and
carry a flag (scfd-entity-model #9).

`OutputSchemaLimitsTests` holds each code-owned answer schema to 16 union members (`anyOf`, a type array), 24 optional
ones and no optional one before a required one: past these Claude 5.5 and earlier refuse the call or can lose a member.
Anthropic also limits the compiled grammar and refuses `extract-event` and `extract-listing` for its size. The AI module then
sends the schema in the instructions: the call succeeds, and only SCFD's reader checks the answer.

Event languages come from explicit event wording. `{{language}}` still describes the post. Existing event answers remain
readable. Register an updated event prompt through the command above to start asking for the new field.

| `extract-event` field | Holds |
|---|---|
| `name` | `{en, original}`: the canonical name without year or ordinal, in English and as the source writes it |
| `editionLabel` | the year or ordinal as written (`2026`, `9th`) |
| `occurrences` | `[{starts, ends, precisionLevel, certaintyType: stated · estimated, evidence}]`, ISO dates at `year` · `month` · `day` · `hour` · `minute` · `second` |
| `place` · `organizer` | `{venue, city, country}` · the organizer's name |
| `languages` | optional `[{code, evidence}]` for the event itself, stored in the extraction's JSON answer |
| `fieldEvidence` | optional `{name, place, formatType, accessType, status}`, a quote for each; an empty one is no quote and is stored as `null` |
| `formatType` | `expo` · `trade-fair` · `runway` · `festival` · `competition` · `conference` · `market` · `exhibition` · `workshop` · `concert` · `other` · `unsure` |
| `accessType` · `prices` | `free` · `ticketed` · `application` · `unknown` · `[{amount, currency, label, evidence}]` |
| `registration` | `{opens, deadline, link}`, each date `{value, precisionLevel, evidence}` |
| `participation` | `exhibitor` · `visitor` · `contestant` · `speaker` · `unsure` |
| `status` | `scheduled` · `cancelled` · `postponed` · `held` · `unsure` |
| `relation` | `{roleType, changes, status}` (below) |
| `fashion` | only for a primary domain under `style-fashion`: `segments` (`apparel` · `textile` · `accessories` · `jewelry` · `footwear` · `handmade` · `beauty` · `unsure`), `garmentCategories` (English slugs), `exhibitorProfile`, `audienceType` (`trade` · `consumer` · `mixed` · `unknown` · `unsure`) |

| `extract-listing` field | Holds |
|---|---|
| `title` · `categoryPath` | a short title · the source's own category path, as given |
| `propertyType` | `apartment` · `house` · `room` · `bed-space` · `commercial` · `land` · `basement` · `unsure`, or `null`. Use `basement` for an offered basement or semi-basement without a more specific unit form. |
| `invalidReasonType` | `null` for a usable offer, else `not-a-property` · `multi-listing` |
| `offerType` | `rent` · `sale` · `rent-or-sale` · `exchange` · `rent-to-own` · `unsure` |
| `space` | Optional `{useType, level, commercialType}`. Advertised use is `residential` · `commercial` · `mixed`. The offered unit's level is `basement` or `semi-basement` with a source quote in `levelEvidence`. Commercial subtypes are `office` · `retail` · `warehouse` · `industrial` · `food-service`. Use `null` for unknown classifications and omit `levelEvidence` when the level is unknown. |
| `price` | `null` without an amount, else `{amount, currencyType: usd · uzs · unsure, periodType, negotiable, evidence}`; `periodType` `hour` · `night` · `day` · `week` · `month` · `year` · `unsure` for a rent, else `null`. Optional `basisType: per-square-meter` records the evidenced rate as quoted. |
| `item` | the unit and its building, for deduplication and filters: `propertyType` (`new-build` · `secondary` · `unsure`), `buildingType` (`brick` · `panel` · `monolithic` · `block` · `wooden` · `unsure`), `yearBuilt`, `rooms`, `layoutType`, `areaM2` `{total, living, kitchen}`, `floor`, `floors`, `ceilingM`, `bathrooms` `{count, type}`, `renovationLevel`, `building` (the complex's name); each `null` when unknown |
| `furnishedType` | `yes` · `partly` · `no` · `unknown` · `unsure` |
| `apartmentAmenities` · `nearbyAmenities` | lists over closed sets (24 and 14 values, plus `unsure`) |
| `location` · `landmarks` | `{district, city, address}` · at most 10 of `{type, name, evidence}`, `type` one of 15 closed values or `unsure` |
| `author` · `noAgents` | `{type: owner · agent · agency · developer · management-company · unknown · unsure}`, no names or contacts · whether the ad refuses agents |
| `relation` | `{roleType, changes, status}` (below) |
| `rentalTerms` | only for a `rent` offer whose primary domain is under `real-estate`: `deposit`, `minimumStay`, `advanceRent`, `utilities`, `commission`, each `{status: unknown · absent · present · conflict, claims: [{evidence, value}]}` as `rental-terms@2`; `commission` holds `{amount, currencyType, percent, rentMultiple}` |
| `acceptedTenants` · `excludedTenants` | lists over one closed set (15 values, plus `unsure`) |
| `urgent` | whether the ad presses for a quick deal |

- The answer may omit `space`, `price.basisType`, an unknown number or `building` of `item`, and an unknown part of
  `location`; an omitted `space` or `price.basisType` stays out of the stored answer, the others are stored as `null`.
  Other fields with nothing to say use `null`, an empty list or `false`. There is no field for a name, a phone or any
  contact: a contact field is an unknown property and the normalizer removes it with a flag. `item.areaM2` has `living`
  and `kitchen` at or under `total`; `floor` is at or under `floors`; a number that breaks the first is dropped with a
  flag, one that breaks the second is kept with a flag.
- The shape follows the prompt drafts' `schema-v2.json`, with the unit and building facts nested in `item`.
- Any `unsure` pick, in a field, a list or a claim's currency, adds a flag; a rental term whose claim the version-2
  checks cannot back (an `hour` or `unsure` duration unit, an `unsure` billing) becomes `unknown` with a flag; an `unsure` or absent currency reads as no currency, which only a quote that names none can back.

- `relation.roleType`: `announcement` · `update` · `report` · `mention` · `unsure` (#3.1). `changes` applies to an `update`
  only: `dates` · `place` · `price` · `program` · `registration` · `deadline` · `results` · `status` · `unsure`, and `status`
  names the new one: `cancelled` · `postponed` · `sold-out` · `withdrawn`. Whether a later ad is the same author's update is the
  subject layer's call; the model reads the post alone.
- `flags`: `[{field, reason, proposed}]`, the model's own plus the check's.
- Normalizing (`AnswerNormalizer`, before the strict read; both passes run with `AiRunRequest.CheckEnums` false, so the AI
  runner checks the answer's shape and types but leaves every out-of-list value, top-level ones such as `formatType` included,
  to this repair): a value outside its enum becomes the enum's `unsure` member, else its `unknown` one, else `null` for a
  nullable field (such as `relation.status`, `invalidReasonType` and the picks of `space`), plus a flag
  `{field: <json path>, reason: "value outside the list", proposed: <the value, 40 characters>}` -- a required enum with none of
  these, a wrong JSON type and a missing required field still reject the answer (`failed`, `answerInvalid`); a minimum-stay
  claim without a positive numeric `count` only turns that term `unknown`, with a flag. In a list (`participation`,
  `fashion.segments`, `exhibitorProfile`, `relation.changes`, `apartmentAmenities`, `nearbyAmenities`, `acceptedTenants`,
  `excludedTenants`) an item outside the enum is dropped, with the flag at `field[index]`, and duplicates go. Case, `-`, `_` and
  spaces do not matter (`trade fair` reads as `trade-fair`), without a flag. An unknown property is removed with a flag
  `reason: "unknown field"`, no value kept (a `phone` or `contacts` an `extract-listing` answer invents goes this way). A
  contact in a rejected value is never kept as `proposed`. The flags ride in the answer's own `flags`, so the checks below carry
  them like the model's; `post-tags` answers take the same repair.
- A strict read beside a schema, and each lenient stored read with a fallback, takes the one-name enum value and refuses
  the comma-combined one on the path it already had for an unreadable value.

## Evidence

- A quote must appear verbatim, starting and ending on token boundaries, in the title or the part of the text the model
  read — the check `rental-terms@2` uses (`RentalTermEvidence.IsQuoted`). A quote of an occurrence, price, registration date,
  language, summary field or landmark may also come from a render of the post's structured fields: `prices`, `dates`, `place` or
  the attribute lines (`ExtractionCorpus`), so a value the source holds only there can be stored. A render is one source: a
  quote never spans two, and one that reads `none` or `unknown` is no source. The `dates` render leaves out an estimated date,
  so an estimate never backs a quote. A rental term may also quote an attribute line, as the prompt renders it (`label: value`,
  `ExtractionCorpus.TermSource`): the lines are one more source after the title and text, and a quote never spans the two, so
  `Комиссионные: Нет` backs an `absent` commission.
- A price's quote must also state its amount (`RentalTermEvidence.HasStatedAmount`). The price rules' own reader reads it
  (`packages/Module/Extraction/extraction.md` § Text prices), currency or not: `50.000 сум` states 50 000, `1 млн 500 тыс`
  1 500 000, `500 тыс` 500 000 and never 500, and `5-7 млн` both of its bounds. A word that only starts like a scale word
  does not count (`800 mingle`), and an amount the reader leaves unclear backs nothing. This holds for a price quoted from
  `prices` too, and for the amount of a Layer 2 deposit, advance or commission.
- A stated date's quote must state the date (`RentalTermEvidence.HasStatedDate`): its year (precision `year`); its month,
  as a name in Uzbek, Russian or English or in a numeric date (`month`); or its day and month together (`day` and finer).
  - A day belongs to its own month: `31 декабря - 2 января` states two dates, not 31 January. It stands before the month
    name or after it (`Dec 5`, `December 5th`, `dekabrning 5-kuni`), or in a numeric date, day first (`05.12`; month
    first where only that reads, as in `12/25/2026`).
  - Every day of a list is stated (`12, 13, 14.12.2026`, `12-, 13-, 14-dekabr`); of a range, only its two ends.
  - A year beside the date must match. A joined pair shares one year: `31 декабря - 2 января 2027` starts in 2026.
  - A month without a day backs any day of it, but only when the quote names no day at all. Outside English, a number after a
    month name that a word follows counts something else (`в декабре 3 показа`), unless the word names a day (`5-kuni`).
  - Without any month the quote's bare numbers are its days (`17 числа`). Clock times, grouped thousands, money, scaled
    numbers, percents and phone numbers name no day.
  - Nor does a number that belongs to a floor, a rating, an area or a version (`4/9 этаж`, `Рейтинг 4.9`), to an address or a
    room (`дом 12, 15 декабря`), to a count (`Dec 12 artists`), or `24/7`. A place's number stays a day when the month follows
    it (`Модный дом 12 декабря`). Of two numbers parted by a comma, the one after a capitalized word is a house
    (`Навои 12, 15 декабря`), unless the word is a preposition or names a day, a month or a show, or the second number is the
    day after it (`Фестиваль 14, 15 декабря`).
  - A month without a day does not back the very number the quote gives to something else (`декабрь 12 мастеров` is not the
    12th). `may` after `you`, `we` or the like is a verb.
  - It reads no weekday, relative phrase or spelled-out number. A range passes on its start or its end.
  - Two cases pass without it: an `estimated` occurrence, whose quote is the model's working-out and is only checked to
    exist, and a date equal to a value of the post's `dates` render, which the source states itself (a prompt may tell the
    model to quote the title for such a date).
- A failing occurrence, price or registration date is dropped; a failing rental term becomes `unknown` with no claims
  (`RentalTermEvidence.CheckListingTerms`, the same per-term rules as version 2). Each gets a flag; the rest of the answer
  stays. The date check adds the flag reason `the quote does not state the date`, with the date as `proposed`.
- Layer 2 reads a conventional unit (`у.е.`, `у. е.`, `y.e.`, `уе`) in a deposit or advance claim as USD, so a claim of USD
  passes and a claim of no or another currency does not. `rental-terms@2` (`RentalTermEvidence.Parse`) keeps its pinned
  rule that a USD claim for `500 у.е.` is rejected (`RentalTermsV2Tests`).
- The checks take time in proportion to the quote and its clause (`HostileTextTests`): a run of blanks counts as two at
  most, a list of days is read once from its month leftwards, and a value looks only at the nearest label on each side,
  up to 300 characters away.
- The utilities cue reads `kommunal`, `komunal`, `kamunal`, `коммунал…`, `комунал…`, `квартплат…` and `utility` / `utilities`.
- Utilities in Uzbek: `narxga kiradi` / `киради` is included, `kirmaydi` / `кирмайди` is separate. What enters a deposit, an
  advance or the utilities themselves (`depozitga kiradi`, `internet kommunalga kiradi`) is refused.
- An inclusion that excepts a named service (`кроме света`, `except water`, `lekin elektr`) is `partial`, never `included`.
- The `commission` term takes the checks of the other terms (`RentalTermEvidence.CheckListingTerms` maps the listing's types
  onto them): the quote holds a commission cue (`комиссия`, `komissiya`, `commission`, `vositachilik haqi` or a broker's fee
  such as `услуги риелтора`); a percent claim states that percent beside the cue; an amount or rent-multiple claim states it; a
  claim without a value says only that one is charged (`есть`, `bor`); an `absent` claim's quote negates the cue
  (`Комиссионные: Нет`, `без комиссии`, `0%`).
- The check runs on the text the prompt held: a phone the scrub replaced is `[phone]` in the corpus too, so a quote
  holding a phone number never matches (`post-tags.md` § Phone scrub).
- Free text is clipped, and a value holding a phone, email, handle or messenger link is dropped whole with a `contacts`
  flag; `categoryPath` and the model's own flags are only clipped.

## Envelope and listing field maps

- `PostEnvelope` (`wod.post.v1`): every field but the schema and the `extraction` stamp is nullable or empty; a missing
  value is null, never a default. Text stays in the source language; the one translation is the tagging pass's
  `extras.postTags.titleEn`. A product breaks the fields down its own way.
- `PostEnvelope.Extras` holds one namespace per source or pass: `source`, `schemaOrg`, `openGraph`, `feed`, `event`,
  `listing`, `postTags`.
- `ExtractionRequest` carries the model gates: the pipeline switch, the source's `isAiAllowed` and the budget. The engine
  passes all three closed, so a capture is read by the deterministic and rule tiers only.
- `DateCertaintyType.Estimated` is the model's reading of the post, such as from a weekday or "next month".
- `PostDate.Status`: for a `DateRoleType.Deadline`, whether the call it closes is open, closed or unknown, as the source
  states it.
- `IListingFieldMap` maps one site's native source fields (the `source` extra of `wod.post.v1`, with its own schema) to
  what listing work reads: the deterministic `ListingProjection`, the attribute lines the listing prompt receives and the
  seller's account type. A source adapter implements it beside its reader, so the engine names no site; a site whose
  reader writes `example.ad.v1` maps its rooms, floor and price to the projection and its `isBusiness` flag to `business`.
  - `ShouldPromptAttributes` sends the fields' `attributes` object to the listing prompt, one `label: value` line per
    attribute.
  - `Seller` returns a site value such as `business`, `private`, `owner` or `agent`; `unknown` when the site has the
    notion but the post states none; empty when the site has no such notion; never a person's name.
  - `Project` returns the projection whose evidence, unknown values, flags and mapping the engine sets from the
    `ListingFieldInput`; null when the post is no housing listing the map recognizes.
- `ListingFieldInput` finds values by path or by attribute label, parses them by the shared housing rules and records
  each value's evidence, the values it could not read and the quality flags the projection carries.
  - `Ceiling` reads metres, centimetres or millimetres; with no unit a value of 2-6 is metres and 200-600 is centimetres.
  - `AddFeatures`: a pair of labels with a comma between them may name one feature; each feature is recorded as evidence.
  - `Money` also checks the amount and currency against the post's schema.org offer, records every source it reads and
    flags each disagreement.
  - `Currency` reads the conventional units `у.е.` (also `у. е.`, `уе`, `y.e.`, `ue`, `uye`), which Tashkent listings use
    for US dollars; a trailing dot is ignored.
  - `AliasKey` also maps `ё` to `е` and every apostrophe to `'`.
- `ListingProjection.HasCombinedOrNumericEnumValue`: `Read` returns no projection for a number or comma-separated names
  in an enum field, so a writer rejects the listing rather than stores it.

## Verbs

| Verb | Does |
|---|---|
| `extract prompt --use-case <event\|listing> --file <draft \| -> [--by <actor>]` | registers a prompt version |
| `extract run --post <id> [--dry-run]` | extracts one tagged post now with its subject type's use case, whatever the demand, and prints the checked answer; a dry run calls the model and stores nothing; it fails when the post is missing, its sources do not allow AI, its current title and text have no done tags naming an event or a listing, no AI runner is composed, or the AI budget is spent |
| `extract backfill [--since <date>] [--limit N]` | queues stored posts whose current tags match a wanted pair and have no done answer (default limit 1000) |
| `extract report [--since <date>]` | one JSON line with, per use case: answers by status and relation role, flags by proposed value, queue depth, attempts, cost and p95 latency from the inference log; no post text |

Re-runs with `--prompt-before`, `--since` and `--dry-run`, and eval sets from stored posts: the `processing` verb and
`api/processing` routes (`ai-operations.md`).

## Results

- `scfd.post_extractions`, keyed by `(post_id, content_hash, use_case)`: revision, prompt version and hash, inference
  id, model, `role`, `answer` (the validated shape above), `flags`, `status` `done` · `failed` · `unavailable`, `error`,
  `attempts`, `created_at`, `updated_at`. A failed or unavailable answer keeps no answer and never replaces a done one.
- A done `extract-event` answer about the post's current title and text resolves the post again in its own
  transaction: when the kind, the post type or an estimated date changes the post, that is a new revision with
  `post.changed`. A listing answer, or one that changes nothing, writes no revision. Step C reads the done rows for the
  current content hash.
- A done `extract-listing` answer about the post's current content is delivered: `post.extracted` on every active
  subscription that holds the post, with `extras.listingAi` (`contract.md` § Listing delivery). A pipeline that finds the
  post later gets the stored answer after its `post.new`. The stored post never holds it, and a failed or unavailable
  answer delivers nothing. The run's `costMicroUsd` rides only on the event; a cached or later sent answer reads zero.

## Estimated dates (S17)

- A post whose readers state no start gets the answer's first occurrence as a `PostDate` with `CertaintyType`
  `estimated`: a `start` at the occurrence's precision, an `end` when the occurrence has one and the post states none,
  each quoting the occurrence's evidence as `raw`.
- A stated date always wins: the readers' dates resolve first, so a later capture that states the start replaces the
  estimate on its next resolve. A stated date carries no `certaintyType` value; it reads as `stated`.
- The answer used is the one about the same title and text as the post's applied tags, so the kind and the estimate
  always come from one reading; a new text keeps the old estimate until its own answers are done.
- `wod.event.v1` emits `starts.certaintyType` and `ends.certaintyType`, `stated` or `estimated` (`../architecture/contract.md`).
- Prompts never read an estimate as the post's own: the `dates` variable of both passes leaves estimated dates out.
- The dedup number signature stays the readers' own dates and prices.
- Eval subjects: `scfd:post:{id}@{revision}` resolves both use cases' variables exactly as the pass builds them, from
  the done tags for that revision's title and text; a subject tagged with the other subject type resolves to nothing
  (`ai-operations.md` § Evals from stored posts).
