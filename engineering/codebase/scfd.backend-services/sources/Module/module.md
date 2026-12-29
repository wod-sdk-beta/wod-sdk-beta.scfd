# ScfdAdapters.Module

Source composition over Scfd.Module. Two extensions register what runs: `AddOcharoEventContentSources` (Afisha's
website broker, Ocharo's filters, provisioner and catalog) and `AddScfdListingContentSources` (OLX's website broker and
content package, the listing filter, the rental-terms processors, the marketplace provisioner, catalog and importer).
Posts already stored from sources no host collects keep their rules: the first extension also registers Craftfair's and
Uzexpocentre's deadline mappers and Instagram's signed media hosts.
The registry also routes readers that no host registers today: ANONS, CAEx, Craftfair/Hunarmand, Uzexpocentre, the
Telegram preview reader (`telegram-preview`, one source per channel, type `Telegram`, URL `https://t.me/{username}`)
and the generic routes (`generic-feed`, `generic-page`, `generic-site`, over the generic readers). The module also
holds a capture cadence per profile (cron `0 1,7,13,19 * * *` in `Asia/Tashkent` unless a profile names its own), the
`ocharo-fashion-v1` delivery filter (rules), the `ocharo-relevance-v1` filter (rules plus a post the model tagged
`type:event` and `domain:style-fashion` at a score of 0.5 or above; `engineering/development/post-tags.md` § No relevance
verdict), Ocharo's one
selector, `ocharo-selector.json` (`OcharoSelector`: the clauses it follows and the registry publishers whose posts count,
or `followRegistry` for every provisioned publisher, resolved to the instance's content publishers at setup) and explicit
repeatable source setup (`Ocharo/`); every marketplace site's listings (the readers: `engineering/architecture/package-registry.md`
§ Source readers), the `marketplace-listing-v1` filter and repeatable marketplace profiles such as Haven's (`Marketplace/`,
`AddScfdListingContentSources`, `MarketplaceProvisioner`). OLX's category rows are mapped by the binding its content
package declares (`engineering/development/source-categories.md` § The category entity).

Not packable: `Scfd.Api` references this project and the image ships it.

```csharp
// After the SCFD engine, readers, posts and delivery registrations:
services.AddOcharoEventContentSources();
// Explicit operator operation, through a scope:
await provisioner.EnsureAsync(enableSchedules: false);
// The same, plus the tenant's `ocharo-events` selector subscription (it follows every publisher the instance provisions):
await provisioner.EnsureAsync(selector: true);
```

`MarketplaceProvisioner.EnsureAsync` takes the collected sources' model-processing mode (`off|manual|auto`; `allowAi` is the alias that opens `off` sources to
`auto`) and sets it on them; the setup verb and route pass none; import-only sources stay `off`.

`selector: true` creates `ocharo-events` once and keeps it as it is afterwards, so a client's edits survive;
`selectorReset: true` puts the file's selector back as a selector change by `ocharo setup`, and a file equal to the stored
selector keeps the version. The per-pipeline `ocharo-fashion-v1` subscriptions keep being created beside it until they retire.

Uses SCFD's migrations and PostgreSQL. It declares no schema of its own or example capability.

## Ocharo setup

- `OcharoContentSourceProvisioner.EnsureAsync` writes no publisher, source or category: it creates the tenant and filtered
  subscriptions on the sources the startup sync stored; repeat calls reuse identities. An Afisha channel's `targetKey` in
  `ocharo-event-sources.json` names its target in Afisha's plan: setup finds that pipeline by source and target key and never
  creates it or changes its limits or cadence. A channel without a `targetKey` belongs to a source without a plan, and setup
  creates its missing pipeline. It looks each
  selected source up by key among the sources this host's last sync accepted, before any write, and answers `Conflict` naming the key
  when one is not stored or its package is not loaded on this host. A target without a stored pipeline answers `Conflict` too,
  before any write. Run it through one operator host at a time.
