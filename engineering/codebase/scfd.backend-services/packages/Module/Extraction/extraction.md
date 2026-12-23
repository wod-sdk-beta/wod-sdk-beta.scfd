# Extraction/

Deterministic and rule tiers implement `IPostExtractor` without model or provider integration.

| Implements (Abstractions) | Produces |
|---|---|
| `Extraction.IPostExtractor` | `Extraction.PostEnvelope` (`wod.post.v1`) for every capture, plus the `wod.event.v1` mapping from `extras.schemaOrg` |

- Tiers run D → R → E → S → L; E, S and L stay off in v0.1 (`ExtractionRequest.Ai`, `IsAiAllowed`, budget).
- Normalization `norm@1`; dates keep their precision; prices as published, never zero for unknown.
- Contact numbers are stored as plain text, normalized (phone to E.164), and matched directly for dedup.
- Writes: `scfd.link_readings.fields` and `tier_map` for the Posts lane to resolve.

## Composition

`AddScfdExtraction()` registers `RulesPostExtractor`. Structured Event fields win; text rules fill missing dates,
prices and contacts. Every filled field records its parser or rule in `FieldSources`, and each envelope records
`norm@1` and `rules@5`.

- `Extras.schemaOrg` retains the original Event node; `Extras.event` contains the deterministic `wod.event.v1` payload
- `EventSchemaMapper.Map(envelope)` exposes that event mapping for a subscription's schema selection
- the mapping fills `organizer` only from a declared organizer (`FieldSources.organizer`), never from a byline or
  publisher; it carries `postedAt` and a `mapping` stamp `{ schema, norm, rules, parser }`
- the top-level `kind` is `PostEnvelope.FormatType`, the format of a done `extract-event` answer, null without one; the
  payload carries no relevance verdict (`engineering/development/post-tags.md` § No relevance verdict)
- `starts` and `ends` carry `certainty`: `stated`, or `estimated` for a date the extraction pass estimated (S17)
- `titles` lists the English title the post-tags pass wrote (`Extras.postTags.titleEn`) as
  `{ text, language: "en", machine: true }` right after `title`; the property is absent, never empty, when the post has none, so a post without tags keeps its earlier bytes
- dates retain stated year/month/day/time precision and offset. Invalid or relative dates remain unresolved
- an application deadline a named reader states in its namespace (`schemaOrg.craftfair.applicationDeadline`,
  `schemaOrg.uzexpocentre.applicationDeadline`, `schemaOrg.afisha.applicationDeadlineEvidence.date`) becomes a
  `DateRoleType.Deadline` date with its precision, raw text and `CallStatus` (Craftfair's status badge: `closed` or `open`,
  else `unknown`) since `rules@5`; the namespace stays untouched and a deadline the source does not state never appears (`ApplicationDeadlines`)
- the mapping's `deadlines` lists `{ kind: application, value, precision, raw, status }` per stated deadline, `[]` when
  none; an envelope from before `rules@5` reads them from its stored namespace
- prices retain stated currency and amount, range or free status; absence never becomes zero (§ Text prices)
- local Uzbek numbers gain `+998` only for an Uzbek source and a recognized local prefix; international numbers
  require a country code. Contacts remain normalized plain text
- the contact rule (`e164-and-email@3`; `rules@5` is unchanged, the golden pages carry it) reads the title, the text, the
  reader's `contacts` metadata (`tel:` and `mailto:` links), the resolved author name (schema.org seller, metadata
  `author` or publisher) and every string value of the reader's listing attributes (`sourceFields.fields.attributes`;
  objects and arrays are walked, other values ignored); the author name and each attribute value go in on their own
  line, so two of them never join into one number. `Author`, `Title` and `Text` keep what they hold. The listing prompt never renders the author name or the
  contacts, and `PhoneScrub` still scrubs the title and text it renders
- `EventSchemaMapper.Map` returns null for a post that is not an event; the payload keeps nulls, so an absent value reads as an explicit
  null, and lists the schema, `title`, `titles`, description, dates with certainty, `deadlines`, organizer, place, offers, source
  structure, `kind` and the `mapping` stamp that names the versions which produced it
- `ListingFieldMaps` holds the host's `IListingFieldMap` maps keyed by source-fields schema: a host collects every source adapter that
  implements it and every map registered on its own, a later map for the same schema wins, and a post whose schema no map names has
  no listing facts, attribute lines or seller; a post's map is the one its `source` extra's string `schema` names, provided its
  `fields` is an object. `ListingSchemaMapper` projects through that map and names no site
- language rules use explicit page/feed locale first, then script and small Uzbek/English lexicons; uncertain text stays `und`
- requesting an AI tier reports `ai_skipped:capability_unavailable`; no model service is called

## Text prices

`ExtractionRules.Prices` (`published-price@2`) reads the amounts a free text mentions, when no structured offer states a
price.

- Role: always `mentioned`. A text also names deposits, fees and discounts, so no amount in it is known to be the asking
  price; only a structured offer is `listed`, and only a `listed` price backs a listing answer without a quote.
- Amounts: thousands groups join with a space, a dot, a comma or an apostrophe (`50.000 сум`, `1.500.000 so'm`,
  `150,000,000 сум`), and one or two digits after the last mark are a fraction (`1.500,00 €`). The whole number is read
  or nothing is: a tail never matches alone.
- Scale words: `тыс`, `ming`, `млн`, `mln`, `млрд`, `mlrd`, `k` and their long forms multiply the amount;
  `1 млн 500 тыс` is one amount. `1,250 млн` can be 1.25 or 1250 million, so it stays unread.
- Currency: a price needs a currency word or sign. `у.е.` and `y.e.` read as `USD`; a sum in any spelling as `UZS`.
- Ranges: `5-7 млн сум` and `от 300 до 500 $` fill `Min` and `Max`. A year or a house number before a price is no lower
  bound, so only the price is read.
- Not prices: a number without a currency, such as a phone number, a year, an area or a time.

## Boundaries

Text-date rules cover ISO dates and `DD.MM.YYYY`, without inventing a year. Relative dates, natural-language month
phrases, ambiguous local phone numbers, subject resolution and broader language classification remain consumer or
future extraction work. The event mapper preserves missing fields; it does not imply validation against a
consumer-provided JSON Schema, whose registration is beyond this slice.
