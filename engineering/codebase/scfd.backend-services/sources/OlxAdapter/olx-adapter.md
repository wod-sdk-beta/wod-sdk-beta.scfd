# ScfdAdapters.Olx

The SCFD adapter over `Scfd.Sources.Olx` ([olx.md](../Olx/olx.md)): the sections, the source configuration, the listing field
map and the operations. It ships only inside the image. `AddScfdListingContentSources` in ScfdAdapters.Module composes the
source from `OlxSourceAdapter` and `OlxCaptureReader`.

Its Tashkent sections cover apartment and house rentals and sales, daily rentals, and commercial rentals and sales.
Each declares `listing` and an appropriate real-estate taxonomy node, so its ads go straight to `extract-listing`.
The sale and commercial sections are available in the OLX source's Settings. Enable them when the intake needs that inventory.

OLX's photos are served from `*.olxcdn.com`, so the adapter declares that domain (`AdapterDescriptor.Media`) and the
host's Files worker copies the first six photos of each ad into private storage, paced two seconds apart per image host
and inside `robots.txt` (`engineering/deployment/deployment.md` § Private source media).

## Reader notes

- Seller: `isBusiness` gives `business` or `private`; else the seller badge among the ad's attributes (`Бизнес`, `Частное лицо`, `Biznes`, `Jismoniy shaxs`); else `unknown`. A badge is compared single-spaced, lowercased and with `ё` as `е`.
- Commercial catalogs cover several kinds of premises; their exact use is read from the individual ad.
