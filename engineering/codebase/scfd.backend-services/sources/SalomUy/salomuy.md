# SalomUy

SCFD reads the [public Tashkent resale apartment catalog](https://ikkilamchi.salomuy.uz/ru/tashkent/prodazha/kvartira)
from the SalomUy marketplace entry. The saved search key in the Listings profile is `salomuy-apartments-sale`.
Catalog discovery uses the published JSON-LD items and advances through the page's links within the apartment sale catalog.
Each detail page must name the requested listing ID and publish a Tashkent location.

The `salomuy.ad.v1` envelope retains the original ID and URL, title, description, price and currency, rooms, area,
floor, location, published date, and gallery photos. The reader reconciles the detail gallery with the JSON-LD images
by photo ID and preserves gallery order. The source's displayed posting date has day precision.

The reader requests the public pages through SCFD's existing fetcher, with a five-second minimum gap and robots rules.
While SalomUy is not a registered site (`MarketplaceRegisteredSites`), the Marketplace catalog has no entry for it and
setup skips its search.
