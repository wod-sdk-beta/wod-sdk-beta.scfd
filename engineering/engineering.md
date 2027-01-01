# engineering/

The HOW of SCFD: one .NET solution (`Scfd.BackendServices.slnx`) for the NuGet family, the source readers and the
hosts, one pnpm workspace for `fe-scfd` and the console, one image. Rules:
wod-ws/conventions/development/repo/structure/domain-structure.md

- [Architecture](architecture/architecture.md): forms, package graph, the source host and its readers.
- [Real-world model](architecture/real-world-model/real-world-model.md): parties, platforms, accounts and posts, and how SCFD's names map onto them.
- [Contract](architecture/contract.md): the broker contract, engine seams, Ocharo setup and marketplace sources.
- [Blockers](architecture/blockers/blockers.md): what can stop collection, and the level each blocker hits.
- [Sources](sources.md): the source inventory and what the deployed host registers.
- [Packages](architecture/package-registry.md): the NuGet family, npm package and the image-only source readers.
- [Composition](architecture/composition.md): standalone UI, capability discovery, the artifact boundary.
- [Decisions](architecture/decisions/decisions.md) · [Flows](architecture/flows/flows.md)
- [Codebase](codebase/codebase.md): what lives where, test tiers.
- [Development](development/development.md): guidelines, rules, repository setup.
- [Deployment](deployment/deployment.md): local Compose, service access, Ocharo provisioning, integrations, Wheelhouse.
- [Research](research/research.md): source and provider evidence.
- [Scripts](scripts/scripts.md): release helpers.
- [Backlog](planning/backlog.md) · active version: newest `planning/version-track/v{X.Y}/`.

## Event ids

SCFD's allocation table. Every log event is a `[LoggerMessage]` method with an id from its area's range; add a range here
before its first id, and keep a retired id in its row. `Scfd.Tests.Architecture` reads this table.

| Range | Area | Retired |
|---|---|---|
| 1001-1099 | Engine: workers, claims, schedules, the run feed (`packages/Module/Engine`) | 1008, 1009 |
| 1201-1299 | AI spend guard (`to-extract/ai/packages/Budgets`) | - |
| 1301-1399 | Captures (`packages/Module/Posts`) | - |
| 1401-1499 | Post extraction and tagging (`packages/Module/PostExtraction`, `Tagging`) | - |
| 1501-1599 | Post search (`packages/Module/Search`) | - |
| 1601-1699 | Subjects (`packages/Module/Subjects`) | - |
| 1701-1799 | Delivery (`packages/Module/Delivery`) | 1702, 1704, 1705 |
| 1801-1899 | Source images (`packages/Module/Media`) | - |
| 2101-2199 | Content package sync; 2101 is the range upsert of the staged core (`to-extract/be/packages/Core`) | - |
| 3001-3099 | Hosting (`packages/Hosting`) | - |
| 4001-4099 | Service hosts (`service/`) | 4001, 4002, 4003 |
| 5001-5099 | Source collection (`sources/Collection`) | - |
| 5101-5199 | Source readers and integrations (the other `sources/` projects) | 5101 |

## Exceptions in outputs

Neither host writes an exception's message to a log, a span or its crash report: a message can quote a post or a
connection string. Each holds the type and SQLSTATE, the stack frames and every inner exception the same way
(staged [`ExceptionOutput`](codebase/scfd.backend-services/to-extract/be/packages/Core/README.md#exception-messages-in-outputs)).

- Logs: the logger factory is wrapped, so every category and sink is covered, EF's and ASP.NET's included, and so is an
  exception in a value, a list or a scope of an event.
- Spans: an exception event holds the type name and frames; no span keeps a status description.
- A process that ends on an exception writes the same to stderr and exits 1; both `Program`s ask for it first.
- Kept everywhere: why a start was refused, which names settings, migrations and types only: SCFD's own refusals
  (`SCFD …`), core's refusal of a store at another level, and the service container's missing or broken registration.
- Kept in the crash report too: a broken setting rule (`OptionsValidationException`) and the error catalogue's text of an
  `AppException`, except an unexpected one's. A log event keeps the catalogue's text where it carries the error as a value.
- A host verb's store error is one stderr line with the type and SQLSTATE (`ServiceVerbGuard`).
- Not covered: a message a call site passes on as text, without the exception. The built-in `config` and `migrate`
  verbs are core's, so a configuration check's note and a migration's result still carry the exception's message.

## Log scopes of background work

Each background unit opens one log scope with its ids, which a structured sink keeps on every entry of the unit.

| Unit | Ids |
|---|---|
| An engine claim | `RunId`, `WorkItemId` |
| A post's pass (tags, extraction, subject) | `PostId`, `ReprocessingRunId`, `LeaseOwner` |
| An image copy | `AssetId`, `ContentSourceId` |
