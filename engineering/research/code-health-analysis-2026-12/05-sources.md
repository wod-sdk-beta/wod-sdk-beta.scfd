# 05 sources -- Collection, readers, integrations, sources/Module

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01).

Part of the [SCFD code-health analysis](code-health-analysis-2026-12.md), which merges duplicates across the 14
reviews and holds the decision queue. Read-only review at `1d54f2fd`; line numbers refer to that commit, and each
confirmed defect carries its status at HEAD `0401a774`. Paths are relative to the repo root:
`B/` = `engineering/codebase/scfd.backend-services/`, `F/` = `engineering/codebase/scfd.frontend-services/`, and a
path that starts with `packages/`, `sources/`, `service/`, `delivery/`, `to-extract/`, `tests/` or `tools/` sits under
`B/`.

Another chat had uncommitted edits, among them `engineering/development/sources-family.md` and `v0.4.md`; this
review read them as they stood. Nothing was built or run.

## Summary

- **Health: good.** The fetch edge is careful: one host lock or reservation per request, same-host redirects only, metering on
  the wire, the size limit on decoded bytes, and a pause on refusal. Readers do no I/O and guard every JSON parse. Both
  integrations stay off until they are configured.
- **Top risk, 05-1.** The generic challenge detector reads marker phrases anywhere in a 2xx body. A normal page can pause the
  whole host, and repeated failures then turn the pipeline off. The Cloudflare JS-detection snippet is a marker it matches.
- **Robots posture gaps.** `*`-led robots patterns are dropped (05-2). `Crawl-delay` is capped at 30 s without notice (05-3). A
  401/403 on `robots.txt` reads as a day of "disallowed", not as a block (05-13).
- **Composition is declared twice.** OLX and Afisha live both as ECA content packages and inside the provisioners' own data,
  logos included, held equal only by tests (05-10). Categories also have two composition paths (05-11). OLX has two
  integrations, and the packable broker is unused in SCFD (05-9). The retire consequence is review C's C-C1.
- **Drift.** `module.md`, `sources-family.md` and `olx-ai.md` describe a composition, package graph and pins that the code no
  longer has (05-19 to 05-23).

## Confirmed defects

