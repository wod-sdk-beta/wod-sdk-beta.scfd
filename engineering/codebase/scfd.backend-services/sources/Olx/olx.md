# Scfd.Sources.Olx

OLX Uzbekistan reader and collection broker of the Sources family (`engineering/development/sources-family.md`), with no
SCFD type. A reader only parses; a broker does I/O only through `IPageFetcher`, `IFetchHostGate` or a collector, never
through its own HttpClient. `ICaptureReader` parses fetched HTML and `ILinkAvailabilityReader` supplies source-aware
checks over what was fetched; SCFD fetches through its paced, robots-aware fetcher. `OlxSourceCollectionBroker` reads a
catalog page or one ad on demand through the static page collector and saves nothing. The SCFD adapter over the reader:
[olx-adapter.md](../OlxAdapter/olx-adapter.md).

Supports public Russian/Uzbek category and search URLs, saved query filters, forward pagination, stable ad IDs,
description, seller, source attributes, explicit prices/currency, publication time, photos and native field snapshots.
Locale and slug changes preserve the ad ID. Original fields use `olx.ad.v1`, independently of `wod.post.v1` mappings.
A shown price in conventional units (`у.е.`, `y.e.`) reads as USD through `SourceCurrencies`, the shared currency map.

Unknown layouts, login/challenge pages and unrelated redirects do not establish deletion. Explicit unavailable-ad
markers and direct 404/410 responses feed the engine's existing disappearance policy. Incomplete search results
never establish that an ad was removed. No account, contact-reveal endpoint or phone API is used. The reader is also the
source's `IChallengeDetector`, joined to the fetch's chain by `AddScfdWebBroker`: an `olx.uz` page whose title or form is
OLX's access challenge pauses the host as a challenge, a 200 included.

The only phones an OLX post carries are those the seller published: in the seller's display name, the title, the text, the
listing attributes or a `tel:` link. The extraction rule (`e164-and-email@3`, `packages/Module/Extraction/extraction.md`)
normalises them to E.164 into the post's `contacts` as plain text; the reader adds nothing for it and reveals nothing.

A capture's photos are `*.olxcdn.com` URLs; the reader itself fetches no image.

Its categories are declared in C# as two enums whose members carry their data as attributes: `OlxExternalCategoryType` names
OLX.uz's 917 categories by our English path (`RealEstateApartmentsSale`), its summaries holding OLX's Russian labels and
each member's `[EnumRoute]` its canonical route (`/nedvizhimost/kvartiry/prodazha/`), the only place OLX's own codes sit, and the enum's own `[EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]` the format every route follows; and
`OlxInternalCategoryType` the 83 internal ones, in two levels (a top category and its leaves; the deal is part of the leaf: `RealEstateApartmentsRental`; `Giveaways` and `Barter` are childless tops that carry their externals themselves), each member's
`[EnumDisplayName]` its English name, `[Parent]` its parent and each leaf's `[MapsFrom]` the external members it covers, each with its whole
route subtree; a parent gets everything its descendants map. The kernel enum readers give the lookups. An OLX change is a
hand edit of the enums, matched by route (`engineering/research/olx-category-registry.md` records the 2026-11-29 read that
seeded them); `OlxCategoryConformanceTests` inherits the ECA test kit's `ContentSourceCategoryConformance`, which fails on a broken declaration.

## Fields an ad always carries

A detail ad that misses one is a failed parse (`ICaptureReader.MissingFields`). The engine writes no capture revision
and the run records the failure; the collection broker fails the read as `UnexpectedContent`. Both call
`ReadWithRequiredFieldsAsync` (`sources/Collection`); an availability check still reads such a page.

OLX names `images` and `price` only in the categories below, each one a captured ad proves. The deepest category of the
tree that the ad's path names decides: a city, region, `/oz/` or `/ru/` segment changes nothing, and a child category
such as `kvartiry_arenda` or `komnaty_arenda` stays unchecked. Other categories name none, since job, giveaway and
unmeasured ads may publish neither.

Where a page links several categories, the ad's path is the one naming the deepest tree category, however many city or
district segments another carries; between two paths to one depth, the longer one is published. A path is looked up whole,
then by each parent, since OLX often appends the city or region as one more segment.

Measured 2026-12-05.

| Category path | Evidence |
|---|---|
| `/nedvizhimost/kvartiry/arenda-dolgosrochnaya` | 10 of 10 earlier SCFD captures of long-term rentals carried photos and a price; 931 of 931 archived OLX housing rows carried a price (`engineering/research/housing-listing-analysis-2026-11/`) |
