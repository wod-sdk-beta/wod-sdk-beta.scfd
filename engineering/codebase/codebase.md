# codebase/

The code lives in `scfd.backend-services/` (.NET) and `scfd.frontend-services/` (Vue).

## Backend

- `Scfd.BackendServices.slnx` groups `Packages/`, `Sources/`, `Services/` and `Tests/`.
- `packages/` holds the NuGet family `WoW2.Sdk.Beta.Be.Scfd.*`: `Domain` (shared business types),
  `Abstractions` (the contract, by concept:
  `Registration`, `Tenants`, `Containers`, `Sources`, `PostPublishers`, `Pipelines`, `Steps`, `Extraction`, `Posts`, `Runs`, `Delivery`,
  `Subjects`, `Reads`, `Search`; the fetching, challenge, rendering and reader seams live in `sources/Abstractions` as
  `WoW.Two.Sdk.Beta.Be.Scfd.Sources.{Fetching,Challenges,Rendering,Readers}`), `Module` (Form 1, with `Migrations/NNN-name/{Apply,Rollback}.sql`), `Client` (Forms
  2/3), `Hosting` (shared startup and controllers) and `Testing` (fake + conformance suite). `Directory.Build.props`
  makes them packable by path; the core pin in `Directory.Packages.props` is their floor.
- `Module`: `Persistence/` (the context and the registry rows), `Store/` (the boot self-test), `Registration/` (the
  broker and its rules), `ApiKeys/` (the key store core's scheme reads), and the lane folders `Capabilities/`,
  `Engine/`, `Readers/`, `Extraction/`, `Posts/`, `Delivery/`, `Sources/` (the console's read side), `Tagging/` (the
  Layer 1 `post-tags` pass over the shared AI contract and the IAB 3.1 taxonomy), `PostExtraction/` (Layer 2
  `extract-event` and `extract-listing`, the demand gate and the evidence check `rental-terms@2` shares), `Subjects/`
  (the subject layer: events with occurrences, cadence and prediction, listings with offers, relations, unsure flags,
  merge and split; the reads `ISubjectsBroker` and the subject change feed), `Reprocessing/` (operator re-runs of the AI
  passes, their status and eval sets from stored posts), `Budget/` (the AI spend guard over the inference log),
  `Catalog/` (which registered sources the instance turns on), `Search/` (post search and the SCFD reads) and
  `ApiOperations/` (the mediator handlers behind the HTTP API), each with its lead doc (`Store/` and `ApiKeys/` are
  named in `Persistence/persistence.md`, which also says a lane's raw-SQL read shapes sit in its `ReadProjections/`
  folder beside the repository, and that `Subjects/Entities/` holds the subject, occurrence and subject event
  entities, which EF does not map). `Client/Subjects/`,
  `Hosting/Subjects/` and `Testing/Subjects/` hold the subject reads' HTTP form, routes, fake and conformance suite.
- `sources/` holds the packable Sources family `Abstractions`, `Aggregates`, `Collection`, `Olx` and `Testing`
  (`WoW2.Sdk.Beta.Be.Scfd.Sources.*`, `engineering/development/sources-family.md`), the 17 named source readers
  `sources/{Source}` (the list: `engineering/architecture/package-registry.md` § Source readers), the opt-in
  `Instagram` and `Integrations` clients, and `Module` (the Ocharo registry `Ocharo/ocharo-event-sources.json`,
  provisioner and filter; `Marketplace/` for the marketplace sites). The readers, the clients and `Module` are not
  packable: `Directory.Build.props` gives them XML docs and warnings as errors, and they ship only inside the image.
  Each reader folder's lead doc holds the source's reading rules.
- `service/Scfd.Api` is the deployed host: Hosting's startup and controllers, the sources, the Ocharo
  controller and the host verbs (`ocharo`, `marketplace`, `rental-terms`, `post-tags`, `extract`, `subjects`; their shared option
  reading in `Configurations/VerbArguments.cs`); it serves the console from `wwwroot` on the same origin as `/api`. It is
  the only deployed host, and the E2E and Conformance tiers boot it; Hosting owns the store boot, API controllers, scoped machine access and local development
  keys under `Registration/Access/`.
- `service/Scfd.RealEstate.Api` runs listing search as a separate process over the SCFD database (Hosting and AI);
  it is in neither the Dockerfile nor `deploy.yml` (`packages/Module/Search/search.md`).
- `service/Scfd.Domain` owns the host's source asset and media rule models.
- Tests: `Scfd.Tests.Unit` (package logic, no I/O), `Architecture` (the entity naming rules over the Module assembly and the EF model, no I/O; the family tiers `Scfd.Sources.Tests.Architecture` and `Scfd.Collection.Tests.Architecture` check the Sources aggregates and the Collection rule), `Integration` (the module over PostgreSQL: rows, self-test, key
  store, partitions, the post-tags and extraction passes on the real AI runner with `ScriptedAiModelCaller`, subject
  resolution, reads and the change feed over scripted extraction rows), `E2E` (the generic host in
  process: boot and refusal, access, the wire, the subject routes, `/health`, the descriptor's dev check), `Conformance`
  (one suite per broker against module, client and fake), `Migrations` (the module's SQL set and the be sdk migration lint from `011` on).
  `ScfdAdapters.Tests.Unit` (readers against source fixtures, fake providers, the registry),
  `ScfdAdapters.Tests.Integration` (Ocharo and OLX pipelines over PostgreSQL) and `ScfdSources.Tests.E2E` (the
  source host: setup authority, capability metadata, the `ocharo`, `rental-terms`, `post-tags`, `extract` and `subjects` verbs, the console on `/` beside `/api`). The database tiers run
  `postgres:18-alpine` in Testcontainers through `tests/Shared/PostgresServer.cs` and `tests/Shared/PostSourcePostgres.cs`
  — one server per test assembly, a fresh database per fixture — so they need Docker. Run them with
  `dotnet test Scfd.BackendServices.slnx`; fixtures and fake providers make no live request.
- `tools/iab-taxonomy-seed.py`: generates `011-taxonomy`'s seed once from IAB Tech Lab's Content Taxonomy 3.1 TSV
  (CC BY 3.0); the SQL is committed, the TSV is not.
- `tools/verify-olx-live.py`: a separately requested, bounded capture against a local source host (default
  `https://localhost:8400`); `--ca-file` trusts its development certificate, API redirects are refused and the
  operator key stays out of evidence and errors. Offline tests: `python3 -m unittest discover -s tools/tests`.

## Frontend

The pnpm workspace publishes `packages/fe-scfd` as `@wow-two-beta/fe-scfd` with `./contracts`, `./kit` and
`./admin` exports. `apps/web` is the console: one route per page, composing `fe-scfd/admin`; `pnpm dev:demo` serves
it with synthetic data.

Rules: wow-two-ws/conventions/development/repo/structure/domain-structure.md
