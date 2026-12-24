# WoD.Sdk.Beta.Be.Eca.Testing.ToExtract

The ECA test kit: ECA's values for the category conformance every content source's category tests inherit, and the spec
checks. It references the ECA contract (`WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract`), the pending core test kit
(`WoD.Sdk.Beta.Be.Testing.ToExtract`) and the ORE test kit (`WoD.Sdk.Beta.Be.Ore.Testing.ToExtract`) alone, never SCFD. Lead doc: [eca.md](../../eca.md).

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
| `Testing.ContentSourceCategories` | `ContentSourceCategoryConformance<TExternal, TInternal>` — inherits the core test kit's `EnumRouteMapConformance<TExternal, TInternal>` and supplies ECA's values only |
| `Testing.ContentSources` | `ContentSourceSpecChecks` — `SpecValid` (one spec) and `SpecsValid` (a set, each failure led by the spec's key), each returning its failures as `{Member}: {message}` |
| `Testing.ContentPackages` | `ContentPackageChecks` — over every registered package's declaration as one set: `SpecsValid`, `KeysUnique`, `SourceAddressesUnique`, `ReferencesResolve`, `LogosValid`, `CategoryBindingsResolve`, `CategoryBindingsUnique`, `CategoryRoutesDeclared` and `Valid` (every check) |
| `Testing.Organizations`, `Testing.Brands` | `OrganizationSpecChecks`, `BrandSpecChecks` — `SpecValid`, failures as `{Member}: {message}`; bound for an OMD test kit, held here while `CheckEcaIsolation` allows no `Omd.Testing` reference |
| `Testing.Logos` | `LogoChecks.FailureOf` — a logo's content is a well-formed SVG (no document type) with an svg root in the SVG namespace, only the listed shape elements and attributes, no `url()` value and no processing instruction; bound for the Files test kit with the publisher logo rules |
| `Testing.ContentPublishers` | `ContentPublisherSpecChecks` — `SpecValid` and `SpecsValid` over publisher specs, returning failures the same way |

## Rules

The rules are the core test kit's (`WoD.Sdk.Beta.Be.Testing.ToExtract`, [README](../../../be/packages/Testing/README.md#rules)):
`EnumRouteMapConformance` runs them, and ECA supplies the values they hold its registries to.

| Value | ECA's |
|---|---|
| route pattern | `ContentSourceCategoryConstants.RoutePattern`, named in the failure; a registration neither loosens nor narrows it |
| target levels | `ContentSourceCategoryConstants.InternalLevels`: two, a top category and its leaves |
| wording | external, internal, category: `Give external category Cats a route`, `Give internal leaf Pets a [MapsFrom] of 1+ members` |
| external-only attributes | `[EnumRoute]`, `[Retired]`, `[RetiredBy]`: no internal member carries one |
| internal-only attributes | `[Parent]`, `[MapsFrom]`: no external member carries one |

Collection and classification are checked apart: every live external leaf sits under exactly one live mapped external
(`MappingSourceLeafCollected`, with `MappingSourceOnce` and `MappingSourceNotNested`), and every external leaf, live or retired,
resolves to an internal category through `EnumRouteMap.CurrentTargetOf` (`MappingSourceLeafClassified`). External parents stay
unmapped by design.

## Reader notes

- the snapshot file stays in the registry's own test project, copied to the output directory: `<None Update="**/Snapshots/*.txt" CopyToOutputDirectory="PreserveNewest" />`
- a member the source drops is retired with `[Retired]` or `[RetiredBy(successor)]`, never removed or renamed: stored rows, old references and an internal leaf's `[MapsFrom]` still name it
- a check never throws for a broken declaration: a kernel reader's refusal is the check's one failure
- a pass says the attributes are whole and consistent; it does not say a route exists on the source's site
- `Eca.Testing.Tests.Unit` runs the suite on a sample market's registry, a registry other than OLX's, and pins ECA's values (`ContentSourceCategoryConformanceTests`); each rule is pinned once, in the core test kit's tests

## Spec checks

A source package's tests run `SpecsValid` over every spec it declares, so a bad spec fails there and the registry stores the declared value as it is. Each check stops a member at its first failure. A text member runs the core test kit's `TextChecks`, the URL the ORE test kit's `UrlChecks` ([README](../../../ore/packages/Testing/README.md)); `SpecsValid` also fails a key two specs declare, and for sources a platform and URL pair two specs declare.

| Publisher member | Rule |
|---|---|
| `Key` | an `OrganizationKey`: lowercase snake_case, at most `OrganizationKey.MaxLength` |
| `Name`, `Description` | at most `MaxNameLength` and `MaxDescriptionLength`, no surrounding whitespace |
| `Logo` | an SVG (`LogoContentType`) of 1 to `MaxLogoSizeBytes` bytes; the content is not parsed yet: the rule moves to the Files test kit (backlog) |

| Source member | Rule |
|---|---|
| `Key` | a `ContentSourceKey`: lowercase snake_case, at most `ContentSourceKey.MaxLength`; by convention the publisher's key and `_` first (`olx_uz_website`) |
| `ContentPublisherKey` | an `OrganizationKey`, checked as the publisher's `Key` is |
| `Name` | at most `MaxNameLength`, no surrounding whitespace |
| `Url` | absolute `http` or `https`, at most `MaxUrlLength`, in its exact absolute form, no fragment or user information; a website names its host by DNS name (`Uri.HostNameType` is `Dns`), every other platform takes exactly its `PlatformAddressShapes` address |
| `ReadMethod` | one `PlatformReadMethods.Of(PlatformInstanceType)` lists for the spec's platform |

## Package checks

A source package's tests run `ContentPackageChecks.Valid` over the declarations of every package a host registers, alone and together:

| Check | Fails when |
|---|---|
| `SpecsValid` | an organization, brand, publisher or source breaks its own spec rules (`SpecValid` of each) |
| `KeysUnique` | two organizations, two brands, two publishers or two sources share a key; an organization and its publisher share theirs by design |
| `SourceAddressesUnique` | two sources read the same platform and URL |
| `ReferencesResolve` | a source names no declared publisher, or a publisher or brand names no declared organization (across packages) |
| `LogosValid` | a brand or publisher logo is not a well-formed SVG, or holds anything outside the plain SVG shapes (`LogoChecks`); an empty logo is the spec check's |
| `CategoryBindingsResolve` | a category binding names a source no package declares |
| `CategoryBindingsUnique` | a source binds two enums, or one enum is bound to two sources, inside a package or across packages; one identical binding repeated passes |
| `CategoryRoutesDeclared` | a category binding names no enum, or a member of its enum carries no route |
