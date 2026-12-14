# ECA -- External Content Access

*Last updated: 2026-12-15*

> The publishers, sources and categories a registry declares, bound for the `wod-sdk-beta.eca` repository; SCFD
> references it as class libraries, never the other way. Until the repository exists it lives here, shaped as that
> repository will be.

| Package | Is | References | Holds |
|---|---|---|---|
| `WoD.Sdk.Beta.Be.Eca.Domain.ToExtract` | domain | BCL | `ContentSourceReadMethod` shared with Platforms |
| `WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract` | contract | ECA Domain, kernel and staged kernel, Files, OMD and Platforms abstractions | Publisher and source specs, keys, access models and category constants. `ContentPackageDeclaration` groups the specs and `ContentSourceCategoryBinding` connects a source key to its external enum |
| `WoD.Sdk.Beta.Be.Eca.Testing.ToExtract` | test kit | ECA Abstractions, staged kernel and ORE test kits | `ContentPublisherSpecChecks`, `ContentSourceSpecChecks` and `ContentSourceCategoryConformance<TExternal, TInternal>` for source packages |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions.ToExtract` | the social media contract | the kernel `WoD.Sdk.Beta.Be.Abstractions`, the eight per-network projects below | nothing of its own: it brings the eight per-network projects together |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.{Facebook,Instagram,Telegram,Threads,TikTok,WhatsApp,X,YouTube}.Abstractions` | one project per network, not packable on their own (`IsPackable` false); Eca.SocialMedia.Abstractions references them | the kernel (Instagram also `WoD.Sdk.Beta.Be.Platforms.Abstractions.ToExtract`) | the network's constants (address host, exact address form, handle pattern with its compiled regular expression) and, for Instagram, its `Platforms` record |

[SCFD Module](../../packages/Module/ContentPackages/content-packages.md) maps these declarations to its own
entities, validates writes and synchronizes its store. ECA has no entity, repository, EF mapping or startup sync.

- `tests/Eca.Abstractions.Tests.Unit` and `tests/Eca.Tests.Unit` check the portable declarations.
  `tests/Eca.Testing.Tests.Unit` exercises the test kit on passing and failing samples. Each registry keeps its
  own external enum snapshot. The conformance suite checks append-only membership, routes and internal mappings.
- `CheckEcaIsolation` and `tests/Eca.Tests.Architecture` guard the dependency direction. No ECA project depends on
  SCFD, Collection or OLX. The contracts also stay independent of the social media family.
- reading content is ECA's concept: `ContentSourceReadMethod` lives in `Eca.Domain`, and each platform declares the methods it allows on its own `PlatformInstanceType` member (`[PlatformReadMethods]`, read through `PlatformReadMethods` of Platforms); `ContentSourceSpecChecks` checks a spec against them in the package's tests
- Projects ending in `.ToExtract` are local project references. They are excluded from SCFD package publishing.
- the OLX source stays in SCFD (`sources/Olx`): it builds on Collection, so its tests live in `Scfd.Collection.Tests.Unit`
- the family layout and the layer rules: [Sources and Collection families](../../../../development/sources-family.md)

## Later

- the registries and their readers
- the page read brokers
- social media sits inside ECA since 2026-12-12 (developer): [social media](packages/SocialMedia/social-media.md), `WoD.Sdk.Beta.Be.Eca.SocialMedia.*`, one project per network under `packages/SocialMedia/`
