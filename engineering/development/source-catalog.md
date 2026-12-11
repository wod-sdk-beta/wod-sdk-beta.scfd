# Source catalog

*Last updated: 2026-12-10*

Each SCFD instance chooses which registered sources it ever uses. The image ships every registered source (the Ocharo
registry, the marketplace sites); the instance's own database records which of them are turned on. The console's
Sources page lists only turned-on sources, and Available lists the rest. Turning a source off disables it on that
instance: its rows, posts, captures, runs and settings stay, and it can be turned on again.

Code: the seam `IPostSourceCatalog` in `packages/Abstractions/Sources/`; the record, the gate fragment and the broker in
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
| Ocharo | publisher `afisha`, channel type `Web` | `OcharoRegisteredSources.Current` (`sources/Module/Ocharo/`), read through `OcharoPostSourceRegistry.RegisteredRoutes` |
| Marketplace | site `olx_uz` | `MarketplaceRegisteredSites.Current` (`sources/Module/Marketplace/`) |

- Each catalog (entries, find, set-up) and each provisioner (setup) reads only its registered set. `OcharoPostSourceRegistry.Routes`
  and `MarketplaceProfiles` keep declaring every route and site, so the registry data checks and the reader, pipeline and
  registry-rule tests still cover them all.
- To register a source again: add its broker in `AddOcharoEventPostSources` or `AddScfdListingPostSources`
  (`services.AddScfdWebBroker<...>()`), and add its publisher ID (and channel type) or site key to the set. Nothing else changes.
- A host that composes another set registers an `OcharoRegisteredSources` or `MarketplaceRegisteredSites` singleton, as the host
  tests do; the deployed host registers none and gets `Current`. The registration extensions perform no I/O.
- An instance that already stamped an entry no catalog offers any more gets an `off` record at the next boot (`updated_by`
  `unregistered`, unless a record exists), so that source never schedules, captures or delivers (`catalog.md`).

## Entries

| Catalog | Entry | Key | 2026-11-21 |
|---|---|---|---|
| Ocharo registry (`ocharo-event-sources.json`) | a publisher with at least one channel in `mode` `reader` or `provider` | `ocharo.{postPublisherId}`, e.g. `ocharo.afisha` | 57 entries |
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
- A source row links to its entry through `scfd.post_sources.catalog_key`. A source with no key (one declared outside a
  catalog entry, or one an earlier release registered over HTTP: no route registers a source any longer) stays outside the
  catalog and is listed and run as before.

## Every source has a publisher

Developer, 2026-11-25: every source has a publisher, a lone source included.

A **post publisher** is the organization or brand that publishes the material SCFD collects. A **post source** is a
site, channel, or feed from which SCFD collects that material. OLX is the publisher with the registry key `olx_uz`.
`www.olx.uz` is a source. The publisher row has a UUID `id` that sources reference through `post_publisher_id`.

- **Rule.** Every source belongs to a post publisher (`scfd.post_sources.post_publisher_id` is NOT NULL). A publisher's
  lone source still has one, named after the publisher's brand (`OLX`, `BirBir`, `Joymee`, `Domtut`).
- **Why.** The console's trail, the source header and the Sources list are built on `publisher > source`.
- **How a registry or profile declares it.** The Ocharo registry holds each channel under a publisher
  (`ocharo-event-sources.json` supplies the name and description). A marketplace profile's search names its
  `MarketplaceSite`, and the site's `PostPublisher` and `Description` are the publisher of the source it sets up and what it says it is. A new registry channel or
  site declares its publisher in the same record; setup declares the publisher and then the source under it. An
  existing source keeps its publisher, as it keeps its name.
