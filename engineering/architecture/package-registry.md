# wod-sdk-beta.scfd — Package registry

*Last updated: 2026-12-11*

> Every package this repo packs (publishing paused 2026-12-11, manual dispatch only), one version line per registry, then the source readers that ship only inside the
> image. Layer rules: wod-ws/conventions/development/repo/structure/domain-structure.md § Layers.

| Package | Layer | References | Heavy deps | Forms | Consumers |
|---|---|---|---|---|---|
| `WoD.Sdk.Beta.Be.Scfd.Domain` | domain | BCL | none | all | SCFD Abstractions and its consumers |
| `WoD.Sdk.Beta.Be.Scfd.Abstractions` | contract | SCFD Domain, `Eca.Abstractions`, `Scfd.Collection.Abstractions`, `Scfd.Delivery.Abstractions`, the AI contract `WoD.Sdk.Beta.Be.Ai.Abstractions` and the kernel `WoD.Sdk.Beta.Be.Abstractions` | none | all | product Domain/Application projects and `sources/*` |
| `WoD.Sdk.Beta.Be.Scfd.Module` | forms | Abstractions, `Eca.Aggregates`, `Eca.Validation`, `Scfd.Collection`, core (Npgsql, EF Core, SQL migrator), Identity.Auth, the AI contract `WoD.Sdk.Beta.Be.Ai.Abstractions` (post-tags, extraction), AngleSharp, Cronos | HTML parser; no browser engine | 1 | products (Form 1), `sources/Module`, both hosts |
| `WoD.Sdk.Beta.Be.Scfd.Client` | forms | Abstractions, core, Identity.Auth | none | 2, 3 | Events, Haven, the ListingShelf view |
| `WoD.Sdk.Beta.Be.Scfd.Hosting` | hosting | Module, core, Identity.Client, ASP.NET shared framework | optional durable BFF session cache; no source or provider dependency | 2, 3 | `service/Scfd.Api` |
| `WoD.Sdk.Beta.Be.Scfd.Testing` | test kit | Abstractions, `Eca.Validation`, `WoD.Sdk.Beta.Be.Testing`; declared exception: core `WoD.Sdk.Beta.Be` for its keyset paging (`Web.Contracts.Paging` in the fakes) | xunit (via be Testing) | all | test projects |
| `WoD.Sdk.Beta.Be.Eca.Abstractions` | contract (ECA, to-extract) | the kernel `WoD.Sdk.Beta.Be.Abstractions` and `WoD.Sdk.Beta.Be.Files.Abstractions` | none | all | SCFD Abstractions, `Scfd.Collection.Abstractions`, the other ECA packages, registry consumers that declare content publishers and content sources without SCFD |
| `WoD.Sdk.Beta.Be.Eca.Aggregates` | aggregates (ECA, to-extract) | Eca.Abstractions, the kernel `WoD.Sdk.Beta.Be.Abstractions`, `WoD.Sdk.Beta.Be.Data.Abstractions` | none | all | Scfd.Module, products that store what the family declares |
| `WoD.Sdk.Beta.Be.Eca.Validation` | edge (ECA, to-extract) | Eca.Abstractions, `WoD.Sdk.Beta.Be.Eca.SocialMedia.Validation`, `WoD.Sdk.Beta.Be.Validation.Formats`, core `WoD.Sdk.Beta.Be`, ASP.NET shared framework | none | all | SCFD Module, SCFD Testing and registry consumers that validate content publisher declarations |
| `WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions` | contract (Collection family) | `Eca.Abstractions`, the kernel `WoD.Sdk.Beta.Be.Abstractions` | none | all | SCFD Abstractions, `Scfd.Collection`, `Scfd.Collection.Testing`, `Scfd.Sources.Olx`, registry consumers that read one registry without SCFD |
| `WoD.Sdk.Beta.Be.Scfd.Collection` | edge (Collection family) | Eca.Abstractions, Scfd.Collection.Abstractions, core, ASP.NET shared framework | none | all | Scfd.Module, `Scfd.Sources.Olx`, `ScfdAdapters.Integrations`, products that read one registry without SCFD |
| `WoD.Sdk.Beta.Be.Scfd.Collection.Testing` | test kit (Collection family) | Scfd.Collection.Abstractions, Eca.Abstractions, `WoD.Sdk.Beta.Be.Testing` | xunit (via be Testing) | all | `Scfd.Collection.Tests.Unit`, `Scfd.Collection.Tests.Architecture`, test projects |
| `WoD.Sdk.Beta.Be.Scfd.Sources.Olx` | edge (OLX source) | Eca.Abstractions, Scfd.Collection.Abstractions, Scfd.Collection, AngleSharp | HTML parser; no browser engine | all | `ScfdAdapters.Olx`, products that read one registry without SCFD |
| `WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions` | contract (Delivery family) | none (BCL only) | none | all | SCFD Abstractions and through it Module, Client, Hosting and Testing; products that query posts without SCFD |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions` | contract (to-extract, social media) | the eight platform projects `WoD.Sdk.Beta.Be.Eca.SocialMedia.{Platform}.Abstractions` (below) | none | all | `SocialMedia.Validation`, Eca.Abstractions (the post source type and read method), Eca.Validation, Scfd.Module, Scfd.Testing, `ScfdAdapters.Telegram`, `ScfdAdapters.Instagram`, `ScfdAdapters.Module`, `Scfd.Infrastructure`, `Scfd.Persistence`; the social media repo once it exists |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Validation` | edge (to-extract, social media) | `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions`, FluentValidation | FluentValidation | all | Eca.Validation (and through it Scfd.Module and Scfd.Testing); the social media repo once it exists |
| `WoD.Sdk.Beta.Be.Validation.Formats` | edge (to-extract, validation) | FluentValidation | FluentValidation | all | Eca.Validation (and through it Scfd.Module and Scfd.Testing); the SDK once it takes the package |
| `@wod-sdk-beta/fe-scfd` | fe | peers `@wod-sdk-beta/fe` `>=0.0.81 <0.1.0`, `lucide-vue-next`, `vue` | none | all | `apps/web`, consoles and product admin pages |

