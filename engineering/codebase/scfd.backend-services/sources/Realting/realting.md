# Realting

The Realting adapter reads two public Tashkent catalogs on `realting.uz`:

- [residential sales](https://realting.uz/tashkent): apartments, houses, cottages and duplexes
- [long-term rentals](https://realting.uz/tashkent/property-to-rent): flats, houses, offices, commercial premises and warehouses

It follows the `?page=N` link to the next page of the same catalog and reads each card's property page. It saves each ad
under the numeric ID in its URL: `/property/{id}` for a sale, `/property-to-rent/{id}` for a rental. Its origin key is
`realting.uz:property:{id}`.

Requests are identified, obey robots rules and are spaced at least five seconds apart. `robots.txt` allows `?page=` and
disallows every other query string (`/*?`, `/*=*`), so the reader's destination policy refuses filters, sorting, the
complaint form and PDF previews.

The reader keeps a detail page only if all of these hold:

- the page's object ID and `og:url` name the requested ad
- the deal matches the URL, checked against the page's view-item category (`sale/…` or `long-term-rental/…`) and its
  breadcrumbs
- the city is Tashkent, read from the location block, else the JSON-LD locality, else the address line

It does no AI processing and no mapping to the listing schema.

## Envelope

`realting.ad.v1`, parser `realting-html@1`. The source capabilities endpoint returns its JSON Schema. Every field is
always present and is null (or empty) when the ad leaves it out.

| Field | Where it comes from |
|---|---|
| `externalId`, `url`, `deal` | the ad URL: `sale` or `longTermRent` |
| `listingCategory`, `propertyKind`, `locationId` | the page's view-item data, such as `long-term-rental` / `office` |
| `schemaType` | the JSON-LD property node's `@type` (`Apartment`). Sale pages only |
| `title`, `description` | the `h1`, then the description block with its line breaks. JSON-LD `name`/`description` as fallback |
| `priceText`, `priceByCurrency`, `pricePeriodText` | the header price: the shown text, the four `data-price-*` display currencies, `в месяц` |
| `priceAmount`, `currency` | JSON-LD `Offer`, else the microdata `Offer`, else the view-item price |
| `pricePerSquareMetreText`, `pricePerSquareMetreUsd` | the header's or parameters' `/м²` price |
| `priceHistory[]` | the "История цены" dropdown, newest first: `date`, `dateText`, `priceText`, `amountUsd`, `priceByCurrency` |
| `areaSquareMetres`, `livingAreaSquareMetres` | `Общая площадь`, `Жилая площадь`. JSON-LD `floorSize` as fallback |
| `roomCount`, `bedroomCount`, `bathroomCount` | parameter labels, then JSON-LD `numberOfRooms`, `numberOfBedrooms`, `numberOfFullBathrooms` |
| `floor`, `buildingFloors`, `yearBuilt` | `Этаж`, `Количество этажей`, `Год постройки`. JSON-LD `yearBuilt`. JSON-LD `floorLevel` only when numeric |
| `country`, `countryCode`, `city`, `district`, `streetAddress`, `metro`, `addressLine` | the location block (`Страна`, `Город`, `Район`, `Адрес`, `Метро`), JSON-LD `PostalAddress`, the line under the title |
| `latitude`, `longitude` | JSON-LD, else the map marker script |
| `sellerType`, `sellerName`, `sellerUrl`, `sellerLanguages` | the publisher card (`Агентство`, name, profile link, `Языки общения`). JSON-LD `RealEstateAgent` as fallback |
| `agencyReference`, `promotionLabel` | the page's `In CRM: …` ID and the paid-placement badge (`Premium`) |
| `imageUrls` | the full-size gallery (`#newbGallery [data-src]`) on Realting's CDN, distinct, in page order |
| `features` | parameter tags that have no value |
| `attributes` | every location or parameter label without a typed field, such as `Ориентир`. A label repeated in a second block is keyed `{block}: {label}` |

Ingestion caps, enforced before persistence:

| Item | Cap |
|---|---|
| title | 500 characters |
| description | 24,000 characters |
| labels | 256 characters |
| price texts | 128 characters |
| images | 100 |
| price-history points | 100 |
| features | 100 |
| attributes | 60, each name ≤ 100 and value ≤ 500 characters |

## Live probe, 2026-11-27 19:00–19:03 UTC

Six requests with `Harvest/0.1`, three or more seconds apart. None was challenged.

| Request | Result |
|---|---|
| `robots.txt` | same as the earlier scan |
| `/tashkent` | "10 789 объектов найдено". 30 cards: 20 apartments, 8 houses, 1 cottage, 1 duplex, all `sale/…` |
| `/tashkent/property-to-rent` | "4 125 объектов найдено". 30 cards: 8 offices, 7 houses, 6 commercial, 5 apartments, 2 warehouses, 1 villa, 1 cottage |
| `/tashkent/property-to-rent?page=2` | 30 new cards, none repeated from page 1. Links to `?page=3` (next) and to the bare path (page 1) |
| `/property-to-rent/3974744` | breadcrumb and site-organization JSON-LD only, no property graph. Price in microdata, coordinates in the map script, no price history |
| `/property/4032963` | full JSON-LD graph: `Apartment`, `Product`, `Offer`, `RealEstateAgent`, `RealEstateListing` |

A sale page from the earlier scan (`/property/4046241`) carried a three-entry price history.

The pagination shows pages 1–3 and an ellipsis, not the last page number. At 30 cards a page, that is about 360 sale pages
and 138 rental pages. The reader stops on the first page without a next link.

## Limits

- No ad shows a posted date, so `PublishedAtUtc` stays null. Price-history dates are price changes, not publication.
- The site recomputes converted prices daily: `priceByCurrency` and the history's USD amounts move with the exchange
  rate. A re-read can therefore store a new capture without any change by the publisher.
- Rental pages have no property JSON-LD, so `schemaType` and `countryCode` stay null for rentals.
- Not read:
  - Uzbek pages (`/uz/…`)
  - short-term rentals, new-building projects and commercial-sale catalogs
  - phone numbers and e-mail, which the page encodes for client-side reveal
  - Telegram links
- Labels seen live: `Страна`, `Город`, `Район`, `Адрес`, `Метро`, `Цена за м²`, `Этаж`, `Количество комнат`,
  `Количество ванных`, `Общая площадь`, `Жилая площадь`, `Количество этажей`. `Количество спален`, `Год постройки`
  and valueless tags have not been seen on a page yet; until a page confirms them, any other label goes to `attributes`.
- Paging past the last page is unverified. A page without cards fails the read.
- Pacing for a 500-post sample: about 500 detail pages and 17 catalog pages at five seconds each, roughly 45 minutes.
  The run budget must allow at least 500 items. The marketplace profile default is 60 per run.
- The fixture tests use synthetic pages modeled on the live markup. Passing them does not establish live access.

## Registration

The marketplace declares `MarketplaceSite.Realting` (`realting_uz`, no check schedule), and the `listings` profile's
Realting searches use it. `marketplace setup --profile listings` declares the `realting.uz` source, as for HATA, with
its site's code-declared publisher; no API call creates a source, and `PUT api/post-sources/{id}` with `postPublisherId`
files it under another declared one. Every source names a publisher
([source catalog](../../../../development/source-catalog.md)).

## Reader notes

- Every field the ad shows in its JSON-LD, its location and parameter blocks, its header and its price history has a typed slot, null when the ad leaves it out; parameter labels without a typed slot stay in `attributes`.
- Sale pages carry a JSON-LD graph (`RealEstateListing`, the property node, `Offer`, the agent); rental pages observed 2026-11-27 carried none, so every field also has an on-page source: the header, the location and parameter blocks, the gallery, the publisher card, the price history and the page's view-item data.
- Both catalogs mix property kinds, so each section implies only its deal node (buying-and-selling or renting-and-leasing); the kind is read from the ad.