- **No placeholder publisher.** Code declares every source (removed 2026-12-06, developer: "remove the logic to register a
  source completely, we do it by code now"; "every source must have a publisher so we won't have a logic of placeholder
  publisher at all"). `PostSourceRegistration.Spec`'s `ContentPublisherKey` is required: the Module-internal declare
  (`IPostSourceDeclarations.DeclarePostSourceAsync`) fails with a validation error when none is named and with not found
  when that publisher is not declared, and no publisher is derived from a URL. The old derivation (the handle as name,
  its snake_case slug as key) and its helper `RegistrationRules.SitePublisher` are gone; migration 055 filed the sources
  that stood without a publisher under their site's publisher once, and stays applied.
- **Key.** The publisher's logical registry identity, an organization's `OrganizationKey`. The registry supplies up to
  `OrganizationKey.MaxLength` (64) characters in lowercase snake_case. SCFD validates the supplied key. Publisher keys are unique across the SCFD database.
- **Name.** The publisher's display label. The current database also enforces case-insensitive name uniqueness.
- **Enforced** by `OcharoPostPublisherRuleTests` and `MarketplacePostPublisherRuleTests` in `ScfdAdapters.Tests.Unit`: they
  load every registry route, preset seed and marketplace profile, run setup against the fake registry and fail naming a
  source filed under no known publisher.
- **Rows an earlier release registered over HTTP.** A source added at runtime before 2026-12-06, such as a user's feed or a
  site registered through `POST api/post-sources` (the route is gone), stays under the publisher it was filed under
  until moved: `PUT api/post-sources/{id}` with `{ "postPublisherId": "…" }` moves the source under a declared publisher
  (operator, `ManagePostSources`); no route declares a publisher or a source. Setup never moves it, so a source of a registry
  site filed under another publisher stays outside the Ocharo selector until moved.
- **`Other`.** The console's `Other` bucket is only a safety net for a source whose publisher the list does not return.

## Post source declaration and storage

A registry groups each source under its owning publisher. `ContentSourceSpec` carries, in order, the source's `Key`,
`ContentPublisherKey`, `Name`, `Type`, `Url` and `ReadMethod`. The host resolves the publisher's UUID and puts it in
`PostSourceRegistration` along with the declaration and host policy.

| Field | Holds |
|---|---|
| `Key` | The source's `ContentSourceKey`: snake_case, up to `ContentSourceKey.MaxLength` (64) characters, such as `olx_uz_website`; it need not start with the publisher's key. Categories target it. |
| `ContentPublisherKey` | The `OrganizationKey` of the content publisher that runs the source. |
| `Name` | The source's name; every source has one. |
| `Type` | The platform the source publishes on: `Web`, `Telegram`, `Instagram`, `X`, `Facebook`, `WhatsApp`, `YouTube`, `Threads` or `TikTok`. |
| `Url` | The address the source is read from, absolute http or https, up to 2048 characters, in its exact absolute form (stored as declared, never rewritten). Required for every source. A website takes any such address; every other type takes exactly its platform's address (the table below). |
| `ReadMethod` | How the source is read, required for every source: `Page` (an HTML page and the posts it links; reads JSON-LD when present), `Sitemap` (every URL the site's sitemap lists), `Feed` (RSS, Atom or ICS) or `Api` (a provider's API). |

The validator also checks the key's, the publisher key's and the name's shape and bounds. It refuses any address that is not
exactly its type's shape and any read method its type does not allow; a refused address is a failure on `Url` and a refused
pair a failure on `ReadMethod`. The social media package (`WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions`) owns the type and
read method enums, the allowed pairs (`PostSourceTypeConstants`) and each platform's host, address shape and handle pattern
(`TelegramConstants`, `InstagramConstants`, `XConstants`, `FacebookConstants`, `WhatsAppConstants`, `YouTubeConstants`,
`ThreadsConstants`, `TikTokConstants`).

| `Type` | `Url`, exactly | Handle pattern | `ReadMethod` allowed |
|---|---|---|---|
| `Web` | any absolute http or https address | none | `Page`, `Sitemap`, `Feed`, `Api` |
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

In SCFD, `scfd.post_sources.id` is the source's UUID and `post_publisher_id` is required. The stored source carries the
spec's fields: `key` (unique), `name` (required), `type`, `url` (the canonical absolute URI) and `read_method`. The unique
`(type, url)` pair identifies the address across the host, so two sources cannot read the same address. The EF mapping
widths come from `ContentSourceConstants` and `ContentSourceKey.MaxLength`, which the spec validator and the entity share. SCFD's own wire models keep the keys as plain strings; the typed keys end at the ECA boundary.

Registration stores the declared URL as given; the validator refuses any URL not already in its exact form (every type:
absolute http or https, no fragment, the string equals its `AbsoluteUri`, at most `MaxUrlLength`; Telegram exactly
`https://t.me/{channel}` with a lowercase 4-32 `[a-z0-9_]` channel; Instagram exactly `https://www.instagram.com/{account}/`)
and validates the supplied name and host settings before writing. It stages the source and its passive sections in one unit of work. A repeated key produces a conflict
that names the key, and a repeated type and URL produces a conflict that names the address.
`PostSourceModel` carries the registered source and its host state to SCFD clients.

An import-only marketplace site is a `Web` source registered with `Permission.Restricted`. The permission stays as it is
until the permission pass (developer, 2026-12-09: "we'll get to permissions and we may change them").

A page that carries JSON-LD is declared as `ReadMethod.Page`. The generic readers choose by the fetched document and the
source's read method, and the JSON-LD reader runs before the page reader, so a `Page` source reads JSON-LD when a page
carries it.

The Marketplace setup declares each site as a web source at `https://{site host}/` with the site's read method (`Api`
for Joymee and Uybor, `Page` for the others); an import-only site registers with `Permission.Restricted`. The Ocharo
setup declares each profile as a web source read by `Sitemap` for the `generic-site` profile and by `Page` for a named
reader, a Telegram source at `https://t.me/{name}` read by `Page` and an Instagram source at
`https://www.instagram.com/{name}/` read by `Api`. `Render` has no specification because the reader finds a JavaScript-only
page while reading it.