The ECA packages (`to-extract/eca`), the Collection family and the Delivery family release on the same `be-v*` line. [Family layout](../development/sources-family.md)

`WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions` opens the Delivery family, the feed-delivery and querying side listed after Sources and
Collection: it lives in `delivery/Abstractions` and holds `PostQueryConstants` (`DefaultPostsLimit`, `MaxPostsLimit`,
`OverviewDays`), which moved out of the post source constants because a source does not define how much a query returns. It
references the SDK and the earlier families only (an MSBuild error in `Directory.Build.targets`, and `verify-release-packages.sh`
on the nuspec).

`WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions` is the first to-extract package: bound for a social media repo that does not exist yet, it
lives in `to-extract/eca/packages/SocialMedia/Abstractions`, is named for that repo, ships on the same `be-v*` line until then and
holds the post source type and read method, and each platform's address shape (`PostSourceAddressShape`, in
`PostSourceTypeConstants.AddressShapes`), built from the platforms' own constants and compiled handle regexes (the eight platform
projects below). It references no SCFD project or package (an MSBuild error in
`Directory.Build.targets`, and `verify-release-packages.sh` on the nuspec); SCFD references it.
(wod-ws `conventions/development/repo/structure/domain-structure.md` § To extract)

The eight platform projects are bound for the same social media repo: `WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Abstractions`, `.Instagram.Abstractions`,
`.X.Abstractions`, `.Facebook.Abstractions`, `.WhatsApp.Abstractions`, `.YouTube.Abstractions`, `.Threads.Abstractions` and `.TikTok.Abstractions`
(`WoD.Sdk.Beta.Be.Eca.SocialMedia.{Platform}.Abstractions`), one per platform under `to-extract/eca/packages/SocialMedia/{Platform}/Abstractions/`
(developer, 2026-12-11: "we'll have each platform in a separate package ... we can stop on Abstractions only"). Each holds that platform's
`{Platform}Constants` (host, address prefix, handle pattern) and the compiled handle regex (`TelegramConstants.ChannelRegex()`,
`InstagramConstants.AccountRegex()`, `XConstants.HandleRegex()`, `FacebookConstants.UsernameRegex()`, `WhatsAppConstants.ChannelIdRegex()`,
`YouTubeConstants.HandleRegex()`, `ThreadsConstants.HandleRegex()`, `TikTokConstants.HandleRegex()`). They are not packed yet and reference
nothing (`CheckSocialMediaPlatformIsolation`, an MSBuild error in `Directory.Build.targets`); `SocialMedia.Abstractions` references all eight, and
SCFD takes them through it. See `to-extract/eca/packages/SocialMedia/Abstractions/README.md`.

