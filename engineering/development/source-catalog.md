# Source catalog

*Last updated: 2026-12-17*

Each SCFD instance chooses which registered sources it ever uses. The image ships every registered source (the Ocharo
registry, the marketplace sites); the instance's own database records which of them are turned on. The console's
Sources page lists only turned-on sources, and Available lists the rest. Turning a source off disables it on that
instance: its rows, posts, captures, runs and settings stay, and it can be turned on again.

Code: the seam `IContentSourceCatalog` in `packages/Abstractions/Sources/`; the record, the gate fragment and the broker in
`packages/Module/Catalog/` (lead doc `catalog.md`); the routes in `packages/Hosting/Sources/`; the catalogs in
`sources/Module/Ocharo/` and `sources/Module/Marketplace/`; the `sources catalog` verb in
`service/Scfd.Api/Sources/`. Developer, 2026-11-21: "instance itself will be able to configure which sources
will be ever turned on - saved in db"; "we can remove afisha etc from this one - like disable not completely remove".

## Registered sources

Developer, 2026-12-09: SCFD registers only two sources, OLX's website (Haven) and Afisha's website (Ocharo), until they run
cleanly for a week. Every other reader project (Anons, BirBir, Caex, Craftfair, Domtut, Etagi, Hata, Immo, Joymee, Realt24,
Realting, SalomUy, Telegram, Uybor, Uzexpocentre, Instagram) stays in the solution with its own tests; the deployed host
no longer registers it and the catalogs no longer offer it. Nothing is deleted: no project, test project, data file or migration.

| Catalog | Registered set | Lives in |
|---|---|---|
| Ocharo | publisher `afisha`, channel type `Web` | `OcharoRegisteredSources.Current` (`sources/Module/Ocharo/`), read through `OcharoContentSourceRegistry.RegisteredRoutes` |
| Marketplace | site `olx_uz` | `MarketplaceRegisteredSites.Current` (`sources/Module/Marketplace/`) |

- Each catalog (entries, find, set-up) and each provisioner (setup) reads only its registered set. `OcharoContentSourceRegistry.Routes`
  and `MarketplaceProfiles` keep declaring every route and site, so the registry data checks and the reader, pipeline and
  registry-rule tests still cover them all.
- Before the v0.4 sync cutover, adding a broker in `AddOcharoEventContentSources` or `AddScfdListingContentSources`
  and including its publisher and channel type or site key in the registered set brings a reader back.
