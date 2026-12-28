# Source categories

*Last updated: 2026-12-23*

How SCFD names a content source's categories in code. The data rules — C# declarations as an enum, English member names,
the registry's codes only in the member's attributes (the route), stable names — are the w2 convention
wod-ws/conventions/development/backend/dotnet/core/mla/constructs/data/reference-data.md; this doc adds SCFD's
names (developer, 2026-11-29).

## Two layers per content source

- must keep two category layers per content source, each its own enum (developer, 2026-12-09):
  - `{Registry}ExternalCategoryType` — the registry's own categories, one member per native node, carrying its route as the kernel's generic `[EnumRoute]`, and the format of its routes as an enum-level `[EnumRoutePattern]`:
    `OlxExternalCategoryType.RealEstateApartmentsSale` → route `/nedvizhimost/kvartiry/prodazha/`.
  - `{Registry}InternalCategoryType` — the registry library's own categories, one member each, carrying its parent as
    `[Parent]`; each internal leaf carries the external members it merges as `[MapsFrom]`, and a parent
    gets everything its descendants map. The tree has two levels, a top category (a vertical) and its leaves:
    `OlxInternalCategoryType.RealEstateApartmentsRental` is a leaf of the vertical `RealEstate` and covers OLX's long-term rent apartments.
    It exists because an external tree is not always fit to select by: split by deal, too fine, or mixing subjects.
- must declare the internal tree and the map with the kernel's generic enum pieces (developer, 2026-12-13): `[Parent]` read by
  `EnumTree<TInternal>` and `[MapsFrom]` read by `EnumMap<TExternal, TInternal>`, in `WoD.Sdk.Beta.Be.Foundation.Enums`
  (`to-extract/be/`, bound for core), so any taxonomy (sectors, regions) and any provider code set reuses them. A member's
  route is enum metadata too (developer, 2026-12-13): `[EnumRoute]` read by `EnumRoutes<TExternal>`, which compares routes as
  written and nests them on `/` segment boundaries. The format those routes follow is declared on the enum itself, as
  `[EnumRoutePattern(pattern)]` (developer, 2026-12-13): ECA provides the pattern string
  (`ContentSourceCategoryConstants.RoutePattern`), `EnumRoutes<TExternal>.Pattern` reads it (null when the enum declares none), and
  nothing at run time checks a route against it or compiles it; the registry's tests do, through the test kits. The coverage -- the leaf that owns each routed
  external and the route-subtree coverage -- lives in the kernel reader `EnumRouteMap<TExternal, TInternal>` (`TargetOf`, `SourcesOf`,
  `RoutesOf`; developer, 2026-12-13).
- must not keep an SCFD-wide category tree: a consumer selects by the internal categories of each content source it
  includes; search and subscription across content sources improve later (developer, 2026-12-09).
- must keep an internal category abstract: one subject, cut at a level-2 grain, never one per registry section
  (OLX: the subject leaves under 11 verticals, and two childless tops) (developer, 2026-11-29).
- must merge every external node into an internal category, never exclude one: a consumer that does not want a
  category leaves it out of its include list (developer, 2026-12-09). A section with no subject gets its own
  category: OLX's giveaway and barter sections become the childless top categories `Giveaways` and `Barter`, each carrying its externals itself (developer, 2026-12-13).
  - A deal is never a type or a level of its own: it sits inside the leaf, `RealEstateApartmentsRental` and
    `RealEstateApartmentsSale` are two leaves directly under the vertical `RealEstate`.
  - A leaf covers every building height and building age of its subject and deal; the request's filter parameters carry that
    specificity, never a finer category.
  - An apartment is residential: a flat used commercially belongs to Commercial premises, as on OLX.uz, uybor,
    domtut, Cian and Rightmove (developer, 2026-11-29).
  - The External → Internal map lists every external route of the leaf, so one internal category walks several
    routes when the source splits its subject and deal into several nodes.
- must ship External, Internal and the External → Internal map (the attributes) inside the registry library, so a product that
  integrates only that registry (no SCFD) can send a request with either an external or an internal category.
- must keep the registry library free of SCFD packages, `Scfd.Abstractions` included; the category types live in a
  registry-neutral package (developer, 2026-11-29: split now, for strict separation).
