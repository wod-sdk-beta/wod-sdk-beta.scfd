# Realt24

The Realt24 adapter reads two Uzbek-language catalogs on `realt24.uz`:
[Tashkent apartments for rent](https://realt24.uz/toshkent/ijaraga-olmoq/kvartiralar/) (section `apartments-rent`)
and [Tashkent apartments for sale](https://realt24.uz/toshkent/sotib-olmoq/kvartiralar/) (section `apartments-sale`).
It pages each catalog with `?page=N` and reads every ad at `/listing/{id}/`. Requests follow the source's robots
policy with at least five seconds between them. The reader runs no page script. It parses the JSON in the page's
`__NEXT_DATA__` script, which holds the site's dehydrated API results.

- **Catalog page.** The reader takes the ads from the catalog's own `/properties` result. The page carries a second
  result, the site-wide newest ads, which the reader skips. It checks that the result is for Tashkent
  (`tashkentcity`), the section's transaction (`rent` or `sale`) and the requested page. It follows the next page only
  while the result's `meta.hasNext` is true.
- **Ad page.** The reader keeps an ad only if it passes three checks:
  - the transaction is `rent` or `sale` (daily rent is skipped);
  - the subcategory is `flatrent`, `secondaryflatsale` or `newbuildingflatsale`;
  - the first breadcrumb is under `/toshkent/`. When the page has no breadcrumbs, the first part of the full address
    must name Tashkent instead.
- **Keys.** `ExternalKey` is the numeric ad ID. `OriginKey` is `realt24.uz:ad:{id}`.
- **Publication time.** `PublishedAtUtc` comes from `publishedAt`, or from `createdAt` when `publishedAt` is absent.
  The page shows a "qo'shildi" (added) date, kept as `postedAtText`. On both probed ads, that date agreed with both
  `publishedAt` and `createdAt` in Tashkent time, so the page does not show which one it uses.

`MarketplaceSite.Realt24` (key `realt24_uz`, no check schedule) names the site, and the Listings profile searches both
catalogs; setup skips those searches while Realt24 is not a registered site (`MarketplaceRegisteredSites`).

## Envelope `realt24.ad.v1` (parser `realt24-next@1`)

`Realt24SourceFields` serializes the envelope, and its JSON Schema is the source capability's `SourceFieldsSchema`.
A value the ad does not publish is null.

| Field | Source |
|---|---|
| `externalId`, `url`, `localeType` | ad ID, canonical `/listing/{id}/`, page locale (`uz` or `ru`) |
| `title`, `secondaryTitle`, `description`, `status` | `name`, `secondaryName`, `description`, `statusKey` |
| `transactionType`, `categoryKey`, `subCategoryKey`, `subCategoryName` | `categoryType.key`, `category.key`, `subCategory` |
| `priceAmount`, `currencyType` | price in the seller's currency (`USD`, `UZS`, `EUR` or `RUB`) |
| `prices`, `pricesPerUnit`, `priceUnit` | `price` and `priceByUnit` in every currency the site converts to, and `unit` (the site's `empty` placeholder is stored as null) |
| `isCommissioned` | the source flag, whose meaning the source does not label |
| `areaSquareMetres`, `roomCount`, `floor`, `buildingFloors`, `ceilingHeightMetres` | characteristics 1, 8, 17, 19 and 20, matched by ID rather than by label |
| `city`, `district`, `street`, `house`, `addressText` | parts of `address.fullAddress`, plus `address.area` and `address.house` |
| `locationRouteKey`, `locationTypeKey`, `latitude`, `longitude`, `metros` | `address` route keys, `geoLocation`, and nearby stations with their distances |
| `sellerId`, `sellerRole`, `sellerRoleName`, `sellerName` | `propertyUser` ID, role (`owner`, `broker` or `realestateagency` seen) and public display name |
| `hasPhone` | whether the ad publishes a phone number |
| `videoUrl`, `viewCount`, `tariffKey` | `videoLink`, views, promotion tariff (`premium` seen) |
| `postedAtText`, `publishedAtUtc`, `createdAtUtc`, `updatedAtUtc` | the displayed date and the three source timestamps |
| `imageUrls`, `layoutImageUrls` | original photo and floor-plan URLs, without duplicates |
| `attributes` | every characteristic label and value, plus any untyped scalar ad property as `property.{name}` |

The capture also carries a schema.org `Product` node with an offer, a postal address and geo coordinates. Each photo
is a `Media` item. The content projection is the envelope without `viewCount`, so a change in views alone does not
create a new capture.

## Live probe (2026-11-27, 19:00 UTC)

Six requests were made 3 seconds apart, as `Harvest/0.1`: `robots.txt`, rent page 1, sale page 1, rent page 2, ad
`25682` (rent) and ad `25677` (sale). Each returned 200 with no challenge.

- **Volume.** Rent had 638 ads on 43 pages of 15. Sale had 504 ads on 34 pages of 15.
- **Paging.** The page links point to `?page=2`, `?page=3`, `?page=4` and the last page. The catalog's `meta` reports
  `currentPage`, `totalPages`, `hasNext` and `hasPrevious`.
- **`robots.txt`.** For `User-agent: *` it allows `/listing` and `/*?page=*$`, and disallows `/*?*` and `/search`.
  Under longest-match rules, `?page=N` is allowed and every other query is not.
- **What the 45 catalog ads showed.** Every full address started with `Toshkent`, and every price was in USD.
  Sale page 1 held only `secondaryflatsale` ads. One ad was `premium`.

## Limits

- The envelope leaves out the phone number and the seller's avatar; the stored page body still contains them. It also
  leaves out viewer state (`isFavorite`, `isHidden`).
- `attributes` keys are the Uzbek labels. A Russian page (`/ru/listing/{id}/`) would use different labels and is not
  read.
- The ad gate accepts `newbuildingflatsale`, which the sale catalog includes, but none of the probed ads were new
  builds, so its page shape is unverified.
- The ingestion caps match BirBir's: title 500 characters, description 24,000, labels 256, images 30 per list,
  metros 10 and attributes 40 (names 100, values 500).
- The reader cannot tell when an ad has disappeared. The probe did not see what the site returns past the last page.
- The probe read page 2 of the rent catalog only. The sale catalog's page 2 and its last page were not fetched.
- The reader passes its fixture tests, but the fixtures do not show that live collection works.
