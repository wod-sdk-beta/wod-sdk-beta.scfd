# wod-sdk-beta.scfd

WoD SCFD (Source Collection and Feed Delivery) reads its named sources and generic web feeds, deduplicates posts,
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
├── development/         ← this repo's dev guidelines (defer to wod-ws/conventions/)
├── planning/            ← backlog.md + version-track/v{X.Y}/ (newest = active; drives the image version only)
├── deployment/          ← deploy.yml · Dockerfile · docker-compose.yml · .env.example · deployment.md
├── research/ · scripts/ ← source and provider reviews · release helpers publish-packages.yml calls
└── codebase/            ← THE CODE — only place code lives
    ├── scfd.backend-services/       ← Scfd.BackendServices.slnx: packages/{Domain,Abstractions,Module,Client,Testing,Hosting} (NuGet) · to-extract/eca/packages/{Abstractions,Aggregates,Validation} (NuGet, WoD.Sdk.Beta.Be.Eca, bound for its own repository) · to-extract/eca/packages/SocialMedia (NuGet, WoD.Sdk.Beta.Be.Eca.SocialMedia: the social media contracts, one project per network, inside ECA) · to-extract/omd/packages/Abstractions (NuGet, WoD.Sdk.Beta.Be.Omd: OMD, Organization Master Data) · to-extract/ore/packages/Urls (WoD.Sdk.Beta.Be.Ore: the URL helpers, not packed yet) · sources/Olx (NuGet, Scfd.Sources.Olx) · sources/{Collection,Collection.Abstractions,Collection.Testing} (NuGet, Scfd.Collection family) · sources/{Source} readers (`OlxAdapter` among them), Instagram, Integrations, Module (image only; the reader list: package-registry § Source readers) · service/{Scfd.Api,Scfd.RealEstate.Api,…} · tests/ · tools/
    └── scfd.frontend-services/      ← pnpm workspace: packages/fe-scfd (npm: contracts · kit · admin) · standalone demo
```

## Rules

- Shape: wod-ws/conventions/development/repo/structure/domain-structure.md; repo-specific deltas only in `engineering/development/`.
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
  `to-extract/eca/packages/{Abstractions,Aggregates,Validation}` are the packable ECA (External Content Access) packages, bound for the `wod-sdk-beta.eca` repository that SCFD references one way, `sources/Olx` (`Scfd.Sources.Olx`) is the packable OLX source and `sources/{Collection,Collection.Abstractions,Collection.Testing}` (`WoD.Sdk.Beta.Be.Scfd.Collection.*`) are the Collection family (`engineering/development/sources-family.md`):
  `to-extract/eca/packages/Aggregates` (`WoD.Sdk.Beta.Be.Eca.Aggregates`) holds the content publisher entities and references `to-extract/eca/packages/Abstractions`, which holds the content publisher, content source and content source category declarations.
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
- Restores read GitHub Packages (`NuGet.config`, `.npmrc`) with the fleet token `WOD_PACKAGES_TOKEN`: locally export it in the shell first
  (`export WOD_PACKAGES_TOKEN="$(security find-generic-password -a "$USER" -s WOD_PACKAGES_TOKEN -w)"`), never print it or write it into a file;
  CI reads the org secret of the same name, and the image build takes it as the BuildKit secret `wod_packages_token`.
- Core is pinned (`BackendSdkVersion`, the exact `@wod-sdk-beta/fe`); a needed core change goes to core first, then the
  pin moves here. `core-latest.yml` tests the newest core nightly; a red run is a fix here, not a gate.
- Schema changes are `packages/Module/Migrations/NNN-name/{Apply,Rollback}.sql` pairs; never edit an applied one.
  Source readers add no schema of their own.
- The store is PostgreSQL with UTF-8 and `pg_trgm`; its tables live in the schema `scfd` with plain names
  (`packages/Module/Migrations/migrations.md` § Schema). Integration, Migrations, Conformance and both E2E tiers run
  `postgres:18-alpine` in Testcontainers and require Docker; the architecture tiers (`Scfd.Tests.Architecture`, `Eca.Tests.Architecture`, `Scfd.Collection.Tests.Architecture`) do no I/O and need none.
- Repository creation, GitHub settings, rollout state and hand steps: `engineering/development/development.md`
  § Repository.
