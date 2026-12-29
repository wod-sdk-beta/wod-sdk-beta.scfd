# WoD.Sdk.Beta.Be.Testing.ToExtract

The enum test kit bound for the core test kit package `WoD.Sdk.Beta.Be.Testing` (folder `src/Testing/Enums/`): the append-only
enum conformance, and the checks and conformances for the declarations the kernel enum readers read without checking
(retirements, tree, map, routes, display names), and the generic checks a domain suite composes: the route map, member and text
checks. Beside them, the PostgreSQL server per test assembly (`src/Testing/Containers/Postgres/`), the machine's clock
(`src/Testing/Time/`) and the event id test (`src/Testing/Architecture/`). It references the pending kernel pieces (`WoD.Sdk.Beta.Be.Abstractions.ToExtract`), core's test kit
package and xunit, never SCFD. It is not packed: it is a project library until the files move into core; the name carries `.ToExtract`
because the core test kit package of the exact name already exists. Lead doc: [be.md](../../be.md).

```csharp
public sealed class SizeConformanceTests : AppendOnlyEnumConformance<SizeType>
{
    protected override string SnapshotPath => Path.Combine("Snapshots", "size-members.txt");
}
```

| Namespace | Holds |
|---|---|
| `Testing.Enums` | `AppendOnlyEnumConformance<TEnum>` — the abstract suite every append-only enum's tests inherit, over one abstract member (`SnapshotPath`, relative to the test output directory) and six facts: the enum carries `[AppendOnly]`; the snapshot lists only current members (a removal or a rename fails, with the hint to retire the member with `[Retired]` or `[RetiredBy(successor)]` instead); the snapshot lists every member once (the failure prints the lines to append); every member keeps its listed value; and the two retirement rules below; `AppendOnlyEnumSnapshot<TEnum>` — `Compare` (pure, over the snapshot's lines) and `CompareFile`; `AppendOnlyEnumSnapshotResult` — the removed, unlisted, duplicate and changed members and the failure message; `SnapshotFile` — reads a snapshot file from the test output directory and parses its lines |
| `Testing.Enums` | the checks, static, each returning its failures (one sentence each that says what to change): `EnumRetirementChecks`, `EnumTreeChecks`, `EnumMapChecks`, `EnumRouteChecks`, `EnumRouteMapChecks`, `EnumMemberChecks`, `EnumDisplayNameChecks`; `EnumMapWording` — the side and member words a mapped pair's messages use (`Default`: source, target, member); `EnumCheck` — `Collect` (turns a kernel reader's refusal into the check's one failure), `Holds` (fails a fact with the rule's name first, then one failure per line), `MembersOf`, `Names` |
| `Testing.Enums` | the conformances that run them, one fact per rule: `EnumTreeConformance<TEnum>`, `EnumMapConformance<TSource, TTarget>`, `EnumRouteConformance<TEnum>`, `EnumDisplayNameConformance<TEnum>`; `EnumRouteMapConformance<TSource, TTarget>` — a routed, append-only source enum mapped onto a tree target enum: it inherits `AppendOnlyEnumConformance<TSource>`, and a subclass supplies the route pattern and its constant's name, the target's most levels, the wording and which attributes belong to which side |
| `Testing.Containers.Postgres` | `PostgresServer` — `SharedAsync` returns the assembly's one throwaway server (`Image` is core's `PostgresFixture.DefaultImage`), `NewDatabase` names a database, `CreateDatabaseAsync` creates one with an encoding and the C locale, `ExecuteAsync` runs one statement and `DropAsync` drops a database; needs Docker; `TestDatabase` — one database, dropped on disposal, readable as its connection string |
| `Testing.Time` | `SystemUtcClock.Instance` — an `IUtcClock` over `TimeProvider.System`, for a test that sets no time of its own |
| `Testing.Architecture` | `EventIdTestBase` — a product's `[LoggerMessage]` ids against its [allocation table](#event-ids), beside core's `EntityNamingTestBase` |
| `Testing.Texts` | `TextChecks.FailureOf` — a declared text: present, within a maximum length, no surrounding whitespace; the failure names the text by its subject, and by its language when a translation fails; `TextChecks.Languages` — the languages a set of localized texts lacks or has too many |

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

`EnumRouteMapConformance` runs the rules above on its two enums (fact rule names `Source*`, `Target*`, `Mapping*`) and these:

