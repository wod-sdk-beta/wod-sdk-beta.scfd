# ScfdAdapters.Domtut

Domtut (domtut.uz) source reader for SCFD. This package performs no network I/O itself: `ICaptureReader` parses
fetched HTML and `ILinkAvailabilityReader` supplies source-aware checks through SCFD's paced (3 s), robots-aware
fetcher. No host registers it: `AddScfdListingContentSources` in ScfdAdapters.Module registers OLX alone.

Reads the server-rendered new-build catalog (`/catalog-nedvijimosty`, its sections, the `*-class` pages, `/uz/`
included) with forward `?p=` pagination and saved filters, and residential-complex pages under `/nedvizhimost/{slug}`.
The key is the page's numeric post ID (`.property[data-id]`), so a renamed slug keeps the post. Extracts title,
description, the published "from" price and currency, per-m² price, developer, address and district, coordinates,
specs, layouts, labels and photos (full `property/` photos over `thumbs/` twins). Original fields use `domtut.ad.v1`.
Domtut states no publication time. `/filter/` searches, rent included, are JavaScript shells and are not fetched.
Its price units read through the shared listing currency map, so `у.е.` is USD.

Direct 404/410 responses, a non-published post status and a not-found page at the requested listing feed the
disappearance policy. Removed listings redirect to `/404`, which robots.txt disallows, so such a redirect stays
inconclusive; so do unknown layouts, challenges and unrelated redirects. No contact-reveal endpoint is used. The reader is
also the source's `IChallengeDetector`, joined to the fetch's chain by `AddScfdWebBroker`: a Domtut challenge page pauses
the host as a challenge, a 200 included.

## Reader notes

- `DomtutUrls` refuses the query fragments Domtut's `robots.txt` disallows (read 2026-11-14): a fetch robots would refuse backs the whole host off.
- The server-rendered routes are the new-build catalog, its sections (instalments, mortgage, special offers) and the housing-class pages.
- A challenge page is recognised by its title or challenge form and is a `Challenge` outcome even at 200.