`WoD.Sdk.Beta.Be.Validation.Formats` is the second: bound for the SDK, it lives in `to-extract/validation/packages/Formats` and
holds the generic FluentValidation rule extensions SCFD must not own (developer, 2026-12-09: "scfd shouldn't own abstract url
validations") -- `TextValidationExtensions` (`MustBeTrimmed`) and `UrlValidationExtensions` (the form checks of an http address).
It references FluentValidation and no SCFD project or package (an MSBuild error in `Directory.Build.targets`, and
`verify-release-packages.sh` on the nuspec); `Eca.Validation` references it and keeps its own refusal messages with
`.WithMessage(...)`. It is extracted once v0.4 passes.

`WoD.Sdk.Beta.Be.Eca.SocialMedia.Validation` is the third: bound for the social media repo beside its Abstractions, it lives in
`to-extract/eca/packages/SocialMedia/Validation` and holds the FluentValidation rule over a platform's own facts --
`PostSourceAddressValidationExtensions.MustBeAPlatformAddress` (a post source's address is exactly its platform's shape; a
type with no shape passes), because SocialMedia owns each platform's host, address shape and handle pattern (developer,
2026-12-09: "let's extract them now"). It references `SocialMedia.Abstractions` and FluentValidation, which the contract
itself never takes, and no SCFD project or package (an MSBuild error in `Directory.Build.targets`, and
`verify-release-packages.sh` on the nuspec); `Eca.Validation` references it and keeps its own refusal message with
`.WithMessage(...)`.

`WoD.Sdk.Beta.Be.Omd.Abstractions` is bound for the `wod-sdk-beta.omd` repository: it lives in `to-extract/omd/packages/Abstractions/` and
holds the organization, `OrganizationKey` and brand contracts. SCFD references it as a class library; it is not packed yet and references no SCFD
project or package (an MSBuild error in `Directory.Build.targets`). See `to-extract/omd/omd.md`.

`WoD.Sdk.Beta.Be.Ore.Urls` is bound for the `wod-sdk-beta.ore` repository: it lives in `to-extract/ore/packages/Urls/` and
holds `UrlParts` (`AbsoluteOf`, `HostOf`, `Normalize`), the URL helpers ECA's `ContentSourceCategoryPathParser` calls. `Eca.Abstractions`
references it as a class library; it is not packed yet and references no other project or package (`CheckOreIsolation` in
`Directory.Build.targets`). See `to-extract/ore/ore.md`.

`WoD.Sdk.Beta.Be.Countries.Abstractions` is bound for the `wod-sdk-beta.countries` repository: it lives in `to-extract/countries/packages/Abstractions/` and
holds the country contract. SCFD references it as a class library; it is not packed yet and references no SCFD project or package
(an MSBuild error in `Directory.Build.targets`). See `to-extract/countries/countries.md`.

`WoD.Sdk.Beta.Be.Platforms.Abstractions` is bound for the `wod-sdk-beta.platforms` repository: it lives in `to-extract/platforms/packages/Abstractions/` and
holds the platform, account and taxonomy contracts. It references OMD only (`OrganizationKey`), is not packed yet and references no SCFD project or
package (an MSBuild error in `Directory.Build.targets`). See `to-extract/platforms/platforms.md`.

`WoD.Sdk.Beta.Be.Posts.Abstractions` is bound for the `wod-sdk-beta.posts` repository: it lives in `to-extract/posts/packages/Abstractions/` and
holds the post contract. It references OMD and Platforms, is not packed yet and references no SCFD project or package
(an MSBuild error in `Directory.Build.targets`). See `to-extract/posts/posts.md`.

## Source readers

Not packable (`Directory.Build.props` packs only the `Sources.Olx` and `Collection[.*]` projects under `sources/` (and the `to-extract/{target}/packages` projects); the readers get XML docs
and warnings as errors, no package); project IDs keep the
`WoD.Sdk.Beta.Be.ScfdAdapters.*` names and namespaces. `service/Scfd.Api` is their only consumer. OLX is split:
its reader and collection broker ship as the packable `Scfd.Sources.Olx`, and `sources/OlxAdapter` holds the adapter alone.