- must name a category by its subject noun, never by an adjective or a deal that reads as a filter:
  `RealEstateResidentialComplexes` (ЖК, one page per complex), never `NewDevelopments` (developer, 2026-11-29).
- must put the External or Internal word in each enum's name, which states the layer a member comes from;
  the lookups are the kernel's static enum readers of the two enums, with no holder class and no lookup type.

```csharp
// a product that uses only the OLX library
var exact = await olx.GetAllAsync(new OlxGetAllRequest
{
    ExternalCategory = OlxExternalCategoryType.RealEstateApartmentsLongTermRent, // one OLX node
});
var merged = await olx.GetAllAsync(new OlxGetAllRequest
{
    InternalCategory = OlxInternalCategoryType.RealEstateApartmentsRental, // every OLX node the leaf merges
});
```

## Requests by category

- a registry's request (`SourceGetAllRequest<TExternal, TInternal>`) names one category, `ExternalCategory` or
  `InternalCategory`, as the enum member itself; `SourceCollectionBroker.CategoryRoutes<TExternal, TInternal>(request)`
  resolves it through the kernel enum readers of those enums, with no registry argument.
  - an external member reads the routes of the live members it stands for now (`EnumRetirements<TExternal>.CurrentOf`): its own when it is live, its
    live successors' when it is retired, none when every successor chain ends at a dropped member.
  - an internal member reads every live route it covers (`EnumRouteMap.RoutesOf`).
  - a request of another registry's enums, one that names both members, or a value its enum does not define fails validation.
  - an empty list reads nothing: `GetAllAsync` reports it as it reports every request with no catalog route.

## The category template (developer, 2026-12-09)

An external category is an enum member carrying its route; an internal category is an enum member carrying its parent;
an internal leaf carries the external members it merges; a parent gets everything its descendants map. A deal is not a
type or a level: it sits inside the leaf (`RealEstateApartmentsRental`), and an internal tree has two levels. The attributes and the readers live in the kernel; each registry
declares its own enums, with the attributes on the members.

