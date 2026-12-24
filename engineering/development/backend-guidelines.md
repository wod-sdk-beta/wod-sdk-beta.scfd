# wod-sdk-beta.scfd — Backend Development Guidelines

Defer to wod-ws/conventions/development/backend/ and the domain repo shape in
wod-ws/conventions/development/repo/structure/domain-structure.md. Repo deltas:

- `packages/*` are the NuGet family: packable, XML docs, warnings as errors, a `README.md` beside each csproj (all set
  by path in `Directory.Build.props`). The publisher, source and category specs live in `WoD.Sdk.Beta.Be.Eca.*`
  (`to-extract/eca/packages`, not packed yet), their entities and validators in `packages/SourceCollection.Aggregates`, and
  the OLX source in `WoD.Sdk.Beta.Be.Scfd.Sources.Olx`. `Scfd.Collection.*` (the seams, the fetching and the test kit) ships
  beside them. The `ScfdAdapters.*` projects ship in the image, and `service/` and `tests/` hold the hosts and test tiers.
  [Sources family](sources-family.md)
- A new package is a `packages/{Layer}/WoD.Sdk.Beta.Be.Scfd.{Layer}.csproj`; its id is the project name (`WoD.…`), its
  namespaces root at `WoD.Sdk.Beta.Be.Scfd`, and its row joins `engineering/architecture/package-registry.md`.
- A new source is a `sources/{Source}/WoD.Sdk.Beta.Be.ScfdAdapters.{Source}.csproj` referencing
  `packages/Abstractions` and its parser only, with an adapter and a capture reader that execute no page script. A
  reader only parses; a broker does I/O only through `IPageFetcher`, `IFetchHostGate` or a collector, never through its
  own HttpClient. `sources/Module` registers it (`AddScfdWebBroker<TAdapter,TReader>`); its lead doc
  `{source}.md` states its discovery scope and evidence limits, and its row joins package-registry § Source readers.
- Runtime, store and API changes belong in `packages/`; a source needing one fixes the package rather than working
  around it. Source readers add no schema.
- A registry supplies canonical publisher declarations. Host sync validates ownership and writes publishers by key.
  [Publisher registry convention](source-catalog.md#publisher-registry-convention)
- The contract (`Abstractions`) holds no DI registration, options binding, logic or I/O; a new broker member gets a
  conformance case in `packages/Testing` that every implementation passes, the fake included.
- Store: PostgreSQL 19 through `DatabaseSettings:ConnectionString` (`DB_CONNECTION` wins); the database must be UTF-8
  and offer `pg_trgm`, or boot refuses it. Tables live in the schema `scfd` with plain names (`scfd.posts`), snake_case
  columns, and enums kept as text that the SQL CHECKs name or, for some source vocabularies, as native enum types
  (`packages/Module/Migrations/migrations.md` § Schema); the module keeps its own keyed Npgsql data source and its migration
  set `scfd`.
- A new table is a new `packages/Module/Migrations/NNN-name/{Apply,Rollback}.sql` pair; never edit an applied one.
  The EF context maps over the SQL and never creates it.
- A lane works in its `packages/Module/{Lane}/` folder and maps the tables its lead doc names; a schema change another
  lane needs is a new migration, agreed in the contract first.
- `dotnet test Scfd.BackendServices.slnx` runs every tier, the source tiers included; the database tiers need Docker;
  the console is built separately (`pnpm build` in the frontend workspace, or the image's Node stage). Fixtures and fake providers make no live request.
- A local run sets its connection string and the operator key (`Scfd:Operator:ApiKey`, `hv_` + 32 letters and
  digits) in `service/Scfd.Api/appsettings.Local.json` (https `8400`, http `8401`), which never leaves the
  machine. `VITE_API_TARGET=https://localhost:8400` points `pnpm dev`'s proxy at it.