## Publisher registration today

![Current publisher registration flow from registry setup to the source's publisher reference](../architecture/flows/publisher-registration.png)

- The setup paths and declaration contract. [Ocharo setup](../codebase/scfd.backend-services/sources/Module/Ocharo/OcharoPostSourceProvisioner.cs) ·
  [Marketplace setup](../codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs) ·
  [ContentPublisherSpec](../codebase/scfd.backend-services/to-extract/eca/packages/Abstractions/ContentPublishers/Models/ContentPublisherSpec.cs)
- The host registration and field checks. [AddScfd](../codebase/scfd.backend-services/packages/Module/ScfdModuleServiceCollectionExtensions.cs) ·
  [Declaration interface](../codebase/scfd.backend-services/packages/Module/Registration/IPostPublisherDeclarations.cs) ·
  [Module broker](../codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs) ·
  [Registration rules](../codebase/scfd.backend-services/packages/Module/Registration/RegistrationRules.cs)
- The storage implementation and the indexes it relies on. [Publisher repository](../codebase/scfd.backend-services/packages/Module/PostPublishers/PostgresPostPublisherRepository.cs) ·
  [Name index](../codebase/scfd.backend-services/packages/Module/Migrations/042-drop-containers/Apply.sql) ·
  [Key index](../codebase/scfd.backend-services/packages/Module/Migrations/050-post-publisher-key/Apply.sql)

### Publisher registry convention

- Each publisher has its own registry package, which declares the publisher and every source it runs: the OLX.uz
  package holds `olx_uz`, its site, Telegram and Instagram sources and its category trees. Ocharo's 125 and
  Marketplace's 11 publishers each get a package. Hosts compose those packages.
- Each publisher key identifies one row across the SCFD database. A source from another registry can reference it.
- Registries supply final values. The host validates the key's syntax and the name and description's bounds and
  whitespace exactly as supplied.
- The host sync validates the combined declarations before writing any rows. A key claimed by two registries
  produces a validation error that identifies the key and both registries.
- Sync upserts by key for the owning registry, preserving the publisher ID and its source links on repeat sync. Store the
  owner with the publisher and enforce the same-owner condition on the write to cover concurrent syncs.
- Registry tests validate their real declaration data and local uniqueness. The host composition test loads
  its selected registries together. The storage test checks that another registry cannot overwrite the row or
  its owner. Both tests read ownership from the registry contract.

### Publisher registry sync design

Today, both provisioners create missing publishers through `IPostSourceDeclarations`, which inherits the
publisher operation from `IPostPublisherDeclarations`. Tests resolve the publisher-only interface directly.
When host sync owns publisher writes, provisioners can look up the saved publisher and the publisher declaration
interface can be retired.

`Sources.Abstractions` owns the publisher spec. `Sources.Validation` supplies its declarative rules through the
backend SDK's Foundation `IValidator<T>`. Registries can validate independently. SCFD validates the supplied values
before writing. Startup sync will check ownership and report validation failures with the owning registry and
publisher key. The database's unique key constraint guarantees one row even when writes race.

The current name fallback lets `olx_uz` find the legacy row keyed `olx`. The development cutover uses the
current registry keys and names, retires name matching and discards the superseded publisher data. Plan the
data cleanup and re-seed together in v0.4.

### Publisher logo design

Each registry keeps its approved artwork in a UTF-8 `.svg` file and embeds it as an assembly resource. The registry
reads the resource once when building its declaration and supplies the bytes in `ContentPublisherSpec.Logo` as a Files
`FileContentSpec`. `ContentPublisherSpecValidator` requires non-empty logo bytes within `MaxLogoSizeBytes` and a declared
type of `image/svg+xml`. `ContentPublisherConstants` owns the size and type values.

Ocharo and Marketplace bundle an SVG monogram for every publisher under their respective `PublisherLogos/` folders.
Each filename uses its publisher key. Publisher declarations require the asset bytes before the host writes a
publisher. Review official artwork in v0.4.

Consumers can serve the bytes directly or map them into their own storage. In SCFD's sync design, the host uploads
the `FileContentSpec` to FSS and assigns the returned file's GUID to `ContentPublisherEntity.LogoFileId`.
Use the publisher key and content fingerprint for the upload's idempotency key so retries
return the same file. Today the field is nullable and the publisher insert omits it. Before making the column required,
decide how SCFD hosts with FSS disabled can serve the registry-supplied assets.
[Publisher repository](../codebase/scfd.backend-services/packages/Module/PostPublishers/PostgresPostPublisherRepository.cs)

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
- `scfd.post_sources.catalog_key text null`, indexed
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
| Image copies | the source-asset worker (`PostgresPostSourceAssetRepository`) | leaves its queued copies queued and unfetched |
| Delivery | the event writes and the selector scope | writes no event for a post whose every link is an off source |
| Section staging at boot | `ReconcileScfdPostSourceSectionsAsync` | is skipped |

- Turning off takes the scheduler lock the master pause takes; a step already in flight may finish.
- Turning on again resumes the source as it was: neither switch changes its pause, schedules, sections or
  model-processing mode.
- Nothing is deleted: rows, posts, captures, runs, subscriptions and their logs stay; events delivered before stay
  delivered, and turning off emits no `post.unmatched`.
- Eval runs over stored posts still run: they score a prompt and change no post and deliver nothing.

## Defaults

- Existing sources stay on: at boot, each catalog stamps `catalog_key` on the sources it set up, matched by key or by type and
  URL, and writes `on` (`updated_by` `existing`) for each stamped key with no record. An existing
  record never changes, and a rerun changes nothing.
- A stamped key that no catalog offers any more (a source that is no longer registered) gets an `off` record
  (`updated_by` `unregistered`) when it has none; an existing record, off or on, never changes.
- On `harvest-dev`, Afisha, ANONS, CAEx, Uzexpocentre and Haven's listing sites stayed on until 2026-12-09; since then only
  Afisha and OLX are offered, and the stamped keys of the others read `off`.
- A fresh instance starts with every entry `new`.

## Who switches

- Platform operators only: `Scfd:Console:OperatorSubjectIds`, the operator API key and operator service clients.
  The switch needs the `ManagePostSources` policy; the catalog read needs the operator too, since it lists the whole
  registry, not one tenant's sources.
- A tenant caller sees neither the catalog nor Available; its Sources page leaves off sources out as well.

## API

| Route | Policy | Does |
|---|---|---|
| `GET api/post-sources/catalog` | operator | lists every entry: key, catalog, name, hosts, channel count, state, changed at and by, and the sources it set up (id, name) |
| `PUT api/post-sources/catalog/{key}` `{ "isTurnedOn": true }` | `ManagePostSources` | turns the entry on; a `new` entry is [set up first](#setting-up-on-turn-on) |
| `PUT api/post-sources/catalog/{key}` `{ "isTurnedOn": false }` | `ManagePostSources` | turns the entry off; a `new` entry gets an off record and nothing is set up |
| `GET api/post-sources/overview` | as before | leaves off sources out |
| `GET api/post-sources`, `GET api/post-sources/{id}` | as before | carry `catalogKey` and `isTurnedOn`; an off source still answers, so its page opens from Available |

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
- `POST api/ocharo/post-sources/setup` and `POST api/marketplace/{profile}/setup` follow the same rules.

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
