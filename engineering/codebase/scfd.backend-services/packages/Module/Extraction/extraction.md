# Extraction/

Deterministic and rule tiers implement `IPostExtractor` without model or provider integration.

| Implements (Abstractions) | Produces |
|---|---|
| `Extraction.IPostExtractor` | `Extraction.PostEnvelope` (`wod.post.v1`) for every capture, plus the `wod.event.v1` mapping from `extras.schemaOrg` |

- Tiers run D → R → E → S → L; `RulesPostExtractor` runs D and R alone, whatever the request says about a model
  (`ExtractionRequest.AiModeType`, `IsAiAllowed`, `IsAiWithinBudget`).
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
- `starts` and `ends` carry `certaintyType`: `stated`, or `estimated` for a date the extraction pass estimated (S17)
- `titles` lists the English title the post-tags pass wrote (`Extras.postTags.titleEn`) as
  `{ text, language: "en", machine: true }` right after `title`; the property is absent, never empty, when the post has none, so a post without tags keeps its earlier bytes
- dates retain stated year/month/day/time precision and offset. Invalid or relative dates remain unresolved
- an application deadline a reader records in its `schemaOrg.{reader}` namespace becomes a `DateRoleType.Deadline` date with
  its precision, raw text and `CallStatus` since `rules@5`; the source's `IApplicationDeadlineMapper` reads that evidence, the
  engine names no reader, the namespace stays untouched and a deadline the source does not state never appears
  - `ApplicationDeadlineMappers` collects the host's mappers as `ListingFieldMaps` collects field maps: every source adapter
    that implements one and every mapper registered on its own. A host that composes none types no deadline
- the mapping's `deadlines` lists `{ kind: application, value, precisionLevel, raw, status }` per stated deadline, `[]` when
  none; an envelope from before `rules@5` reads them from its stored namespace
- prices retain stated currency and amount, range or free status; absence never becomes zero (§ Text prices)
- local Uzbek numbers gain `+998` only for an Uzbek source and a recognized local prefix; international numbers
  require a country code. Contacts remain normalized plain text
- the contact rule (`e164-and-email@3`; `rules@5` is unchanged, the golden pages carry it) reads the title, the text, the
  reader's `contacts` metadata (`tel:` and `mailto:` links), the resolved author name (schema.org organizer or seller,
  metadata `author` or publisher) and every string value of the reader's listing attributes (`sourceFields.fields.attributes`;
  objects and arrays are walked, other values ignored); the author name and each attribute value go in on their own
  line, so two of them never join into one number. `Author`, `Title` and `Text` keep what they hold. The listing prompt never renders the author name or the
  contacts, and `PhoneScrub` still scrubs the title and text it renders
- `EventSchemaMapper.Map` returns null for a post that is not an event; the payload keeps nulls, so an absent value reads
  as an explicit null, and lists the schema, `title`, `titles`, description, dates with certainty, `deadlines`, `postedAt`,
  organizer, place, offers, contacts, source tags, links, media, language, source structure, `kind` and the `mapping` stamp
  that names the versions which produced it
- `ListingFieldMaps` holds the host's `IListingFieldMap` maps keyed by source-fields schema: a host collects every source adapter that
  implements it and every map registered on its own, a later map for the same schema wins, and a post whose schema no map names has
  no listing facts, attribute lines or seller; a post's map is the one its `source` extra's string `schema` names, provided its
  `fields` is an object. `ListingSchemaMapper` projects through that map and names no site
- the language is that of the post's words; the page or feed locale decides only when they say nothing (§ Language)
- requesting an AI tier reports `ai_skipped:capability_unavailable`; no model service is called

## Text prices

`ExtractionRules.Prices` (`published-price@2`) keeps the amounts of a free text that have a currency, when no structured
offer states a price. `TextAmountReader` reads them; the check of a model's quote uses the same reader
(`engineering/development/extraction.md` § Evidence).

- Role: always `mentioned`. A text also names deposits, fees and discounts, so no amount in it is known to be the asking
  price; only a structured offer is `listed`, and only a `listed` price backs a listing answer without a quote.
- Amounts: thousands groups join with a space of any width, a dot, a comma or an apostrophe (`50.000 сум`,
  `1.500.000 so'm`, `150,000,000 сум`), and one or two digits after the last mark are a fraction (`1.500,00 €`). The
  whole number is read or nothing is: a tail never matches alone.
- Scale words: `тыс`, `тыщ`, `ming`, `млн`, `mln`, `млрд`, `mlrd`, `k`, `к` and their long forms multiply the amount, an
  Uzbek case suffix allowed (`500 mingdan`). `к` apart from its number scales it only when no other word follows
  (`300 к сум`, not `300 к оплате`), `т` only before a currency (`500 т. сум`) and `M` only after a currency sign (`$2M`).
