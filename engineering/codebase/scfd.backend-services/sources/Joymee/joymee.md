# Joymee

The Joymee adapter reads one catalog from Joymee's public listing API on `api.joymee.uz`:
[Tashkent apartments, long-term rent](https://api.joymee.uz/api/v1/announcement/?deal_type=2&property_type=1&region=59&ordering=newest&page=1&perPagePlain=5)
(section `apartments-rent`, newest first). The section implies the tags `listing` and `real-estate/apartments`, so a
post it supplies is tagged in code, not by a model. Requests are identified and at least three seconds apart.

- **Two steps.** `enumerate` reads a catalog page and `detail` reads each listing's JSON at
  `/api/v1/announcement/{id}/`; Capture, Post Preview Capture and Sweep all run both.
- **Paging.** The reader follows the page's `next` link only when it is on `api.joymee.uz` and names page + 1.
- **Gate.** Only `https://api.joymee.uz` without user info or fragment. A catalog URL must carry exactly the five
  filters above (`deal_type=2`, `property_type=1`, `region=59`, `ordering=newest`, `perPagePlain=5`) and a page of 1 or
  more; a listing URL has no query. A redirect to another listing or page is refused. A listing is captured only when
  it is active (`status` 1), a long-term rent (`deal_type` 2), an apartment (`property_type` 1) in Tashkent (region
  59); any other listing yields no capture.
- **Keys.** `ExternalKey` is the listing ID. `Url` is the public ad page `https://joymee.uz/announcements/{id}`.
  `OriginKey` is `joymee.uz:ad:{id}`. `PublishedAtUtc` is `ads_at`.

## Envelope `joymee.ad.v1` (parser `joymee-json@2`)

`JoymeeSourceFields` serializes the envelope, and its JSON Schema is the source capability's `SourceFieldsSchema`:
title, description, price text, posting time, seller name, city, district, address line, advertiser type, whether
the publisher is verified, previous price, category, deal and property type, the apartment detail (type, area,
floor, floors, repair, rooms), pricing (currency, price and range), coordinates, the attribute lines and the photos.
The capture also carries a schema.org `Product` node with an offer. `JoymeeSourceAdapter.ListingFields` maps the
envelope for listing work.

## Limits

- Photos are kept only from `https://cdn.joymeemedia.uz`; others are dropped.
- The currency is read from the provider's code (1 UZS, 2 USD); any other code leaves it empty.
- The reader has no check step, so it cannot tell when an ad has disappeared.
- `tests/ScfdAdapters.Tests.Unit` covers the reader against fixtures (`Sources/Joymee`); they do not show that live
  collection works.

The `joymee-apartments-rent` search of the Haven and Listings profiles names it
(`sources/Module/Marketplace/MarketplaceProfiles.cs`); setup skips it while Joymee is not a registered site
(`MarketplaceRegisteredSites`).

## Reader notes

- `advertiserType` 1 reads `owner`, 2 reads `agent`, else `unknown`; a badge among the attributes is never read.
