# WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract

The registry-neutral ECA (External Content Access) contract used by registry libraries, readers and SCFD: content publishers, content sources and
source category trees. It references `WoD.Sdk.Beta.Be.Eca.Domain.ToExtract` for `ContentSourceReadMethod`, `WoD.Sdk.Beta.Be.Abstractions`, `WoD.Sdk.Beta.Be.Files.Abstractions` for shared
file content, `WoD.Sdk.Beta.Be.Platforms.Abstractions.ToExtract` for the `PlatformInstanceType` a source publishes on, `WoD.Sdk.Beta.Be.Omd.Abstractions.ToExtract` for `OrganizationKey` and `WoD.Sdk.Beta.Be.Abstractions.ToExtract` (a project reference: the staged core kernel piece, bound for `WoD.Sdk.Beta.Be.Abstractions`, that holds `EnumDisplayName` and `EnumDisplayNames<TEnum>`, the append-only enum pieces `AppendOnly`, `Retired`, `RetiredBy` and `EnumRetirements<TEnum>`, and the tree, map and route pieces `Parent`, `EnumTree<TEnum>`, `MapsFrom`, `EnumMap<TSource, TTarget>`, `EnumRoute` and `EnumRoutes<TEnum>`, and the typed string key pieces `IStringKey<TSelf>`, `StringKeys.IsValid<TKey>` and `StringKeyJsonConverter<TKey>` behind `ContentSourceKey`; one way, the kernel never references ECA). It knows nothing of
collection: the broker, reader, fetch, challenge and render seams live in SCFD's Collection family, after this one.

