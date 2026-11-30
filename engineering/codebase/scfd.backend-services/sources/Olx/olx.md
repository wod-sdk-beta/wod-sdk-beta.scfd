# ScfdAdapters.Olx

OLX Uzbekistan source reader for SCFD. This package performs no network I/O itself:
`ICaptureReader` parses fetched HTML and `ILinkAvailabilityReader` supplies source-aware checks through SCFD's
paced, robots-aware fetcher. `AddScfdListingSources` in ScfdAdapters.Module composes the source.

Supports public Russian/Uzbek category and search URLs, saved query filters, forward pagination, stable ad IDs,
description, seller, source attributes, explicit prices/currency, publication time, photos and native field snapshots.
Locale and slug changes preserve the ad ID. Original fields use `olx.ad.v1`, independently of `wow2.post.v1` mappings.
A shown price in conventional units (`у.е.`, `y.e.`) reads as USD through the shared listing currency map.

Unknown layouts, login/challenge pages and unrelated redirects do not establish deletion. Explicit unavailable-ad
markers and direct 404/410 responses feed the engine's existing disappearance policy. Incomplete search results
never establish that an ad was removed. No account, contact-reveal endpoint or phone API is used. The reader is also the
source's `IChallengeDetector`, joined to the fetch's chain by `AddScfdWebBroker`: an `olx.uz` page whose title or form is
OLX's access challenge pauses the host as a challenge, a 200 included.

The only phones an OLX post carries are those the seller published: in the seller's display name, the title, the text, the
listing attributes or a `tel:` link. The extraction rule (`e164-and-email@3`, `packages/Module/Extraction/extraction.md`)
normalises them to E.164 into the post's `contacts` as plain text; the reader adds nothing for it and reveals nothing.

Its photos are served from `*.olxcdn.com`, so the adapter declares that domain (`AdapterDescriptor.Media`) and the host's
Files worker copies the first six photos of each ad into private storage, paced two seconds apart per image host and
inside `robots.txt`; the reader itself fetches no image (`engineering/deployment/deployment.md` § Private source media).

Its Tashkent sections cover apartment and house rentals and sales, daily rentals, and commercial rentals and sales.
Each declares `listing` and an appropriate real-estate taxonomy node, so its ads go straight to `extract-listing`.
The sale and commercial sections are available in the OLX source's Settings. Enable them when the intake needs that inventory.

Its category tree is data, not code: `olx-uz.categories.json`, embedded, holds OLX.uz's 917 categories keyed by our
English path (`real-estate/apartments`), with uz and ru names and picker flags; OLX's own codes stay only in the stored
route (`/nedvizhimost/kvartiry/`) and the OLX id. The adapter serves it as `ISourceCategoryCatalog`. An OLX change is an
edit to that file: `tools/olx-categories.py` regenerates it from a fresh read
(`engineering/research/olx-category-registry.md`), and `OlxCategoryTreeTests` fail on a broken tree.
