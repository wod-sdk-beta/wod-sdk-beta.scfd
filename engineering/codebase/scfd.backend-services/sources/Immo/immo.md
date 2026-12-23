# Immo

The Immo adapter reads two Russian-language catalogs on `immo.uz`:
[Tashkent apartments for sale](https://immo.uz/tashkent/kupit-kvartiru) (section `apartments-sale`) and
[Tashkent new-build complexes](https://immo.uz/tashkent/novostroyki) (section `complexes`). Immo is sale only. It pages
each catalog with `?page=N`. Requests follow the source's robots policy with at least five seconds between them. The
reader runs no page script.

## How it reads a page

Each page carries its state as `window.__NUXT__=(function(a,b,…){…; return {…}}(…))`. `ImmoNuxtState` decodes that
script as data. It accepts only literals, parameter names, member assignments, `Array(n)`, `new Set([…])` and
`new Date(…)`. It substitutes each parameter by its argument and refuses anything else, so it never evaluates code. The
API results sit under hashed keys, so the reader finds each one by its shape, never by its key.

- **Apartment catalog page.** This page produces the apartment captures directly. An ad has no server-rendered page of
  its own: its address (`/tashkent/kupit-kvartiru/{slug}__{id}`, from the site's route table) redirected to the catalog
  when fetched. The reader takes the result whose `meta.path` is `/api/v1/apartments` and whose `current_page` is the
  requested page. It keeps each ad whose `location.slug` is `tashkent`, one capture per ad. Each capture's `Url` is the
  ad's own address. Its `RequestUrl`, `FinalUrl` and `Body` are those of the catalog page.
- **Complex catalog page.** The reader takes the `/api/v1/buildings` result and lists each Tashkent complex at
  `/novostroyki/zhk-{slug}__{id}`. It skips an address that `robots.txt` would block.
- **Complex page.** The reader reads one complex from its page. It reads the building record, the description and
  attributes, the gallery, the room-type layouts, the complex's own apartment offers, the payment promotions and the
  JSON-LD `AggregateOffer`. It ignores the "similar complexes" lists on the page.
- **Paging.** Both catalogs follow the next page only while the result's `links.next` is set and `current_page` is below
  `last_page`.
- **Checks.** A page must render the requested address: Nuxt's `path` must equal the request. A redirect to another
  catalog page or complex page is refused.
- **Keys.** `ExternalKey` is `apartment:{id}` or `complex:{id}`, because the two ID ranges can overlap. `OriginKey` is
  `immo.uz:{kind}:{id}`. The envelope's `externalId` is the bare number.
- **Publication time.** The site states none; it shows only a relative "updated" label (`вчера`). `PublishedAtUtc` is
  null, and every capture carries the warning `publication_time_unresolved`.

`MarketplaceSite.Immo` (key `immo_uz`, no check schedule) names the site, and the Listings profile searches its apartment
and complex catalogs; setup skips those searches while Immo is not a registered site (`MarketplaceRegisteredSites`).

## Envelope `immo.ad.v1` (parser `immo-nuxt@1`)

`ImmoSourceFields` serializes the envelope, and its JSON Schema is the source capability's `SourceFieldsSchema`. One
envelope serves both kinds, and `type` says which one a capture is. A value the post does not publish is null. A field
of the other kind is null too, and a list of the other kind is empty.

| Field | Source |
|---|---|
| `type`, `externalId`, `url`, `slug`, `localeType` | `apartment` or `complex`, the ID, the site address, `slug`, page `lang` |
| `title`, `titleUz`, `description`, `descriptionUz` | `name`, `name_uz`, `description`, `description_uz` (a complex's HTML is turned into text) |
| `priceAmount`, `pricePerSquareMetre` | an apartment's `price` and `price_per_meter` |
| `minPrice`, `maxPrice`, `minPricePerSquareMetre`, `maxPricePerSquareMetre` | a complex's price range |
| `currencyLabel`, `currencyType` | `currency` as published (`y.e.`), read as `USD` |
| `isPriceFrom`, `hasMortgage`, `availability` | the apartment flags and the availability key (`in_stock` seen) |
| `areaSquareMetres`, `roomCount`, `floor`, `buildingFloors` | parsed from an apartment title such as `67 м², 3-комн. квартира, 5/10` |
| `updatedText` | the relative "updated" label; it is left out of the content projection |
| `complexId`, `complexSlug`, `complexName`, `complexUrl` | the complex an apartment belongs to (`product`) |
| `handoverText`, `handoverDate`, `className` | the handover label, a complex's handover date (`rental_period`, `dd.MM.yyyy`) and its class |
| `sellerId`, `sellerSlug`, `sellerType`, `sellerTypeLabel`, `sellerLogoUrl` | the publishing organization (`realtor` or `builder`) |
| `developerName`, `developerFinishedProjects`, `developerInProgressProjects` | a complex's developer company and its project counts |
| `hasPhone` | whether the organization lists a phone number |
| `regionSlug`, `city`, `district`, `districtUz`, `address`, `addressUz`, `landmark` | `location` |
| `latitude`, `longitude`, `mapImageUrl`, `metros` | the coordinates, the static map image, and nearby stations with distance and line |
| `layouts` | a complex's room-type groups: name, room count, offer count label, price range label with its low and high prices, smallest area |
| `offers`, `offerCount` | a complex's own apartment offers (price, per m², "from" flag, area, rooms, floor, floors, handover, finishing) and the total it reports |
| `promotions` | a complex's mortgage and installment terms |
| `wallMaterial`, `finishing`, `ceilingHeightText`, `floorsText`, `siteAreaText`, `housingCount` | complex attributes matched by slug |
| `hasUndergroundParking`, `hasSecurity`, `hasCommercialRoom` | complex attributes read as yes or no (`Есть` or `Нет`) |
| `jsonLdLowPrice`, `jsonLdHighPrice`, `jsonLdOfferCount`, `jsonLdPriceCurrency`, `jsonLdPriceValidUntil` | the complex page's JSON-LD `AggregateOffer` |
| `imageUrls` | original photos under `https://main.immo.uz/uploads/`, the main photo first, without duplicates |
| `attributes` | every complex attribute by its label, plus any untyped scalar property as `property.{name}` |

**Zero prices.** The site publishes `0` ("0 y.e.") as a placeholder. Every price field keeps such a zero as null and
adds a capture warning `price_zero_placeholder:{field}`. This covers layout and offer prices and the JSON-LD prices.
A zero never becomes a price of 0, which the engine would read as free.

Each capture also carries a schema.org `Product` node. For an apartment it holds an `Offer`. For a complex it holds an
`AggregateOffer`. Both have a postal address and geo coordinates. Each photo is a `Media` item.

## Live probe (2026-11-27, 19:11 to 19:15 UTC)

Six requests were made at least 3 seconds apart, as `Harvest/0.1`. Each returned 200 with no challenge:

1. `robots.txt`
2. the apartment catalog, page 1
3. the apartment catalog, page 2
4. the complex catalog, page 1
5. the Nuxt entry script `/_nuxt/DEH-Z5e1.js`, read as text for its route table
6. ad `1455868`, which redirected to the catalog

The ad links are rendered client-side, so no page named the ad route. The complex page was not refetched. Its fixture
follows tonight's scan copy of `/novostroyki/zhk-oz-makon__109` (2026-11-27).

- **Volume.** Apartments: page 1 reported 845 ads on 43 pages of 20, and page 2 reported 841 two minutes later. The
  page's SEO text still says 359. Complexes: 578 on 58 pages of 10, while the Uzbek SEO title says 597.
- **Paging.** The page links point to `?page=2`, `?page=3`, `?page=4` and the last page. `meta` reports `current_page`,
  `last_page`, `per_page` and `total`, and `links.next` is set.
- **`robots.txt`.** It allows the catalog and complex paths. It disallows `/api/`, `/ajax/`, `/*.html$`,
  `/*location*`, `/*?sortBy`, `/*?scrollTo=*` and `*?deadline=*`. The reader refuses every query except `?page=N`, and
  any address that contains `location` or ends in `.html`.
- **What the 40 catalog ads showed.** Every ad was from a realtor, in Tashkent, priced in `y.e.`, `in_stock` and tied to
  a complex. One ad (`1455661`) had a zero price. On complex page 1, 3 of 10 complexes had a zero `min_price`.

## Collecting a sample

500 apartments take 25 catalog pages, about 2 minutes at the 5-second pace. A complex costs one catalog slot plus its own
page, so 500 complexes take 50 catalog pages and 500 complex pages, about 46 minutes. Set the pipeline's page and item
limits to match.

## Limits

- The envelope leaves out phone numbers and an apartment seller's name; the stored page body still contains them.
  It keeps a complex developer's company name. Some ad descriptions name the agency in free text.
- The catalog's per-room price and area summary is not read. The complex page's layouts and offers carry those values.
- The complex page's realtor resale units and FAQ text are not read. Whether every resale unit also appears in the
  apartment catalog was not checked.
- The catalog mixes new-build and resale units (`housing_type: all`). The new-build-only filter
  (`/tashkent/kupit-kvartiru/new`) was not probed.
- An apartment's area, rooms and floors come from its title. A title in another form, such as a studio or a free
  layout, leaves them null.
- `y.e.` is read as US dollars. The JSON-LD says `UZS` for the same amounts and is kept as published.
- Only the Russian pages are read. The Uzbek pages under `/uz/` are refused; the Uzbek fields come from the Russian
  page's `*_uz` values.
- The ingestion caps match Realt24's: title 500 characters, description 24,000, labels 256, images 30, metros 10 and
  attributes 40 (names 100, values 500). Layouts are capped at 20, offers at 50 and promotions at 10.
- The reader cannot tell when an ad or complex has disappeared. The probe did not see what the site returns past the
  last page, and it did not fetch the last page of either catalog.
- The reader passes its fixture tests, but the fixtures do not show that live collection works.

## Reader notes

- Nuxt serializes the state as a function whose parameters stand for repeated values, a run of assignments into those parameters and one returned object literal.
- `ImmoNuxtState` accepts strings, numbers, booleans, `null`, `void 0`, `Array(n)`, `new Set([…])`, `new Date(…)`, objects, arrays, parameter names and member assignments; it substitutes each parameter by its argument, refuses anything else and evaluates no expression.
- The JSON-LD `priceCurrency` is kept as published (`UZS`) although the amounts are in y.e.