- Compound amounts: `1 млрд 200 млн 500 тыс` and `15 ming 500 so'm` are one amount each.
- Currency: a price needs a currency word or sign beside it, after the number or before it (`$50`, `USD 50`). A sign
  belongs to the number it touches, the one before it first (`500$2 комнатная` is 500). `у.е.` and `y.e.` read as `USD`.
  As `UZS` read `uzs`, `сум`, `сумм`, `сўм`, `сом`, `so'm`, `som` and `sum` with their case endings, also when Latin and
  Cyrillic letters mix (`cум`).
- Ranges: `5-7 млн сум` and `от 300 до 500 $` fill `Min` and `Max`. A year or a date before a price is no lower bound, so
  only the price is read; after `$50 - ` a number that counts something else (`12 декабря`, `2 комнаты`) is no upper
  bound.
- A number that names a place is no lower bound either. After `№`, `кв`, `дом`, `д.`, `эт` or the like, a number of up to
  three digits never is (`Кв. 45 - 400$` reads 400). After a room (`комната`, `зал`, `стенд`) or a name, which is a
  capitalized word that does not speak of a price, it is one only from a third of the price up, or from a fifth with no
  blank beside the dash: `Дача 80 - 100$` and `Сумки 10-50$` are ranges, `Юнусабад 19 - 150$` reads 150.
- Left unread, because the size has two readings: `1,250 млн` (1.25 or 1250 million), `1 млн 500 сум`,
  `2 тысячи 500 USD`, a signed amount that touches an unknown letter (`$2B`) or stands before an area, a short scale or a
  count (`$100 м2`, `$2 bn`, `$1 500 чел`), and two currencies around one number (`$700 000 сум`).
- Another dollar is not `USD` and stays unread: `C$100`, `HK$500`, `$500 CAD`; `US$500` is `USD`.
- Not prices: a number without a currency, a phone number, a dash chain (`2-5-9`), a floor (`5/9`, `этаж 3 500 USD` reads
  500), a size (`3х3`), an offer (`1+1`), a number after `№`, two joined days, hours or a time right before the price
  (`12-14 100 $`, `с 10 до 19 100 000 сум`, `19-30 100 000 сум`), an area or a percent, a room count (`2к$450` reads 450),
  and the people or seats after a price (`$50 500 мест` reads 50).
- Known misreadings: any other number right before a three-digit price joins it (`Юнусабад 11 400 $` reads 11400), since
  `комната 2 000 $` is written the same way. A house number from a third of the price up reads as a range
  (`Юнусабад 19 - 50$`), and a real range wider than that after a name loses its low end (`Сумки 10 - 50$` reads 50).
- Cost: reading takes time in proportion to the text, whatever it holds (`HostileTextTests`). A pattern repeats only
  parts that cannot match the same characters two ways, a run of blanks is atomic, and a chain of slashes or thousands
  has a bound.

## Language

`ExtractionRules.Language` (`language-words@2`) reads the title and text. A page's `<html lang>` or a feed's language is
about the site around an ad, so it decides only when the words do not.

- Known words: a short list per language of frequent ad and event words, plus the Uzbek letters (`ў қ ғ ҳ`, Latin `o'`
  and `g'`) and the Russian `ы` and `щ`. `квартира`, `ремонт`, `этаж` and `аренда` are in Uzbek ads too and count for none.
- Words of a language: a script's words split between its two languages (Cyrillic: Russian, Uzbek; Latin: Uzbek,
  English) as their known words do. One known word speaks for at most 4, so a name in a list carries few others. A
  script with no known word holds names and model numbers.
- Brands: beside Cyrillic words a Latin word of up to 3 letters is not read, and one English word alone is none. A word
  known only by the `o'` or `g'` it opens with is Uzbek beside another Uzbek word: `o'clock` and `O'Reilly` open so too.
- Result: the most words; a tie goes to the page's locale. `isMixed`: two languages with 3 known words each. `script` is
  that of the language's words; without words, the one most letters are in.
- `confidence`: 1 when the page agrees, 0.8 without it, 0.5 for a tie, 0.4 without words, which takes the page's locale,
  else `ru` for a mostly Cyrillic text; else the code is `und`, with no confidence. An English page claims nothing about a
  mostly Cyrillic text.
- `fieldSources.language` is deterministic only when the page's locale gave the code, else the rules'.
- Stored posts are not re-read: an unchanged capture writes no reading, so a post keeps its language until its content
  changes or another capture joins it. Tags and extractions hash the title and text only: a new language queues neither.

## Boundaries

Text-date rules cover ISO dates and `DD.MM.YYYY`, without inventing a year. Relative dates, natural-language month
phrases, ambiguous local phone numbers and broader language classification remain consumer or future extraction work.
The event mapper preserves missing fields; it does not imply validation against a consumer-provided JSON Schema, whose
registration is beyond this slice.