- DI builds the provisioner (internal) from the registry, the host's `EligibleContentSources`, the internal
  `IContentSourceModeService` and `IPipelineScheduleService`, `IDeliveryBroker`, the host's `PipelinePlanDeclaration`s, the instance's
  `IContentSourceCatalogRecords` (or none) and `OcharoRegisteredSources` (or `Current`).
- Cadences start disabled unless `enableSchedules`, which on a planned pipeline only turns on the capture and check rows it
  holds and its plan declares. On an unplanned one a request also switches on the registry cadences of pipelines that
  already exist, keeping any row they hold (a tuned interval, or the old fixed six hours) and adding the rows they lack.
  The channel's profile gives the capture cadence (four daily windows on a cron by default); a check, where the
  profile declares one, runs every 24 hours.
- `tenantSlug` names the owning tenant, `ocharo` by default; another slug gives that tenant its own subscriptions over the
  same shared pool, such as an isolation probe.
- `modelProcessing` sets the mode of every selected source, through `IContentSourceModeService`, which updates the mode and
  `updated_at` of its settings row and nothing else. Without it a source keeps its stored mode (the sync seeds a new one with
  the configured default), so a source an operator switched to `manual` or `auto` never makes a later setup refuse.
- `selector` binds the shipped selector file to the instance's content publishers and creates the tenant's `ocharo-events`
  subscription over it, live from now on; one that exists, whatever its state, is kept as it is so a
  client's edits survive. A file that lists its publishers needs every one to have a content publisher, so a selected setup
  that skips one refuses before the subscription is touched; a file that follows the registry binds every provisioned
  publisher and refuses only when there is none.
- `selectorReset` puts the file's selector back on an existing subscription as a selector change by `ocharo setup` and
  requires `selector`; an equal selector keeps the current version, and an archived subscription is left as it is.
- Only registered sources are set up (`OcharoRegisteredSources`): a publisher or channel type outside the set is no
  collector, and naming its publisher is refused as an unavailable one.
- With the catalog records every publisher entry setup sets up is stamped on its sources and turned on (`setup`). A setup
  that names no publisher skips the entries the instance turned off, lists their keys in `OcharoSetup.Skipped` and leaves
  them off; naming a publisher (`contentPublisherIds`) turns that entry on even when it was off. `recordCatalog` false leaves
  the stamping and the record to the caller, as the catalog's own set-up does.
- Status reads what setup owns on a target and writes nothing: the tenant and each selected channel's pipeline with its
  schedules. A tenant setup has not created answers `NotFound`; a channel without a pipeline reads as a row with no
  pipeline. With no publishers selected it lists every default channel and every other channel a selected setup provisioned,
  such as CAEx's calendar.
- A source's console name: a site by its host without `www.`, a Telegram channel by its `@username`, an Instagram account
  by its username, a feed by its host.
- A channel's source specification takes the profile's type and read method at the address `TryReadUrl` reads from the
  seed: `https://www.instagram.com/{username}/` for an Instagram account, `https://t.me/{username}` for a Telegram channel,
  the seed itself for a feed, the site's root for any other web source.
- Setup takes a specification's source by key among the accepted ones. Status and catalog reads also fall back to the one
  at its address, else a web source at the same host read the same way.
- A generic route key (`generic-feed`, `generic-page`, `generic-site`) names the generic adapter of one read method from
  `AddScfdReaders()`. A source reaches its adapter by its [binding](../../packages/Module/Engine/engine.md#reader-binding), never by
  the profile key: a host that registers such a channel binds the read method (`BindGenericReaders`), and a source a named
  reader is bound to runs that reader, whatever the channel's key says. `Scfd.Api` binds no generic reader.
- The switch keeps the section's staged path: an existing capture row on a staged section stays disabled so it can be reused
  later, and a pipeline whose schedules went off automatically (`PipelineModel.AutoOff`) gets none and stays as it is until an
  operator turns a row back on.
- `instagramHourly` states a cadence and a limit, so it is no switch: it writes the pipeline through `UpdatePipelineAsync`, over the
  values read just before.

## What setup leaves alone

Both setups keep what an operator decided, and say so (`SetupLookup`, `ScheduleProvisioning`):

- Setup's only write to a pipeline that exists, `instagramHourly` aside (it saves over the values it just read, so an operator's
  save between the two is lost), is `IPipelineScheduleService.TurnOnAsync`, which turns the asked rows on as they are
  stored at that moment. A name, limit, cadence or switch an operator saves, or a newer plan another host syncs, while setup
  runs stays. Setup then reads the pipeline again, so its answer tells what is stored.
