# ECA -- External Content Access

*Last updated: 2026-12-12*

> The publishers, sources and categories a registry declares, bound for the `wod-sdk-beta.eca` repository; SCFD
> references it as class libraries, never the other way. Until the repository exists it lives here, shaped as that
> repository will be.

| Package | Is | References | Holds |
|---|---|---|---|
| `WoD.Sdk.Beta.Be.Eca.Abstractions` | the contract | the kernel `WoD.Sdk.Beta.Be.Abstractions`, `WoD.Sdk.Beta.Be.Files.Abstractions`, SocialMedia.Abstractions (a source's type and read method), `WoD.Sdk.Beta.Be.Omd.Abstractions` (`OrganizationKey`), `WoD.Sdk.Beta.Be.Ore.Urls` | `ContentPublishers` (`ContentPublisherSpec`, its constants) · `ContentSources` (`ContentSourceKey`, `ContentSourceSpec`, its constants) · `ContentSourceCategories` (the category attributes, registry, path parser and ref model); no collection seam |
| `WoD.Sdk.Beta.Be.Eca.Aggregates` | the entities | Eca.Abstractions, the kernel, `WoD.Sdk.Beta.Be.Data.Abstractions` | `ContentPublishers.Entities` (`ContentPublisherEntity`, keyed by an `OrganizationKey`) |
| `WoD.Sdk.Beta.Be.Eca.Validation` | the validators | Eca.Abstractions, SocialMedia.Abstractions and SocialMedia.Validation, Validation.Formats, core `WoD.Sdk.Beta.Be`, the ASP.NET shared framework | the publisher, source, category ref and category registry validators |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions` | the social media contract (packable) | the kernel `WoD.Sdk.Beta.Be.Abstractions`, the eight per-network projects below | `PostSources` (the post source types and read methods, the read methods each type allows, each platform's address shape) |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Validation` | the social media rules (packable) | Eca.SocialMedia.Abstractions, FluentValidation | `PostSources` rule extensions: an address that is exactly its platform's |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.{Facebook,Instagram,Telegram,Threads,TikTok,WhatsApp,X,YouTube}.Abstractions` | one project per network, not packable on their own (`IsPackable` false); Eca.SocialMedia.Abstractions references them | the kernel (Instagram also `WoD.Sdk.Beta.Be.Platforms.Abstractions`) | the network's constants (address host, exact address form, handle pattern with its compiled regular expression) and, for Instagram, its `Platforms` record |

- tests: `tests/Eca.Tests.Unit` (the declarations and their validators) and `tests/Eca.Tests.Architecture` (the layer
  rules, the entity naming and the enum naming); both do no I/O
- namespace root `WoD.Sdk.Beta.Be.Eca` (social media: `WoD.Sdk.Beta.Be.Eca.SocialMedia`); each package folder carries its README
- references the SDK, its own packages and the packages it builds on (social media, validation formats, `Omd.Abstractions` for the organization key, `Ore.Urls` for the URL helpers) only; no SCFD
  project or package, and none of Collection or OLX (`CheckEcaIsolation` in `Directory.Build.targets`)
- packable like the other to-extract packages, on SCFD's `be-v*` line until the repository exists
- the OLX source stays in SCFD (`sources/Olx`): it builds on Collection, so its tests live in `Scfd.Collection.Tests.Unit`
- the family layout and the layer rules: [Sources and Collection families](../../../../development/sources-family.md)

## Later

- the registries and their readers
- the page read brokers
- social media sits inside ECA since 2026-12-12 (developer): [social media](packages/SocialMedia/social-media.md), `WoD.Sdk.Beta.Be.Eca.SocialMedia.*`, one project per network under `packages/SocialMedia/`
