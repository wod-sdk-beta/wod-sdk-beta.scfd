# Source categories

*Last updated: 2026-12-09*

How SCFD names a post source's categories in code. The data rules — C# declarations as an enum, English member names,
the registry's codes only in the paired data (the route), stable names — are the w2 convention
wow-two-ws/conventions/development/backend/dotnet/core/mla/constructs/data/reference-data.md; this doc adds SCFD's
names (developer, 2026-11-29).

## Two layers per post source

- must keep two category layers per post source, each its own enum (developer, 2026-12-09):
  - `{Registry}ExternalCategory` — the registry's own categories, one member per native node, paired with its route:
    `OlxExternalCategoryType.RealEstateApartmentsSale` → route `/nedvizhimost/kvartiry/prodazha/`.
  - `{Registry}InternalCategory` — the registry library's own categories, one member each, paired with its parent; a
    mapper maps each internal leaf to external members, and a parent gets everything its descendants map:
    `OlxInternalCategoryType.RealEstateApartments` covers long-term rent, sale, exchange and daily-rent apartments.
    It exists because an external tree is not always fit to select by: split by deal, too fine, or mixing subjects.
- must not keep an SCFD-wide category tree: a consumer selects by the internal categories of each post source it
  includes; search and subscription across post sources improve later (developer, 2026-12-09).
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
- must ship External, Internal and the External → Internal map inside the registry library, so a product that
  integrates only that registry (no SCFD) can send a request with either an external or an internal category.
- must keep the registry library free of SCFD packages, `Scfd.Abstractions` included; the category types live in a
  registry-neutral package (developer, 2026-11-29: split now, for strict separation).
- must name a category by its subject noun, never by an adjective or a deal that reads as a filter:
  `RealEstateResidentialComplexes` (ЖК, one page per complex), never `NewDevelopments` (developer, 2026-11-29).
- must put the External or Internal word in each enum's name, which states the layer a member comes from;
  `{Registry}Categories` holds only the registry's declarations and lookups.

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

An external category is an enum member and its route; an internal category is an enum member and its parent; a mapper
maps internal leaves to external members; a parent gets everything its descendants map. A deal is not a type: it is an
internal child. The generic records and the lookups live in the registry-neutral package; each registry declares its own
enums and rows.

