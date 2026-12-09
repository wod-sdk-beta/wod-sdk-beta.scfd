# Source categories

*Last updated: 2026-12-08*

How SCFD names a registry's categories in code. The data rules — a data file, English kebab-case keys, the registry's
codes only in `nativeId` and `route`, labels, stable keys, generated constants — are the w2 convention
wow-two-ws/conventions/development/backend/dotnet/core/mla/constructs/data/reference-data.md; this doc adds SCFD's
names (developer, 2026-11-29).

## Three layers

- deferred (developer, 2026-12-06): the SCFD category layer — consumers filter by topic words for now; Internal
  categories stay as configuration, and External exists to apply that configuration.
- must keep three category layers, each with its own generated constants (developer, 2026-11-29):
  - `{Registry}ExternalCategories` — the registry's own tree, one constant per native node:
    `OlxExternalCategories.RealEstate.Apartments.Sale` → key `real-estate/apartments/sale`, route
    `/nedvizhimost/kvartiry/prodazha/`.
  - `{Registry}InternalCategories` — the registry library's own categories, each merging one or more external nodes:
    `OlxInternalCategories.RealEstate.Apartments` merges long-term rent, sale, exchange and daily-rent apartments.
  - `ScfdCategories` — SCFD's abstract tree across every source ever added, so it holds more categories than any
    one registry: `ScfdCategories.RealEstate.Apartments`.
- must keep an internal or SCFD category abstract: one subject, cut at SCFD's level-2 grain, never one per registry
  section (OLX: 60 internal categories under 11 verticals) (developer, 2026-11-29).
  - Apartments covers every deal, building height and building age; the request's filter parameters carry that
    specificity, never a finer category.
  - An apartment is residential: a flat used commercially belongs to Commercial premises, as on OLX.uz, uybor,
    domtut, Cian and Rightmove (developer, 2026-11-29).
  - The External → Internal map lists every external route of the subject, so one internal category walks several
    routes (Apartments: long-term rent, sale, exchange, daily rent).
- must ship External, Internal and the External → Internal map inside the registry library, so a product that
  integrates only that registry (no SCFD) can send a request with either an external or an internal category.
- must keep the Internal → `ScfdCategories` map in SCFD; the registry library references no SCFD package,
  `Scfd.Abstractions` included, and the types both use live in a registry-neutral package (developer, 2026-11-29:
  split now, for strict separation).
- must name a category by its subject noun, never by an adjective or a deal that reads as a filter:
  `real-estate/residential-complexes` (ЖК, one page per complex), never `new-developments` (developer, 2026-11-29).
- may give an internal category the same key as an SCFD category when both mean the same set
  (`real-estate/apartments`); they stay separate constants in separate packages, joined by the map.
- must not name any layer `{Registry}Categories`: the External or Internal word states which tree a constant comes
  from.

```csharp
// a product that uses only the OLX library (names not final beyond the class names)
var exact = await olx.GetAllAsync(new OlxGetAllRequest
{
    Category = OlxExternalCategories.RealEstate.Apartments.Sale, // one OLX node
});
var merged = await olx.GetAllAsync(new OlxGetAllRequest
{
    Category = OlxInternalCategories.RealEstate.Apartments, // every OLX apartments node
});
```

## The category template (developer, 2026-12-08)

The category vector follows the layer-1 template of the data and behavior constructs: constants, enums, specs and
validators, with the runtime trees trusting validated specs.

| Part | Where | Holds |
|---|---|---|
| Constants | `sources/Abstractions/PostSourceCategories/Constants/` | `CategoryConstants`: `MaxDepth` (6) and `KeyPattern` |
| Enums | `sources/Abstractions/PostSourceCategories/Enums/` | `CategoryLayerType`, `CategoryDealType` |
| Specs | `sources/Abstractions/PostSourceCategories/Models/` | `ExternalCategorySpec`, `InternalCategorySpec`, and the roots `ExternalCategoryTreeSpec`, `CategoryMapSpec` |
| Validators | `sources/Validation/PostSourceCategories/Validators/` | one per spec above, and `PostSourceCategoryRefValidator` |
| Runtime | `sources/Abstractions/PostSourceCategories/` | `CategoryKey` (path helpers), `CategoryTree`, `ExternalCategoryTree`, `CategoryMap`, `PostSourceCategoryLayers`, `PostSourceCategoryRef` |

- must declare a registry's category data as specs, never as nodes built in code:
  - `ExternalCategoryTreeSpec` — the external tree: the post source key it belongs to and its `ExternalCategorySpec`
    categories (key, native id, labels, route, picker flag). It holds no host: a different base URL is a different
    source, so `ExternalCategoryTree.Load` and `CategoryMap.Build` take the post source's `Url`, and a route's host is
    matched against that URL's host.
  - `CategoryMapSpec` — the internal tree and its map: the external tree spec, the `InternalCategorySpec`
    categories with their merges, the deal per external key and the excluded keys.
- must validate a spec where the host accepts it: the validators sit in `Scfd.Sources.Validation`, which the
  `AddScfd()` scan of that assembly registers, so a host resolves `IValidator<ExternalCategoryTreeSpec>`,
  `IValidator<CategoryMapSpec>` and `IValidator<PostSourceCategoryRef>`.
- must keep every data check in the validators: key form, depth (`CategoryConstants.MaxDepth`), repeats, missing
  parents, native-id and route repeats, routes being relative paths, merges, deals and
  exclusions naming existing external keys, no merge or deal under another, no merge touching an excluded subtree,
  every external leaf merged or excluded, and defined enum values. A ref's validator checks the source is a post
  source key (`PostSourceSpecConstants`), the layer is defined and the key matches `CategoryConstants.KeyPattern`.
- must keep the runtime types free of data validation: `CategoryTree`, `ExternalCategoryTree`, `CategoryMap` and
  `PostSourceCategoryRef` guard against `null` only and expect a spec its validator passed. Lookups keep their
  `ArgumentException` for a caller's mistake: a key the tree lacks, or a ref for another source in `PostSourceCategoryLayers`.
- must validate a registry's real declaration data in a registry test: `OlxCategoryTreesTests` runs the embedded OLX
  file through `ExternalCategoryTreeSpecValidator`, so `OlxCategoryTrees.External` loads without a check of its own.
- must target a category at its post source's key: `PostSourceCategoryRef.Source`, `ExternalCategoryTreeSpec.PostSourceKey`
  and `PostSourceCategoryLayers.Source` hold the post source key, a snake_case key that starts with the publisher key and `_`
  (`olx_uz_website`), never a registry name such as `olx-uz`.
- must keep category path segments kebab-case (`real-estate/apartments`); only the source key is snake_case.
- persisted marketplace values keep their old form until the development cutover re-seeds them: `MarketplaceSite.Key`
  and catalog keys such as `marketplace.olx-uz`. The OLX adapter links to a marketplace site by the site's host
  (`CanServe`), not by key, so the source key rename leaves the link working.

## Where they come from

- the OLX tree: `scfd.backend-services/sources/Olx/olx_uz_website.categories.json`, regenerated by
  `scfd.backend-services/tools/olx-categories.py`; the registry doc is
  [olx-category-registry.md](../research/olx-category-registry.md).
- a registry change ships as a new package version: a rename or a moved route changes no constant; a new node adds one;
  a removed node's constant turns `[Obsolete]` first and goes at the next major.