| Rule | Check | Holds |
|---|---|---|
| `SourceRouteDeclared` | `EnumRouteChecks.RoutesDeclared` | every source member carries `[EnumRoute]` |
| `SourceRoutePatternExpected` | `EnumRouteChecks.PatternIs` | the source enum's pattern is exactly the subclass's |
| `TargetDepth` | `EnumTreeChecks.DepthAtMost` | the target tree has at most the subclass's levels; self parents and loops are `ParentValid`'s |
| `MappingLeafOnly` | `EnumMapChecks.MappedOnLeavesOnly` | a target parent carries no `[MapsFrom]`; every target leaf names 1+ sources |
| `MappingSourceNotNested` | `EnumRouteMapChecks.MappedSourcesNotNested` | no mapped source nests, by route, under another mapped source |
| `MappingSourceLeafCollected` | `EnumRouteMapChecks.LiveSourceLeavesCollected` | collection: every live source leaf sits under one live mapped route, itself or a route ancestor; a retired mapped source collects nothing, since `EnumRouteMap.RoutesOf` drops it |
| `MappingSourceLeafClassified` | `EnumRouteMapChecks.SourceLeavesClassified` | classification: every source leaf, live or retired, resolves through `EnumRouteMap.CurrentTargetOf`; parents stay unmapped |
| `SourceAttributePlaced`, `TargetAttributePlaced` | `EnumMemberChecks.AttributesAbsent` | no member carries an attribute of the other side |
| `MemberValueDistinct` | `EnumMemberChecks.ValuesDistinct` | no two members of either enum share a value |
| `MemberSnakeCaseNameDistinct` | `EnumMemberChecks.SnakeCaseNamesDistinct` | no two members of either enum share a snake_case name (`EnumSnakeCaseNames`), the key a store writes |

## Reader notes

- a snapshot file holds one `Name = value` line per member, the value as the enum declares it; blank lines and lines starting with `#` are skipped, each entry is trimmed, and names compare ordinal and case-sensitive; a changed or missing value fails `Snapshot_ShouldKeepEveryMembersValue`; routes are not pinned, since a moved route keeps its member
- the file is append-only: never edit or delete a line, append each new member at the end; a rename shows as one removed and one unlisted name
- the snapshot file stays in the enum's own test project, copied to the output directory: `<None Update="**/Snapshots/*.txt" CopyToOutputDirectory="PreserveNewest" />`
- derive one sealed, public test class per enum; xUnit runs the inherited facts on it
- `Be.Testing.Enums.Tests.Unit` pins each rule on a passing and a failing sample (`Enum*ChecksTests`, `EnumRouteMapChecksTests`, `Texts/TextChecksTests`), a fact's failure naming its rule, and runs every conformance on the sample enums (`SampleSizeType`, `SampleAisleType`, `SampleSectionType`)
- a check never throws for a broken declaration: a kernel reader's refusal becomes the check's one failure, and a fact's `Holds` names its rule first
- the checks read through the kernel readers, which validate nothing at run time; a domain's own conformance may call a check from a fact of its own
- published numeric values stay stable: compiled callers can embed them even when storage uses keys, so the snapshot pins each value

## Event ids

A product subclasses `EventIdTestBase` once and gives its assemblies and the text of the document that holds its table. The
text may come from a file or an embedded resource.

```csharp
public sealed class EventIdTests : EventIdTestBase
{
    protected override IEnumerable<Assembly> Assemblies => [typeof(Program).Assembly, typeof(OrderModule).Assembly];

    protected override string AllocationDocument => File.ReadAllText("architecture.md");
}
```

- the table stands under a heading `Event ids` of any level: the first cell of a row holds a range (`1000-1099`) or a single
  id, the last one the retired ids and ranges (`1003, 1010-1012`); other rows are skipped
- five facts: each event states its id, no two share one, each lies in a range, none is retired, and no two ranges overlap
- a product with no event, or a document with no row, fails rather than passing on nothing

## Extraction tasks

- [ ] When extracting `Testing.ToExtract`, add a reusable CI check in each repository that owns append-only snapshots.
  Compare each snapshot against its version at the Git base revision. Require all previous entries to remain
  unchanged and in order at the start of the file. Allow appends. Reject edits, reordering, removed entries
  and deleted snapshots, including a rename made in both the enum and its snapshot in the same change.
