# wod-sdk-beta.scfd — Package registry

*Last updated: 2026-12-29*

> Every package this repo packs (publishing paused 2026-12-11, manual dispatch only), one version line per registry, then the source readers that ship only inside the
> image. Layer rules: wod-ws/conventions/development/repo/structure/domain-structure.md § Layers.
> This is the one package inventory: [All projects](#all-projects) is generated from the solution, and CI fails while it or
> the rows of the two tables drift (`engineering/scripts/package-registry.sh`).

| Package | Layer | References | Heavy deps | Forms | Consumers |
|---|---|---|---|---|---|
| `WoD.Sdk.Beta.Be.Scfd.Domain` | domain | BCL | none | all | SCFD Abstractions and its consumers |
| `WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions` | contract | Kernel, `Eca.Abstractions`, `Scfd.Collection.Abstractions` | none | all | SCFD Abstractions and SourceCollection.Aggregates |
| `WoD.Sdk.Beta.Be.Scfd.SourceCollection.Aggregates` | stored model | SourceCollection.Abstractions, core, staged Core and Data.Abstractions | key validation | 1 | SCFD Module |
| `WoD.Sdk.Beta.Be.Scfd.Abstractions` | contract | SCFD Domain, SourceCollection.Abstractions, `Eca.Abstractions`, `Scfd.Collection.Abstractions`, `Scfd.Delivery.Abstractions`, the AI contract `WoD.Sdk.Beta.Be.Ai.Abstractions` and the kernel `WoD.Sdk.Beta.Be.Abstractions` | none | all | product Domain/Application projects and `sources/*` |
| `WoD.Sdk.Beta.Be.Scfd.Validation` | request rules | Abstractions, core, staged Core | FluentValidation (via core) | 1 | SCFD Module and Testing |
| `WoD.Sdk.Beta.Be.Scfd.Module` | forms | Abstractions, Validation, SourceCollection.Aggregates, staged Data.Abstractions, `Scfd.Collection`, ECA social media contracts, core (Npgsql, EF Core, SQL migrator), Identity.Auth, the AI contract `WoD.Sdk.Beta.Be.Ai.Abstractions` (post-tags, extraction) and the staged AI packages, AngleSharp, Cronos, ASP.NET shared framework | HTML parser; no browser engine | 1 | products (Form 1), `sources/Module`, both hosts |
| `WoD.Sdk.Beta.Be.Scfd.Client` | forms | Abstractions, core and staged Core, Identity.Auth, ASP.NET shared framework | none | 2, 3 | Events, Haven, the ListingShelf view |
| `WoD.Sdk.Beta.Be.Scfd.Hosting` | hosting | Module, core, Identity.Auth, Identity.Client, Files.Client, ASP.NET shared framework | optional durable BFF session cache; no source or provider dependency | 2, 3 | `service/Scfd.Api`, `service/Scfd.RealEstate.Api` |
| `WoD.Sdk.Beta.Be.Scfd.Testing` | test kit | Abstractions, Validation, `Eca.Testing`, `WoD.Sdk.Beta.Be.Testing`, ASP.NET shared framework; declared exception: core `WoD.Sdk.Beta.Be` for its keyset paging (`Web.Contracts.Paging` in the fakes) | xunit (via be Testing) | all | test projects |
| `WoD.Sdk.Beta.Be.Eca.Domain.ToExtract` | domain (ECA, to-extract) | BCL | none | all | Eca.Abstractions, `WoD.Sdk.Beta.Be.Platforms.Abstractions.ToExtract` (the read methods each platform declares, one way) |
| `WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract` | contract (ECA, to-extract) | `Eca.Domain`, kernel and staged kernel, Files, OMD and Platforms abstractions | none | all | SCFD Abstractions, `Scfd.Collection.Abstractions`, ECA Testing and packages declaring publishers, sources and category bindings |
| `WoD.Sdk.Beta.Be.Eca.Testing.ToExtract` | test kit (ECA, to-extract) | Eca.Abstractions, `WoD.Sdk.Beta.Be.Testing.ToExtract`, `WoD.Sdk.Beta.Be.Omd.Testing.ToExtract`, `WoD.Sdk.Beta.Be.Ore.Testing.ToExtract` (project references, not packed) | xunit (via Testing.ToExtract) | all | `Scfd.Collection.Tests.Unit` (OLX), `Eca.Testing.Tests.Unit`, `Scfd.Testing`, every content source category registry's tests |
| `WoD.Sdk.Beta.Be.Ai.Abstractions.ToExtract` | contract (AI, to-extract) | BCL | none | all | `WoD.Sdk.Beta.Be.Ai.Budgets.ToExtract`, Scfd.Module |
| `WoD.Sdk.Beta.Be.Ai.Budgets.ToExtract` | edge (AI, to-extract) | `WoD.Sdk.Beta.Be.Ai.Abstractions` and its staged additions, staged Core, ASP.NET shared framework | none | all | Scfd.Module ([AI](../codebase/scfd.backend-services/to-extract/ai/ai.md)) |
| `WoD.Sdk.Beta.Be.Omd.Testing.ToExtract` | test kit (OMD, to-extract) | `WoD.Sdk.Beta.Be.Omd.Abstractions.ToExtract`, `WoD.Sdk.Beta.Be.Testing.ToExtract` | xunit (via Testing.ToExtract) | all | `WoD.Sdk.Beta.Be.Eca.Testing.ToExtract`, `Omd.Testing.Tests.Unit` |
| `WoD.Sdk.Beta.Be.Ore.Testing.ToExtract` | test kit (ORE, to-extract) | none | none | all | `WoD.Sdk.Beta.Be.Eca.Testing.ToExtract`, `Ore.Testing.Tests.Unit` |
| `WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions` | contract (Collection family) | `Eca.Abstractions`, the kernel `WoD.Sdk.Beta.Be.Abstractions` | none | all | SCFD Abstractions, `Scfd.Collection`, `Scfd.Collection.Testing`, `Scfd.Sources.Olx`, registry consumers that read one registry without SCFD |
| `WoD.Sdk.Beta.Be.Scfd.Collection` | edge (Collection family) | Eca.Abstractions, Scfd.Collection.Abstractions, core, staged Core, ASP.NET shared framework | none | all | Scfd.Module, `Scfd.Sources.Olx`, `ScfdAdapters.Integrations`, products that read one registry without SCFD |
| `WoD.Sdk.Beta.Be.Scfd.Collection.Testing` | test kit (Collection family) | Scfd.Collection.Abstractions, Eca.Abstractions, `WoD.Sdk.Beta.Be.Testing` | xunit (via be Testing) | all | `Scfd.Collection.Tests.Unit`, `Scfd.Collection.Tests.Architecture`, test projects |
| `WoD.Sdk.Beta.Be.Scfd.Sources.Olx` | edge (OLX source) | Eca.Abstractions, Scfd.Collection.Abstractions, Scfd.Collection, AngleSharp | HTML parser; no browser engine | all | `ScfdAdapters.Olx`, products that read one registry without SCFD |
| `WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions` | contract (Delivery family) | none (BCL only) | none | all | SCFD Abstractions and through it Module, Client, Hosting and Testing; products that query posts without SCFD |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions.ToExtract` | contract (to-extract, social media) | the eight platform projects `WoD.Sdk.Beta.Be.Eca.SocialMedia.{Platform}.Abstractions` (below) | none | all | Scfd.Module, `ScfdAdapters.Telegram`, `ScfdAdapters.Instagram`, `ScfdAdapters.Module`; the social media repo once it exists |
| `@wod-sdk-beta/fe-scfd` | fe | peers `@wod-sdk-beta/fe` `>=0.0.97 <0.1.0`, `lucide-vue-next`, `vue` | none | all | `apps/web`, consoles and product admin pages |

Every `*.ToExtract` row is a to-extract project: named for the package it becomes plus `.ToExtract` (developer, 2026-12-14), `IsPackable` false, used as a project library until the repo is refined and the pieces are pushed; `verify-release-packages.sh` rejects a packed package whose nuspec depends on one. The Collection family and the Delivery family release on the same `be-v*` line. [Family layout](../development/sources-family.md)

[ECA](../codebase/scfd.backend-services/to-extract/eca/eca.md) owns portable declarations and conformance tests.
[SourceCollection.Abstractions](../codebase/scfd.backend-services/packages/SourceCollection.Abstractions/README.md)
exposes the public models. [SourceCollection.Aggregates](../codebase/scfd.backend-services/packages/SourceCollection.Aggregates/README.md)
owns publisher, source, settings and category entities, repository contracts and entity validators.
[Scfd.Module](../codebase/scfd.backend-services/packages/Module/ContentPackages/content-packages.md) owns the
PostgreSQL implementations and startup sync. The existing SCFD tables and migration history stay in place.

`WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions` opens the Delivery family, the feed-delivery and querying side listed after Sources and
Collection: it lives in `delivery/Abstractions` and holds `PostQueryConstants` (`DefaultPostsLimit`, `MaxPostsLimit`,
`MaxPostImages`, `OverviewDays`), since a source does not define how much a query returns. It references the SDK and the
earlier families only (an MSBuild error in `Directory.Build.targets`, and `verify-release-packages.sh` on the nuspec).

`WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions.ToExtract` groups the eight network projects below.
`ContentSourceReadMethod` lives in ECA Domain. Platforms defines the address shapes and allowed read
methods. SCFD consumes those contracts. ECA has no dependency on SCFD.
(wod-ws `conventions/development/repo/structure/domain-structure.md` § To extract)

The eight platform projects are bound for the same social media repo: `WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Abstractions.ToExtract`, `.Instagram.Abstractions`,
`.X.Abstractions`, `.Facebook.Abstractions`, `.WhatsApp.Abstractions`, `.YouTube.Abstractions`, `.Threads.Abstractions` and `.TikTok.Abstractions`
(`WoD.Sdk.Beta.Be.Eca.SocialMedia.{Platform}.Abstractions`), one per platform under `to-extract/eca/packages/SocialMedia/{Platform}/Abstractions/`
(developer, 2026-12-11: "we'll have each platform in a separate package ... we can stop on Abstractions only"). Each holds that platform's
`{Platform}Constants` (host and the network facts besides the address shape; the address prefix, suffix, handle pattern and compiled regex live in Platforms' `PlatformAddressShapes`). They are not packed yet and reference
only Platforms (`CheckSocialMediaPlatformIsolation`, an MSBuild error in `to-extract/eca/Directory.Build.targets`); `SocialMedia.Abstractions` references all eight, and
SCFD takes them through it. See `to-extract/eca/packages/SocialMedia/Abstractions/README.md`.

`WoD.Sdk.Beta.Be.Omd.Abstractions.ToExtract` is bound for the `wod-sdk-beta.omd` repository: it lives in `to-extract/omd/packages/Abstractions/` and
holds the organization, `OrganizationKey` and brand contracts. SCFD references it as a class library; it is not packed yet and references no SCFD
project or package (an MSBuild error in `to-extract/omd/Directory.Build.targets`). Its test kit `WoD.Sdk.Beta.Be.Omd.Testing.ToExtract`
(`to-extract/omd/packages/Testing/`, not packed) holds the organization and brand spec checks. See `to-extract/omd/omd.md`.

`WoD.Sdk.Beta.Be.Ore.Urls.ToExtract` is bound for the `wod-sdk-beta.ore` repository: it lives in `to-extract/ore/packages/Urls/` and
holds `UrlParts` (`AbsoluteOf`, `HostOf`, `Normalize`). Nothing references it since ECA's category routes moved to one canonical
format read by the kernel's `EnumRoutes<TEnum>` (developer, 2026-12-13); it is not packed yet and references no other project or package (`CheckOreIsolation` in
`to-extract/ore/Directory.Build.targets`). Its test kit `WoD.Sdk.Beta.Be.Ore.Testing.ToExtract` (`to-extract/ore/packages/Testing/`, not packed) holds the
URL checks (`UrlChecks`) the ECA test kit runs on a content source's address. See `to-extract/ore/ore.md`.

`WoD.Sdk.Beta.Be.Abstractions.ToExtract` holds the pieces bound for the core kernel package `WoD.Sdk.Beta.Be.Abstractions` (repository
`wod-sdk-beta.be`, folder `src/Abstractions/Foundation/`): it lives in `to-extract/be/packages/Abstractions/` and holds
`EnumDisplayNameAttribute` and `EnumDisplayNames<TEnum>` (`Foundation/Naming/`: the English display name of an enum member) and the
append-only enum pieces (`Foundation/Enums/`: `AppendOnlyAttribute`, `RetiredAttribute`, `RetiredByAttribute` and
`EnumRetirements<TEnum>`, which ECA's category registry reads retirement through), the enum routes and the enum tree and map (`ParentAttribute` with
`EnumTree<TEnum>`, `MapsFromAttribute` with `EnumMap<TSource, TTarget>`, which the registry composes for its internal tree and its
map), in the namespaces the kernel will own, so
extraction moves the files and renames nothing. It cannot take the kernel's exact name, because ECA already references
the kernel package of that name. `Eca.Abstractions` references it as a class library; it is not packed, is BCL-only and references
no project or package (`CheckBeIsolation` in `Directory.Build.targets`). See `to-extract/be/be.md`.

`WoD.Sdk.Beta.Be.Testing.ToExtract` holds the pieces bound for the core test kit package `WoD.Sdk.Beta.Be.Testing` (folder
`src/Testing/Enums/`): it lives in `to-extract/be/packages/Testing/` and holds `AppendOnlyEnumConformance<TEnum>` (the suite every
append-only enum's tests inherit: the `[AppendOnly]` marker and a members snapshot that only grows), `AppendOnlyEnumSnapshot<TEnum>`,
`AppendOnlyEnumSnapshotResult`, `SnapshotFile` and the `Enum*` rule checks and conformance suites. It cannot take the test kit's exact name, because SCFD's tests already reference
the package of that name. `Eca.Testing` references it as a class library; it is not packed and references `Abstractions.ToExtract`
and xunit alone (`CheckBeTestingIsolation` in `Directory.Build.targets`). See `to-extract/be/be.md`.

`WoD.Sdk.Beta.Be.Countries.Abstractions.ToExtract` is bound for the `wod-sdk-beta.countries` repository: it lives in `to-extract/countries/packages/Abstractions/` and
holds the country contract. Only its tests reference it; it is not packed yet and references no SCFD project or package
(an MSBuild error in `to-extract/countries/Directory.Build.targets`). See `to-extract/countries/countries.md`.

`WoD.Sdk.Beta.Be.Platforms.Abstractions.ToExtract` is bound for the `wod-sdk-beta.platforms` repository: it lives in `to-extract/platforms/packages/Abstractions/` and
holds the platform, account and taxonomy contracts and each platform's read methods (`[PlatformReadMethods]` on every `PlatformInstanceType`
member, read through `PlatformReadMethods`). It references OMD (`OrganizationKey`) and `Eca.Domain` (`ContentSourceReadMethod`, one way), is not packed yet and references no SCFD project or
package (an MSBuild error in `to-extract/platforms/Directory.Build.targets`). See `to-extract/platforms/platforms.md`.

`WoD.Sdk.Beta.Be.Posts.Abstractions.ToExtract` is bound for the `wod-sdk-beta.posts` repository: it lives in `to-extract/posts/packages/Abstractions/` and
holds the post contract. It references OMD and Platforms, is not packed yet and references no SCFD project or package
(an MSBuild error in `Directory.Build.targets`). See `to-extract/posts/posts.md`.

## Source readers

Not packable (under `sources/`, `Directory.Build.props` packs only the `Sources.Olx` and `Collection[.*]` projects); the
readers get XML docs and warnings as errors, no package. Project IDs keep the
`WoD.Sdk.Beta.Be.ScfdAdapters.*` names and namespaces. `service/Scfd.Api` is their only consumer. OLX is split:
its reader and collection broker ship as the packable `Scfd.Sources.Olx`, and `sources/OlxAdapter` holds the adapter alone.

A reader only parses; a broker does I/O only through `IPageFetcher`, `IFetchHostGate` or a collector, never through its
own HttpClient.

- The deployed host registers only Afisha's website (Ocharo) and OLX's website (Haven) as private sources over public
  SCFD, until they run cleanly for a week; the other readers stay in the solution and are registered again where
  `OcharoRegisteredSources` and `MarketplaceRegisteredSites` say.

| Project | Responsibility | References |
|---|---|---|
| `ScfdAdapters.Afisha` | public category/detail discovery, embedded event schedules | Abstractions, AngleSharp |
| `ScfdAdapters.Anons` | event graph, Editor.js body, observed calendar URLs | Abstractions, AngleSharp |
| `ScfdAdapters.Caex` | bounded public venue calendar, date and organizer evidence | Abstractions, AngleSharp |
| `ScfdAdapters.Craftfair` | artisan events, application deadline/status evidence | Abstractions, AngleSharp |
| `ScfdAdapters.Uzexpocentre` | printed-year calendar rows and carried table cells | Abstractions, AngleSharp |
| `ScfdAdapters.Olx` | the adapter and pipeline plan: sections, configuration and listing field maps | `Scfd.Sources.Olx`, Abstractions |
| `ScfdAdapters.BirBir` | apartment rental discovery, stable ad identity and typed listing fields | Abstractions, AngleSharp |
| `ScfdAdapters.Joymee` | rental catalog discovery, JSON detail captures and typed listing fields | Abstractions |
| `ScfdAdapters.Hata` | Tashkent apartment rental discovery and public HTML listing facts | Abstractions, AngleSharp |
| `ScfdAdapters.Domtut` | listing discovery, extraction and source-aware availability checks | Abstractions, AngleSharp |
| `ScfdAdapters.Etagi` | Tashkent apartment sale and rent discovery and listing fields | Abstractions, AngleSharp |
| `ScfdAdapters.Immo` | Tashkent apartment sale and new-build complex discovery and listing fields | Abstractions, AngleSharp |
| `ScfdAdapters.Realt24` | Tashkent apartment rent and sale discovery and listing fields | Abstractions, AngleSharp |
| `ScfdAdapters.Realting` | Tashkent sale and long-term rental discovery and property captures | Abstractions, AngleSharp |
| `ScfdAdapters.SalomUy` | Tashkent resale apartment discovery and listing fields | Abstractions, staged Core, AngleSharp |
| `ScfdAdapters.Uybor` | Tashkent apartment rent and sale listings from the public listing API | Abstractions |
| `ScfdAdapters.Telegram` | public channel preview pages, one capture per message with its permalink and publication time | Abstractions, ECA social media contracts, AngleSharp |
| `ScfdAdapters.Instagram` | persisted publisher validation, capture broker and pipeline mapping over the reusable core Instagram client | Abstractions, ECA social media contracts, core |
| `ScfdAdapters.Integrations` | proxy/IP lease, supplied sessions, 2Captcha client | Abstractions, `Scfd.Collection`, core |
| `ScfdAdapters.Module` | Ocharo registry, source composition, filtering and explicit setup; the marketplace | the source projects, Module, core, the AI contract |

## All projects

Every library project of the solution and the npm package, each with its folder (under `scfd.backend-services/`, the npm
one under `scfd.frontend-services/`) and its `<Description>`. Do not edit the list by hand:
`engineering/scripts/package-registry.sh --write` rebuilds it.

<!-- projects: generated by engineering/scripts/package-registry.sh --write -->
| Project | Folder | Ships as | Purpose |
|---|---|---|---|
| `WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions` | `delivery/Abstractions` | NuGet package | Delivery contracts: the post query constants, the page limits and the overview window a post query uses. |
| `WoD.Sdk.Beta.Be.Scfd.Abstractions` | `packages/Abstractions` | NuGet package | SCFD contract: the registration broker, the step-broker contract, the wod.post.v1 envelope and delivery types, over the Collection contract's seams and captures. |
| `WoD.Sdk.Beta.Be.Scfd.Client` | `packages/Client` | NuGet package | SCFD Forms 2 and 3: the contract over the running SCFD service's HTTP API. |
| `WoD.Sdk.Beta.Be.Scfd.Domain` | `packages/Domain` | NuGet package | Provider-free domain types for SCFD search and source collection. |
| `WoD.Sdk.Beta.Be.Scfd.Hosting` | `packages/Hosting` | NuGet package | SCFD HTTP hosting with scoped service tokens, local API key access and database startup. |
| `WoD.Sdk.Beta.Be.Scfd.Module` | `packages/Module` | NuGet package | SCFD Form 1: the registry and engine over the consumer's PostgreSQL database, with its SQL migration set and boot self-test. |
| `WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions` | `packages/SourceCollection.Abstractions` | NuGet package | SCFD publisher and source models, source status and collection policies. |
| `WoD.Sdk.Beta.Be.Scfd.SourceCollection.Aggregates` | `packages/SourceCollection.Aggregates` | NuGet package | SCFD entities, repository contracts and validators for publishers, sources, settings and categories. |
| `WoD.Sdk.Beta.Be.Scfd.Testing` | `packages/Testing` | NuGet package | SCFD test kit: a fake registration broker and the conformance suite every implementation must pass. |
| `WoD.Sdk.Beta.Be.Scfd.Validation` | `packages/Validation` | NuGet package | SCFD request validators: the input rules the module and the test kit's fakes share. |
| `WoD.Sdk.Beta.Be.Scfd.Collection` | `sources/Collection` | NuGet package | Sources collection edge: direct, paced, robots-aware fetching with decoding and metering, an in-memory host repository and AddSourceCollection, free of any registry or SCFD store. |
| `WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions` | `sources/Collection.Abstractions` | NuGet package | Registry-neutral collection contracts: the collection broker, readers, captures, fetching, challenge and rendering seams. |
| `WoD.Sdk.Beta.Be.Scfd.Collection.Testing` | `sources/Collection.Testing` | NuGet package | Collection test kit: a fake page fetcher, a fake browser renderer and the conformance suite every source collection broker must pass. |
| `WoD.Sdk.Beta.Be.Scfd.Sources.Olx` | `sources/Olx` | NuGet package | OLX Uzbekistan for the Sources family: collection broker, capture reader, URL rules, category tree; no SCFD type. |
| `@wod-sdk-beta/fe-scfd` | `packages/fe-scfd` | npm package | SCFD TypeScript contracts, registry client and reusable management components. |
| `WoD.Sdk.Beta.Be.Ai.Abstractions.ToExtract` | `to-extract/ai/packages/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Ai.Abstractions` | AI contract additions: the spend guard's reading and reservation, and the repair of answer values outside their list. |
| `WoD.Sdk.Beta.Be.Ai.Budgets.ToExtract` | `to-extract/ai/packages/Budgets` | to-extract, becomes `WoD.Sdk.Beta.Be.Ai.Budgets` | AI spend guard: the inference log's cost in a window against a limit, with calls in flight held against it. |
| `WoD.Sdk.Beta.Be.Abstractions.ToExtract` | `to-extract/be/packages/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Abstractions` | The enum display names and readers, the error texts, the typed string key, the text cut and the UTC clock contract bound for the core kernel. |
| `WoD.Sdk.Beta.Be.Analyzers.ToExtract` | `to-extract/be/packages/Analyzers` | to-extract, becomes `WoD.Sdk.Beta.Be.Analyzers` | Build-time checks for doc comments, names and signature layout, bound for the core SDK. |
| `WoD.Sdk.Beta.Be.ToExtract` | `to-extract/be/packages/Core` | to-extract, becomes `WoD.Sdk.Beta.Be` | Key validation, PostgreSQL range execution, the UTC clock and schedule slots, service-client credentials, exception redaction and host verbs for the backend SDK. |
| `WoD.Sdk.Beta.Be.Data.Abstractions.ToExtract` | `to-extract/be/packages/Data.Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Data.Abstractions` | Provider-independent range write contracts for the backend SDK. |
| `WoD.Sdk.Beta.Be.Testing.ToExtract` | `to-extract/be/packages/Testing` | to-extract, becomes `WoD.Sdk.Beta.Be.Testing` | Test pieces bound for the core test kit: enum conformances, a throwaway PostgreSQL server per assembly, the machine's clock and the event id test. |
| `WoD.Sdk.Beta.Be.Countries.Abstractions.ToExtract` | `to-extract/countries/packages/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Countries.Abstractions` | Contracts for countries: the states and territories ISO 3166 lists. |
| `WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract` | `to-extract/eca/packages/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Eca.Abstractions` | Registry-neutral contracts for content publishers, content sources and category trees. |
| `WoD.Sdk.Beta.Be.Eca.Domain.ToExtract` | `to-extract/eca/packages/Domain` | to-extract, becomes `WoD.Sdk.Beta.Be.Eca.Domain` | Provider-free ECA enums, such as the ways a content source is read. |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions.ToExtract` | `to-extract/eca/packages/SocialMedia/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions` | The social media platforms' own constants, gathered: hosts, address forms and handle patterns. |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Facebook.Abstractions.ToExtract` | `to-extract/eca/packages/SocialMedia/Facebook/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Eca.SocialMedia.Facebook.Abstractions` | Contracts for Facebook content sources: the address host and the network facts besides the address shape. |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Abstractions.ToExtract` | `to-extract/eca/packages/SocialMedia/Instagram/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Abstractions` | Contracts for Instagram content sources: the address host and the network facts besides the address shape. |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Abstractions.ToExtract` | `to-extract/eca/packages/SocialMedia/Telegram/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Abstractions` | Contracts for Telegram content sources: the address host and the network facts besides the address shape. |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Threads.Abstractions.ToExtract` | `to-extract/eca/packages/SocialMedia/Threads/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Eca.SocialMedia.Threads.Abstractions` | Contracts for Threads content sources: the address host and the network facts besides the address shape. |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.TikTok.Abstractions.ToExtract` | `to-extract/eca/packages/SocialMedia/TikTok/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Eca.SocialMedia.TikTok.Abstractions` | Contracts for TikTok content sources: the address host and the network facts besides the address shape. |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.WhatsApp.Abstractions.ToExtract` | `to-extract/eca/packages/SocialMedia/WhatsApp/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Eca.SocialMedia.WhatsApp.Abstractions` | Contracts for WhatsApp content sources: the address host and the network facts besides the address shape. |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.X.Abstractions.ToExtract` | `to-extract/eca/packages/SocialMedia/X/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Eca.SocialMedia.X.Abstractions` | Contracts for X content sources: the address host and the network facts besides the address shape. |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.YouTube.Abstractions.ToExtract` | `to-extract/eca/packages/SocialMedia/YouTube/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Eca.SocialMedia.YouTube.Abstractions` | Contracts for YouTube content sources: the address host and the network facts besides the address shape. |
| `WoD.Sdk.Beta.Be.Eca.Testing.ToExtract` | `to-extract/eca/packages/Testing` | to-extract, becomes `WoD.Sdk.Beta.Be.Eca.Testing` | ECA test kit: the conformance suite every content source category registry's tests inherit. |
| `WoD.Sdk.Beta.Be.Omd.Abstractions.ToExtract` | `to-extract/omd/packages/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Omd.Abstractions` | Contracts for OMD (Organization Master Data): organizations and brands. |
| `WoD.Sdk.Beta.Be.Omd.Testing.ToExtract` | `to-extract/omd/packages/Testing` | to-extract, becomes `WoD.Sdk.Beta.Be.Omd.Testing` | OMD test kit: the checks of declared organization and brand specifications. |
| `WoD.Sdk.Beta.Be.Ore.Testing.ToExtract` | `to-extract/ore/packages/Testing` | to-extract, becomes `WoD.Sdk.Beta.Be.Ore.Testing` | ORE test kit: the URL checks a package runs on the addresses it declares. |
| `WoD.Sdk.Beta.Be.Ore.Urls.ToExtract` | `to-extract/ore/packages/Urls` | to-extract, becomes `WoD.Sdk.Beta.Be.Ore.Urls` | URL helpers: the absolute http address of a text, a host without its www label and a normalized path. |
| `WoD.Sdk.Beta.Be.Platforms.Abstractions.ToExtract` | `to-extract/platforms/packages/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Platforms.Abstractions` | Contracts for platforms and taxonomies. |
| `WoD.Sdk.Beta.Be.Posts.Abstractions.ToExtract` | `to-extract/posts/packages/Abstractions` | to-extract, becomes `WoD.Sdk.Beta.Be.Posts.Abstractions` | Contracts for posts: anything published publicly. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Afisha` | `sources/Afisha` | image only | Afisha.uz source adapter and event reader for SCFD, with source-specific discovery and date evidence. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Anons` | `sources/Anons` | image only | ANONS.uz public event discovery and capture reader for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.BirBir` | `sources/BirBir` | image only | BirBir Tashkent apartment rental discovery and listing fields for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Caex` | `sources/Caex` | image only | CAEx public venue calendar source adapter and deterministic reader for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Craftfair` | `sources/Craftfair` | image only | Craftfair public event source adapter and deterministic reader for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Domtut` | `sources/Domtut` | image only | Domtut discovery, listing extraction and source-aware availability checks for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Etagi` | `sources/Etagi` | image only | Public Etagi Tashkent apartment sale and rent discovery and listing fields for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Hata` | `sources/Hata` | image only | Public HATA apartment rental discovery and listing captures for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Immo` | `sources/Immo` | image only | Public Immo Tashkent apartment sale and new-build complex discovery and listing fields for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Instagram` | `sources/Instagram` | image only | Instagram Business Discovery adapter with bounded, credential-isolated recent-media collecting. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Integrations` | `sources/Integrations` | image only | Explicitly configured proxy, IP-lease, account-session and CAPTCHA clients for SCFD source readers. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Joymee` | `sources/Joymee` | image only | Joymee's public rental search and listing reader for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Module` | `sources/Module` | image only | Source composition and Ocharo event filtering over the SCFD engine. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Olx` | `sources/OlxAdapter` | image only | The SCFD adapter over Sources.Olx: OLX Uzbekistan's sections, source configuration and listing field map. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Realt24` | `sources/Realt24` | image only | Public Realt24 Tashkent apartment rent and sale discovery and listing fields for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Realting` | `sources/Realting` | image only | Public Realting Tashkent sale and long-term rental discovery and property captures for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.SalomUy` | `sources/SalomUy` | image only | Public SalomUy Tashkent resale apartment discovery and listing fields for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Telegram` | `sources/Telegram` | image only | Telegram public channel preview source adapter and deterministic reader for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Uybor` | `sources/Uybor` | image only | Uybor's public Tashkent apartment rent and sale listing API reader for SCFD. |
| `WoD.Sdk.Beta.Be.ScfdAdapters.Uzexpocentre` | `sources/Uzexpocentre` | image only | Uzexpocentre public event source adapter and deterministic reader for SCFD. |
<!-- projects: end -->

## Pins

`Directory.Packages.props` holds the version numbers.

- Core pin: `BackendSdkVersion`; Identity (`IdentitySdkVersion`) supplies API-key auth and the BFF client.
- Files pin: `FilesSdkVersion` — `Files.Client` in Hosting, `service/Scfd.Api` and `service/Scfd.Infrastructure`.
- AI pin: `AiSdkVersion` — `Ai.Abstractions` in Abstractions, Module and `sources/Module`, `Ai.Module` and `Ai.Providers` in
  both hosts (`Ai.Providers` in `service/Scfd.Infrastructure` too), `Ai.Hosting` (the `api/ai` routes, operators only) in
  `service/Scfd.Api`, `Ai.Testing` (`ScriptedAiModelCaller`) in the Integration, Migrations and both E2E tiers.
- The Client takes client-credentials tokens through the be sdk's `Http.Auth`; `Scfd.Tests.Unit` uses Identity's
  `FakeTokenIssuer`.
- The console uses the frontend SDK's `AuthProvider`, BFF strategy, request scope and CSRF transport.
