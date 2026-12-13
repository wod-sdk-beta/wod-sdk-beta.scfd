# WoD.Sdk.Beta.Be.Testing.ToExtract

The enum test kit bound for the core test kit package `WoD.Sdk.Beta.Be.Testing` (folder `src/Testing/Enums/`): the append-only enum conformance, and the checks and conformances for the declarations the kernel enum readers read without checking (retirements, tree, map, routes, display names). It references the pending kernel pieces (`WoD.Sdk.Beta.Be.Abstractions.ToExtract`, for the enum attributes and readers) and xunit, never SCFD. It is not packed: it is a project library, read by the ECA test kit and the registries' tests, until the files move into core; the name carries `.Pending` because SCFD's tests already reference the core test kit package of the exact name. Lead doc: [be.md](../../be.md).

```csharp
public sealed class SizeConformanceTests : AppendOnlyEnumConformance<SizeType>
{
    protected override string SnapshotPath => Path.Combine("Snapshots", "size-members.txt");
}
```

| Namespace | Holds |
|---|---|
| `Testing.ToExtract` | `AppendOnlyEnumConformance<TEnum>` — the abstract suite every append-only enum's tests inherit, over one abstract member (`SnapshotPath`, relative to the test output directory) and five facts: the enum carries `[AppendOnly]`; the snapshot lists only current members (a removal or a rename fails, with the hint to retire the member with `[Retired]` or `[RetiredBy(successor)]` instead); the snapshot lists every member once (the failure prints the lines to append); and the two retirement rules below; `AppendOnlyEnumSnapshot<TEnum>` — `Compare` (pure, over the snapshot's lines) and `CompareFile`; `AppendOnlyEnumSnapshotResult` — the removed, unlisted and duplicate names and the failure message; `SnapshotFile` — reads a snapshot file from the test output directory and parses its lines |
| `Testing.ToExtract` | the checks, static, each returning its failures (one sentence each that says what to change): `EnumRetirementChecks`, `EnumTreeChecks`, `EnumMapChecks`, `EnumRouteChecks`, `EnumDisplayNameChecks`; `EnumCheck` — `Collect` (turns a kernel reader's refusal into the check's one failure), `Holds` (fails a fact with the rule's name first, then one failure per line), `MembersOf`, `Names` |
| `Testing.ToExtract` | the conformances that run them, one fact per rule: `EnumTreeConformance<TEnum>`, `EnumMapConformance<TSource, TTarget>`, `EnumRouteConformance<TEnum>`, `EnumDisplayNameConformance<TEnum>`; a domain conformance that inherits another base, such as ECA's `ContentSourceCategoryConformance`, calls the checks from facts of its own |

## Rules

Enum validation runs only in package test projects: the kernel readers (`EnumRetirements`, `EnumTree`, `EnumMap`, `EnumRoutes`, `EnumDisplayNames`) build their maps without checks and throw only on a declaration they cannot read (a `[RetiredBy]`, `[Parent]` or `[MapsFrom]` naming no defined member, an `[EnumRoute]` with a null route). These rules hold the rest.

| Rule (fact) | Check | Holds |
|---|---|---|
| `RetiredOnce` (`AppendOnlyEnumConformance.Retirements_ShouldRetireAMemberOnce`) | `EnumRetirementChecks.RetiredOnce` | a member carries `[Retired]` or `[RetiredBy]`, not both: `[RetiredBy]` implies retired |
| `SuccessorValid` (`AppendOnlyEnumConformance.Retirements_ShouldNameValidSuccessors`) | `EnumRetirementChecks.SuccessorsValid` | a successor is a defined member, never the member itself, and no successor chain loops |
| `ParentValid` (`EnumTreeConformance.Parents_ShouldBeValid`) | `EnumTreeChecks.ParentsValid` | a parent is a defined member, never the member itself, and no parent chain loops; `ParentLoopsOf` lists the loops |
| `SourceMappedOnce` (`EnumMapConformance.Map_ShouldListEachSourceOnce`) | `EnumMapChecks.SourcesMappedOnce` | a source is a defined member, listed on one target only, once |
| `RoutePatternDeclared` (`EnumRouteConformance.RoutePattern_ShouldBeDeclared`) | `EnumRouteChecks.PatternDeclared` | the enum declares an `[EnumRoutePattern]` that is a regular expression |
| `RouteMatchesPattern` (`EnumRouteConformance.Routes_ShouldMatchThePattern`) | `EnumRouteChecks.RoutesMatchPattern` | every route matches its enum's pattern; a missing or broken pattern is `RoutePatternDeclared`'s |
| `RouteUnique` (`EnumRouteConformance.Routes_ShouldBeUnique`) | `EnumRouteChecks.RoutesUnique` | no two members declare one route, compared as written |
| `DisplayNameDeclared` (`EnumDisplayNameConformance.DisplayNames_ShouldBeDeclared`) | `EnumDisplayNameChecks.Declared` | every member carries a non-blank `[EnumDisplayName]` |

## Reader notes

- a snapshot file holds one member name per line; blank lines and lines starting with `#` are skipped, each name is trimmed, and names compare ordinal and case-sensitive
- the file is append-only: never edit or delete a line, append each new member at the end; a rename shows as one removed and one unlisted name
- the snapshot file stays in the enum's own test project, copied to the output directory: `<None Update="**/Snapshots/*.txt" CopyToOutputDirectory="PreserveNewest" />`
- derive one sealed, public test class per enum; xUnit runs the inherited facts on it
- `Be.Testing.Enums.Tests.Unit` pins each rule on a passing and a failing sample (`Enum*ChecksTests`), a fact's failure naming its rule, and runs every conformance on the sample enums (`SampleSizeType`, `SampleAisleType`, `SampleSectionType`)
- a check never throws for a broken declaration: a kernel reader's refusal becomes the check's one failure, and a fact's `Holds` names its rule first
- the checks read through the kernel readers, which validate nothing at run time; a domain's own conformance may call a check from a fact of its own
- Keep published numeric values stable. Compiled callers can embed them even when storage uses keys.
  The current snapshot checks names only.

## Extraction tasks

- [ ] When extracting `Testing.ToExtract`, add a reusable CI check in each repository that owns append-only snapshots.
  Compare each snapshot against its version at the Git base revision. Require all previous entries to remain
  unchanged and in order at the start of the file. Allow appends. Reject edits, reordering, removed entries
  and deleted snapshots, including a rename made in both the enum and its snapshot in the same change.
