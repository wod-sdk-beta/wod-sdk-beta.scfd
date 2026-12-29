# WoD.Sdk.Beta.Be.Abstractions.ToExtract

The enum display names, the error texts, the append-only enum attributes, the enum retirement reader, the enum tree, map and route readers, the
typed string key, the text cut, the UTC clock and failure streak contracts, the exception name, the snake_case enum text, the
enum wire map and the strict enum converters bound for the core kernel
package `WoD.Sdk.Beta.Be.Abstractions` (folders `src/Abstractions/Foundation/Naming/`, `src/Abstractions/Foundation/Errors/`, `src/Abstractions/Foundation/Enums/`,
`src/Abstractions/Foundation/Identifiers/`, `src/Abstractions/Foundation/Serialization/`, `src/Abstractions/Foundation/Text/`, `src/Abstractions/Foundation/Time/` and
`src/Abstractions/Foundation/Logging/`). It references the published kernel it joins, for `AppError`, and nothing else. It is not packed: it is a project
library until the files move into the kernel; the name carries `.ToExtract` because the kernel package of the exact name already
exists. Lead doc: [be.md](../../be.md).

| Namespace | Holds |
|---|---|
| `Foundation.Naming` | `EnumDisplayNameAttribute` — the English display name of an enum member, on the field; `EnumDisplayNames<TEnum>` — `Of` (the declared name, else the member name humanized: `ElectronicsPhones` is `Electronics phones`, a run of capitals such as `PC` is kept; an undefined value is its number) and `TryGetDeclared` (true only for a non-blank declared name); the attributes are read once per enum into a `FrozenDictionary`; `SnakeCaseEnum<TEnum>` — the text a store keeps for an enum: `ToText`, `Parse` (a text that names no member throws `InvalidOperationException`), `TryParse` (ignores case) and `ReadStored` (also an older writer's member name, else null) |
| `Foundation.Errors` | `ErrorText` — an error's key, default text and translations, and the `AppError` built from them; `ErrorTextExtensions` — `MessageKey` of an error and the `DeclaredErrorTexts` of an assembly ([error texts](Foundation/Errors/errors.md)) |
| `Foundation.Localization` | `LocalizedText` — a text for people, its default and its translations by language; `LocalizedJson` — a JSON document built for one reader; `LocalizedTextJsonConverter` and `LocalizedJsonConverter` — write the reader's text, or the default one when no reader is known ([localized texts](Foundation/Localization/localized-texts.md)) |
| `Foundation.Serialization` | `EnumWireMap<TEnum>` — `ToText` and `Parse` by the wire strings the enum's JSON converter writes, for a route or a query that reads them; `Converters.StrictEnumConverter` — writes enums by name in one casing, reads them in any and refuses unknown names, numbers and lists of names; `Converters.SnakeCaseEnumConverter<TEnum>` — the same with the snake_case names of one enum |
| `Foundation.Identifiers` | `IStringKey<TSelf>` — a typed key over a string: the static `Pattern` and `MaxLength`, the static `Create(string)` and the instance `Value`; a key is a `readonly record struct`, keeps its own constants and constructor, and builds from a text without checking it; `StringKeys.IsValid<TKey>(string?)` — true when the text is not empty, is at most `MaxLength` characters and matches `Pattern` (invariant culture); the regular expression of each key type is built once, on its first check; `StringKeyJsonConverter<TKey>` — reads and writes a key as a plain JSON string and throws a `JsonException` for any other token; it builds the key unchecked, `IsValid` judges it; a key opts in with `[JsonConverter(typeof(StringKeyJsonConverter<TKey>))]`; the kernel's `KeyConstants` (the snake and kebab case patterns) stay in the kernel package |
| `Foundation.Text` | `TextExtensions.Cut(value, maxLength)` — the value's first `maxLength` UTF-16 characters, one fewer where the cut would split a surrogate pair; the value itself when it already fits |
| `Foundation.Enums` | `AppendOnlyAttribute` marks an enum whose members are never removed or renumbered; `RetiredAttribute` and `RetiredByAttribute` mark a member dropped, or replaced by named successors; `EnumRetirements<TEnum>` reads them once per enum into frozen maps (`Retired`, `Successors`, `IsRetired`, `SuccessorsOf`, `CurrentOf`); `ParentAttribute` declares a member's parent and `EnumTree<TEnum>` reads the tree once per enum (`Parents`, `Children`, `Roots`, `ParentOf`, `ChildrenOf`, `IsLeaf`, `DepthOf`, `AncestorsOf`; an undefined parent throws on the first read, a self parent or a loop is kept and every walk up ends where it would repeat); `MapsFromAttribute` lists, on a target member, the members of another enum it maps from, and `EnumMap<TSource, TTarget>` reads the direct map once per pair (`Sources`, `Targets`, `SourcesOf`, `TargetOf`: a source listed twice maps to the first declared target); `EnumRouteAttribute` declares a member's relative path, `EnumRoutePatternAttribute` declares on the enum the regular expression its routes follow (the domain provides the string), and `EnumRoutes<TEnum>` reads the routes once per enum (`Routes`, `Members`, `Parents`, `Children`, `RouteOf`, `TryFind`, `TryFindDeepest`, `ParentOf`, `ChildrenOf`: compared as written, ordinal, with no normalization; a route nests under each declared route that is a prefix of it ending in `/`; a route several members declare names the first declared; `Pattern` is the enum's declared pattern, or null; the reader checks no route against it or compiles it at run time: the declaring domain's validator and tests check the format) |
| `Foundation.Time` | `IUtcClock` — the current UTC instant (`UtcNow`: offset zero, cut down to whole microseconds, the precision of `timestamptz`), `GetTimestamp` and `GetElapsedTime` for durations; `ToMicroseconds` cuts an instant a caller gave the same way; the implementation is Core's `UtcClock` · `FirstInstantAt` — the first instant a zone's clocks show a local time, or the first valid minute after the gap that skips it |
| `Foundation.Logging` | `FailureRecoveryModel` — what an ended run of failures held (failures, those not logged, the time they took); Core's `FailureStreak` returns it · `ExceptionNames.NameOf` — an exception's type name, with the SQLSTATE of a database error, never its message |

## Enum readers

- the readers (`EnumRetirements`, `EnumTree`, `EnumMap`, `EnumRoutes`, `EnumRouteMap`, `EnumDisplayNames`) read an enum's attributes once, on first use, into frozen maps; a later call is a dictionary read, never reflection
- two members that share a value share the first declared member's retirement, parent, sources, route and display name
- a successor, parent or source that is no defined member fails the first use, and every use after it, with an `InvalidOperationException`; so does a null route
- every per-member method of `EnumRetirements`, `EnumTree`, `EnumMap`, `EnumRoutes` and `EnumRouteMap` throws an `ArgumentException` naming the parameter for a value that is no member of its enum, never a null, an empty list or a false: a caller guards nothing itself (`EnumDisplayNames` takes any value: an undefined one is its number)
- an append-only enum's published members are permanent, as stored rows, messages and consumers name them: append a new member at the end, retire a dropped one with `[Retired]`, or with `[RetiredBy]` when another member replaces it, never both
- never delete, rename or mark a retired member `[Obsolete]`: the attribute warns the build at each reference
- a split repeats `[RetiredBy]` on one member, one successor each; a merge is several members naming one successor; a chain is allowed
- `CurrentOf` returns the member itself when live, else the live members at the ends of its successor chains, distinct, depth first in declaration order; empty when every chain ends in a drop; a loop ends where it would repeat
- `[Parent]` goes on a member of a tree enum and names a member of the same enum, one parent at most; a root carries none; `[MapsFrom]` goes on a target member and lists source members
- `EnumTree` keeps a self parent or a parent loop as declared, and every walk up ends where it would repeat; `EnumTreeChecks` reports them
- `EnumMap` reads the direct map only: what a target covers beyond the members it lists is `EnumRouteMap`'s; a source several targets list maps to the first declared, which `EnumMapChecks` reports; a target carrying `[MapsFrom]` with no source is a key with an empty list
- `EnumRoutes` compares a route as written: ordinal, with no normalization, so another case, no trailing `/`, a host or a query misses
- a route nests under each declared route that is a proper prefix of it ending in `/`: `/a/b/` under `/a/` and `/`, never under `/a/b`, `/a` or `/a/bc/`; `TryFindDeepest` tries each such prefix, longest first
- a route several members declare names the first declared of them, as the member at that route and as a parent; `EnumRouteChecks` reports it
- a member without `[EnumRoute]` is absent from every route map; whether each must carry one, and the format a route follows, is the enum's tests' to judge (`EnumRouteChecks`): the reader neither compiles the pattern nor checks a route against it
- `EnumRouteMap<TSource, TTarget>` (over `EnumMap`, `EnumRoutes`, `EnumTree` and `EnumRetirements`): a mapped, routed source covers its whole route subtree; `TargetOf` is the target of the source or of its nearest mapped route ancestor, else null; `CurrentTargetOf` is that `TargetOf`, else for a retired source the `TargetOf` of the first member of its `EnumRetirements.CurrentOf` that has one, else null (a live source has no other); `SourcesOf` lists the routed sources a target and its descendants map, once each, a source two targets list going to the first; `RoutesOf` lists their routes without the retired sources', distinct, in that order; a retired source keeps its own target and adds its successor's route nowhere
- `EnumDisplayNames.Of` returns the declared name, else the member name humanized (PascalCase split into words, the first word capitalized, later words lower-cased, a run of capitals such as `PC` kept); of members sharing a value, the first declared name wins

## Snake case names

`SnakeCaseNames.Of` converts an identifier to snake_case, splitting at a lowercase-to-capital or letter-digit boundary, before
the last capital of an acronym that a lowercase letter follows (`HTTPServer` reads `http_server`), and at `_`, `-` and
whitespace; it matches core's `CaseMapper.ToSnakeCase`, so stored keys stay as written. `EnumSnakeCaseNames<TEnum>` reads each
member's name (`Names`) and the member at each name (`Members`, which throws when two members share one: `TVStand` and
`TvStand` both read `tv_stand`); `SnakeCaseEnum` reads it. The test kit's `EnumMemberChecks.SnakeCaseNamesDistinct`
catches such a pair in a package's tests.

## Current target

`EnumRouteMap.CurrentTargetOf` gives a member's own target (its mapping or a route ancestor's); else it walks the member's
successor chains depth first, in declaration order, and takes the first successor's own target, a retired successor's included,
so `A [RetiredBy(B)]` with `B [Retired]` and only `B` mapped resolves to `B`'s target.
