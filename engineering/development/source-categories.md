# Source categories

*Last updated: 2026-12-10*

How SCFD names a content source's categories in code. The data rules — C# declarations as an enum, English member names,
the registry's codes only in the member's attributes (the route), stable names — are the w2 convention
wod-ws/conventions/development/backend/dotnet/core/mla/constructs/data/reference-data.md; this doc adds SCFD's
names (developer, 2026-11-29).

## Two layers per content source

- must keep two category layers per content source, each its own enum (developer, 2026-12-09):
  - `{Registry}ExternalCategory` — the registry's own categories, one member per native node, carrying its route as `[ContentSourceCategoryRoute]`:
    `OlxExternalCategoryType.RealEstateApartmentsSale` → route `/nedvizhimost/kvartiry/prodazha/`.
  - `{Registry}InternalCategory` — the registry library's own categories, one member each, carrying its parent as
    `[ContentSourceCategoryParent]`; each internal leaf carries the external members it merges as `[ContentSourceCategoryExternals]`, and a parent
    gets everything its descendants map:
    `OlxInternalCategoryType.RealEstateApartments` covers long-term rent, sale, exchange and daily-rent apartments.
    It exists because an external tree is not always fit to select by: split by deal, too fine, or mixing subjects.
- must not keep an SCFD-wide category tree: a consumer selects by the internal categories of each content source it
  includes; search and subscription across content sources improve later (developer, 2026-12-09).
- must keep an internal category abstract: one subject, cut at a level-2 grain, never one per registry section
  (OLX: 63 subject categories under 12 verticals, and 14 deal children) (developer, 2026-11-29).
- must merge every external node into an internal category, never exclude one: a consumer that does not want a
  category leaves it out of its include list (developer, 2026-12-09). A section with no subject gets its own
  category: OLX's giveaway and barter sections become `OtherGiveaways` and `OtherBarter`.
  - A deal is never a type: it is an internal child of its subject, `RealEstateApartmentsRental` and
    `RealEstateApartmentsSale` under `RealEstateApartments` (developer, 2026-12-09).
  - Apartments covers every deal, building height and building age; the request's filter parameters carry that
    specificity, never a finer category.
  - An apartment is residential: a flat used commercially belongs to Commercial premises, as on OLX.uz, uybor,
    domtut, Cian and Rightmove (developer, 2026-11-29).
  - The External → Internal map lists every external route of the subject, so one internal category walks several
    routes (Apartments: long-term rent, sale, exchange, daily rent).
- must ship External, Internal and the External → Internal map (the attributes) inside the registry library, so a product that
  integrates only that registry (no SCFD) can send a request with either an external or an internal category.
- must keep the registry library free of SCFD packages, `Scfd.Abstractions` included; the category types live in a
  registry-neutral package (developer, 2026-11-29: split now, for strict separation).
- must name a category by its subject noun, never by an adjective or a deal that reads as a filter:
  `RealEstateResidentialComplexes` (ЖК, one page per complex), never `NewDevelopments` (developer, 2026-11-29).
- must put the External or Internal word in each enum's name, which states the layer a member comes from;
  `{Registry}Categories` holds only the registry's lookups.

```csharp
// a product that uses only the OLX library
var exact = await olx.GetAllAsync(new OlxGetAllRequest
{
    Category = OlxExternalCategoryType.RealEstateApartmentsSale.ToRef(), // one OLX node
});
var merged = await olx.GetAllAsync(new OlxGetAllRequest
{
    Category = OlxInternalCategoryType.RealEstateApartments.ToRef(), // every OLX apartments node
});
```

## The category template (developer, 2026-12-09)

An external category is an enum member carrying its route; an internal category is an enum member carrying its parent;
an internal leaf carries the external members it merges; a parent gets everything its descendants map. A deal is not a
type: it is an internal child. The attributes and the lookups live in the registry-neutral package; each registry
declares its own enums, with the attributes on the members.

