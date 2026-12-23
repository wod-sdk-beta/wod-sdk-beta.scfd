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

## Pipeline plan

`OlxPipelinePlan.Declaration` declares the seven searches as [pipeline targets](../../packages/Abstractions/README.md#pipeline-plans)
of `olx_uz_website`, each with the category it selects, the region `tashkent` and one start URL, the category's plain address.
`AddScfdListingContentSources` registers it beside OLX's broker and package, and the startup sync writes the pipelines.

- Every target keeps 60 ads, 70 requests and 20 minutes per run, captures every 2 hours and checks every 24 hours.
- A target key is snake_case (`apartments_rent`). The section and marketplace search keys (`apartments-rent`) are other
  identifiers and are never read as a target key.

## Start addresses

OLX's `robots.txt` (read 2026-12-23) disallows a query that holds `search[`, `reason=` or `ad_reason`: a filter or a sort order of
the site's own form. The plain category address, its `?page=N` and an ad's address are permitted, and they are all the reader
asks for. With no sort order OLX lists ads by refresh time, newest first, with promoted ads between them (one page read
2026-12-23), so a walk still meets the new ads first.

- `OlxSourceAdapter.ValidatePipeline` refuses to save a pipeline with such an address and names the rule, unless the source
  is read whatever `robots.txt` says. A refused fetch would pause OLX's lane for every pipeline.
- A pipeline stored with such a filter stays as it is: its reads end `RobotsDisallowed`, and an operator can still rename it
  or turn it off. `105-olx-start-addresses` moved the ones that only sorted (`packages/Module/Migrations/migrations.md`).
- `RecordedRobotsTests` fetches every declared address under the recorded rules, a new target included.

## Reader notes

- Seller: `isBusiness` gives `business` or `private`; else the seller badge among the ad's attributes (`Бизнес`, `Частное лицо`, `Biznes`, `Jismoniy shaxs`); else `unknown`. A badge is compared single-spaced, lowercased and with `ё` as `е`.
- Commercial catalogs cover several kinds of premises; their exact use is read from the individual ad.
