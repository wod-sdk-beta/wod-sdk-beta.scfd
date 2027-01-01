# WoD.Sdk.Beta.Be.Analyzers.ToExtract

The build checks bound for the core SDK (an analyzers project core does not have yet, `src/Analyzers/`). Every project of
this solution loads them as analyzers ([Directory.Build.props](../../../../Directory.Build.props)); `.editorconfig` sets
their severity to error. The project takes the SDK's own Roslyn and nothing else. Lead doc: [be.md](../../be.md).

| Rule | Reports | Switched on by |
|---|---|---|
| `WODDOC001` | a member that implements an interface member and does not carry `<inheritdoc />` | the severity, and the build property `RequireInheritdoc=true` with XML documentation generated |
| `WODDOC002` | a doc tag over more than one line, or a `///` line over 120 characters | the severity |
| `WODDOC003` | a class or interface named `…Repository` whose own `<summary>` does not start with `Accesses` | the severity |
| `WODNAME001` | a type name that ends in a suffix whose role another suffix owns, such as `Store` for `Repository` | the severity |
| `WODNAME002` | a request type or a read method named `List…`, where the name is `GetAll…` or `Get…` | the severity |
| `WODNAME003` | a method of a `…Repository` type that starts with no accepted verb, is public and starts with `Read` or `Build` or names SQL or a command, or is a helper that names either without `Build` | the severity |
| `WODFMT001` | declared parameters that are neither at most 2 on one line nor one per line | the severity |
| `WODFMT002` | a long or multi-line return type that does not take one type argument or tuple element per line | the severity |

`RequireInheritdoc` is true in every project outside the `tests/` folders (`Directory.Build.props`).

- `WODDOC001` skips a positional record's property: its parameter declares it, where no doc of its own fits
- `WODDOC002` reads `///` lines only, not `/** */`; a line of four slashes or more is a plain comment
- `WODDOC003` holds wod-ws `repository.md` § Summary: it reads classes, record classes and interfaces, type parameters
  aside, and the same `///` lines; it passes a missing or inherited summary, a part of a partial type without one and
  generated code
- `WODFMT001` reads methods, constructors, local functions, delegates and primary constructors; it skips lambdas,
  anonymous methods, indexers, operators, calls and generated code
- `WODNAME002` holds wod-ws `data.md` § Shared rules: it reads classes, structs and records ending in `Query`, `Command`
  or `Request`, and methods named `List…` that return a task or a sequence; it skips overrides, interface implementations
  (the interface's own member is reported), local functions and generated code
- `WODNAME003` holds wod-ws `repository.md` § Method names: it reads the methods of classes, records and interfaces ending
  in `Repository`; the first word is matched whole against the list in
  [RepositoryMethodNameAnalyzer](RepositoryMethodNameAnalyzer.cs), and a name ending in `Sql` or `Command`, before an
  optional `Async`, starts with `Build`. A `public` method, which an interface member is by default, starts with neither
  `Read` nor `Build` and ends in neither `Sql` nor `Command`: those name non-public helpers. It skips overrides, explicit implementations, members of other interfaces,
  operators, local functions and generated code; a `…Repository` interface's member in source is reported on the interface

## Return type layout

`WODFMT002` reads a return type with type arguments or a tuple when it spans several lines, or when its line, up to the
member's `(` and without the parameters, is over 120 characters. The shape it asks for:

```csharp
    public async Task<Result<
        IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
        IReadOnlyList<RangeWriteFailureModel>
    >> UpsertRangeAsync(
```

- the first line ends at the `<` or `(` of the first list with 2 items or more, else of the deepest single argument
- each type argument or tuple element takes one line, 4 spaces deeper than the member, however long it is
- the closing brackets, with any `?` or `[]`, start the next line at the member's indent, before the name and its `(`
- it reads methods, interface members, local functions and delegates; it skips properties, operators, lambdas, generated
  code and a declaration with a comment or a preprocessor line between its first modifier and its `(`

## Folded suffixes

The list is the Folds table of wod-ws `conventions/development/backend/dotnet/core/mla/constructs/constructs.md`, held in
[SuffixFoldAnalyzer](SuffixFoldAnalyzer.cs). A type that extends or implements a `System` or `Microsoft` type with the same
suffix keeps the word, as a `TimeProvider` does. `HostedService` is the exception: every hosted service implements
`IHostedService`, so the word is always reported.

A repo lists the names it keeps in a `SuffixFoldAllowed.txt` passed as an `AdditionalFiles` item:

- one type name per line, or `*Name` for every name that ends in `Name`
- blank lines and lines starting with `#` are skipped
- [this repo's list](../../../../SuffixFoldAllowed.txt) holds the names that stood when the check was switched on