| Part | Where | Holds |
|---|---|---|
| Attributes | `to-extract/eca/packages/Abstractions/ContentSourceCategories/Attributes/` | `ContentSourceCategoryRouteAttribute(route)` on an external member, `ContentSourceCategoryParentAttribute(parent)` on an internal member that has a parent, `ContentSourceCategoryExternalsAttribute(params categories)` on an internal leaf |
| Lookups | `to-extract/eca/packages/Abstractions/ContentSourceCategories/Registries/` | `ContentSourceCategoryRegistry<TExternal, TInternal>` over the enums' attributes, read once at construction: `RouteOf`, `TryFindExternal`, `ParentOf`, `ChildrenOf`, `ExternalsOf`, `RoutesFor`, `InternalOf`, and the declarations as read: `Routes`, `Parents`, `Mappings` |
| Ref | `to-extract/eca/packages/Abstractions/ContentSourceCategories/Models/`, `Enums/` and `Parsers/` | `ContentSourceCategoryRefModel` (a sealed record of a `ContentSourceKey`, `ContentSourceCategoryLayerType` and the enum member's name as key) and `ContentSourceCategoryPathParser` (route and URL reading; the URL helpers are `UrlParts` of `Ore.Urls`) |
| Ref validator | `to-extract/eca/packages/Validation/ContentSourceCategories/Validators/` | `ContentSourceCategoryRefModelValidator` |
| Declaration validator | `to-extract/eca/packages/Validation/ContentSourceCategories/Validators/` | `ContentSourceCategoryRegistryValidator<TExternal, TInternal>`: the eight rules below |
| Per registry | `sources/{Registry}/` | the enums `{Registry}ExternalCategoryType` and `{Registry}InternalCategoryType` with their attributes, and the static `{Registry}Categories` |

- must declare a registry's categories as two enums whose members carry the data as attributes, plus `OlxCategories.cs`
  (developer, 2026-12-10):
  - external members — `[ContentSourceCategoryRoute("/nedvizhimost/kvartiry/")]`, one per member in the source's order, a relative
    path on the source's host.
  - internal members — `[ContentSourceCategoryParent(...)]` on every member but a vertical; `[ContentSourceCategoryExternals(...)]` on every leaf,
    the external members it merges in the order written, each covering its whole route subtree.
  - `Current` — the lazy `ContentSourceCategoryRegistry<TExternal, TInternal>` over the registry's `WebsiteUrl`, and a `ToRef()`
    extension on each enum that makes the `ContentSourceCategoryRefModel` of source key, layer and member name.
- must give an external member's enum summary the source's own label (OLX: the ru label) and an internal member's the
  English label; both enums serialize by name (`JsonStringEnumConverter<T>`), never as a number.
- must keep the runtime type free of data validation: `ContentSourceCategoryRegistry` and `ContentSourceCategoryRefModel` guard against
  `null` only and trust the declarations. `ContentSourceCategoryRegistry` reads the attributes once at construction and tolerates
  a rule break (the first member in order wins), so the validator can report it; a declaration-shape error the compiler
  would catch if it could (two members sharing a value, an attribute argument that is not a defined member, an attribute
  on the wrong enum) throws `InvalidOperationException` naming the member and the fix. Lookups keep their
  `ArgumentException` for a caller's mistake: a member the enum does not define, or a member with no route.
- must validate a registry's declarations with `ContentSourceCategoryRegistryValidator<TExternal, TInternal>`, which checks both
  enums' attributes; every message names the offending member and the attribute (developer, 2026-12-09). The
  open generic is not picked up by the assembly scan, so the registry's unit test runs it:
  `new ContentSourceCategoryRegistryValidator<OlxExternalCategoryType, OlxInternalCategoryType>().Validate(OlxCategories.Current)`
  must be valid. The eight rules:
  1. every external member carries `[ContentSourceCategoryRoute]`;
  2. every route is a relative path;
  3. routes are unique after normalisation;
  4. a parent is never the member itself and no parent chain loops, so every sub-category has exactly one parent and the
     tree is rooted;
  5. a parent (an internal member with children) carries no `[ContentSourceCategoryExternals]`, and every internal leaf carries one
     naming at least one external;
  6. no external is named twice, by two leaves or twice by one;
  7. no mapped external nests under another mapped external (route prefix), which keeps a parent's routes free of another
     category's ads;
  8. every external leaf (an external no other external nests under) is covered by a mapped external at or above it; with
     6 and 7 that is exactly once, chosen over "at least one" because `InternalOf` gives an ad one internal category.
- must keep the registry's own unit test for the lookups on real data, not for the rules above: `OlxCategoriesTests`
  asserts the lookups (`RoutesFor(RealEstateApartments)` is four routes; `InternalOf` of a child of a mapped external is
  that external's leaf), the attributes' counts and `ToRef()`.
- must validate a ref where the host accepts it: `ContentSourceCategoryRefModelValidator` sits in `Eca.Validation`,
  which the `AddScfd()` scan of that assembly registers, so a host resolves `IValidator<ContentSourceCategoryRefModel>`. It checks
  the source is a content source key (`ContentSourceKey`), the layer is defined and the key is not empty and at most 128
  characters. Whether the layer's enum has the member is the broker's parse (`Enum.TryParse`, ordinal, exact name), which
  answers an invalid request naming the layer and key.
- must target a category at its content source's key: `ContentSourceCategoryRefModel.Source` holds the `ContentSourceKey`, a snake_case
  key that starts with the publisher key and `_` (`olx_uz_website`), never a registry name such as `olx-uz`.
- must name an enum member by its English path in PascalCase (`RealEstateApartmentsSale`) and never rename one once
  published; only the source key is snake_case.
- persisted marketplace values keep their old form until the development cutover re-seeds them: `MarketplaceSite.Key`
  and catalog keys such as `marketplace.olx-uz`. The OLX adapter links to a marketplace site by the site's host
  (`CanServe`), not by key, so the source key rename leaves the link working.

## Lookups and paths

- a route is a path on the source's host (`/nedvizhimost/kvartiry/`); a lookup also takes an absolute URL on the host of
  the source's URL. The query, the fragment, a trailing `/` and a leading `www.` on the host do not matter
  (`ContentSourceCategoryPathParser.PathOf`, which reads addresses through `UrlParts` in `Ore.Urls`).
  - `ContentSourceCategoryPathParser.RelativePathOf` reads a route that names no host: null for an absolute URL, a host or a non-path.
  - a relative route resolves against one placeholder root, so it reads as the same path whichever source it is bound to.
- `TryFindExternal(pathOrUrl)` finds the external whose route is the path, or the deepest segment prefix of it; false for a
  URL on another host.
- `ExternalsOf(internal)` lists the externals the category and its descendants map: its own, then each child's in member
  order; each covers its whole route subtree. `RoutesFor` lists their routes as declared.
- `InternalOf(external)` is the internal leaf that maps the external, else the leaf of its nearest mapped route ancestor;
  null when neither maps it or the external has no route. An external two internals map belongs to the first in member order.
- `Routes`, `Parents` and `Mappings` are `FrozenDictionary` maps, frozen at the end of the constructor; they expose the declarations as read, for the validator (enumeration order is not the member order): a member without a
  route has no `Routes` entry, a top category no `Parents` entry, and a `Mappings` list is as written, duplicates kept.
- each attribute sits on one enum only; the other enum's member carrying one is a declaration-shape error:
  - `[ContentSourceCategoryRoute]` on an external member.
  - `[ContentSourceCategoryParent]` on an internal member that has a parent; a top category carries none.
  - `[ContentSourceCategoryExternals]` on an internal leaf; a parent carries none, since it gets its descendants'.
- `[ContentSourceCategoryParent]` and `[ContentSourceCategoryExternals]` take `object` arguments to keep a call site short
  (`[ContentSourceCategoryExternals(OlxExternalCategoryType.Jobs)]`); the registry's constructor checks each is a defined member of
  the registry's enum.
- a ref's key is the name of the registry's enum member for its layer. A ref is a sealed record, so equality reads the source,
  the layer and the key, ordinally, and a ref equals the same ref read from the wire.
  - wire form: `{"source":"olx_uz_website","layerType":"internal","key":"RealEstateApartments"}`.
  - `ToString()`: `{source}:{layer}:{key}`, such as `olx_uz_website:internal:RealEstateApartments`.
  - the constructor checks no data: a ref read from the wire is valid only after its validator passed it.

## Where they come from

- must declare a registry's categories in C# only, in its library: the enums `{Registry}ExternalCategoryType` and
  `{Registry}InternalCategoryType`, with the data as attributes on their members; no data file, generator or script is kept
  (developer, 2026-12-09).
- the OLX categories: `scfd.backend-services/sources/Olx/OlxExternalCategoryType.cs`, `OlxInternalCategoryType.cs`, seeded once from the 2026-11-29 read recorded in
  [olx-category-registry.md](../research/olx-category-registry.md).
- a registry change is a hand edit of the enum and its attributes, shipped as a new package version: a rename or a moved route
  changes no member name; a new node adds a member and its attributes; a removed node's member turns `[Obsolete]` first and goes at
  the next major.
