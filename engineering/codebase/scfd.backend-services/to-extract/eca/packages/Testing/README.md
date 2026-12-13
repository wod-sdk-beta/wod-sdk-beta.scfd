# WoD.Sdk.Beta.Be.Eca.Testing.ToExtract

The ECA test kit: the conformance suite every content source's category tests inherit, and the category checks it
runs. It references the ECA contract (`WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract`) and the pending core test kit
(`WoD.Sdk.Beta.Be.Testing.ToExtract`) alone, never SCFD. Lead doc: [eca.md](../../eca.md).

```csharp
public sealed class OlxCategoryConformanceTests
    : ContentSourceCategoryConformance<OlxExternalCategoryType, OlxInternalCategoryType>
{
    protected override string SnapshotPath => Path.Combine("Olx", "Snapshots", "olx-external-category-members.txt");
}
```

Enum validation runs only in package test projects. The kernel enum readers build their maps from
the attributes without checks, so a registration's tests inherit this suite and a broken declaration fails there, never at run
time. Only a declaration the kernel readers cannot read throws when a reader first reads it: a `[Parent]`, `[MapsFrom]` or
`[RetiredBy]` naming no defined member, or an `[EnumRoute]` with a null route.

| Namespace | Holds |
|---|---|
| `Testing.ContentSourceCategories` | `ContentSourceCategoryConformance<TExternal, TInternal>` — inherits `AppendOnlyEnumConformance<TExternal>` and adds one fact per rule below; `ContentSourceCategoryChecks` — the category checks, static, each returning its failures |
| `Testing.ContentSources` | `ContentSourceSpecChecks` — `SpecValid` (one spec) and `SpecsValid` (a set, each failure led by the spec's key), each returning its failures as `{Member}: {message}` |
| `Testing.ContentPublishers` | `ContentPublisherSpecChecks` — `SpecValid` and `SpecsValid` over publisher specs, returning failures the same way |

## Rules

A fact fails with its rule's name first, then one failure per line, each saying what to change. A generic rule calls a check of
`WoD.Sdk.Beta.Be.Testing.ToExtract` on the registry's enums; a category rule calls `ContentSourceCategoryChecks`.

| Fact | Rule | Check |
|---|---|---|
| `Enum_ShouldBeMarkedAppendOnly`, `Snapshot_ShouldListOnlyCurrentMembers`, `Snapshot_ShouldListEveryMemberOnce` | the external enum carries `[AppendOnly]` and its members snapshot only grows (inherited) | `AppendOnlyEnumConformance` |
| `Retirements_ShouldRetireAMemberOnce` | `RetiredOnce`: an external carries `[Retired]` or `[RetiredBy]`, not both (inherited) | `EnumRetirementChecks.RetiredOnce` |
| `Retirements_ShouldNameValidSuccessors` | `SuccessorValid`: a successor is a defined member, never the member itself, and no chain loops (inherited) | `EnumRetirementChecks.SuccessorsValid` |
| `ExternalRoutes_ShouldBeDeclaredOnEveryMember` | `ExternalRouteDeclared`: every external carries `[EnumRoute]` | `ContentSourceCategoryChecks.ExternalRoutesDeclared` |
| `ExternalRoutePattern_ShouldBeDeclared` | `ExternalRoutePatternDeclared`: the external enum declares an `[EnumRoutePattern]` that is a regular expression | `EnumRouteChecks.PatternDeclared` |
| `ExternalRoutePattern_ShouldBeEcasFormat` | `ExternalRoutePatternEcas`: that pattern is `ContentSourceCategoryConstants.RoutePattern`, so no registration loosens ECA's format | `ContentSourceCategoryChecks.ExternalRoutePatternIsEcas` |
| `ExternalRoutes_ShouldMatchThePattern` | `ExternalRouteCanonical`: every route matches its enum's pattern | `EnumRouteChecks.RoutesMatchPattern` |
| `ExternalRoutes_ShouldBeUnique` | `ExternalRouteUnique`: no two externals declare one route, compared as written | `EnumRouteChecks.RoutesUnique` |
| `ExternalDisplayNames_ShouldBeDeclared`, `InternalDisplayNames_ShouldBeDeclared` | `ExternalDisplayNameDeclared`, `InternalDisplayNameDeclared`: every member carries a non-blank `[EnumDisplayName]` | `EnumDisplayNameChecks.Declared` |
| `InternalParents_ShouldBeValid` | `InternalParentValid`: a parent is a defined member, never the member itself, and no parent chain loops | `EnumTreeChecks.ParentsValid` |
| `InternalTree_ShouldHaveTwoLevels` | `InternalDepthTwo`: no internal's parent has a parent; a self parent or a loop is the parent rule's | `ContentSourceCategoryChecks.InternalDepthTwo` |
| `Mappings_ShouldNameEachExternalOnce` | `MappingExternalOnce`: a mapped external is a defined member, named once, within one list and across leaves | `EnumMapChecks.SourcesMappedOnce` |
| `Mappings_ShouldSitOnLeavesOnly` | `MappingLeafOnly`: a parent carries no `[MapsFrom]`; every leaf carries one naming 1+ externals | `ContentSourceCategoryChecks.MappingOnLeavesOnly` |
| `Mappings_ShouldNotNestOneMappedExternalUnderAnother` | `MappingExternalNotNested`: no mapped external nests (route prefix) under another mapped one, which keeps a parent's routes free of another category's ads | `ContentSourceCategoryChecks.MappedExternalsNotNested` |
| `Mappings_ShouldCoverEveryExternalLeaf` | `MappingExternalLeafCovered`: every external leaf is mapped or under a mapped external; a leaf retired by a successor may be uncovered, a leaf retired with none stays covered, since its stored rows resolve through its own mapping | `ContentSourceCategoryChecks.ExternalLeavesCovered` |
| `ExternalMembers_ShouldCarryNoInternalAttributes` | `ExternalAttributePlaced`: no external carries `[Parent]` or `[MapsFrom]` | `ContentSourceCategoryChecks.ExternalAttributesPlaced` |
| `InternalMembers_ShouldCarryNoExternalAttributes` | `InternalAttributePlaced`: no internal carries `[EnumRoute]`, `[Retired]` or `[RetiredBy]` | `ContentSourceCategoryChecks.InternalAttributesPlaced` |
| `Members_ShouldHaveValuesOfTheirOwn` | `MemberValueDistinct`: no two members of either enum share a value | `ContentSourceCategoryChecks.MemberValuesDistinct` |

`MappingExternalOnce`, `MappingExternalNotNested` and `MappingExternalLeafCovered` together cover every live external leaf
exactly once, chosen over "at least one" because `EnumRouteMap.CurrentTargetOf` gives an ad one internal category; a retired leaf
with a successor is answered through `CurrentOf` and the successor's own mapping. The nesting and coverage rules read only the
routes in ECA's format; a route outside it is the route rules' to report.

## Reader notes

- the snapshot file stays in the registry's own test project, copied to the output directory: `<None Update="**/Snapshots/*.txt" CopyToOutputDirectory="PreserveNewest" />`
- a member the source drops is retired with `[Retired]` or `[RetiredBy(successor)]`, never removed or renamed: stored rows, old references and an internal leaf's `[MapsFrom]` still name it
- a check never throws for a broken declaration: a kernel reader's refusal is the check's one failure
- a pass says the attributes are whole and consistent; it does not say a route exists on the source's site
- `Eca.Testing.Tests.Unit` runs the suite on a sample market's registry, a registry other than OLX's, and pins each category rule on a passing and a failing sample (`ContentSourceCategoryChecksTests`)

## Spec checks

A source package's tests run `SpecsValid` over every spec it declares, so a bad spec fails there and the registry stores the declared value as it is. Each check stops a member at its first failure.

| Publisher member | Rule |
|---|---|
| `Key` | an `OrganizationKey`: lowercase snake_case, at most `OrganizationKey.MaxLength` |
| `Name`, `Description` | at most `MaxNameLength` and `MaxDescriptionLength`, no surrounding whitespace |
| `Logo` | an SVG (`LogoContentType`) of 1 to `MaxLogoSizeBytes` bytes |

| Source member | Rule |
|---|---|
| `Key` | a `ContentSourceKey`: lowercase snake_case, at most `ContentSourceKey.MaxLength`; by convention the publisher's key and `_` first (`olx_uz_website`) |
| `ContentPublisherKey` | an `OrganizationKey`, checked as the publisher's `Key` is |
| `Name` | at most `MaxNameLength`, no surrounding whitespace |
| `Url` | absolute `http` or `https`, at most `MaxUrlLength`, in its exact absolute form, no fragment or user information; a website names its host by DNS name, every other platform takes exactly its `PlatformAddressShapes` address |
| `ReadMethod` | one `PlatformReadMethods.Of(PlatformInstanceType)` lists for the spec's platform |