### 05-1 (high; medium if no registered host serves the snippet) A 2xx content page with a marker phrase reads as a challenge or login wall and pauses the host
- **Status:** open at HEAD `0401a774`.
- **Layer:** `sources/Collection` (Scfd.Collection).
- **Where:**
  - [`GenericChallengeDetector.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/GenericChallengeDetector.cs#L27-L28): the JS-interstitial markers `/cdn-cgi/challenge-platform/`,
    `Just a moment...` and `Checking your browser`.
  - `:33-47`: the phrases `verify you are human` and `unusual traffic`, plus `captcha`.
  - `:50-51`: the login wall, `sign in to continue`, `log in to continue` and `login required`.
  - Each check matches anywhere in the first 64 KB of any HTML body, whatever the status ([`SourceFetchHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L715-L723)).
  - A verdict pauses the host with exponential backoff ([`SourceFetchHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L127-L133), [L725-L737](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L725-L737)).
- **Reproduction:** each probe below is status 200, `text/html`:
  - `<html><h1>Jazz night</h1><p>Doors open soon</p><script>a.src='/cdn-cgi/challenge-platform/scripts/jsd/main.js'</script></html>`
    returns `Challenge` / `JsInterstitial`. This is Cloudflare's "JavaScript detections" snippet, which Cloudflare injects into
    ordinary pages.
  - `<html><p>Just a moment... the show starts at 8</p></html>` returns `Challenge`.
  - A Telegram preview page whose post says "Login required for the beta" returns `LoginRequired`.
  - Each verdict pauses the host for 5 min, doubling up to 1 h, so every source on the host stops. Repeated runs then count
    toward pipeline auto-off.
- **Note:** [`GenericChallengeDetectorTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Collection.Tests.Unit/Fetching/GenericChallengeDetectorTests.cs#L16-L17) pins the short-page cases. `Detect_ShouldLeaveAnEmbeddedContactFormReadable`
  shows the intent that embedded widgets do not count, but that guard exists only for captcha widgets.
- **Fix:**
  - On a 2xx, flag an interstitial only when it shows itself as one: the marker in `<title>`, `cf-chl-`, the `cf-mitigated`
    header, or a page whose body is the challenge form.
  - Never flag on `/cdn-cgi/challenge-platform/`, which is also a script path on normal pages.
  - Read login-wall phrases only on 401/403, or in the title or heading of a page that has no main content.
- **Run to size it:** fetch one registered page per host and grep for `/cdn-cgi/challenge-platform/`.

### 05-2 (medium) Robots rules that do not start with `/` are dropped, so paths the site disallows get fetched
- **Status:** open at HEAD `0401a774`.
- **Layer:** `sources/Collection`.
- **Where:** [`RobotsRules.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/RobotsRules.cs#L62) keeps a rule only when `value.StartsWith('/')`.
- **Reproduction:**
  `RobotsRules.Parse("User-agent: *\nDisallow: *?sort=\nDisallow: *.pdf", "SCFD/0.1").IsAllowed(new Uri("https://h/list?sort=price"))`
  returns `true`, and `/a.pdf` is allowed too.
- **Why it matters:**
  - Google and Bing honour `*`-led patterns, and sites write them that way.
  - RFC 9309's grammar requires `/`, but the posture is to read inside what the site asked for.
- **Fix:** accept a value that starts with `*` as a path pattern, matched from the path start (`*` already compiles to `.*`).
  Keep ignoring other values.
- **Run to size it:** grep the registered hosts' `robots.txt` for `^(Dis)?allow:\s*[^/\s]`.

### 05-3 (medium) `Crawl-delay` above 30 s is silently cut to 30 s
- **Status:** open at HEAD `0401a774`.
- **Layer:** `sources/Collection`.
- **Where:** [`RobotsRules.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/RobotsRules.cs#L69) uses `Math.Min(delay, 30)`.
- **Doc conflict:** [`Collection/README.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/README.md#L32-L34) says a `Crawl-delay` "binds both paths". No doc mentions a cap.
- **Reproduction:** `RobotsRules.Parse("User-agent: *\nCrawl-delay: 120", "SCFD/0.1").CrawlDelay` is `00:00:30`. The host is
  read four times faster than it asked.
- **Fix:**
  - Honour it up to `ReadingPaceConstants.MaxDelayMs` (60 s), which already bounds a host's configurable gap.
  - A delay the fetcher cannot honour becomes an outcome that reads nothing, never a faster read.
  - Document the bound in the README.

### 05-4 (low) `ocharo-fashion-v1` passes Silk Road tourism events
- **Status:** open at HEAD `0401a774`.
- **Layer:** `sources/Module` (Ocharo).
- **Where:**
  - [`OcharoFashionFilter.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoFashionFilter.cs#L40): `Subject` matches `silk` and `ш[её]лк`.
  - `:47`: `EventContext` matches `expo`, `exhibit` and `festival`.
- **Reproduction:** `IsMatch(new PostEnvelope { Type = Event, Title = "Silk Road Tourism Expo", Text = "The Silk Road tourism exhibition." })`
  returns `true`. The CAEx fixture at [`CaexCaptureReaderTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdAdapters.Tests.Unit/Sources/Caex/CaexCaptureReaderTests.cs#L108) is exactly
  such an event. "Великий шёлковый путь" and "Ipak yo'li" events match the same way.
- **Fix:** exclude the Silk Road phrases (`silk road`, `шелков\w* пут`, `ipak yo['‘’ʻ]?li`) before `Subject`. Add 05-MT5.

### 05-5 (low, latent) Ocharo setup's `modelProcessing` never reaches Afisha's synced source
- **Status:** open at HEAD `0401a774`.
- **Layer:** `sources/Module` (Ocharo).
- **Where:**
  - [`OcharoContentSourceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoContentSourceProvisioner.cs#L365) keys the spec `afisha_{channel}`, for example
    `afisha_exhibitions_ru`.
  - The package declares `afisha_website` ([`AfishaContentPackage.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Afisha/Declarations/AfishaContentPackage.cs#L19)).
  - `FindContentSource` reuses the synced row by URL, but the mode re-declare is guarded by `source.Key == spec.Key.Value`
    (`:153`).
- **Reproduction:**
  1. Run `SyncScfdContentPackagesAsync`.
  2. Run `EnsureAsync(contentPublisherIds: ["afisha"], modelProcessing: Auto)`.
  3. Setup reports success, and `afisha_website` stays `Off`.
- **Why tests miss it:** [`OcharoContentSourcesTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdAdapters.Tests.Unit/Ocharo/OcharoContentSourcesTests.cs#L227-L245) passes only because it runs no package sync, so the provisioner
  creates its own `afisha_exhibitions_ru`.
- **Why it is latent:** no production caller passes `modelProcessing`. [`OcharoSetupVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Ocharo/OcharoSetupVerb.cs#L62) and
  [`OcharoRequestHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/ApiOperations/Ocharo/Handlers/OcharoRequestHandler.cs#L34) do not, and neither does the marketplace path ([`module.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/module.md#L28-L29)).
- **Fix:** resolve packaged sources strictly by key (see 05-10). Delete the unused `modelProcessing`/`allowAi` parameters on
  both provisioners, which a Prototype can do outright, or wire them through the verbs and routes with a sync-first test
  (05-MT6).

## Plausible

### 05-6 (medium) Offset-less timestamps are read three different ways across readers
- **Status:** unchanged at HEAD `0401a774`; the run still settles it.
- **Layer:** `sources/{Afisha,Anons,Joymee,Etagi,Immo,Realt24,Uybor}`, with a shared helper in `sources/Collection.Abstractions`.
- **The three readings:**
  - `DateTimeStyles.None` treats a value with no offset as the server's local zone (UTC in the image, the developer's zone in
    tests): [`AfishaCaptureReader.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Afisha/AfishaCaptureReader.cs#L276-L279) (the `publishedAt`, `article:published_time` and `time[datetime]` fallbacks,
    [L152-L154](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Afisha/AfishaCaptureReader.cs#L152-L154)), [`AnonsCaptureReader.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Anons/AnonsCaptureReader.cs#L217-L218) and [`JoymeeCaptureReader.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Joymee/JoymeeCaptureReader.cs#L106).
  - `AssumeUniversal` treats it as UTC: [`EtagiCaptureReader.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Etagi/EtagiCaptureReader.cs#L633-L637), [`ImmoCaptureReader.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Immo/ImmoCaptureReader.cs#L846-L848),
    [`Realt24CaptureReader.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Realt24/Realt24CaptureReader.cs#L537-L539) and [`UyborCaptureReader.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Uybor/UyborCaptureReader.cs#L373-L377).
  - Converted from Asia/Tashkent: [`BirBirCaptureReader.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/BirBir/BirBirCaptureReader.cs#L19) · [L87-L88](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/BirBir/BirBirCaptureReader.cs#L87-L88) and [`ContentSourcePostDates.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourcePostDates.cs#L48-L52).
  - Only OLX refuses one outright ([`OlxCaptureReader.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Olx/OlxCaptureReader.cs#L504-L507) · [L545](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Olx/OlxCaptureReader.cs#L545)).
- **Effect if a source omits the offset:** `PublishedAtUtc` is 5 h off. For Afisha and Anons it also depends on the host's TZ.
- **Run to confirm:** count stored capture timestamps without an offset per source (`publishedAt`, `ads_at`, `createdAt`,
  `datetime` attributes). Run each reader's fixture with the offset stripped under `TZ=UTC` and under `TZ=Asia/Tashkent`.
- **Fix:** one reader helper, `SourceTimestamps.Read(text, TimeZoneInfo sourceZone)`, beside `SourceCurrencies`. A value with
  no offset is read in the source's zone, as `ContentSourcePostDates` already does. Part of 05-12.

### 05-7 (low) The `public` audience syncs OLX and Afisha with no reader composed
- **Layer:** `service/Scfd.Api`.
- **Where:** [`Configurations/HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.cs#L29) registers both packages for every audience. [L33-L36](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.cs#L33-L36)
  composes their readers and provisioners only for `internal`.
- **Effect:** a public host writes `olx_uz_website`, `afisha_website` and OLX's 917 category rows, and serves sources that
  nothing can read.
- **Run to confirm:** boot with `Scfd:Sources:Audience=public`, list the content sources, and start a run on `olx_uz_website`.
- **Fix:** register the packages inside the `internal` branch, beside their readers.

## Design improvements

### 05-9 (medium) OLX has two integrations, and the packable one is unused in SCFD
- **Layer:** `sources/Olx` and `sources/OlxAdapter`.
- **The two integrations:**
  - `OlxSourceCollectionBroker` builds catalog URLs from the `OlxExternalCategoryType` routes ([`OlxSourceCollectionBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Olx/OlxSourceCollectionBroker.cs#L48-L73)).
    It is registered only by `AddOlxSourceCollectionBroker`, which no SCFD host calls; only tests do.
  - Production reads OLX through `OlxSourceAdapter` and `GenericStepBroker`, with seven hard-coded catalog URLs
    ([`OlxSourceAdapter.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/OlxAdapter/OlxSourceAdapter.cs#L13-L34)). Those URLs repeat the enum routes ([`OlxExternalCategoryType.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Olx/OlxExternalCategoryType.cs#L581) · [L616](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Olx/OlxExternalCategoryType.cs#L616) · [L631](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Olx/OlxExternalCategoryType.cs#L631) · [L646](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Olx/OlxExternalCategoryType.cs#L646) · [L696](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Olx/OlxExternalCategoryType.cs#L696))
    and a second `NewestFirst` constant ([`OlxSourceCollectionBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Olx/OlxSourceCollectionBroker.cs#L17)).
- **Fix:** build the adapter's sections and the Haven searches from `OlxExternalCategoryType` members plus a region, through
  one `OlxUrls.Catalog(member, region)` that owns `NewestFirst`. The routes then live once and the broker and the engine read
  the same URLs.

### 05-10 (medium) OLX and Afisha are declared twice: as ECA content packages and in the provisioners' own data
- **Layer:** `sources/Module`.
- **OLX:** `MarketplaceSite.Olx` ([`MarketplaceProfile.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProfile.cs#L70-L71)) repeats the package's key, host, name and
  description. `B/sources/Module/Marketplace/PublisherLogos/olx_uz.svg` is byte-identical to `B/sources/Olx/Declarations/olx_uz.svg`.
- **Afisha:** the `afisha` entry in `B/sources/Module/Ocharo/ocharo-event-sources.json` repeats the name and description.
  `B/sources/Module/Ocharo/PublisherLogos/afisha.svg` is byte-identical to `B/sources/Afisha/Declarations/afisha.svg`.
- **Both provisioners still declare:** [`MarketplaceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L212-L222) and [`OcharoContentSourceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoContentSourceProvisioner.cs#L133-L145).
- **What keeps them equal:** [`OlxContentPackageTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdAdapters.Tests.Unit/Declarations/OlxContentPackageTests.cs#L35) and [`AfishaContentPackageTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdAdapters.Tests.Unit/Declarations/AfishaContentPackageTests.cs#L32). The Afisha test exempts the
  source key, which is how 05-5 arises.
- **Consequence:** review C's C-C1, where the sync retires provisioner rows.
- **Fix:**
  - Provisioners resolve packaged publishers and sources by key from the registered `ContentPackageDeclaration`s and never
    declare them. This is the open v0.4 item "Setup resolves synced sources strictly by key".
  - Drop the duplicate logos, `MarketplaceSite.Olx`'s publisher text, and the registry's `afisha` name and description. The
    registry entry names the package key.

### 05-11 (low) Categories have two composition paths
- **Layer:** `packages/Module`.
- **The two paths:**
  - Production maps a source's categories from the packages' `CategoryBindings` ([`ScfdDbContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L29),
    [`ScfdModelContributions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdModelContributions.cs#L35-L36)).
  - The public `AddScfdContentSourceCategories<TExternal>` ([`ScfdContentSourceCategoryServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdContentSourceCategoryServiceCollectionExtensions.cs#L17))
    is a second way in, and only tests call it (`B/tests/Scfd.Tests.Unit/Store/ContentSourceCategoryModelTests.cs`, [`RepositoryHost.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Repositories/RepositoryHost.cs#L41)).
- **Fix:** delete the extension. Tests compose categories through a test `ContentPackageDeclaration`, as production does.

### 05-12 (low) Reader helpers are copied between readers
- **Layer:** `sources/*` readers, with the helpers going to `sources/Collection.Abstractions/Readers`.
- **Measured overlap:**
  - Etagi, Immo and Realt24 share 131-154 identical unique lines each: `Property`, `Scalar`, `Text`, `Number`, `Boolean`,
    `Instant`, `PositiveDecimal`, `WholeNumber`, `NumericId`, `Items`, `Parse`, `Attributes`, `Add`, `Metros`, `CatalogPage`,
    `IsPublic`, `CanRead`.
  - Across readers: `Property` x9, `Scalar` x7, `Clean` x6, `PositiveDecimal` x5, `Number` x5, `Boolean` x5, and
    `Decode(FetchedDocument)` in Afisha, Anons, Olx and Domtut.
  - Eight readers keep private currency maps (Joymee `:98`, Etagi `:164,278`, BirBir `:92`, Immo `:613`, Afisha and Anons
    projectors). Only OLX uses the shared `SourceCurrencies`.
- **Fix:** one reader-support set in `Collection.Abstractions.Readers`: JSON scalar reads, decoding by charset, a positive
  decimal or whole number, currency through `SourceCurrencies`, and 05-6's timestamp. This feeds the v0.4 item "Read every
  source through one general reader with per-source overrides".

### 05-13 (low) A 401/403 on `robots.txt` becomes a cached "disallow all" for 24 h instead of a block
- **Layer:** `sources/Collection`.
- **Where:** [`SourceFetchHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L520-L530). A `Blocked` verdict on robots does not pause the host. The body becomes
  `Disallow: /` and is cached for `RobotsCacheDuration` (24 h) in the host's durable state. It is pinned by
  `FetchAsync_ShouldTreatRobots403AsDisallowAll`.
- **Effect:** a WAF block of the crawler reads as `RobotsDisallowed` page by page for a day. It is not a block that pauses the
  host and counts toward turn-off.
- **Fix:** a 401/403 robots reply is `Blocked`. Pause the host with the refusal backoff and cache the rules only for that pause.

### 05-14 (low) A host that times out is never paused
- **Layer:** `sources/Collection`.
- **Where:**
  - [`SourceFetchHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L164-L191) (unpaced) and [L275-L304](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L275-L304) (paced) pause on `NetworkError`, `ResponseTooLarge` and HTTP
    errors, but let the timeout's `OperationCanceledException` pass.
  - [`PageFetcher.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/PageFetcher.cs#L47-L50) maps it to `FetchTimeout`.
- **Effect:** a host that hangs is re-hit at the normal gap, and each request holds the lock up to `Timeout` (60 s).
- **Fix:** record a `FetchTimeout` pause like `NetworkError`. Add 05-MT3.

### 05-15 (low) `Scfd.Collection` pulls in all of core and ASP.NET for a few helpers
- **Layer:** core first, then `sources/Collection`.
- **Where:** [`WoD.Sdk.Beta.Be.Scfd.Collection.csproj`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/WoD.Sdk.Beta.Be.Scfd.Collection.csproj#L12-L13) (`FrameworkReference Microsoft.AspNetCore.App`,
  `WoD.Sdk.Beta.Be`). The code uses only `Foundation.{Results,Errors,Enums,Options}` and `Http.Safety`.
- **Effect:** every OLX-only consumer inherits ASP.NET. The root cause is the same as review A's D6.
- **Fix:** core ships framework-free Foundation and Http.Safety packages, and Collection drops the framework reference.

### 05-16 (low) The source posture in CLAUDE.md is implemented on other units
- **Layer:** `packages/Module` (engine) and `CLAUDE.md`.
- **The rule:** CLAUDE.md:44-49 says "a challenge, block or rate limit pauses the source" and "one the challenger can't unblock
  turns off".
- **The code:**
  - The fetch layer pauses the host, which stops every source on it ([`SourceFetchHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L725-L737)).
  - The engine turns a pipeline off (`PipelineAutoOff`, `pipelines.auto_off_*`).
  - No source state changes.
- **Fix:** either state the rule as "pauses the host, turns the pipeline off" or move auto-off to the source when v0.4's
  on/off source lands.

## Doc drift

### 05-19 (medium) `B/sources/Module/module.md` and `source-categories.md` describe a composition the code no longer has
- **Readers:** [`module.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/module.md#L3-L5) says the module composes ANONS, CAEx, Craftfair, Uzexpocentre and the Telegram
  preview reader. Production composes only Afisha ([`OcharoServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoServiceCollectionExtensions.cs#L19)) and OLX
  ([`MarketplaceServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceServiceCollectionExtensions.cs#L25)). [`package-registry.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/package-registry.md#L104-L106) says so correctly.
- **Categories:**
  - [`module.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/module.md#L14-L15) and [`source-categories.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-categories.md#L277-L279) say `AddScfdListingContentSources` maps
    OLX's category entity through `AddScfdContentSourceCategories`. It does not; the package bindings do (05-11).
  - [`source-categories.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-categories.md#L265) describes the same extension as the composition path.

### 05-20 (medium) The `sources-family.md` package table is stale
- **[L24](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/sources-family.md#L24) and [L91](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/sources-family.md#L91):** Eca.Abstractions is said to reference `Eca.SocialMedia.Abstractions` and `Ore.Urls`. Its csproj
  references `Eca.Domain`, `Platforms.Abstractions`, `Omd.Abstractions` and `be.Abstractions.ToExtract`, and no project
  references `Ore.Urls` at all (it appears only in `Scfd.BackendServices.slnx`). .claude/rules/file-references.md's "used by
  ECA's category path parser" is stale for the same reason.
- **`:25`:** Aggregates holds "no repository or validator yet", but it holds three entities and three repository contracts
  (`IContentPublisherRepository`, `IContentSourceRepository`, `IContentSourceCategoryRepository`).
- **`:26`:** `OlxCategories` does not exist. It became the two enums.
- **Missing packages:** Eca.Domain, Persistence, Registration and Testing are not in the table, though `:32-33` names
  Persistence and Testing.

### 05-21 (low) Stale pins
- **[`olx-ai.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/olx-ai.md#L110-L114):** "the package pin moved to `10.0.3-beta` … SCFD verification uses that
  published version". `AiSdkVersion` is `11.0.6-beta` ([`Directory.Packages.props`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Packages.props#L13)).
- **[`package-registry.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/package-registry.md#L133):** "Core pin `11.0.23-beta`". `BackendSdkVersion` is `11.0.45-beta`
  ([`Directory.Packages.props`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Packages.props#L11)).

### 05-22 (low) `engineering/sources.md:7-42` does not say what the deployed host reads
- It lists 16 website readers and the Telegram and Instagram publishers. It never says that the deployed host registers only
  Afisha and OLX, or that Instagram is not composed at all.
- **Fix:** one line, linking `package-registry.md` § Source readers.

### 05-23 (low) Small inaccuracies
- **[`Collection/README.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/README.md#L72):** names `ContentEncodings` as a type. The type is `ContentDecoder`; `ContentEncodings`
  is only the file name.
- **README `:32-34`:** the `Crawl-delay` cap (05-3).
- **README `:157-158`:** "a run returns … the first catalog page's failure". [`SourceCollectionPipelines.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Pipelines/SourceCollectionPipelines.cs#L76-L78) fails the run
  on any page's failure and drops the counts of the pages already handled.
- **[`source-categories.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-categories.md#L13) · [L15](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-categories.md#L15):** names `{Registry}ExternalCategory` and `{Registry}InternalCategory`. The types and the same
  doc's [L90](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-categories.md#L90) and [L290](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-categories.md#L290) use `…CategoryType`.

## Missing tests

| Id | Behaviour | Tier |
|---|---|---|
| 05-MT1 | 05-1: a 200 article that carries the Cloudflare JSD script path, "Just a moment..." in text, or "Login required" in a post stays readable; a real interstitial (title or `cf-chl-`) still pauses | `B/tests/Scfd.Collection.Tests.Unit/Fetching/GenericChallengeDetectorTests` |
| 05-MT2 | `RobotsRules`: `*`-led patterns (05-2), `Crawl-delay` above 30 s (05-3), a group with several `User-agent` lines, agent token matching (today `product.Contains(agent)`, [`RobotsRules.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/RobotsRules.cs#L73-L76)) | `B/tests/Scfd.Collection.Tests.Unit/Fetching/RobotsRulesTests` (3 facts today) |
| 05-MT3 | Robots 401 and 404 (only 403 is pinned), robots 5xx after the cache expired, and host state after `FetchTimeout` (05-14) | `B/tests/Scfd.Collection.Tests.Unit/Fetching/{FetchTransportTests,PacedFetchTests}` |
| 05-MT4 | Pipelines: a later page's failure, the run's reported counts, and its checkpoints; checkpoint eviction past `MaximumEntries` | `B/tests/Scfd.Collection.Tests.Unit/Pipelines` |
| 05-MT5 | `OcharoFashionFilter` directly: today it is covered only through `OcharoRelevanceFilterTests`. A table of passes and refusals including the Silk Road cases (05-4) | `B/tests/ScfdAdapters.Tests.Unit/Ocharo` |
| 05-MT6 | Ocharo and marketplace setup after the package sync: the packaged source is reused by key, and a mode request reaches it (05-5). Review C's MT-6 covers the retire side | `B/tests/ScfdSources.Tests.E2E/OcharoSetupVerbTests` |
| 05-MT7 | Each reader with an offset-less timestamp fixture under two `TZ` values (05-6) | `B/tests/ScfdAdapters.Tests.Unit/Sources/*` |
| 05-MT8 | The `public` audience composes no packages (05-7) | `ScfdSources.Tests.E2E` |

## False positives

- **A pipeline's own gap below the 2 s minimum (`GapMs` 0) is not a pacing violation.** It is a documented operator choice
  ([`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L445-L447), Collection README:32). Crawl-delay, Retry-After and pauses still bind
  ([`SourceFetchHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L331-L339)).
- **A redirect cannot charge the wrong host's lease or robots.** `IsSafeRedirect` requires the same host ([`SourceFetchHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L743-L745)).
  An http to https hop re-reads robots because the origin differs ([L494-L496](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L494-L496)).
- **Instagram media fetched with `RobotsPolicyType.Ignore`** ([`ContentSourceAssetWorker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Infrastructure/Media/BackgroundServices/ContentSourceAssetWorker.cs#L83))
  is acceptable. These are official API artifacts, documented at [`deployment/instagram.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/instagram.md#L100), and Instagram is
  not composed in Scfd.Api.
- **The Instagram broker fetches outside `IPageFetcher` and `IFetchHostGate`, and that is fine.** It is a Graph API call behind
  the engine's request gate and the quota handler ([`InstagramStepBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Instagram/InstagramStepBroker.cs#L64-L71)), not a page read.
- **`AddOlxContentPackage` is called twice** ([`HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.cs#L29), [`MarketplaceServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceServiceCollectionExtensions.cs#L26)). It is
  idempotent by reference ([`OlxServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Olx/DependencyInjection/OlxServiceCollectionExtensions.cs#L20)).
- **OLX category routes all pass the destination policy.** The 12 top segments of the 917 routes are all in `OlxUrls.CatalogPath`
  ([`OlxUrls.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Olx/OlxUrls.cs#L102)), so no category read is refused as `NotApproved`.
- **No reader does network I/O.** A grep for `HttpClient`, `SendAsync`, `IPageFetcher` and similar finds nothing in the 17
  readers.
- **No reader parses JSON unguarded.** Every reader's JSON parse sits in try/catch. The one unguarded `GetBoolean`
  ([`AnonsCaptureReader.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Anons/AnonsCaptureReader.cs#L113)) reads the reader's own projection.
- **Integrations cannot switch themselves on.** `ConfiguredFetchTransportFactory` goes direct when `!Enabled`
  ([`ConfiguredFetchTransportFactory.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Integrations/Routing/ConfiguredFetchTransportFactory.cs#L43-L44)). An inline proxy or profile without `Enabled` fails validation
  ([`ScfdIntegrationOptions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Integrations/ScfdIntegrationOptions.cs#L64-L68)). CAPTCHA needs both switches ([`TwoCaptchaSolver.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Integrations/Captcha/TwoCaptchaSolver.cs#L100-L105)). Sessions need a route
  that lists them.
- **No secret is logged or echoed.** Proxy settings are keyed by a password hash (`SharedProxyClients.Settings`).
- **`TimeZoneInfo.FindSystemTimeZoneById("Asia/Tashkent")` in a static initializer** ([`BirBirCaptureReader.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/BirBir/BirBirCaptureReader.cs#L19)) is
  safe. The `aspnet:11.0` Debian image ships tzdata.
- **`ICaptchaSolver` has no consumer.** It is off by default and is the seam for the v0.4 "challenger"; it is not a posture
  breach today.

## Checked, nothing found

- **Collection fetching:**
  - The unpaced path holds the host lock end to end. The paced path reserves, checks the pause after its wait, and records
    under short locks.
  - `NextAllowedAt` is saved before connecting.
  - The 304 replay with the size check, decoding (gzip trailer, Brotli end) and wire metering.
  - Cookie and authorization isolation from the shared validator cache.
  - Route robots caching (`RouteRobotsCache`) and the destination and prefix policies.
  - `FetchHostGate`: robots go to the real route, and the gate reads at most once and refuses a read that left the host.
  - `PageReading` availability and the shell check.
- **Collection brokers and pipelines:**
  - Request validation, cursor round-trip and category resolution (`CategoryRoutes`).
  - DI idempotence: `AddSourceCollection`, `AddChallengeDetector` and `AddSourceCollectionBroker`.
  - Option validation: user agent, 2-30 s minimum, limits.
  - The pipeline gate and hosted service.
- **Collection.Testing:** `FakePageFetcher` and `FakeBrowserRenderer` honour the destination policy, and the conformance suite
  covers validation, retired categories and outcome mapping.
- **Readers (17):**
  - References are `Scfd.Abstractions` plus AngleSharp (Telegram adds the SocialMedia contract).
  - The OLX reader: identity across locale and slug, challenge, removed and inactive, gallery, price regex with the
    negotiable zero, currency through `SourceCurrencies`, offset-required timestamps, the catalog prefix stop.
  - `OlxUrls.NextPage`: filter preservation and cycle refusal.
  - CAEx and Craftfair dates are English-format by design.
- **Instagram and Integrations:**
  - Disabled by default, because Scfd.Api never calls `AddScfdInstagram`.
  - Access tokens are validated before use.
  - Session cookies are HTTPS-only and HttpOnly.
  - Provider calls use a separate guarded client.
- **sources/Module:**
  - Ocharo registry validation, ranks and ids, and `TryReadUrl`.
  - Registered-set filtering.
  - Marketplace `FindContentSource`, `SpecOf` and the import path split.
  - `MarketplaceListingFilter`.
  - Overlap with the ECA packages and the startup sync is reported as 05-5, 05-10 and 05-11, and as review C's C-C1 for the
    retire side.
- **Docs:** every link in `engineering/sources.md` resolves. `olx-ai.md`'s processor keys (`rental-terms@1`, `rental-terms@2`)
  and use case match the code, and so does "Haven's three OLX searches". The enforcement targets named in `sources-family.md`
  (`CheckEca*`, `CheckCollectionContractReferences`, `CheckDeliveryFamilySeparation`) exist in `Directory.Build.targets`, and
  its named tests exist.
- **Working tree:**
  - `sources/{Abstractions,Aggregates,Domain,Testing,Validation}` hold only untracked `obj/` or `bin/` leftovers; deleting them
    locally is harmless.
  - `EverySource.cs` is copied into three test projects; the v0.4 item "turn tests/Shared into a test-support project" covers
    it.
