# Source inventory

SCFD uses generic readers and named adapters. Each installation chooses which catalog entries to register and run.
Consumer clients can get the sources available to their collection through `GetAllSources`.
[Catalog states](development/source-catalog.md)

## Website readers

| Source | Coverage |
|---|---|
| Afisha.uz | Editorial events and articles. [Afisha reader](codebase/harvest.backend-services/sources/Afisha/afisha.md) |
| ANONS | Events index and event details. [ANONS reader](codebase/harvest.backend-services/sources/Anons/anons.md) |
| CAEx | Exhibition centre calendar. [CAEx reader](codebase/harvest.backend-services/sources/Caex/caex.md) |
| Craftfair and Hunarmand | Artisan fairs, exhibitions and publisher pages. [Craftfair reader](codebase/harvest.backend-services/sources/Craftfair/craftfair.md) |
| Uzexpocentre | Exhibition calendar and edition details. [Uzexpocentre reader](codebase/harvest.backend-services/sources/Uzexpocentre/uzexpocentre.md) |
| OLX | Marketplace listings, including Tashkent rentals. [OLX reader](codebase/harvest.backend-services/sources/Olx/olx.md) |
| BirBir | Marketplace listings and rental profiles. [BirBir reader](codebase/harvest.backend-services/sources/BirBir/birbir.md) |
| Domtut | Real estate listings. [Domtut reader](codebase/harvest.backend-services/sources/Domtut/domtut.md) |
| HATA | Long-term apartment rentals in Tashkent. [HATA reader](codebase/harvest.backend-services/sources/Hata/hata.md) |
| Joymee | Real estate listings in the Haven profile. [Joymee adapter](codebase/harvest.backend-services/sources/Joymee/JoymeeSourceAdapter.cs) |
| SalomUy | Tashkent resale apartments in the Listings profile. [SalomUy reader](codebase/harvest.backend-services/sources/SalomUy/salomuy.md) |

Generic readers cover examples such as Spot.uz RSS, Idem ICS and the Ichkari and Texworld sitemaps.
[Generic readers](codebase/harvest.backend-services/packages/Module/Readers/readers.md) · [Reviewed entry points](research/ocharo-source-registry.md)

## Telegram publishers

Reviewed public preview routes include `@uzbektourismofficial`, `@iteca`, `@artacademyuz`, `@aydatuda` and
`@proartworld`. The publisher registry also records reference and manual-review channels.
[Telegram reader](codebase/harvest.backend-services/sources/Telegram/telegram.md) · [Reviewed channels](research/ocharo-source-registry.md)

## Instagram publishers

Registry entries include Teplo Market (`@teplomarket_`), Teplo Fest (`@teplofest`), Teplo Store (`@teplostore_2022`),
Afisha (`@afishauzb`), Art Time (`@art_time_uz`), Human House (`@humanhousegallery`) and Ichkari (`@ichkari.tashkent`).
Collection depends on the installation's Meta connection and publisher eligibility.
[Instagram setup](deployment/instagram.md)

## Source catalogs

- Ocharo uses the [publisher registry](codebase/harvest.backend-services/sources/Module/Ocharo/ocharo-event-sources.json)
  for exact website, feed, Telegram and Instagram entries and their collection modes.
- Haven uses the [marketplace profile](codebase/harvest.backend-services/sources/Module/Marketplace/MarketplaceProfiles.cs)
  for rental collection and imports.