| Part | Where | Holds |
|---|---|---|
| Attributes | `to-extract/be/packages/Abstractions/Foundation/Enums/` | the generic attributes of `WoD.Sdk.Beta.Be.Foundation.Enums` (`to-extract/be/`): `EnumRouteAttribute(route)` on an external member, `EnumRoutePatternAttribute(pattern)` on the external enum (the format its routes follow), `ParentAttribute(parent)` on an internal member that has a parent, `MapsFromAttribute(params sources)` on an internal leaf, and on an external member `RetiredAttribute` (dropped, nothing replaces it) or `RetiredByAttribute(successor)` (retired, a member replaces it; repeatable), on an external enum marked `AppendOnlyAttribute` |
| Lookups | `to-extract/be/packages/Abstractions/Foundation/Enums/` | the kernel's static readers, each read lazily once per enum: `EnumRoutes<TExternal>` (`RouteOf`, `TryFindDeepest`, the routes and their nesting), `EnumTree<TInternal>` (`ParentOf`, `ChildrenOf`), `EnumMap<TExternal, TInternal>` (the direct map), `EnumRetirements<TExternal>` (`IsRetired`, `SuccessorsOf`, `CurrentOf`) and `EnumRouteMap<TExternal, TInternal>` (the route-subtree coverage: `SourcesOf`, `RoutesOf`, `CurrentTargetOf`); ECA adds no lookup type |
| Route format | `to-extract/eca/packages/Abstractions/ContentSourceCategories/Constants/` | `ContentSourceCategoryConstants.RoutePattern` (`^/([a-z0-9_-]+/)+\z`), the pattern string every external enum declares as its `[EnumRoutePattern]`; no compiled regex |
| Declaration rules | `to-extract/eca/packages/Testing/ContentSourceCategories/` (ECA's values) and `to-extract/be/packages/Testing/` (the rules) | `ContentSourceCategoryConformance<TExternal, TInternal>`, which every registration's tests inherit, and the checks it calls: the rules below |
| Per registry | `sources/{Registry}/` | the enums `{Registry}ExternalCategoryType` and `{Registry}InternalCategoryType` with their attributes; no lookup class: a file calls the kernel readers of the two enums directly |

- must declare a registry's categories as two enums whose members carry the data as attributes
  (developer, 2026-12-10):
  - the external enum — `[EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]`, below `[AppendOnly]`: the one route
    format, declared on the enum so a route reads and compares as written; the test kit holds the declaration to ECA's pattern.
  - external members — `[EnumRoute("/nedvizhimost/kvartiry/")]`, one per member in the source's order, a canonical relative
    path on the source's host (it matches the enum's `[EnumRoutePattern]`); and `[EnumDisplayName("Apartments")]`, so a category reads in English at runtime through
    `EnumDisplayNames<TEnum>` (`WoD.Sdk.Beta.Be.Foundation.Naming`, staged in `to-extract/be/` for the core kernel). Every external
    member carries both; how a member is named, summarised and displayed: [ECA Abstractions README § External enum](../codebase/scfd.backend-services/to-extract/eca/packages/Abstractions/README.md#external-enum).
  - internal members — `[EnumDisplayName(...)]` on every member (a top category and a leaf alike), the English name a person reads;
    `[Parent(...)]` on every member but a top category; `[MapsFrom(...)]` on every leaf,
    the external members it merges in the order written, each covering its whole route subtree. A leaf's parent is a vertical,
    never another leaf's: the tree has two levels.
  - no holder class and no `using` alias (developer, 2026-12-14): a file calls the kernel readers on the two enums,
    `EnumRoutes<OlxExternalCategoryType>.Routes` for OLX; an alias only where one file repeats a long closed generic many times.
- must give an internal member's enum summary the English label; both enums serialize by name (`JsonStringEnumConverter<T>`), never as a number.
  An external member's summary and display name: [ECA Abstractions README § External enum](../codebase/scfd.backend-services/to-extract/eca/packages/Abstractions/README.md#external-enum).
- must keep the runtime type free of data validation: the kernel readers trust the declarations: each reads its attributes once per
  enum, on first use, and builds
  its maps without checks (developer, 2026-12-13): a rule break, two members sharing a value and an attribute on the wrong enum are
  read as declared (the first member in order wins) and left to the test kit; only an attribute argument that is not a defined
  member, which a kernel reader cannot read, throws `InvalidOperationException` naming the member and the fix, on the first use and every use after it. Lookups keep their
  `ArgumentException` for a caller's mistake: a member the enum does not define; a member with no route is `null` from `EnumRoutes<TExternal>.RouteOf`.
- must check a registry's declarations in its own test project, never at run time (developer, 2026-12-13): enum validation runs
  only in package test projects. The registry's tests inherit `ContentSourceCategoryConformance<TExternal, TInternal>` (the
  ECA test kit `WoD.Sdk.Beta.Be.Eca.Testing.ToExtract`), one fact per rule, each failing with the rule's name and one line per offending
  member that names the member and the attribute; OLX's is `OlxCategoryConformanceTests`. Every rule is generic: the suite inherits
  `EnumRouteMapConformance<TSource, TTarget>` of the core test kit `WoD.Sdk.Beta.Be.Testing.ToExtract` and supplies ECA's values (the
  route pattern, two levels, the external/internal wording, which attributes belong to which side); each kit pins its rules on a passing and a failing sample
  ([ECA Testing README](../codebase/scfd.backend-services/to-extract/eca/packages/Testing/README.md#rules)). The rules:
  1. every external member carries `[EnumRoute]` (`SourceRouteDeclared`, generic `EnumRouteChecks.RoutesDeclared`);
  2. every route matches the external enum's own `[EnumRoutePattern]` (`Regex.IsMatch` with `RegexOptions.CultureInvariant`;
     `SourceRouteCanonical`, generic `EnumRouteChecks.RoutesMatchPattern`), which rule 14 holds to
     `ContentSourceCategoryConstants.RoutePattern`, a relative path with a leading and a trailing `/` and lowercase slug segments;
     an enum that declares no pattern has none to hold its routes to, and rule 14 reports it; rules 7 and 8 read every declared route;
  3. routes are unique, compared as written (`SourceRouteUnique`, generic `EnumRouteChecks.RoutesUnique`);
  4. a parent is a defined member, never the member itself, and no parent chain loops, so every sub-category has exactly one
     parent and the tree is rooted (`TargetParentValid`, generic `EnumTreeChecks.ParentsValid`);
  5. a parent (an internal member with children) carries no `[MapsFrom]`, and every internal leaf carries one
     naming at least one external (`MappingLeafOnly`, generic `EnumMapChecks.MappedOnLeavesOnly`);
  6. no external is named twice, by two leaves or twice by one (`MappingSourceOnce`, generic `EnumMapChecks.SourcesMappedOnce`);
  7. no mapped external nests under another mapped external (route prefix), which keeps a parent's routes free of another
     category's ads (`MappingSourceNotNested`, generic `EnumRouteMapChecks.MappedSourcesNotNested`);
  8. collection: every live external leaf sits under exactly one live mapped external, itself or a route ancestor (with 6
     and 7); a retired mapped external still classifies its own stored rows but collects nothing, since `EnumRouteMap.RoutesOf`
     drops it (`MappingSourceLeafCollected`, generic `EnumRouteMapChecks.LiveSourceLeavesCollected`). Classification, checked
     apart: every external leaf, live or retired, resolves through `EnumRouteMap.CurrentTargetOf`: its own or a route ancestor's
     mapping, else the nearest target along its successor chains, retired successors included; external parents stay unmapped
     (`MappingSourceLeafClassified`, generic `EnumRouteMapChecks.SourceLeavesClassified`);
  9. every external member carries a non-blank `[EnumDisplayName]` (`SourceDisplayNameDeclared`, generic `EnumDisplayNameChecks.Declared`);
  10. every internal member carries a non-blank `[EnumDisplayName]` (`TargetDisplayNameDeclared`, generic `EnumDisplayNameChecks.Declared`);
  11. an internal tree has two levels, a top category and its leaves: no member's parent has a parent (`TargetDepth`, generic `EnumTreeChecks.DepthAtMost` at `ContentSourceCategoryConstants.InternalLevels`);
  12. a member carries `[Retired]` or `[RetiredBy]`, not both (`RetiredOnce`, generic `EnumRetirementChecks.RetiredOnce`, inherited
      from `AppendOnlyEnumConformance`);
  13. a successor is a defined member, never the member itself, and a successor chain never loops (`SuccessorValid`, generic
      `EnumRetirementChecks.SuccessorsValid`, inherited);
  14. the external enum declares an `[EnumRoutePattern]` that is a regular expression (`SourceRoutePatternDeclared`, generic
      `EnumRouteChecks.PatternDeclared`), and its value equals `ContentSourceCategoryConstants.RoutePattern`, so no registration
      loosens or narrows ECA's route format (`SourceRoutePatternExpected`, generic `EnumRouteChecks.PatternIs`);
  15. no external member carries `[Parent]` or `[MapsFrom]`, and no internal member `[EnumRoute]`, `[Retired]` or `[RetiredBy]`
      (`SourceAttributePlaced`, `TargetAttributePlaced`, generic `EnumMemberChecks.AttributesAbsent`): the kernel readers read none of them there;
  16. no two members of either enum share a value (`MemberValueDistinct`, generic `EnumMemberChecks.ValuesDistinct`); no two members of either enum share a snake_case name, the key
      a store writes (`MemberSnakeCaseNameDistinct`, generic `EnumMemberChecks.SnakeCaseNamesDistinct`): a stored row names a member.
- must keep a registry's own unit test for what the kernel readers give on its data, never for the readers or the rules above:
  `OlxCategoriesTests` asserts it (`EnumRouteMap.RoutesOf(RealEstate)` is 17 routes, apartments first; `CurrentTargetOf` of a
  child of a mapped external is that external's leaf) and the attributes' counts.
- must key a source's category rows by its content source key, `ContentSourceKey`: a snake_case
  key that starts with the publisher key and `_` (`olx_uz_website`), never a registry name such as `olx-uz`.
- must name an internal member by its English path in PascalCase (`RealEstateApartmentsRental`) and never rename one once
  published, as an external member is ([ECA Abstractions README § External enum](../codebase/scfd.backend-services/to-extract/eca/packages/Abstractions/README.md#external-enum)); only the source key is snake_case.

## Lookups and paths

- a route is a canonical path on the source's host (`/nedvizhimost/kvartiry/`), in the one format
  `ContentSourceCategoryConstants.RoutePattern` gives and the external enum declares as its `[EnumRoutePattern]`, so routes are read and compared as written (`EnumRoutes<TExternal>`,
  ordinal, no normalization) and no lookup needs URL code.
- the lookups are the kernel's static enum readers, with no ECA lookup type (developer, 2026-12-14): every reader is static and
  takes no source URL, so an instance would hold nothing; each reads its attributes once per enum, lazily, and a declaration it
  cannot read fails the first use.
  - `EnumRoutes<TExternal>`: `RouteOf`, `TryFindDeepest`, `Routes`; `EnumTree<TInternal>`: `ParentOf`, `ChildrenOf`, `Parents`;
    `EnumMap<TExternal, TInternal>`: `Sources`; `EnumRetirements<TExternal>`: `IsRetired`, `SuccessorsOf`, `CurrentOf`, `Retired`,
    `Successors`; `EnumRouteMap<TExternal, TInternal>`: `SourcesOf`, `RoutesOf`, `CurrentTargetOf`, `TargetOf`.
  - a value outside its enum throws `ArgumentException` naming the parameter, the one rule of every kernel reader (kernel README,
    § Enum readers); `RouteOf` gives null for an external with no route, so a caller that needs one states it (`Routes[external]`),
    since the test kit holds every external to a route.
  - a caller with a raw path or URL builds the canonical route itself: the OLX reader strips the `oz`/`ru` prefix and
    passes `"/" + segments + "/"`.
  - a route nests under each declared route that is a prefix of it ending in `/`: `/a/b/` under `/a/`, never under `/a/bc/`.
- `EnumRoutes<TExternal>.TryFindDeepest(route)` finds the external whose route is the canonical route, or else the deepest declared route it nests
  under; a URL, a query or another case misses, and a route without its trailing `/`
  reads as a child of its parent.
- `EnumRouteMap.SourcesOf(internal)` lists the externals the category and its descendants map: its own, then each child's in member
  order; each covers its whole route subtree. `EnumRouteMap.RoutesOf` lists their routes as declared.
- `EnumRouteMap.CurrentTargetOf(external)` is the internal leaf that maps the external, else the leaf of its
  nearest mapped route ancestor; null when none maps it. An external two internals map belongs to the first in member order. A
  retired external answers by its own coverage first, else by the first leaf along its successor chains, retired successors
  included; `EnumRouteMap.TargetOf` is the own coverage alone.
- `EnumRoutes.Routes`, `EnumTree.Parents`, `EnumMap.Sources` and `EnumRetirements.Successors` are `FrozenDictionary` maps and `Retired` a `FrozenSet`, frozen on first use; they expose the declarations as read (enumeration order is not the member order): a member without a
  route has no `Routes` entry, a top category no `Parents` entry, a `Sources` or `Successors` list is as written, duplicates kept, `Retired` holds the members carrying `[Retired]` and `Successors` those carrying `[RetiredBy]`.
- the maps cache the attribute reads on purpose, never reflection per call (developer, 2026-12-13): with 200 routes, 10,000 listing
  paths resolve in 0.74 ms cached against 4.23 s and 1.33 GB allocated by reflection (~5,700× slower); one cached path walk costs
  ~74 ns, and building the maps costs ~0.35 ms once (BenchmarkDotNet 0.15.8, net11.0, Release, Apple M4 Max).
- each attribute sits on one enum only; the other enum's member carrying one is a declaration-shape error:
  - `[EnumRoute]`, `[Retired]` and `[RetiredBy]` on an external member, and `[EnumRoutePattern]` on the external enum.
  - `[Parent]` on an internal member that has a parent; a top category carries none.
  - `[MapsFrom]` on an internal leaf; a parent carries none, since it gets its descendants'.
- `[Parent]`, `[MapsFrom]` and `[RetiredBy]` take `object` arguments to keep a call site short
  (`[MapsFrom(OlxExternalCategoryType.Jobs)]`); their kernel readers check each is a defined member of its enum on their first
  read, which a reader's first use triggers: a parent of the internal enum, a source and a successor of the external enum.
- a self parent or a parent loop does not fail the read: `EnumTree` keeps it as declared and ends every walk up where it would
  repeat, and the test kit reports it (rule 4).

## Retired externals

A source's external tree changes over time. Its external enum is an append-only enum, marked `[AppendOnly]`: a member the source
removes is never deleted, renamed or marked `[Obsolete]`: it is retired, so stored rows and old references keep resolving.

- `[AppendOnly]`, `[Retired]`, `[RetiredBy(successor)]` and `EnumRetirements<TEnum>` are generic, bound for the core kernel
  (`WoD.Sdk.Beta.Be.Foundation.Enums` in `WoD.Sdk.Beta.Be.Abstractions.ToExtract`, `to-extract/be/`): any append-only enum uses them,
  a registry's external enum among them.
- `[Retired]` (no arguments) marks an external the source dropped, with nothing in its place.
- `[RetiredBy(successor)]` marks one a member of the same enum replaces; it implies retired, so a member carries one of the two,
  never both. It repeats on one member for a split (`Stalls` retired by `Fruit` and `Vegetables`), several members naming one
  successor are a merge, and a chain (`a` retired by `b`, `b` retired by `c`) is allowed.
- on a registry both go on the external enum only; on an internal member they are a declaration-shape error, as is a successor
  that is no defined member of the external enum.
- never `[Obsolete]`: an internal leaf's `[MapsFrom]` still names the retired external, and every such
  reference would warn the build.
- reads: `EnumRetirements<TEnum>` reads both attributes once per enum into frozen maps, and a caller reads through it:
  `IsRetired(external)`; `SuccessorsOf(external)` (the direct successors, in declaration order); `CurrentOf(external)` (the live
  members at the ends of its chains: the member itself when live, empty when every chain ends at a member retired with no
  successor; distinct, in a stable order; a loop ends where it would repeat, so it hangs nothing); the maps `Retired` and
  `Successors`.
- `EnumRouteMap.RoutesOf` skips retired externals, since the source no longer lists them; `SourcesOf`, `RouteOf` and `TryFindDeepest` still
  answer for them, and a leaf's `[MapsFrom]` keeps naming a retired member.
- the test kit reports a member carrying both attributes, a member naming itself and a successor loop; a retired leaf with 1+
  successors may be uncovered, a leaf retired with no successor must stay covered.
- the category sync upserts a row for every external member, retired ones included, and never deletes one. A member the
  declaration gives no route is stored without one, which frees its route; a retired member without a route is left as it is.
- each source's external members snapshot file (OLX: `tests/Scfd.Collection.Tests.Unit/Olx/Snapshots/olx-external-category-members.txt`)
  stays in the registry's own test project. The registry's tests inherit `ContentSourceCategoryConformance` (the ECA test
  kit `WoD.Sdk.Beta.Be.Eca.Testing.ToExtract`), which builds on `AppendOnlyEnumConformance<TEnum>` (the pending core test kit
  `WoD.Sdk.Beta.Be.Testing.ToExtract`): a test fails when the external enum lacks `[AppendOnly]`, when a listed member is removed or
  renamed, when a listed member's value changes (each line reads `Name = value`; a route is not pinned, since a moved
  route keeps its member), and when a member is unlisted or listed twice, printing the lines to append. The file is append-only: never edit or
  delete a line, append each new member at the end.

## Internal changes

An internal tree only maps externals and keeps queries short, so it changes freely and is never retired (developer, 2026-12-13).

- an internal member may be added, renamed, moved or removed in any release; it carries no retirement attribute.
- no row stores an internal category, so a remapped external moves to its new internal category with the enums' release and the
  store has nothing to rewrite (developer, 2026-12-13).
- a request naming an unknown internal key must never expand to every category. The broker currently rejects such a
  request. Handling removed keys during collection is independent of storage sync.

## The category entity

- [SCFD Module](../codebase/scfd.backend-services/packages/Module/ContentSourceCategories/content-source-categories.md)
  stores one row per external member of a source. Two records in
  [SourceCollection.Aggregates](../codebase/scfd.backend-services/packages/SourceCollection.Aggregates/ContentSourceCategories/Entities)
  describe a category. The collection validator uses the same snake_case member key as the database mapping.
  - `ContentSourceCategoryEntity`, the abstract base record, holds `Id`, `ContentSourceId`, `ContentSourceKey`, `Route`,
    the two audit times and the `ContentSource` navigation. Migration 089 links each row to its source by ID and key.
  - `ContentSourceCategoryEntity<TExternal>`, a sealed generic record, owns the source's external member, `External`. The closed generic type
    over a source's external enum is that source's entity (`ContentSourceCategoryEntity<OlxExternalCategoryType>` for OLX); no class is
    written per source.
- every binding names its enum's category set (`CategorySetKey`, such as `olx_uz_categories`), and every row stores it. A
  source whose rows hold another key is refused, so another enum cannot give stored member names a new meaning; renaming
  the enum keeps the key ([content source categories § Category set](../codebase/scfd.backend-services/packages/Module/ContentSourceCategories/content-source-categories.md#category-set)).
- a row's identity is its source and external member (`ux_content_source_categories_source_external`, `087`): the route is the row's
  current address and may move while the member stays, and two members of one source never share a route. The internal category is not
  stored: its mapping is logged for telemetry later (developer, 2026-12-13). No run row stores a link to it: a run's read joins
  the row of its own listing by the selection's external key.
- a row is built with `new ContentSourceCategoryEntity<TExternal>(id, source, external)`, which takes `Route` from `EnumRoutes<TExternal>`, so a
  new row's route never disagrees with its member; a member that declares no route is refused (developer, 2026-12-14). The
  startup sync builds its rows with `ContentSourceCategoryEntity<TExternal>.AsDeclared`, which stores no route for such a
  member, so a route a declaration dropped does not stay on the row.
- a host composes one enum per source key and one key per enum: `AddScfdContentSourceCategories` throws when a key is registered with a
  second enum or an enum under a second key, and the context refuses the same conflict at model build (developer, 2026-12-14).
- a typed read goes through `ScfdDbContext.CategoriesOf<TExternal>()`, which filters by the composed source's key: with one source composed
  EF omits the discriminator filter, so an unfiltered typed query reads and cleans every source's rows (developer, 2026-12-14).
- one table, `scfd.content_source_categories` (`086-content-source-categories`), maps the whole family: EF table-per-hierarchy, whose
  discriminator is the mapped `content_source_key` itself (no shadow property); a row reads back as the closed type of its source.
  - `route` (`text`, null for a member without one since `112`) holds `Route` as declared. The unique constraint on (`content_source_key`, `route`),
    `ux_content_source_categories_source_route`, is checked at commit since migration 091. Member uniqueness stays immediate.
  - `external_key` (`text`) holds `External`: the member's name in snake_case, such as `real_estate_apartments_long_term_rent`; the pair
    (`content_source_key`, `external_key`) is unique, `ux_content_source_categories_source_external` (`087`). The converter is
    the module's `SnakeCaseEnum`. Every closed type shares the one column and brings its own converter; EF sees it as nullable (table per
    hierarchy), so the mapping marks it required.
- a host maps a source's categories from the registered package's `CategoryBindings` (`OlxContentPackage` declares OLX's). A source can
  also be composed with `AddScfdContentSourceCategories<TExternal>(source)` (`WoD.Sdk.Beta.Be.Scfd.Module`), which only tests call today.
  Either way an internal `IScfdModelContribution` keyed by the source key maps the table and creates nothing, before the first read of the
  store, and the same source twice changes nothing.
  - `ScfdDbContext` maps the root and applies every contribution when it builds its model, and only when one exists: an abstract root with no
    derived type is not mapped, so a host that composes no source has no category entity.
  - EF caches a model per context type, so `AddScfd` replaces the context's `IModelCacheKeyFactory` with one keyed by the context type, design
    time and the contributions' sorted keys; two hosts in one process with different sources each get their own model.
- startup sync retains category rows when a source declaration is absent. The repository restricts reads to mapped
  sources. A retired external stays in the enum so its rows still load.

## Where they come from

- must declare a registry's categories in C# only, in its library: the enums `{Registry}ExternalCategoryType` and
  `{Registry}InternalCategoryType`, with the data as attributes on their members; no data file, generator or script is kept
  (developer, 2026-12-09).
- the OLX categories: `scfd.backend-services/sources/Olx/OlxExternalCategoryType.cs`, `OlxInternalCategoryType.cs`, seeded once from the 2026-11-29 read recorded in
  [olx-category-registry.md](../research/olx-category-registry.md).
- a registry change is a hand edit of the enum and its attributes, shipped as a new package version: a rename or a moved route
  changes no member name; a new node adds a member and its attributes; a removed node's member is never deleted or renamed, only
  marked retired by `[Retired]` or `[RetiredBy]` (§ Retired externals), so stored rows and old references keep resolving. Never `[Obsolete]`: the internal
  leaves' mappings still name retired externals, and every such reference would warn the build (developer, 2026-12-13).