- At [cutover](../planning/version-track/v0.4/upsert-range.md#sources-without-a-package), include its registry
  package in the same change. Verify the stored source key and immutable fields on a database copy first.
  Only source IDs accepted by the committed sync can run on this host.
- A host that composes another set registers an `OcharoRegisteredSources` or `MarketplaceRegisteredSites` singleton, as the host
  tests do; the deployed host registers none and gets `Current`. The registration extensions perform no I/O.
- Before cutover, boot can insert an `off` record for a previously stamped key a catalog omits.
  After cutover, omission only excludes that source from this host's eligible set. Keep its stored rows and
  shared switch intact. See [registration and counts](../planning/version-track/v0.4/upsert-range.md#registration-and-counts).

## Entries

| Catalog | Entry | Key | 2026-11-21 |
|---|---|---|---|
| Ocharo registry (`ocharo-event-sources.json`) | a publisher with at least one channel in `mode` `reader` or `provider` | `ocharo.{contentPublisherId}`, e.g. `ocharo.afisha` | 57 entries |
| Marketplace (`MarketplaceProfile` sites) | a site | `marketplace.{siteKey}`, e.g. `marketplace.olx_uz` | 4 entries (BirBir's import and collection sites share `birbir_uz`) |

The 2026-11-21 counts are history: since 2026-12-09 only Afisha (`ocharo.afisha`, its web channels) and OLX (`marketplace.olx_uz`)
are offered.

- An entry is the unit the console and the developer name: a publisher (Afisha, ANONS) or a site (OLX, BirBir). Its
  channels or searches turn on and off with it; a channel's own choice stays with its pipeline (sections, pause).
- A registry wave adds entries by editing the data file; a new entry starts `new` on every instance, so a wave never
  starts collecting anywhere by itself.
- A publisher with no collectible channel (`planned`, `reference`, `manual`) is no entry, since nothing of it could run; a
  publisher or channel that is not registered is no entry or channel either.
- An Ocharo entry's sources land in the owning tenant's `ocharo-events` container, as `ocharo setup` puts them, one per host (an
  Instagram channel's host is its username, a Telegram channel's `tg:{username}`).
- A marketplace site's searches turn on and off with its entry, whichever profile lists them; its sources land in each profile's
  private container, one per site and intake mode, so a site with a collected and an import-only variant (BirBir) is one entry
  covering two sources.
- Listing the entries performs no I/O.
- Tests reach the sources the instance does not register through `EverySource`: in the unit tier the registered sets
  with nothing left out, in the integration tier a host with every source's provisioners.
- A marketplace import for a site whose entry is turned off is refused with `source-turned-off` and writes no capture,
  post or link; turning the entry on lets the same import through.
- A source row links to its entry through `scfd.content_source_settings.catalog_key`. A source with no key (one stored outside a
  catalog entry) stays outside the
  catalog and is listed and run as before.

## Every source has a publisher

Developer, 2026-11-25: every source has a publisher, a lone source included.

A **post publisher** is the organization or brand that publishes the material SCFD collects. A **post source** is a
site, channel, or feed from which SCFD collects that material. OLX is the publisher with the registry key `olx_uz`.
`www.olx.uz` is a source. The publisher row has a UUID `id` that sources reference through `content_publisher_id`.

- **Rule.** Every source belongs to a post publisher (`scfd.content_sources.content_publisher_id` is NOT NULL). A publisher's
  lone source still has one, named after the publisher's brand (`OLX`, `BirBir`, `Joymee`, `Domtut`).
- **Why.** The console's trail, the source header and the Sources list are built on `publisher > source`.
- **How a registry or profile declares it.** The Ocharo registry holds each channel under a publisher
  (`ocharo-event-sources.json` supplies the name and description). A marketplace profile's search names its
  `MarketplaceSite`, and the site's `ContentPublisher` and `Description` are the publisher of the source it sets up and what it says it is. A new registry channel or
  site names its publisher in the same record; the startup sync stores the publisher and then the source under it from the
  host's content package, and setup looks the stored source up. An existing source keeps its publisher, as it keeps its name.
- **No placeholder publisher.** Code supplies every source (removed 2026-12-06, developer: "remove the logic to register a
  source completely, we do it by code now"; "every source must have a publisher so we won't have a logic of placeholder
  publisher at all"). A source spec's `ContentPublisherKey` is required: the sync's source range stores a source only under
  a publisher its own package stored in the same sync (`PublisherNotStored` otherwise), and no publisher is derived from a URL. The old derivation (the handle as name,
  its snake_case slug as key) and its helper `RegistrationRules.SitePublisher` are gone; migration 055 filed the sources
  that stood without a publisher under their site's publisher once, and stays applied.
- **Key.** The publisher's logical registry identity, an organization's `OrganizationKey`. The registry supplies up to
  `OrganizationKey.MaxLength` (64) characters in lowercase snake_case. SCFD validates the supplied key. Publisher keys are unique across the SCFD database.
- **Name.** The publisher's display label. The current database also enforces case-insensitive name uniqueness.
- **Enforced** by `OcharoContentPublisherRuleTests` and `MarketplaceContentPublisherRuleTests` in `ScfdAdapters.Tests.Unit`: they
  load every registry route, preset seed and marketplace profile, run setup against the fake registry and fail naming a
  source filed under no known publisher.
- **`Other`.** The console's `Other` bucket is only a safety net for a source whose publisher the list does not return.

## Post source declaration and storage

A registry groups each source under its owning publisher. `ContentSourceSpec` carries, in order, the source's `Key`,
`ContentPublisherKey`, `Name`, `PlatformInstanceType`, `Url` and `ReadMethod`. The Module resolves the publisher's
UUID by key. `ContentSourceRegistration` adds SCFD policy to the declaration.

| Field | Holds |
|---|---|
| `Key` | The source's `ContentSourceKey`: snake_case, up to `ContentSourceKey.MaxLength` (64) characters, such as `olx_uz_website`; it need not start with the publisher's key. Categories target it. |
| `ContentPublisherKey` | The `OrganizationKey` of the content publisher that runs the source. |
| `Name` | The source's name; every source has one. |
| `PlatformInstanceType` | The platform the source publishes on. `Other` covers websites. Named platforms include `Telegram`, `Instagram`, `X`, `Facebook`, `WhatsApp`, `YouTube`, `Threads` or `TikTok`. |
| `Url` | The address the source is read from, absolute http or https, up to 2048 characters, in its exact absolute form (stored as declared, never rewritten). Required for every source. A website takes any such address; every other type takes exactly its platform's address (the table below). |
| `ReadMethod` | How the source is read, required for every source: `Page` (an HTML page and the posts it links; reads JSON-LD when present), `Sitemap` (every URL the site's sitemap lists), `Feed` (RSS, Atom or ICS) or `Api` (a provider's API). |

Package tests run ECA's `ContentSourceSpecChecks` over the declarations. `ContentSourceReadMethod` belongs to
ECA Domain. Platforms declares each `PlatformInstanceType` and its allowed methods through `PlatformReadMethods`.

| `PlatformInstanceType` | `Url`, exactly | Handle pattern | `ReadMethod` allowed |
|---|---|---|---|
| `Other` | any absolute http or https address | none | `Page`, `Sitemap`, `Feed`, `Api` |
| `Telegram` | `https://t.me/{channel}` | `^[a-z][a-z0-9_]{3,31}$` | `Page` |
| `Instagram` | `https://www.instagram.com/{account}/` | `^[a-z0-9._]{1,30}$` | `Api` |
| `X` | `https://x.com/{handle}` | `^[a-z0-9_]{1,15}$` | `Page` |
| `Facebook` | `https://www.facebook.com/{username}` | `^[a-z0-9.]{5,50}$` | `Page` |
| `WhatsApp` | `https://www.whatsapp.com/channel/{id}` | `^[A-Za-z0-9]{20,30}$` (case kept) | `Page` |
| `YouTube` | `https://www.youtube.com/@{handle}` | `^[a-z0-9._-]{3,30}$` | `Page` |
| `Threads` | `https://www.threads.com/@{handle}` | `^[a-z0-9._]{1,30}$` | `Page` |
| `TikTok` | `https://www.tiktok.com/@{handle}` | `^[a-z0-9._]{2,24}$` | `Page` |

Every source states its read method, a named-reader source included. A named web reader claims a web source by its host;
it does not look at the read method. So Uybor and Joymee state `Api`, the other named web readers state `Page`, a generic
site states `Sitemap`, Telegram states `Page` (the public `t.me/s` preview) and Instagram states `Api` (Business
Discovery).

[SCFD sources](../codebase/scfd.backend-services/packages/Module/Sources/sources.md) use
`scfd.content_sources.id` as the source UUID. The table requires a publisher ID and key. It enforces unique
source keys and unique `(platform_instance_type, url)` pairs. Pipelines reference this ID.
`scfd.content_source_settings` has its own primary key and a unique `content_source_id` foreign key.
`ContentSourceModel` carries the registered source and its host state to SCFD clients.

The [package sync](../codebase/scfd.backend-services/packages/Module/ContentPackages/content-packages.md)
may update a source's name, read method and registration status. A changed publisher, platform or URL on the
same key currently produces a conflict in the summary and leaves the source row unchanged.
At [cutover](../planning/version-track/v0.4/upsert-range.md#one-failure-at-the-sync-boundary), the conflict
fails the whole sync and stops startup.

An import-only marketplace site is a `Web` source registered with `Permission.Restricted`. The permission stays as it is
until the permission pass (developer, 2026-12-09: "we'll get to permissions and we may change them").

A page that carries JSON-LD is declared as `ReadMethod.Page`. The generic readers choose by the fetched document and the
source's read method, and the JSON-LD reader runs before the page reader, so a `Page` source reads JSON-LD when a page
carries it.

The Marketplace setup looks up each site's web source at `https://{site host}/` with the site's read method (`Api`
for Joymee and Uybor, `Page` for the others); an import-only site's source is `Permission.Restricted`. The Ocharo
setup looks up each profile's source: a web source read by `Sitemap` for the `generic-site` profile and by `Page` for a named
reader, a Telegram source at `https://t.me/{name}` read by `Page` and an Instagram source at
`https://www.instagram.com/{name}/` read by `Api`. `Render` has no specification because the reader finds a JavaScript-only
page while reading it.

## Publisher registration today

![Current publisher registration flow from registry setup to the source's publisher reference](../architecture/flows/publisher-registration.png)

- The setup paths and the publisher spec. [Ocharo setup](../codebase/scfd.backend-services/sources/Module/Ocharo/OcharoContentSourceProvisioner.cs) ·
  [Marketplace setup](../codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs) ·
  [ContentPublisherSpec](../codebase/scfd.backend-services/to-extract/eca/packages/Abstractions/ContentPublishers/Models/ContentPublisherSpec.cs)
- The host registration and field checks. [AddScfd](../codebase/scfd.backend-services/packages/Module/ScfdModuleServiceCollectionExtensions.cs) ·
  [Sync service](../codebase/scfd.backend-services/packages/Module/ContentPackages/Services/ContentPackageSyncService.cs) ·
  [Module broker](../codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs) ·
  [Registration rules](../codebase/scfd.backend-services/packages/Module/Registration/RegistrationRules.cs)
- The storage implementation and the indexes it relies on. [Publisher repository](../codebase/scfd.backend-services/packages/Module/ContentPublishers/Repositories/PostgresContentPublisherRepository.cs) ·
  [Name index](../codebase/scfd.backend-services/packages/Module/Migrations/042-drop-containers/Apply.sql) ·
  [Key index](../codebase/scfd.backend-services/packages/Module/Migrations/050-post-publisher-key/Apply.sql)

Only the [startup sync](../codebase/scfd.backend-services/packages/Module/ContentPackages/content-packages.md) writes
publishers, sources and categories, through the repositories' `UpsertRangeAsync`. Setup looks sources up. The following
registry ownership rules are design goals.

### Publisher registry convention

- Each publisher has its own registry package, which declares the publisher and every source it runs: the OLX.uz
  package holds `olx_uz`, its site, Telegram and Instagram sources and its category trees. Ocharo's 125 and
  Marketplace's 11 publishers each get a package. Hosts compose those packages.
- Each publisher key identifies one row across the SCFD database. SCFD requires a source, its publisher and
  its category bindings in the same registry. Adapters can ship separately. ECA allows cross-package references
  for other consumers.
- Registry tests check the supplied key syntax, name and description bounds and whitespace. Repositories
  validate the entities and input ranges.
- [SCFD sync](../planning/version-track/v0.4/upsert-range.md#publisher-key-ownership) treats the canonical
  publisher key as registry identity. Pin that key in each registry's tests and exercise all registries
  together. Each host checks only its loaded declarations before calling Files or writing rows.
- Reject duplicate claims by separate declarations and references outside a publisher's registry.
  Upsert by key and keep publisher IDs and links stable. Enforce immutable parent IDs and keys on write
  and readback. Cooperating syncs serialize database changes with the sync's own transaction-scoped lock.
- A package loaded alone under the same key is treated as the same publisher. Project names and package
  settings cannot independently establish ownership. [Independent registry verification](../planning/backlog.md#sources)
  is deferred until independently distributed registries share a writable store.

### Publisher registry sync design

Both provisioners write no publisher or source. Each looks its sources up by key among the ones this host's last sync
accepted (`EligibleContentSources`) and refuses with `Conflict` naming the key when one is not stored or its package
is not loaded; only the Afisha and OLX packages exist today, so setup of a source without a package refuses.

`Eca.Abstractions` owns the publisher spec. `Eca.Testing` supplies `ContentPublisherSpecChecks` to registry tests.
The Module's `ContentPublisherValidator` checks the row before writing. A package publisher that matches an existing
name under another key fails the sync with a conflict. Database uniqueness covers concurrent inserts.

### Publisher logo design

Each registry keeps its approved artwork in a UTF-8 `.svg` file and embeds it as an assembly resource. The registry
reads the resource once when building its declaration and supplies the bytes in `ContentPublisherSpec.Logo` as a Files
`FileContentSpec`. A registry's tests run `ContentPublisherSpecChecks`, which requires non-empty logo bytes within `MaxLogoSizeBytes` and a declared
type of `image/svg+xml`. `ContentPublisherConstants` owns the size and type values.

Ocharo and Marketplace bundle an SVG monogram for every publisher under their respective `PublisherLogos/` folders.
Each filename uses its publisher key. The sync requires the asset bytes before the host writes a
publisher. Review official artwork in v0.4.

SCFD stores the required Files ID in `ContentPublisherEntity.LogoFileId`. Package sync reuses a matching logo
or uploads the new bytes before its transaction, using the publisher key and SHA-256 for idempotency.
The [publisher repository](../codebase/scfd.backend-services/packages/Module/ContentPublishers/Repositories/PostgresContentPublisherRepository.cs)
persists the ID. [The publisher doc](../codebase/scfd.backend-services/packages/Module/ContentPublishers/content-publishers.md)
describes the upload.

Files currently delivers uploaded SVG originals as attachments. The logo delivery work covers serving verified
static SVG originals by URL so consumers can display them as images at any size.

## States

| State | Record | Sources page | Available | Runs, captures, AI, delivery |
|---|---|---|---|---|
| `new` | none, and no source set up | — | listed | nothing exists to run |
| `on` | `is_turned_on = true`, or none with a source set up | listed | — | as the source's own settings say |
| `off` | `is_turned_on = false` | hidden | listed, `Turned off {date}` | none |

## Record

Migration `019-source-catalog` (expand-only, lock-safe, as the migration lint requires):

- `scfd.catalog_sources`: `key text primary key`, `is_turned_on boolean not null`, `updated_at timestamptz not null`,
  `updated_by text not null` (an Identity subject, `operator-key`, `setup`, `existing` or `unregistered`)
- `scfd.content_source_settings.catalog_key text null`, indexed
- the rollback drops both

The record belongs to the instance, not to a tenant: Haven's instance and Ocharo's `harvest-dev` each keep
their own in their own database, and both list every registered entry.

## What an off source never does

A source is off when `scfd.catalog_sources` holds `is_turned_on = false` for its `catalog_key`; one SQL fragment states
it, and every gate reads it when it acts, not when the work was queued.

| Work | Gate | An off source |
|---|---|---|
| Scheduled runs | the scheduler's candidate query (`ScfdEngine.QueueDueAsync`) | is never a candidate |
| Manual runs, setup `--run`, run resume | `RunPlanner.QueueAsync`, `ModuleRunBroker` resume | refused with `source-turned-off` |
| Capture | the work claim (`ScfdEngine.ClaimAsync`) | leaves its queued work queued and unclaimed |
| Capture writes and imports | `ModulePostBroker.SaveCaptureAsync` | refused |
| AI: tags, extraction, subjects, re-runs, the Post Content Processing stage | the model-processing fragments (`PostgresPostTagsRepository.AutoSql`, `ModeSql`), re-checked at claim | reads as `off`: queues nothing, and drops queued work at claim as mode `off` does; `processing rerun` restores it |
| Image copies | the source-asset worker (`PostgresContentSourceAssetRepository`) | leaves its queued copies queued and unfetched |
| Delivery | the event writes and the selector scope | writes no event for a post whose every link is an off source |
| Section staging at boot | `ReconcileScfdContentSourceSectionsAsync` | is skipped |

- Turning off takes the scheduler lock the master pause takes; a step already in flight may finish.
- Turning on again resumes the source as it was: neither switch changes its pause, schedules, sections or
  model-processing mode.
- Nothing is deleted: rows, posts, captures, runs, subscriptions and their logs stay; events delivered before stay
  delivered, and turning off emits no `post.unmatched`.
- Eval runs over stored posts still run: they score a prompt and change no post and deliver nothing.

## Defaults

- Before the v0.4 sync cutover, each catalog stamps `catalog_key` on the sources it set up, matched by key or by type and
  URL, and writes `on` (`updated_by` `existing`) for each stamped key with no record. An existing
  record never changes, and a rerun changes nothing.
- Before cutover, a stamped key missing from every catalog gets an `off` record (`updated_by` `unregistered`)
  when it has none. Existing records stay unchanged.
- After cutover, limit stamping, switch defaults, section creation and stage seeding to committed source IDs.
  Skip these steps for an empty set. Never change shared switches because a host omits a package.
- On `harvest-dev`, Afisha, ANONS, CAEx, Uzexpocentre and Haven's listing sites stayed on until 2026-12-09; since then only
  Afisha and OLX are offered, and the stamped keys of the others read `off`.
- A fresh instance starts with every entry `new`.

## Who switches

- Platform operators only: `Scfd:Console:OperatorSubjectIds`, the operator API key and operator service clients.
  The switch needs the `ManageContentSources` policy; the catalog read needs the operator too, since it lists the whole
  registry, not one tenant's sources.
- A tenant caller sees neither the catalog nor Available; its Sources page leaves off sources out as well.

## API

| Route | Policy | Does |
|---|---|---|
| `GET api/content-sources/catalog` | operator | lists every entry: key, catalog, name, hosts, channel count, state, changed at and by, and the sources it set up (id, name) |
| `PUT api/content-sources/catalog/{key}` `{ "isTurnedOn": true }` | `ManageContentSources` | turns the entry on; a `new` entry is [set up first](#setting-up-on-turn-on) |
| `PUT api/content-sources/catalog/{key}` `{ "isTurnedOn": false }` | `ManageContentSources` | turns the entry off; a `new` entry gets an off record and nothing is set up |
| `GET api/content-sources/overview` | as before | leaves off sources out |
| `GET api/content-sources`, `GET api/content-sources/{id}` | as before | carry `catalogKey` and `isTurnedOn`; an off source still answers, so its page opens from Available |

- An unknown key answers 404. A set-up that fails answers 409 with its reason, and the record stays as it was.
- The verb `sources catalog [--state new|on|off]`, `sources catalog on <key>` and `sources catalog off <key>` does the
  same reads and switches for Wheelhouse Run, one JSON line each.

## Setting up on turn on

- A `new` entry turned on is set up through its catalog's provisioner with schedules off and model processing `off`,
  the defaults `ocharo setup` and `marketplace setup` use without `--schedules`.
- An Ocharo publisher lands in the pool (tenant `ocharo` follows it); a marketplace site lands in each
  profile that lists it, with that profile's searches on the site as pipelines.
- The source then reads Manual on Sources until its schedules are switched on in its Settings, or a setup with
  `--schedules` runs.
- An `off` entry turned on resumes as it was; one turned off before anything was set up is set up as a `new` one.

## Setup verbs

- `ocharo setup` and `marketplace setup` stamp `catalog_key` and turn on every entry they set up.
- A bulk setup (`ocharo setup` with no `--publisher`, `marketplace setup --profile`) skips an `off` entry and lists it under
  `skipped`, so it never turns an operator's deliberate off back on.
- `ocharo setup --publisher <id>` names the entry, so it turns that publisher on even when it was off.
- `POST api/ocharo/content-sources/setup` and `POST api/marketplace/{profile}/setup` follow the same rules.

## Console

- Collect › Sources lists the turned-on sources of the pool; the sidebar count counts only them.
- Collect › Available, for operators only, lists every `new` and `off` entry with search and the Cards/Rows switch:
  name, catalog (Events or Listings), hosts and channels; an off entry adds `Turned off {date}` and links to its
  sources. Each card has **Turn on**; its count sits in the sidebar.
- A catalog source's Settings tab reads "Turned on for this instance" with **Turn off**. A confirm names the entry and
  every source it covers, and says what stops and what stays; the console then opens Available.
- The Sources gallery's "Available only" toggle becomes "Active only": it hides paused and unavailable sources, which
  is a different question.
- The demo client seeds `new` and `off` entries, so Available renders in `pnpm dev:demo`.

## Limits

- Two publishers claiming one host would share one source row and the first publisher's key; the registry has none
  (each Instagram account and each Telegram channel is its own source).
- A source's favicon copy still fetches while it is off: one request per host, outside the posts.
- The catalog has no `packages/Client` broker: the console reads it over HTTP, and no product embeds it yet.

## Stored source lookup

- `IContentSourceCatalog` finds the stored sources of its entries by key, else by type and address
- the marketplace catalog finds a site's source by its source key, else by host, read method and mode
- the Ocharo catalog finds a source by key, address or shared site host
