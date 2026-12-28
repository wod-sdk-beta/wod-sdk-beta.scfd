# ECA -- External Content Access

*Last updated: 2026-12-29*

> The publishers, sources and categories a registry declares, bound for the `wod-sdk-beta.eca` repository; SCFD
> references it as class libraries, never the other way. Until the repository exists it lives here, shaped as that
> repository will be.

| Package | Is | References | Holds |
|---|---|---|---|
| `WoD.Sdk.Beta.Be.Eca.Domain.ToExtract` | domain | BCL | `ContentSourceReadMethod` shared with Platforms |
| `WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract` | contract | ECA Domain, kernel and staged kernel, Files, OMD and Platforms abstractions | Publisher and source specs, keys, access models and category constants. `ContentPackageDeclaration` groups the specs and `ContentSourceCategoryBinding` connects a source key to its external enum |
| `WoD.Sdk.Beta.Be.Eca.Testing.ToExtract` | test kit | ECA Abstractions and the core, OMD and ORE test kits | `ContentPublisherSpecChecks`, `ContentSourceSpecChecks`, `ContentPackageChecks` and `ContentSourceCategoryConformance<TExternal, TInternal>` for source packages ([README](packages/Testing/README.md)) |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions.ToExtract` | the social media contract | the eight per-network projects below | nothing of its own: it brings the eight per-network projects together |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.{Facebook,Instagram,Telegram,Threads,TikTok,WhatsApp,X,YouTube}.Abstractions` | one project per network, not packable on their own (`IsPackable` false); Eca.SocialMedia.Abstractions references them | `WoD.Sdk.Beta.Be.Platforms.Abstractions.ToExtract` | the network's constants (the address host; Instagram also its CDN hosts) and, for Instagram, its `Platforms` record |

A host maps these declarations to its own entities, validates writes and synchronizes its store; SCFD's Module does so
today. ECA has no entity, repository, EF mapping or startup sync.

- `tests/Eca.Abstractions.Tests.Unit` checks the portable declarations.
  `tests/Eca.Testing.Tests.Unit` exercises the test kit on passing and failing samples. Each registry keeps its
  own external enum snapshot. The conformance suite checks append-only membership, routes and internal mappings.
- reading content is ECA's concept: `ContentSourceReadMethod` lives in `Eca.Domain`, and each platform declares the methods it allows on its own `PlatformInstanceType` member (`[PlatformReadMethods]`, read through `PlatformReadMethods` of Platforms); `ContentSourceSpecChecks` checks a spec against them in the package's tests
- Projects ending in `.ToExtract` are local project references. They are excluded from SCFD package publishing.

## Layer rules

`Directory.Build.targets` of this folder refuses a wrong reference before it resolves; `tests/Eca.Tests.Architecture` reads
the built contract, domain and test kit.

- ECA depends on nothing of SCFD, EF Core or the SDK's data packages: it sits beneath its hosts
- beneath ECA: the kernel and Files abstractions, the OMD and Platforms contracts, the core, OMD and ORE test kits, and the
  other pieces pending for the core
- `Eca.Domain` uses the BCL alone
- `Eca.Abstractions` takes `Eca.Domain`, the kernel and its pending pieces, the Files, OMD and Platforms abstractions:
  nothing else, no framework reference, no social media project, no store
- a social media platform project takes Platforms alone; no social media package takes the ECA contract
- a package opens its internals to `Eca.Tests.*` only
- every enum ends in `Type`, `Status`, `Level` or `Method`

## Source categories

- each content source keeps two category enums: `{Registry}ExternalCategoryType`, the source's own tree, one member per
  node with its `[EnumRoute]`, append-only; `{Registry}InternalCategoryType`, the library's own tree of two levels, whose
  leaves name the external members they merge with `[MapsFrom]`
- an external tree is selected from through the internal one, since it may split by deal, run too fine or mix subjects
- the member rules: [Abstractions README § External enum](packages/Abstractions/README.md#external-enum); what a
  registry's tests check: [Testing README § Rules](packages/Testing/README.md#rules)

## Later

- the registries and their readers
- the page read brokers
- social media sits inside ECA since 2026-12-12 (developer): [social media](packages/SocialMedia/social-media.md), `WoD.Sdk.Beta.Be.Eca.SocialMedia.*`, one project per network under `packages/SocialMedia/`