| Namespace | Holds |
|---|---|
| `ContentSourceCategories` | an external member's route is the generic `[EnumRoute]` of `Abstractions.ToExtract` (`WoD.Sdk.Beta.Be.Foundation.Enums`), in the one format `Constants/ContentSourceCategoryConstants.RoutePattern` gives (`^/([a-z0-9_-]+/)+\z`: a relative path with a leading and a trailing `/` and lowercase slug segments); an internal member's parent is the generic `[Parent]` and the external members an internal leaf merges the generic `[MapsFrom]`, both of `Abstractions.ToExtract` (`WoD.Sdk.Beta.Be.Foundation.Enums`); an external enum is an append-only enum (`[AppendOnly]`) and retires a member with the generic `[Retired]` (dropped, nothing replaces it) or `[RetiredBy(successor)]` (retired, repeatable, one successor each: a split repeats it, a merge names one successor from several members, a chain is allowed) of `Abstractions.ToExtract` (`WoD.Sdk.Beta.Be.Foundation.Enums`); the lookups are the kernel's readers of `WoD.Sdk.Beta.Be.Foundation.Enums`, with no ECA lookup type: `EnumRoutes<TExternal>` for the routes (compared as written; `TryFindDeepest` takes a canonical route and finds the deepest declared route it nests under), `EnumTree<TInternal>` for the tree, `EnumMap<TExternal, TInternal>` for the direct map, `EnumRetirements<TExternal>` for the retirement of an external (its direct successors and the live members at the ends of its chains) and `EnumRouteMap<TExternal, TInternal>` for the route-subtree coverage, every map frozen on first use (so enumeration order is not the declaration order) |
| `ContentPublishers` | `Models/ContentPublisherSpec` — a publisher declared in code, keyed by an `OrganizationKey`; `ContentPublisherConstants` — its name, description and logo bounds; the key's bounds are `OrganizationKey.MaxLength` and `Pattern` |
| `ContentPackages` | `Models/ContentPackageDeclaration` — what a source package declares: its `OrganizationSpec`, `BrandSpec`, `ContentPublisherSpec`, `ContentSourceSpec` and `ContentSourceCategoryBinding` lists (a binding names the source, its external enum and the enum's `CategorySetKey`, which never changes); a package registers one (`AddOlxContentPackage`, `AddAfishaContentPackage`) and a consumer resolves every registered one as an `IEnumerable<ContentPackageDeclaration>`; there is no generic registration yet: the contract takes no DI package (`CheckEcaContractReferences`) |
| `ContentPublishers.Extensions` | `ContentPublisherExtensions.ToContentPublisherSpec(brand, organization)` — the publisher an organization runs under its brand: the organization's key, the brand's name, default description and logo (the brand keeps the description's translations, and a consumer takes them from the package's `Brands`); a brand of another organization throws |
| `ContentSources` | `Models/ContentSourceKey` — a source's key, a record struct over a string (`Value`, `MaxLength` 64, `Pattern`) and an `IStringKey<ContentSourceKey>` of the kernel, so `StringKeys.IsValid<ContentSourceKey>` checks its text and the kernel's `StringKeyJsonConverter<ContentSourceKey>` reads and writes it as a plain string; `Models/ContentSourceSpec` — a source's key, publisher key (an `OrganizationKey`), name, `PlatformInstanceType` (`Other` is any website), URL and read method; its read method `ContentSourceReadMethod` (`Page`, `Sitemap`, `Feed`, `Api`) lives in `WoD.Sdk.Beta.Be.Eca.Domain.ToExtract`, same namespace; the address shapes live in `Platforms.Abstractions` (`PlatformAddressShape`, `PlatformAddressShapes.ByInstanceType`); the read methods each platform allows are its own declaration (`[PlatformReadMethods]`, read through `PlatformReadMethods` of `Platforms.Abstractions`); `ContentSourceConstants` — its name and URL bounds |
| `Logos` | `LogoChecks.FailureOf` — a logo's content is a well-formed SVG (no document type) with an svg root in the SVG namespace, only the listed shape elements and attributes, no `url()` value or CSS escape and no processing instruction. The test kit runs it over every declared logo and SCFD's startup sync before it stores a publisher's; bound for Files with the publisher logo rules |

### External enum

The rules for every source's external category enum, so each enum keeps only a one-line summary per member:

- a member is named by its English path, parent segments first (`RealEstateApartmentsSale`), never renamed once published, and
  stored and sent by name
- its summary reads `Refers to {Source}'s «{label}» category.`, the label in the source's own language
- its `[EnumDisplayName]` holds the node's own English name, never the path (`Sale`, not `Real estate apartments sale`);
  translations come later
- every member carries `[EnumDisplayName]` and an `[EnumRoute]` in the canonical format; every internal member carries an
  `[EnumDisplayName]` too (the ECA test kit's conformance checks both)

### Retired externals

A source's external tree changes over time. A member the source removed is never deleted, renamed or marked `[Obsolete]`: stored
rows and old references keep resolving, an internal leaf's `[MapsFrom]` still names the retired
external, and `[Obsolete]` would make every such reference warn the build. It stays in its enum and is retired by an
attribute on the external enum only, an append-only enum marked `[AppendOnly]`: `[Retired]` when nothing replaces it, `[RetiredBy(successor)]`
when a member does (repeat it to split one member into several; several members naming one successor merge). `RetiredBy`
implies retired, so a member carries one of the two. `EnumRetirements.CurrentOf` gives the live members a retired one now resolves to,
`EnumRouteMap.RoutesOf` skips retired externals, and `EnumRoutes.RouteOf` and `TryFindDeepest` still answer for them. The attributes and `EnumRetirements<TEnum>`
are the generic append-only enum pieces (`to-extract/be/`); a registry's tests inherit `ContentSourceCategoryConformance` of the
ECA test kit `WoD.Sdk.Beta.Be.Eca.Testing.ToExtract`, which checks the marker, the external members snapshot and every declaration rule; the
kernel readers build their maps without checks.

The kernel readers cache every attribute read in frozen maps, never reading by reflection per call (with 200 routes,
10,000 listing paths resolve in 0.74 ms cached against 4.23 s by reflection).

The rules a publisher or a source spec must pass are in `WoD.Sdk.Beta.Be.Eca.Testing.ToExtract`'s README; a
registry's categories are checked by its own unit tests ([eca.md](../../eca.md#source-categories)).
