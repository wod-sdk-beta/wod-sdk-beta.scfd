# BE

*Last updated: 2026-12-17*

> The kernel, runtime and test kit pieces bound for `wod-sdk-beta.be` reference no SCFD project.

| Project | Holds |
|---|---|
| [`WoD.Sdk.Beta.Be.ToExtract`](packages/Core/README.md) | Shared [key validation](packages/Core/Foundation/Validation/Formats/KeyValidationExtensions.cs), the [range result factory](packages/Core/Data/Ranges/UpsertRangeResultFactory.cs) and PostgreSQL range writes for the core runtime, with the `Be.Data.Tests.Unit` suite for results and the `Be.Data.Tests.Integration` suite for writes |
| [`WoD.Sdk.Beta.Be.Data.Abstractions.ToExtract`](packages/Data.Abstractions/README.md) | Range repository interface, per-call options, outcomes and failures, with `Be.Data.Abstractions.Tests.Unit`. The staged kernel supplies [`RangeProcessingMethod`](packages/Abstractions/Foundation/Ranges/RangeProcessingMethod.cs). |
| `WoD.Sdk.Beta.Be.Abstractions.ToExtract` (`packages/Abstractions`) | `Foundation/Naming/`: `EnumDisplayNameAttribute` (the English display name of an enum member) and `EnumDisplayNames<TEnum>` (`Of`, `TryGetDeclared`, read once per enum into a `FrozenDictionary`) · `Foundation/Enums/`: `AppendOnlyAttribute` (an append-only enum: its members are only added or retired, never renamed or removed), `RetiredAttribute` and `RetiredByAttribute(successor)` (a retired member: dropped, or replaced; a split repeats it, a merge is several members naming one successor, chains allowed) and `EnumRetirements<TEnum>` (`IsRetired`, `SuccessorsOf`, `CurrentOf` and the maps `Retired` and `Successors`, read once per enum into frozen maps), `ParentAttribute(parent)` and `EnumTree<TEnum>` (a tree enum: `ParentOf`, `ChildrenOf`, `Roots`, `IsLeaf`, `DepthOf`, `AncestorsOf` and the maps `Parents` and `Children`), `MapsFromAttribute(params sources)` and `EnumMap<TSource, TTarget>` (the direct map from another enum: `SourcesOf`, `TargetOf` and the maps `Sources` and `Targets`), `EnumRouteMap<TSource, TTarget>` (over the map and the routes: a mapped, routed source covers its route subtree; `TargetOf`, `SourcesOf`, `RoutesOf`), `EnumRouteAttribute(route)`, `EnumRoutePatternAttribute(pattern)` and `EnumRoutes<TEnum>` (a member's relative path, compared as written with no normalization: `RouteOf`, the exact `TryFind`, the deepest-declared-prefix `TryFindDeepest` on `/` segment boundaries, the nesting `ParentOf` and `ChildrenOf`, and the maps `Routes`, `Members`, `Parents` and `Children`; a member without a route is absent from them; the enum-level `[EnumRoutePattern]` is the regular expression its routes follow, the domain provides the string and `Pattern` reads it, null when none is declared, and nothing is checked against it at run time: the enum's tests do, through the `EnumRouteChecks` of `Testing.ToExtract`), each read once · `Foundation/Identifiers/`: `IStringKey<TSelf>` (a typed key over a string: the static `Pattern`, `MaxLength` and `Create(string)` and the instance `Value`; each key keeps its own constants, constructor, `IsValid` and `ToString`), `StringKeys.IsValid<TKey>(string?)` (not empty, at most `MaxLength` characters, matches `Pattern`; the regular expression of each key type built once, invariant culture) and `StringKeyJsonConverter<TKey>` (reads and writes the key as a plain JSON string, builds it unchecked and throws a `JsonException` for any other token) · `Foundation/Text/`: `TextExtensions.Cut` (a length cut that never splits a surrogate pair) |
| `WoD.Sdk.Beta.Be.Testing.ToExtract` (`packages/Testing`) | `Enums/`: `AppendOnlyEnumConformance<TEnum>` (the abstract suite: the enum carries `[AppendOnly]`, its snapshot lists only current members, its snapshot lists every member once, each member is retired once and every successor is valid), the checks `EnumRetirementChecks`, `EnumTreeChecks`, `EnumMapChecks`, `EnumRouteChecks` and `EnumDisplayNameChecks` (static, each returning its failures; `EnumCheck` collects and asserts them) and the conformances that run them (`EnumTreeConformance<TEnum>`, `EnumMapConformance<TSource, TTarget>`, `EnumRouteConformance<TEnum>`, `EnumDisplayNameConformance<TEnum>`): the kernel readers build their maps without checks, and enum validation runs only in package test projects; `AppendOnlyEnumSnapshot<TEnum>` and `AppendOnlyEnumSnapshotResult` (the members snapshot comparison and its failure message), `SnapshotFile` (reads a snapshot file from the test output directory) |

- **Targets:** the kernel package `WoD.Sdk.Beta.Be.Abstractions`, folder `src/Abstractions/Foundation/` (`Naming/`, `Enums/`, `Identifiers/`, `Text/`), and the
  test kit package `WoD.Sdk.Beta.Be.Testing`, folder `src/Testing/Enums/`, of the core repository (`wod-sdk-beta.be`). Their
  namespaces are already the targets' (`WoD.Sdk.Beta.Be.Foundation.Naming`, `WoD.Sdk.Beta.Be.Foundation.Enums`, `WoD.Sdk.Beta.Be.Foundation.Identifiers`,
  `WoD.Sdk.Beta.Be.Foundation.Text`,
  `WoD.Sdk.Beta.Be.Testing.Enums`), so extraction moves the files, drops the `.ToExtract` suffix and renames no namespace.
- **Why `.ToExtract`:** each staged project takes the target package name plus `.ToExtract` to avoid collisions. The kernel package
  `WoD.Sdk.Beta.Be.Abstractions` and the test kit package `WoD.Sdk.Beta.Be.Testing` already exist as published packages, and two assemblies would share one
  simple name. At extraction the projects and their tests go, the files move into core and the project references go with them.
- the kernel is BCL-only, so `Abstractions.ToExtract` references no project, package or framework (`CheckBeIsolation` in `Directory.Build.targets`)
- `Testing.ToExtract` references `Abstractions.ToExtract` as its one project and xunit as its package: only the SDK's own packages and the
  test frameworks, never SCFD (`CheckBeTestingIsolation`)
- not packed: they ship inside core
- English only: translations of a display name come later
- an append-only enum's snapshot file stays in its own test project, copied to the output directory; the kit only reads it
- `Be.Abstractions.Pending.Tests.Unit` (`tests/`) pins the declared name, the humanized fallback, `TryGetDeclared` and the retirements
  (live, dropped, single successor, split, merge, chain, a chain ending in a drop, a loop, an un-retired member), the tree, the map
  and the routes (exact and deepest lookups, nesting on `/` boundaries, a route declared twice, a null route) and the typed string key
  (`StringKeyTests`: valid and invalid text, null and empty, the longest length and one more, a pattern and a length per key type, the
  plain JSON string form, the round trip, an unchecked read and a non-string token that throws `JsonException`), and the text cut
  (`TextExtensionsTests`);
  `Be.Testing.Enums.Tests.Unit` pins the snapshot comparison and each enum rule on a passing and a failing sample, runs every conformance on sample enums, and runs the append-only one on an unmarked one
  to fail the marker check
- core's `EnumNameMapper` (`Foundation/Naming`) maps a member to a case-styled machine string; this is the human-readable name, so
  the two do not share a word