A reader only parses; a broker does I/O only through `IPageFetcher`, `IFetchHostGate` or a collector, never through its
own HttpClient.

- The deployed host registers only Afisha's website (Ocharo) and OLX's website (Haven) as private sources over public
  SCFD, until they run cleanly for a week; the other readers stay in the solution and are registered again where
  `OcharoPostSourceRegistry` and `MarketplaceRegisteredSites` say.

| Project | Responsibility | References |
|---|---|---|
| `ScfdAdapters.Afisha` | public category/detail discovery, embedded event schedules | Abstractions, AngleSharp |
| `ScfdAdapters.Anons` | event graph, Editor.js body, observed calendar URLs | Abstractions, AngleSharp |
| `ScfdAdapters.Caex` | bounded public venue calendar, date and organizer evidence | Abstractions, AngleSharp |
| `ScfdAdapters.Craftfair` | artisan events, application deadline/status evidence | Abstractions, AngleSharp |
| `ScfdAdapters.Uzexpocentre` | printed-year calendar rows and carried table cells | Abstractions, AngleSharp |
| `ScfdAdapters.Olx` | the adapter only: sections, configuration and listing field maps | `Scfd.Sources.Olx`, Abstractions |
| `ScfdAdapters.BirBir` | apartment rental discovery, stable ad identity and typed listing fields | Abstractions, AngleSharp |
| `ScfdAdapters.Joymee` | rental catalog discovery, JSON detail captures and typed listing fields | Abstractions |
| `ScfdAdapters.Hata` | Tashkent apartment rental discovery and public HTML listing facts | Abstractions, AngleSharp |
| `ScfdAdapters.Domtut` | listing discovery, extraction and source-aware availability checks | Abstractions, AngleSharp |
| `ScfdAdapters.Etagi` | Tashkent apartment sale and rent discovery and listing fields | Abstractions, AngleSharp |
| `ScfdAdapters.Immo` | Tashkent apartment sale and new-build complex discovery and listing fields | Abstractions, AngleSharp |
| `ScfdAdapters.Realt24` | Tashkent apartment rent and sale discovery and listing fields | Abstractions, AngleSharp |
| `ScfdAdapters.Realting` | Tashkent sale and long-term rental discovery and property captures | Abstractions, AngleSharp |
| `ScfdAdapters.SalomUy` | Tashkent resale apartment discovery and listing fields | Abstractions, AngleSharp |
| `ScfdAdapters.Uybor` | Tashkent apartment rent and sale listings from the public listing API | Abstractions |
| `ScfdAdapters.Telegram` | public channel preview pages, one capture per message with its permalink and publication time | Abstractions, AngleSharp |
| `ScfdAdapters.Instagram` | persisted publisher validation, capture broker and pipeline mapping over the reusable core Instagram client | Abstractions, core |
| `ScfdAdapters.Integrations` | proxy/IP lease, supplied sessions, 2Captcha client | Abstractions, core |
| `ScfdAdapters.Module` | Ocharo registry, source composition, filtering and explicit setup; the marketplace | the source projects, Module, core |

## Pins

- Core pin: `BackendSdkVersion` `11.0.5-beta`; Identity `11.0.0-beta` supplies API-key auth and the BFF client.
- Files pin: `FilesSdkVersion` `11.0.0-beta` — `Files.Client` in `service/Scfd.Api` and `service/Scfd.Infrastructure`.
- AI pin: `AiSdkVersion` `11.0.0-beta` — `Ai.Abstractions` in Module, `Ai.Module`, `Ai.Providers` and `Ai.Hosting`
  (the `api/ai` routes, operators only) in the host,
  `Ai.Testing` (`ScriptedAiModelCaller`) in the Integration and source E2E tiers.
- The Client takes client-credentials tokens through the be sdk's `Http.Auth`; `Scfd.Tests.Unit` uses Identity's
  `FakeTokenIssuer`.
- The console uses the frontend SDK's `AuthProvider`, BFF strategy, request scope and CSRF transport.