- A row the plan dropped is not asked for, so it stays off even when an operator gave it another cadence and the sync
  therefore kept that cadence.
- A schedule an operator turned off stays off, also with `enableSchedules`: `ScheduleModel.TurnedOffAtUtc` tells it from a planned
  row nobody touched, and the registration lists its kind in `SchedulesLeftOff`. `pipelines schedule … --off` and a stage save that
  says off leave the mark on any row, a pipeline update only on a row that was on. Turning the row on again clears it.
- A subscription setup made earlier is reused whatever its status, an active one before a suspended one before an archived one,
  and `SubscriptionStatus` reports it. Setup never replaces it, never resumes it and never makes a second one beside it.
- The setup verbs print both on stderr and in their JSON line.
- A listing import needs an active subscription and answers `Conflict` for any other.

## Ocharo selector and filters

- `OcharoSelector.Resolve` binds the selector file to the instance's content publishers, matching a publisher by its
  key (the registry's publisher id), never by name; every resolved reference carries the registry's `contentPublisher` ID and
  `sourceName`.
- A listed selector binds the publishers `ContentSources` lists, in that order, and answers a validation error naming the first
  one the instance lacks. A selector that follows the whole registry binds every provisioned publisher in registry rank
  order, uses any listed entries as per-publisher context overrides, skips a listed one that is not provisioned and answers
  a validation error when the instance holds none.
- `ocharo-relevance-v1` selects what `ocharo-fashion-v1` selects plus an event the model tagged under `style-fashion`: the
  post carries tier `SmallModel` tags `type:event` and `domain:style-fashion`, each scored at `MinConfidence` (0.5) or above.
  The tags overlay writes every ancestor of a node, so a post tagged `style-fashion/womens-fashion` carries
  `domain:style-fashion` too.
- The model's confidence is the score every tag of its answer carries; a rule's tag (tier `Rules`) carries none and never
  counts. With tagging off no post carries a model tag, so the filter selects exactly what the rules select.
- Another product's pair, such as Haven's `listing` + `real-estate`, stays out of Ocharo's feed.
- The key stays `ocharo-relevance-v1`, which stored subscriptions reference.

## Marketplace setup

- `MarketplaceProvisioner.EnsureAsync` creates what the profile names and is missing, for the registered sites only: a search
  on a site outside the set is left alone. It writes no source: each site's source is looked up by key among the sources this
  host's last sync accepted, and a source not stored or not accepted answers `Conflict` naming the key.
- An OLX search names its target in OLX's plan (`MarketplaceSearch.TargetKey`): setup finds that pipeline by source and target
  key and never creates it or changes its limits or cadence, so Haven and Listings share one pipeline whichever is set up
  first. A target without a stored pipeline answers `Conflict` before any write. A search without a target key belongs to a site
  without a plan, and setup creates its missing pipeline with the profile's limits and cadence.
- Schedules start disabled unless requested. A request turns on the capture and check rows a planned pipeline's plan
  declares, and the profile's cadences of an unplanned one that already exists, keeping an operator-tuned interval.
- Repeat calls reuse identities and issue no key unless `keys` asks. Run it through one operator host at a time: the registry
  rejects conflicting creates.
- Collected sources start closed to models (`Off`); `modelProcessing` sets the mode of every collected source as `OcharoContentSourceProvisioner.EnsureAsync` does, and without it an existing source keeps its mode. `allowAi` alone is
  the older switch: it opens a closed collected source to `Auto` and never changes a `manual` or `auto` one; with
  `modelProcessing` it is refused unless that is `Auto`. Import-only sources keep their mode.
- `siteKey` names one site as the catalog names an entry: only that site's searches, wherever the profile lists them, and
  its entry turns on even when it was off; none sets up the whole profile. A whole-profile setup skips the entries the
  instance turned off and lists them in `MarketplaceSetup.Skipped`.
- `recordCatalog` stamps the instance's catalog key on the sources setup sets up and turns their entries on (`setup`); false
  leaves both to the caller, as the catalog's own set-up does. Without the catalog records setup neither stamps nor skips.
- A site's source is the one with its key among the accepted ones; a collected source takes the requested model-processing
  mode. Status and catalog reads fall back to the web source at the site's host that is read the same way and is import-only
  exactly when the site is.
- An import-only site's source sits at `/import`, so it does not share an address with the collection source of the same host;
  setup tells the two apart by that path.
- Status reads what setup owns for a profile and writes nothing: a tenant setup has not created answers `NotFound`; a search
  without a pipeline reads as a row with no pipeline.
- The consumer's `events:read` key is issued or rotated as `keys` asks; setup reports the newest active one, with its secret
  only when this call issued it.
- `MarketplaceProfile.Limits` bounds the pipelines of sites without a plan: a run's page count includes every ad detail it reads, so `MaxPages` is the items plus a few
  search pages; `MaxItems` is what bounds a run. An OLX search page weighs about 2 MB.
- `MarketplaceListingFilter` delivers listings only: a search page, an article or an unrecognised post stays out. Lifecycle
  events of a post the subscription already received (`link.state`, merges) pass regardless, as for every filter; a revision
  that only adds or changes the post's tags, whatever wrote them (a section's implied tags, a model answer), raises no
  `post.changed`, since the subscriber reads the listing, not Layer 1.
