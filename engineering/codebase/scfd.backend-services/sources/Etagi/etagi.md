# Etagi

The Etagi adapter reads two Russian-language catalogs on `tashkent.etagi.com`, the Tashkent office of the Etagi
agency: [Tashkent apartments for sale](https://tashkent.etagi.com/realty/) (section `apartments-sale`) and
[Tashkent apartments for rent](https://tashkent.etagi.com/realty_rent/) (section `apartments-rent`). Every ad is the
agency's own stock. It pages each catalog with `?page=N` and reads every ad at `/realty/{id}/` or
`/realty_rent/{id}/`. Requests follow the source's robots policy with at least five seconds between them. The reader
runs no page script. It parses the JSON in the page's `var data=` script (the server state the page hydrates from),
the breadcrumbs in `var afterSsrData=`, and the server-rendered blocks marked with `data-testid`.

- **Catalog page.** The page renders only 6 of its 30 cards as HTML, so the reader takes the ads from the state's
  list (`lists.flats` for sale, `lists.rents` for rent). It checks that `settings.url` is the catalog's path and
  that the list's `offset` is `(page - 1) × limit`. It keeps an item only when its `action_sl` is the catalog's deal
  (`sale` or `lease`) and its `class` is `flats`. It follows the next page while `page × limit` is below the
  filter's `count`.
- **Ad page.** The reader keeps an ad only if it passes three checks:
  - `object_id` and `pageData.objectId` are the ID in the URL;
  - `action_sl` matches the catalog the URL is under (`sale` on `/realty/`, `lease` on `/realty_rent/`) and `class`
    is `flats`;
  - `meta.city` is Tashkent. When the city is absent, `city_id` must be `1706`.
- **Keys.** `ExternalKey` is the numeric object ID (`object_id`, the ID in the URL). `OriginKey` is
  `tashkent.etagi.com:object:{id}`. The state's `_object_id` is a different, internal property record ID, kept as
  `propertyId`.
- **Publication time.** The page shows no publication date, only "Объявление изменено" (ad changed) with a date, and
  the state carries the matching `ad_updated_at`. `PublishedAtUtc` stays null. The envelope keeps the change date as
  `updatedAtText` and `updatedAtUtc`.

`MarketplaceSite.Etagi` (key `etagi_tashkent`, no check schedule) names the site, and the Listings profile searches both
catalogs; setup skips those searches while Etagi is not a registered site (`MarketplaceRegisteredSites`).

## Envelope `etagi.ad.v1` (parser `etagi-html@1`)

`EtagiSourceFields` serializes the envelope, and its JSON Schema is the source capability's `SourceFieldsSchema`.
A value the ad does not publish is null. Names in parentheses are the state's keys on `objects.flat`.

| Field | Source |
|---|---|
| `externalId`, `url`, `localeType` | object ID, canonical ad URL, `settings.lang` (`ru`) |
| `title`, `pageTitle`, `description`, `status` | the `object_title` block (else `title`), the page `title`, `notes`, `status` |
| `transactionType`, `realtyClass`, `objectType`, `objectTypeText`, `objectTypeId`, `ticketTypeId`, `propertyId` | `action_sl` (`sale` or `lease`), `class`, `type`, `type_text`, `object_type_id`, `ticket_type_id`, `_object_id` |
| `priceAmount`, `priceCurrencyType`, `pricePerSquareMetre`, `priceText`, `pricePeriodText`, `deposit` | `price`, `ui.activeCurrency.selected` (`UE`), `price_m2`, the shown price and its period (`мес.` on rent), `deposit` |
| `areaSquareMetres`, `totalAreaSquareMetres`, `kitchenAreaSquareMetres`, `ceilingHeightMetres` | `square`, `square_total`, `square_kitchen`, `additional_meta.ceiling_height` |
| `roomCount`, `floor`, `buildingFloors`, `buildingYear`, `deadlineYear`, `onDeadline` | `rooms`, `floor`, `floors`, `building_year`, `deadline_y`, `ondeadline` |
| `repairTypeId`, `repairText`, `wallId`, `wallsText` | `keep`, the "Ремонт" characteristic, `wall_id`, `meta.walls` |
| `isStudio`, `studioTypeId`, `isNewBuilding`, `euro` | `studio`, `studio_type`, `isNewBuilding`, `euro` (unlabeled on the page) |
| `isExclusive`, `isSellOff`, `debtTransfer`, `shareSale`, `hasInstallment`, `withStuff`, `onlineShowing` | the sale flags of the same names, and `online_showing` |
| `rentalPeriodId`, `shortPeriod`, `bedsCount`, `animalsAllowed`, `childrenAllowed`, `forStudents`, `withoutFurniture` | the rent fields of the same names |
| `utilitiesCost`, `utilitiesMeters`, `utilitiesHeating` | `komunal_cost`, `komunal_counts`, `komunal_heating`, flags the page does not label |
| `city`, `cityDistrict`, `district`, `street`, `house`, `newComplex`, `addressText` | `meta.*`, `house_num`, and the shown address line |
| `latitude`, `longitude`, `cityId`, `cityDistrictId`, `districtId`, `streetId`, `addressId`, `newHousesId` | `la`, `lo` and the location IDs |
| `metros`, `timeToMetroMinutes`, `metroDistanceMetres` | `metro_stations` (ID, name, distance), `time_to_metro`, `metro_distance` |
| `agentId`, `officeId`, `hasPhone` | `user_id`, `office_id`, whether the agent record carries a phone |
| `photoCount`, `hasVideos`, `imageUrls` | `media.photos`, `has_videos`, the photo URLs in `groupedObjectMedia` (else `main_photo`) |
| `updatedAtText`, `updatedAtUtc`, `breadcrumbs` | the shown change date, `ad_updated_at`, the breadcrumb titles |
| `attributes` | every characteristic and rental term by its Russian label, each non-null `additional_meta` value as `meta.{name}`, and any untyped ad property as `property.{name}` |

The capture also carries a schema.org `Product` node with an offer, a postal address and geo coordinates. The
offer's `priceCurrency` reads `UE` as `USD`: the site's conversion table gives у.е. a rate of 1 and UZS the dollar
rate. Each photo is a `Media` item. The page carries no view count or other metric, so the content projection is
the whole envelope.

## Live probe (2026-11-27, 19:11 to 19:13 UTC)

Six requests were made at least 3 seconds apart, as `Harvest/0.1`: `robots.txt`, sale page 1, rent page 1, sale
page 2, ad `14889707` (sale) and ad `14883549` (rent). Each returned 200 with no challenge.

- **Volume.** Sale showed "3 530 предложений" (`count` 3530), which is 118 pages of 30. Rent showed
  "74 предложения" (`count` 74), which is 3 pages of 30.
- **Paging.** The server-rendered page has no pager links. The state maps a `page` query parameter to the list
  offset. Sale page 2 returned `offset` 30, echoed `/realty/?page=2` in `settings.originalUrl`, and listed 30 ads,
  none of them on page 1.
- **`robots.txt`.** Unchanged from the 2026-11-27 scan. For `User-agent: *` it disallows `/backend/`, `/rest/`,
  `/msearcher_ajax.php`, `*/page-*/page-`, `/auth` and a few account paths. No rule covers `/realty/`,
  `/realty_rent/` or `?page=`; `page` appears only in a `Clean-param` hint.
- **Bot check.** Every page names a bot-check cookie (`altstats` in `_emetricsConfig`). It did not block any request.
- **What the 90 catalog items showed.** All were `class` `flats`, `type` `flat`, city Ташкент (`city_id` 1706) and
  not aggregator objects. Sale items were `action_sl` `sale` with `ticket_type_id` 1; rent items were `lease` with 3.
  Every price was in у.е.
- **The two ads.** On the saved pages the reader filled 68 of 83 fields on the sale ad and 67 on the rent ad; the
  rest were null because the ad has no such value (rent fields on a sale ad and the reverse). Neither description
  held a phone number, and both passed through unchanged.

## Limits

- The envelope leaves out the agent's name, phone, photo and rating. The stored page body still contains them. The
  description keeps the seller's text, with Uzbek phone numbers (`+998` numbers and spaced nine-digit numbers)
  replaced by `[phone]`. A name written into the description stays.
- `attributes` keys are the Russian labels. The English (`/en-us/`) and Uzbek (`/uz-uz/`) pages are not read.
- The server HTML of each probed ad held seven characteristic rows, and the sale ad also had a "Показать больше"
  (show more) button. Rows shown only after that button are not read from the HTML. The typed fields and `meta.*`
  entries come from the state.
- The ingestion caps match BirBir's: title 500 characters, description 24,000, labels 256, images 30, metros 10,
  breadcrumbs 10 and attributes 40 (names 100, values 500). The probed rent ad filled all 40 attributes. Its last
  three `property.*` entries (`crosslink_house_address_url`, `no_semantic_url`, `showLeasesNumber`) were dropped.
- The sale catalog orders new builds last. The probe saw no new-build item, so whether one links to
  `/realty/{id}/` and passes the ad gate is unverified. New-build complexes (`/zastr/`), houses and commercial
  property are not read.
- The reader cannot tell when an ad has disappeared. The probe did not see what the site returns past the last page,
  and it fetched neither rent page 2 nor any last page.
- The reader passes its fixture tests, and it parsed the five saved live pages (three catalogs, two ads) as
  expected. Neither shows that a scheduled live collection works.

## Reader notes

- The reader leaves out ad properties that duplicate a typed one: `_ticket_id` (is `object_id`), `address` (is `address_id`), the `metro_*` scalars (repeat the first station) and `main_photo` (one of the photos).
- `additional_meta` entries already typed, or repeating a typed flag as yes/no, are not repeated in `meta.*`.
