# Uybor

The Uybor adapter reads two catalogs from Uybor's public listing API on `api.uybor.uz`:
[Tashkent apartments for rent](https://api.uybor.uz/api/v1/listings?operationType__eq=rent&category__eq=7&region__eq=13&limit=20&page=1)
(section `apartments-rent`) and
[Tashkent apartments for sale](https://api.uybor.uz/api/v1/listings?operationType__eq=sale&category__eq=7&region__eq=13&limit=20&page=1)
(section `apartments-sale`). Region `13` is Tashkent city and category `7` is apartments. The site's own catalog at
`uybor.uz/listings` renders in the browser from this API, so its HTML holds no ads. Requests are identified and at
least three seconds apart, as for Joymee.

- **One step.** Each catalog item already carries the whole listing, photos included. The API's single-listing
  response (`/api/v1/listings/{id}`) has the same fields without `media`. So the catalog page is both the enumeration
  and the capture: every item becomes a capture, and the plan has no detail step.
- **Paging.** The response is `{"total": N, "results": [...]}` with no next link. The reader requests
  `limit=20&page=N`, starting at page 1, and follows `page + 1` while `page × 20 < total` and the page is not empty.
  The default order is by `upAt` (last raised), newest first.
- **Gate.** The reader accepts only the two catalog URLs: exactly these five parameters, with `limit=20` and a page
  of 1 or more. It keeps an item only if its `regionId` is 13, its `categoryId` is 7 and its `operationType` matches
  the catalog's. Duplicate IDs on a page are read once.
- **Keys.** `ExternalKey` is the listing ID. `Url` is the public ad page `https://uybor.uz/listings/{id}`. `OriginKey` is
  `uybor.uz:ad:{id}`. `PublishedAtUtc` is `createdAt`.

Register `api.uybor.uz` as a site source with its group first, the same way as Joymee. `MarketplaceSite.Uybor` (key
`uybor_uz`, no check schedule) is ready for a profile search, but no profile uses it yet.

## Route: API catalog vs. ad page

The developer's call (2026-11-28) was "whichever gives us full post info". The probe compared the API's
single-listing response, a catalog item, and the `__NEXT_DATA__` of the same listing's ad page (`1325961`).

| Field | API listing | API catalog item | Ad page `__NEXT_DATA__` |
|---|---|---|---|
| rooms, area, floor, floors (`room`, `square`, `floor`, `floorTotal`) | yes | yes | yes |
| repair, wall material (`repair`, `foundation`) | code | code | code (the page shows a label) |
| price, currency, period, both conversions, som equivalent | yes | yes | yes |
| address line, coordinates | yes | yes | yes |
| region, district, street, zone, metro, category | IDs only | IDs only | objects with ru, uz and en names |
| photos (`media`) | no | yes | yes |
| seller type | no | no | `user.role` (`private` seen) |
| seller name | no | no | `user.firstName`, `lastName`, `displayName` |
| amenities (`facilities`) | no | no | yes (15 on the probed ad) |
| dates: created, updated, raised, expiry and promotion expiries | yes | yes | yes |
| description, moderation, promotion flags, counters | yes | yes | yes |
| phone number | no | no | no |

The ad page carries the most: place names, the seller type and amenities. The reader still uses the API catalog,
because the engine cannot reach the ad pages from it. `GenericStepBroker` follows a discovered URL only on the host
of the page that found it, so an API catalog cannot hand `uybor.uz` ad pages to a detail step. `uybor.uz` has no
index of its own ads either (see the sitemap probe below): its only sitemap lists 21 landing pages and no ad, and a
landing page renders its ads in the browser from the API. Reading the ad pages needs a cross-host follow-up in
`packages/Module`. The catalog item is the richest route that runs today, and it keeps every field the API sends.

### Sitemap probe (2026-11-27, 19:32 UTC)

Three requests at least 2 seconds apart, as `Harvest/0.1`, with no challenge:

| # | Request | Result |
|---|---|---|
| 1 | `uybor.uz/robots.txt` | 200. Unchanged: disallows only `/admin/`, `/cgi-bin/` and `/tmp/`, and names only `sitemap.xml`. |
| 2 | `uybor.uz/sitemap.xml` | 200, a static `urlset` (last modified 2026-05-19) of 21 landing pages such as `/arenda-kvartir-tashkent` and `/2-komnatnaya-prodaja-vtorichka-tashkent`, each `lastmod` 2023-05-15. No `sitemapindex`, no child sitemap, no `/listings/{id}` URL. |
| 3 | `uybor.uz/arenda-kvartir-tashkent` | 200, a Next.js page (`/[slug]`) whose `pageProps` hold only `seo` text and `listingSearchParams` (`category__eq`, `operationType__eq`). No ad link and no ad data in the HTML. |

## Envelope `uybor.ad.v1` (parser `uybor-api@1`)

`UyborSourceFields` serializes the envelope, and its JSON Schema is the source capability's `SourceFieldsSchema`.
Field names follow the API's own. Provider codes are kept as sent. A value the item does not publish is null.

| Field | Source |
|---|---|
| `externalId`, `url` | `id`, the public ad page |
| `operationType`, `categoryId`, `subCategoryId` | as sent (`rent` or `sale`, `7`, null seen) |
| `description` | the seller's text |
| `price`, `priceCurrency`, `priceType`, `isPriceAuction`, `pricePeriodUnit` | as sent (`usd` and `uzs`, `all`, `month` or null on a sale) |
| `priceEquivalent`, `prices` | the som equivalent (sent as a decimal string) and the `usd` and `uzs` conversions |
| `address`, `countryId`, `regionId`, `cityId`, `districtId`, `streetId`, `zoneId`, `metroId`, `residentialComplexId` | the address line and place IDs |
| `room`, `lat`, `lng`, `square`, `floor`, `floorTotal`, `isNewBuilding`, `repair`, `foundation` | as sent (`room` is a code such as `studio`, `2` or `6+`) |
| `userId` | the publisher's account ID; the API names no person |
| `moderationStatus`, `isActive`, `isVip`, `isPremium`, `isUrgently` | status and promotion flags |
| `createdAt`, `updatedAt`, `upAt`, `expiredAt`, `urgentlyExpiredAt`, `verifiedExpiredAt`, `premiumExpiredAt`, `vipExpiredAt` | the source timestamps, in UTC |
| `views`, `clicks`, `favorites` | counters at capture time |
| `media`, `imageUrls` | each photo's `id`, `fileName` and `url`, and the photo URLs; only `https` URLs on `uybor.uz` or its subdomains, without duplicates |
| `attributes` | any item property this version does not type, as `property.{name}`; an object or array is kept as its JSON text |

The envelope leaves out `isFavorite`, which is viewer state. The capture also carries a schema.org `Product` node with
an offer (lease or sale), a postal address and geo coordinates. The API has no title, so the `Product` name is the
first line of the description. Each photo is a `Media` item. The content projection is the envelope without the three
counters, so a change in counts alone does not create a new capture.

## Live probe (2026-11-27, 19:12 UTC)

Six requests were made at least 3 seconds apart, as `Harvest/0.1`, with no challenge:

| # | Request | Result |
|---|---|---|
| 1 | `uybor.uz/robots.txt` | 200. `User-agent: *` disallows only `/admin/`, `/cgi-bin/` and `/tmp/`. Names `sitemap.xml`. |
| 2 | `api.uybor.uz/robots.txt` | 404, so the API host sets no rule. |
| 3 | rent catalog, page 1 | 200, JSON. `total` 10,102, 20 items, all region 13. |
| 4 | sale catalog, page 1 | 200, JSON. `total` 1,873, 20 items, all region 13, `pricePeriodUnit` null. |
| 5 | `api.uybor.uz/api/v1/listings/1325961` | 200, JSON. The same fields as the catalog item, without `media`. |
| 6 | `uybor.uz/listings/1325961` | 200, HTML with `__NEXT_DATA__` (`props.pageProps.listing`). |

- **Volume.** Tashkent has 10,102 apartments for rent and 1,873 for sale: 506 and 94 pages of 20. The site-wide rent
  count was 10,519 in the earlier scan the same day. A 500-ad sample takes 25 catalog requests.
- **Page 1 is the first page.** IDs are assigned site-wide in sequence. Rent item 1325961 and sale item 1325960
  were the newest on their pages, and 1325961 also led the site-wide rent catalog in the scan about 50 minutes
  earlier. So no newer page 0 exists.
- **What the 40 catalog items showed.** Every price was in `usd`. Rent periods were `month`. Repair codes seen were
  `evro`, `sredniy`, `kapital`, `chernovaya` and `custom`. Room codes were `studio`, `1` to `5` and `6+`. One sale
  item was VIP. `subCategoryId` was null throughout. Every photo was on `api.uybor.uz`.
- **reCAPTCHA.** The ad page loads Google's reCAPTCHA Enterprise script with its badge hidden. The probe's text match
  flagged it, but the page was a normal 200 with its data, not a challenge.

## Limits

- The envelope lacks the place names, seller type and amenities that the ad page carries (see the route table). No
  `uybor.uz` page lists ad URLs, so they need a cross-host follow-up from the API catalog.
- The order is by `upAt`, so an ad raised during a crawl can move to an earlier page. It can then be read twice or
  pushed past the crawl. The reader dedupes only within a page; the engine dedupes by `ExternalKey`.
- Only `limit=20` was verified. Larger pages might be capped without notice, so the reader accepts no other size.
- Daily rent is not filtered out: a rent item keeps whatever `pricePeriodUnit` it sends (`month` was the only one seen).
- The reader has no check step and cannot tell when an ad has disappeared. The probe did not read past the last page.
- The probe read only page 1 of each catalog. Page 2 and the last page were not fetched.
- The reader passes its fixture tests, but the fixtures do not show that live collection works.

## Reader notes

- Each catalog implies the tags `listing` and `real-estate/apartments`, as Realt24's do, so a post it supplies is tagged in code, not by a model.
- Each catalog item carries the whole listing, photos included, while the single-listing response leaves the photos out, so the catalog page is both the enumeration and the capture.
- The scope gate: the catalog filter is on the request, and each item must still say Tashkent city, apartments and the catalog's own operation.
- Each capture's URL is the one a visitor opens on `uybor.uz`.