| Part | Where | Holds |
|---|---|---|
| Declared rows | `sources/Abstractions/PostSourceCategories/` | `ExternalCategory<TCategory>(Category, Route)` and `InternalCategory<TCategory>(Category, Parent)` records |
| Mapper seam | `sources/Abstractions/PostSourceCategories/` | `IPostSourceCategoryMapper<TInternal, TExternal>`: `Map(category)` gives the externals an internal category merges, none for a parent |
| Lookups | `sources/Abstractions/PostSourceCategories/` | `PostSourceCategories<TExternal, TInternal>` over the rows and the mapper: `RouteOf`, `TryFindExternal`, `ParentOf`, `ChildrenOf`, `ExternalsOf`, `RoutesFor`, `InternalOf`, and the declarations as given: `Externals`, `Internals`, `Mapper` |
| Ref | `sources/Abstractions/PostSourceCategories/` | `PostSourceCategoryRef` (source key, `CategoryLayerType`, the enum member's name as key) and `CategoryRoute` (route and URL reading) |
| Ref validator | `sources/Validation/PostSourceCategories/Validators/` | `PostSourceCategoryRefValidator` |
| Declaration validator | `sources/Validation/PostSourceCategories/Validators/` | `PostSourceCategoriesValidator<TExternal, TInternal>`: the nine rules below |
| Per registry | `sources/{Registry}/` | the enums `{Registry}ExternalCategory` and `{Registry}InternalCategory`, the static `{Registry}Categories` and `Mappers/{Registry}CategoryMapper` |

- must declare a registry's categories as two enums, two collections in `{Registry}Categories`, one file each
  (`OlxCategories.External.cs`, `.Internal.cs`), plus `OlxCategories.cs`, and a mapper `Mappers/OlxCategoryMapper.cs`
  (developer, 2026-12-09):
  - `External` — `ExternalCategory<{Registry}ExternalCategory>` rows, one per member in the source's order, each with
    its route, a relative path on the source's host (`/nedvizhimost/kvartiry/`).
  - `Internal` — `InternalCategory<{Registry}InternalCategory>` rows, one per member with its parent; a vertical has none.
  - `{Registry}CategoryMapper` — an `IPostSourceCategoryMapper<TInternal, TExternal>`, a sealed stateless class with one
    switch expression over the internal leaves, `_ => []` for a parent; a mapped external covers its whole route subtree.
  - `Current` — the lazy `PostSourceCategories<TExternal, TInternal>` over the registry's `WebsiteUrl` and the mapper,
    and a `ToRef()` extension on each enum that makes the `PostSourceCategoryRef` of source key, layer and member name.
- must give an external member's enum summary the source's own label (OLX: the ru label) and an internal member's the
  English label; both enums serialize by name (`JsonStringEnumConverter<T>`), never as a number.
- must keep the runtime type free of data validation: `PostSourceCategories` and `PostSourceCategoryRef` guard against
  `null` only and trust the declarations. `PostSourceCategories` builds its lookups by calling the mapper for every
  declared internal member and tolerates a bad declaration (the first row of a member wins), so the validator can report
  it. Lookups keep their `ArgumentException` for a caller's mistake: a member the registry did not declare.
- must validate a registry's declarations with `PostSourceCategoriesValidator<TExternal, TInternal>`, which checks both
  enums' pairing with their data and the mapper; every message names the offending member (developer, 2026-12-09). The
  open generic is not picked up by the assembly scan, so the registry's unit test runs it:
  `new PostSourceCategoriesValidator<OlxExternalCategoryType, OlxInternalCategoryType>().Validate(OlxCategories.Current)`
  must be valid. The nine rules:
  1. every external member is declared exactly once, and nothing undeclared appears;
  2. every route is a relative path;
  3. routes are unique after normalisation;
  4. every internal member is declared exactly once;
  5. a parent is a declared member, never the member itself, and no parent chain loops, so every sub-category has exactly
     one parent and the tree is rooted;
  6. a parent (an internal member with children) maps nothing, and every internal leaf maps at least one declared external;
  7. no external is mapped twice, by two leaves or twice by one;
  8. no mapped external nests under another mapped external (route prefix), which keeps a parent's routes free of another
     category's ads;
  9. every external leaf (an external no other external nests under) is covered by a mapped external at or above it; with
     7 and 8 that is exactly once, chosen over "at least one" because `InternalOf` gives an ad one internal category.
- must keep the registry's own unit test for the lookups on real data, not for the rules above: `OlxCategoriesTests`
  asserts the lookups (`RoutesFor(RealEstateApartments)` is four routes; `InternalOf` of a child of a mapped external is
  that external's leaf), the mapper's rows and `ToRef()`.
- must validate a ref where the host accepts it: `PostSourceCategoryRefValidator` sits in `Scfd.Sources.Validation`,
  which the `AddScfd()` scan of that assembly registers, so a host resolves `IValidator<PostSourceCategoryRef>`. It checks
  the source is a post source key (`PostSourceConstants`), the layer is defined and the key is not empty and at most 128
  characters. Whether the layer's enum has the member is the broker's parse (`Enum.TryParse`, ordinal, exact name), which
  answers an invalid request naming the layer and key.
- must target a category at its post source's key: `PostSourceCategoryRef.Source` holds the post source key, a snake_case
  key that starts with the publisher key and `_` (`olx_uz_website`), never a registry name such as `olx-uz`.
- must name an enum member by its English path in PascalCase (`RealEstateApartmentsSale`) and never rename one once
  published; only the source key is snake_case.
- persisted marketplace values keep their old form until the development cutover re-seeds them: `MarketplaceSite.Key`
  and catalog keys such as `marketplace.olx-uz`. The OLX adapter links to a marketplace site by the site's host
  (`CanServe`), not by key, so the source key rename leaves the link working.

## Where they come from

- must declare a registry's categories in C# only, in its library: the enums `{Registry}ExternalCategory` and
  `{Registry}InternalCategory`, and the rows in `{Registry}Categories`; no data file, generator or script is kept
  (developer, 2026-12-09).
- the OLX categories: `scfd.backend-services/sources/Olx/OlxExternalCategoryType.cs`, `OlxInternalCategoryType.cs` and
  `OlxCategories.External.cs` and `.Internal.cs` and `Mappers/OlxCategoryMapper.cs`, seeded once from the 2026-11-29 read
  recorded in
  [olx-category-registry.md](../research/olx-category-registry.md).
- a registry change is a hand edit of the enum and its rows, shipped as a new package version: a rename or a moved route
  changes no member name; a new node adds a member and a row; a removed node's member turns `[Obsolete]` first and goes at
  the next major.
