# wow-two-sdk-beta.scfd

WoW2 SCFD (Source Collection and Feed Delivery) reads its named sources and generic web feeds, deduplicates posts,
checks for deletions and delivers updates to subscribing products. Sourcing serves internal use only, and every item
credits its source by the external link (events-integration #50).

## Lazy loading

- Do NOT pre-read files at conversation start; open a file only when the task needs it.
- `.claude/rules/file-references.md` is a lookup table, not a reading list.
- Navigate code under `engineering/codebase/` with `tree`/`find`/`grep` — it is not listed in references.

## Structure

```
product/                 ← the capability (no code): product · context · features · flows · brand
engineering/             ← the HOW
├── architecture/        ← architecture · contract · package-registry · composition · decisions/ · flows/
├── development/         ← this repo's dev guidelines (defer to wow-two-ws/conventions/)
├── planning/            ← backlog.md + version-track/v{X.Y}/ (newest = active; drives the image version only)
├── deployment/          ← deploy.yml · Dockerfile · docker-compose.yml · .env.example · deployment.md
├── research/ · scripts/ ← source and provider reviews · release helpers publish-packages.yml calls
└── codebase/            ← THE CODE — only place code lives
    ├── scfd.backend-services/       ← Scfd.BackendServices.slnx: packages/{Domain,Abstractions,Module,Client,Testing,Hosting} (NuGet) · sources/{Aggregates,Abstractions,Olx,Validation} (NuGet, Scfd.Sources family) · sources/{Collection,Collection.Abstractions,Collection.Testing} (NuGet, Scfd.Collection family) · sources/{Source} readers (`OlxAdapter` among them), Instagram, Integrations, Module (image only; the reader list: package-registry § Source readers) · service/{Scfd.Api,Scfd.RealEstate.Api,…} · tests/ · tools/
    └── scfd.frontend-services/      ← pnpm workspace: packages/fe-scfd (npm: contracts · kit · admin) · standalone demo
```

## Rules

- Shape: wow-two-ws/conventions/development/repo/structure/domain-structure.md; repo-specific deltas only in `engineering/development/`.
- The contract lives in `packages/Abstractions`; Module (Form 1) and Client (Forms 2/3) implement it, and
  `Scfd.Tests.Conformance` runs the eight suites in `packages/Testing` (`RegistrationBrokerConformance`,
  `RunBrokerConformance`, `PostDeliveryBrokerConformance`, …) against Module, Client and the fake; `ScfdReadBrokerConformance`
  has no fake and runs against Module and Client only. The engine seams and the lane that implements each: `engineering/architecture/contract.md`.
- Each engine lane works in its `packages/Module/{Lane}/` folder, whose lead doc names its seam and its tables.
- A package references only what its layer row allows. Hosting supplies shared startup, machine access and the HTTP
  mirror for both hosts.
- `service/Scfd.Api` is the one deployed host: Hosting, `sources/Module`, the Ocharo routes and the `ocharo`
  host verb; it serves the console from `wwwroot` on the same origin as `/api`, and the E2E and Conformance tiers boot
  it too. `service/Scfd.RealEstate.Api` runs listing search as a separate host that is not deployed yet.
- The `ScfdAdapters.*` projects under `sources/` are not packable and ship only inside the image;
  `sources/{Aggregates,Abstractions,Olx,Validation}` are the packable Scfd.Sources family and `sources/{Collection,Collection.Abstractions,Collection.Testing}` (`WoW.Two.Sdk.Beta.Be.Scfd.Collection.*`) are the Collection family (`engineering/development/sources-family.md`):
  `sources/Aggregates` (`WoW.Two.Sdk.Beta.Be.Scfd.Sources.Aggregates`) holds the publisher entities and references `sources/Abstractions`, which holds the publisher, source and category declarations.
  Each reader (`OlxAdapter` among them) references `packages/Abstractions` and its parser and only parses; brokers fetch,
  through `IPageFetcher`, `IFetchHostGate` or collectors. `sources/Module` composes them over `packages/Module`.
- Source posture: read directly, identified, inside `robots.txt` and paced; a challenge, block or rate limit pauses
  the source. Proxy/IP, CAPTCHA, account-session and Instagram integrations stay disabled until explicitly configured.
- SCFD has no permission, restriction or authorization state for a source. A source is on or off: one the challenger
  can't unblock turns off after repeated failures, or an operator turns it off by hand (developer, 2026-12-08).
- Management screens ship in `fe-scfd`'s `./admin` export; `apps/web`'s console composes them and builds none itself.
- Standalone UI work uses `pnpm dev:demo` with synthetic client data. `VITE_API_TARGET` selects a local API key host.
- Source capability discovery returns declarative metadata through `IPostSourceConfigurationProvider`; no reader
  implementation or credential enters the UI package. See `engineering/architecture/composition.md`.
- Package publishing is paused (developer, 2026-12-11): `publish-packages.yml` runs only by hand. When it runs, versions come from tags (`be-v*` NuGet, `fe-v*` npm); never commit a version,
  never create a GitHub Release for a package tag. The image version comes from the version track (`v*`).
- Core is pinned (`BackendSdkVersion`, the exact `@wow-two-beta/fe`); a needed core change goes to core first, then the
  pin moves here. `core-latest.yml` tests the newest core nightly; a red run is a fix here, not a gate.
- Schema changes are `packages/Module/Migrations/NNN-name/{Apply,Rollback}.sql` pairs; never edit an applied one.
  Source readers add no schema of their own.
- The store is PostgreSQL with UTF-8 and `pg_trgm`; its tables live in the schema `scfd` with plain names
  (`packages/Module/Migrations/migrations.md` § Schema). Integration, Migrations, Conformance and both E2E tiers run
  `postgres:18-alpine` in Testcontainers and require Docker; the architecture tiers (`Scfd.Tests.Architecture`, `Scfd.Sources.Tests.Architecture`, `Scfd.Collection.Tests.Architecture`) do no I/O and need none.
- Repository creation, GitHub settings, rollout state and hand steps: `engineering/development/development.md`
  § Repository.