- `MarketplaceProfiles.Haven` (`rent-res`): category slugs as OLX's own category tree names them (read
  2026-11-14). Haven v1.0 read every Tashkent apartment and ListingShelf the same category; rent-only categories leave sales
  out before classification.
- `MarketplaceProfiles.Listings` (`listings`) is a local sample for a schema analysis of the posts' own fields, with no AI:
  every catalog of OLX, Joymee, HATA, Realting, Realt24, SalomUy, Etagi and Immo, rent and sale where the site has both;
  Uybor is left out while its route changes.
- The sample is collected in two stages per search. Registration caps a run's pages at 100, and a capture run counts every ad
  it reads as a page, so a capture run never reaches 500 ads: a Post Preview Capture run (catalog pages only, bounded by
  `MaxRequests`; 80 pages hold at least 500 ads on every catalog, Joymee's eight a page included), then a Post FollowUp
  Capture run that reads `MaxItems` (500, the batch cap) pending ads. Immo's apartment catalog yields its ads on the catalog
  pages, so its preview run saves them directly; Etagi's rent catalog holds 74 ads, so its sale search carries the source.
  Budgets allow a 500-ad run at a five-second pace on a host two searches share. On OLX the plan's limits hold (60 ads a run),
  so its sample grows over several runs unless an operator raises the pipeline's limits.
  Setup takes only the registered sites' searches, so of this profile it provisions OLX's.
- A site with an import-only and a collected source gives each its own source-key suffix (`{site key}_{suffix}`), so the two
  keys differ.

## Rental terms

- `RentalTermsDefinition` names the versioned OLX rental-terms use case; the answer types, their wire options and the evidence
  check live in the module's `PostExtraction` lane, which embeds the same terms in `extract-listing`.
- `RentalTermsV2Processor` keeps the checked answer of a link whose description did not change (a price or photo edit) under
  the same route and prompt, so a newer capture does not pay the model again.
- The spend guard (`Scfd:Processing:Budget`), when the host composes it, stops the model call at its limit and the stage
  reports its unavailable outcome, so a later run retries once the window resets. A wait for room under the limit that
  takes a third of the step defers the reading instead, so the model keeps the rest of the step to answer in.
- The shared cache only validates schema; the evidence-checked result is stored and reused in SCFD.
- A result names the description it answers by the lowercase hex SHA-256 of the whole saved text, not only the part sent to
  the model, as the evidence check reads both.
