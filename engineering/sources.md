# Source inventory

SCFD uses generic readers and named adapters. Each installation chooses which catalog entries to register and run.
Consumer clients can get the sources available to their collection through `ListAvailableContentSourcesAsync`.
[Catalog states](development/source-catalog.md)
The deployed host registers only Afisha and OLX; no other reader listed here, Instagram's included, runs there
([source readers](architecture/package-registry.md#source-readers)).

## Website readers

| Source | Coverage |
|---|---|
| Afisha.uz | Editorial events and articles. [Afisha reader](codebase/scfd.backend-services/sources/Afisha/afisha.md) |
| ANONS | Events index and event details. [ANONS reader](codebase/scfd.backend-services/sources/Anons/anons.md) |
| CAEx | Exhibition centre calendar. [CAEx reader](codebase/scfd.backend-services/sources/Caex/caex.md) |
| Craftfair and Hunarmand | Artisan fairs, exhibitions and publisher pages. [Craftfair reader](codebase/scfd.backend-services/sources/Craftfair/craftfair.md) |
| Uzexpocentre | Exhibition calendar and edition details. [Uzexpocentre reader](codebase/scfd.backend-services/sources/Uzexpocentre/uzexpocentre.md) |
| OLX | Marketplace listings, including Tashkent rentals. [OLX reader](codebase/scfd.backend-services/sources/Olx/olx.md) |
| BirBir | Marketplace listings and rental profiles. [BirBir reader](codebase/scfd.backend-services/sources/BirBir/birbir.md) |
| Domtut | Real estate listings. [Domtut reader](codebase/scfd.backend-services/sources/Domtut/domtut.md) |
| HATA | Long-term apartment rentals in Tashkent. [HATA reader](codebase/scfd.backend-services/sources/Hata/hata.md) |
| Joymee | Tashkent long-term apartment rentals from the public listing API. [Joymee reader](codebase/scfd.backend-services/sources/Joymee/joymee.md) |
| Etagi | Tashkent apartments for sale and rent, the agency's own stock. [Etagi reader](codebase/scfd.backend-services/sources/Etagi/etagi.md) |
| Immo | Tashkent apartments for sale and new-build complexes. [Immo reader](codebase/scfd.backend-services/sources/Immo/immo.md) |
| Realt24 | Tashkent apartments for rent and sale. [Realt24 reader](codebase/scfd.backend-services/sources/Realt24/realt24.md) |
| Realting | Tashkent residential sales and long-term rentals. [Realting reader](codebase/scfd.backend-services/sources/Realting/realting.md) |
| SalomUy | Tashkent resale apartments in the Listings profile. [SalomUy reader](codebase/scfd.backend-services/sources/SalomUy/salomuy.md) |
| Uybor | Tashkent apartments for rent and sale from the public listing API. [Uybor reader](codebase/scfd.backend-services/sources/Uybor/uybor.md) |

A host binds the generic readers to the read methods it leaves to them; the deployed one binds none. They cover examples such as Spot.uz RSS, Idem ICS and the Ichkari and Texworld sitemaps.
[Generic readers](codebase/scfd.backend-services/packages/Module/Readers/readers.md) · [Reviewed entry points](research/ocharo-source-registry.md)

## Telegram publishers

Reviewed public preview routes include `@uzbektourismofficial`, `@iteca`, `@artacademyuz`, `@aydatuda` and
`@proartworld`. The publisher registry also records reference and manual-review channels.
[Telegram reader](codebase/scfd.backend-services/sources/Telegram/telegram.md) · [Reviewed channels](research/ocharo-source-registry.md)

## Instagram publishers

Registry entries include Teplo Market (`@teplomarket_`), Teplo Fest (`@teplofest`), Teplo Store (`@teplostore_2022`),
Afisha (`@afishauzb`), Art Time (`@art_time_uz`), Human House (`@humanhousegallery`) and Ichkari (`@ichkari.tashkent`).
Collection depends on the installation's Meta connection and publisher eligibility.
[Instagram setup](deployment/instagram.md)

## Source catalogs

- Ocharo uses the [publisher registry](codebase/scfd.backend-services/sources/Module/Ocharo/ocharo-event-sources.json)
  for exact website, feed, Telegram and Instagram entries and their collection modes.
- Haven uses the [marketplace profile](codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProfiles.cs)
  for rental collection; setup provisions its OLX searches only.

## Startup sync

Only the startup sync writes publishers, sources and categories, through range upserts, and the pipelines the adapters'
plans declare, in one transaction. A host
syncs exactly the packages it loads. The [package lead doc](codebase/scfd.backend-services/packages/Module/ContentPackages/content-packages.md)
holds the steps and counts. The host runs them after the store migration and verification:

1. Check the loaded packages, their pipeline plans and the [reader bindings](codebase/scfd.backend-services/packages/Module/Engine/engine.md#reader-binding)
   as one set; a broken rule stops the sync before Files or any SQL.
2. Upload or reuse each publisher's logo in Files, outside the transaction.
3. Begin the transaction and take the sync's own lock, then upsert publishers, sources and categories in that order.
4. Seed default settings for each inserted source and check that every accepted source has a settings row. Model
   processing starts at `Scfd:ContentSources:DefaultModelProcessingMode`, and at `off` for an import source (`/import`),
   which marketplace setup refuses otherwise. A stored row keeps its mode.
5. Write the declared [pipeline plans](codebase/scfd.backend-services/packages/Module/ContentPackages/content-packages.md#pipeline-plans):
   new targets start with their schedules off, and every value or switch an operator set stays.
6. Commit, then publish the accepted source ids as the host's eligible set.
7. Reconcile the catalog and the source sections, then seed the pipeline stages, over the accepted sources only.

- An absent package writes nothing. A registry the host does not load stays as stored and readable: rows, posts,
  history, timestamps, settings and switches. Its sources are not accepted, so this host runs no pipeline for them
  and a setup verb naming one answers `Conflict` naming the key. The registry's return reuses its ids and settings.
- A host with no package syncs nothing and runs no pipeline. The eligible set starts empty and a failed sync leaves the
  previous one; the planner, the scheduler and the work claimer read only that set, so a host collects only for the sources
  its last sync accepted.
- Setup verbs look sources up by key among the accepted ones and never write one. `ocharo setup`, `marketplace setup`,
  `pipelines run` and `sources catalog on <key>` run the sync first (`ContentPackageSyncVerbExtensions.TrySyncContentPackagesAsync`),
  after their arguments parse; on a failure they write one line with the error type and stop before provisioning, starting a
  run or switching an entry on. Every other command of these verbs and a bad command line never sync.
- Logos go to Files before the transaction. A lookup outage or a failed upload stops the sync before any write; only a
  file Files reports as missing or cannot serve is uploaded again.
- A broken composition rule, a changed publisher, platform or URL on a stored source, a parent the store does not hold, a
  name or address another key holds, a stored source without settings, or a deferred route conflict at the commit fails the whole
  sync. It rolls back and the serving host does not start: startup throws before the catalog and pipeline steps.
- Events: `2102` `Information` reports the insert and update counts of each vector, pipeline targets included. `2103` `Error` reports a failed
  sync with the `Phase` (the failed stage), the source and publisher key when known, the `ErrorType` and at most ten
  failures as position, kind, type and field codes; it carries no error text and no value. `2104` `Error` reports a commit
  whose acknowledgement was lost; reconcile the stored rows by key before the next start. `2105` `Error` reports any
  other sync that threw, by the exception's type and never its message. `2106` `Warning` counts the stored pipeline
  targets no loaded plan declares and names at most ten; each keeps running under its switch until an operator turns it off. `2101`, the
  repositories' per-range `Debug` summary, shares the `2100` range.
  Every area's range is in [the allocation table](engineering.md#event-ids).

## Planned Haven additions

| Source | Scope | Next step |
|---|---|---|
| Realt24 and HATA | Long-term apartments in Tashkent | Evaluate the existing Listings readers in Haven. Measure fresh, unique listings against OLX and Joymee. |
| Urbo | Long-term apartments in Tashkent | Evaluate its licensed partner API or export. [Data access](https://urbo.uz/data-use) |
| Airbnb | Stays in Tashkent | [Categories and filters](#airbnb-categories-for-haven) |

### Airbnb categories for Haven

Use **property category** for Haven's Airbnb category selection. Keep destination, place type and stay length as
independent selections.

#### Host property picker

The host listing setup showed 30 property options on 2026-12-08.

House, Apartment, Barn, Bed & breakfast, Boat, Cabin, Camper/RV, Casa particular, Castle, Cave, Container,
Cycladic home, Dammuso, Dome, Earth home, Farm, Guesthouse, Hotel, Houseboat, Minsu, Riad, Ryokan,
Shepherd’s hut, Tent, Tiny home, Tower, Treehouse, Trullo, Windmill, Yurt.

These options describe the property at listing setup. Verify which types surface in Tashkent separately.
[Airbnb host guide](https://www.airbnb.com/resources/hosting-homes/a/is-my-place-right-for-airbnb-4)

#### Tashkent search and browse

The Tashkent Homes search showed four **Property type** choices on 2026-12-08. They were House, Apartment,
Guesthouse and Hotel. The separate **Type of place** filter offered Any type, Room and Entire home. Other filter
groups covered price, rooms and beds, amenities, booking options, standout stays, accessibility and host language.
[Tashkent Homes search](https://www.airbnb.com/s/Tashkent--Uzbekistan/homes?place_id=ChIJk1BMkb-KrjgRVNMnB0d5NC0)

The **Other types of stays** section links these collections by destination.

| Destination | Property collections | Themed collections |
|---|---|---|
| [Tashkent city](https://www.airbnb.com/tashkent-uzbekistan/stays) | Apartments, condos, serviced apartments, houses, guesthouses, hostels, hotel rooms | Breakfast, family-friendly, hot tub, pet-friendly, pools, waterfront |
| [Tashkent Region](https://www.airbnb.com/tashkent-region-uzbekistan/stays) | City categories plus villas | City themes plus beach access, lake access and ski-in/ski-out |
| [Tashkent District](https://www.airbnb.com/tashkent-district-uzbekistan/stays) | Condos, guesthouses, hotel rooms | Family-friendly, hot tub, pet-friendly, pools |

The district also has an Apartments page. Monthly stays are available across property types and begin at 28 nights.
[District apartments](https://www.airbnb.com/tashkent-district-uzbekistan/stays/apartments) · [City monthly stays](https://www.airbnb.com/tashkent-uzbekistan/stays/monthly) · [Monthly search](https://www.airbnb.com/help/article/3511)

Listings that Airbnb labels Tashkent also identify lofts, townhouses, villas, boutique hotels and aparthotels.
The full set of detailed listing types present in Tashkent remains unverified.
[Loft](https://www.airbnb.com/rooms/46849455) · [Townhouse](https://www.airbnb.com/rooms/1607221368832300700) · [Villa](https://www.airbnb.com/rooms/1614632753287777764) · [Boutique hotel](https://www.airbnb.com/rooms/28250667) · [Aparthotel](https://www.airbnb.com/rooms/1381458103859290837)

Apartments, condos and serviced apartments can be separate external selections mapped to the internal
`real-estate/apartments` category. The serviced apartments collection can include rooms, so an entire-unit
selection needs a place-type check.
[Serviced apartments](https://www.airbnb.com/tashkent-uzbekistan/stays/serviced-apartments) · [SCFD category conventions](development/source-categories.md)
