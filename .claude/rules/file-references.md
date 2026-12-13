# File References

> **Lookup table only.** Do NOT read files proactively — only when the current task requires them.
> **Tracks docs outside `engineering/codebase/`.** Source files are navigated via `tree`/`find`/`grep`, never listed here.

| Question about | Read |
|---|---|
| The capability — problem, forms, model, phases | `product/product.md` |
| Terms: one word per concept, the three stage names | `product/glossary.md` |
| Name and one-line description (read by consoles) | `product/product.json` |
| State, tasks, decisions | `product/context.md` |
| Feature list + state | `engineering/planning/backlog.md` § Features |
| One feature's spec | `product/features/{feature}.md` |
| User / product flows | `product/flows/flows.md` |
| Hosted pages' brand | `product/brand/brand.md` |
| Technical overview · stack · map | `engineering/engineering.md` |
| System design — forms map, package graph, service role | `engineering/architecture/architecture.md` |
| The broker contract, every form | `engineering/architecture/contract.md` |
| Packages, layers, consumers | `engineering/architecture/package-registry.md` |
| Runtime composition — standalone UI, capability discovery, artifact boundary | `engineering/architecture/composition.md` |
| Real-world model -- organizations, platforms, accounts, posts, SCFD's mapping | `engineering/architecture/real-world-model/real-world-model.md` |
| Technical flows | `engineering/architecture/flows/flows.md` |
| Architecture decisions | `engineering/architecture/decisions/decisions.md` |
| What lives where in the code | `engineering/codebase/codebase.md` |
| Backend dev guidelines | `engineering/development/backend-guidelines.md` |
| Frontend dev guidelines | `engineering/development/frontend-guidelines.md` |
| Iteration / version workflow | `engineering/development/iteration-guide.md` |
| Backlog — every unbuilt item | `engineering/planning/backlog.md` |
| Active version | newest `engineering/planning/version-track/v{X.Y}/v{X.Y}.md` |
| Working rules for agents | `engineering/development/rules.md` |
| AI post tagging (Layer 1): prompt, verbs, rollout | `engineering/development/post-tags.md` |
| AI extraction (Layer 2): use cases, demand, evidence, verbs | `engineering/development/extraction.md` |
| Subjects: events, listings, roles, cadence, unsure flags, reads, the change feed, verbs | `engineering/development/subjects.md` |
| AI operations: model-processing mode per source, re-runs, status, evals from stored posts, the `api/ai` mount | `engineering/development/ai-operations.md` |
| Selector subscriptions: the `subscriptions` host verb (list, change, preview, diff, explain, adopt), the shadow procedure, a consumer's switch | `engineering/development/subscription-selectors.md` |
| OLX rental-terms processing | `engineering/development/olx-ai.md` |
| Source catalog: which registered sources an instance turns on, the gates, the Available page | `engineering/development/source-catalog.md` |
| Sources and Collection families: packages, layer rules, enforcement | `engineering/development/sources-family.md` |
| Source categories: the three layers | `engineering/development/source-categories.md` |
| Source inventory | `engineering/sources.md` |
| Repository — how it was created, GitHub settings, rollout state | `engineering/development/development.md` § Repository |
| Deploy / ops — local Compose, service access, Ocharo provisioning, integrations | `engineering/deployment/deployment.md` |
| Instagram operation | `engineering/deployment/instagram.md` |
| Local lanes (ocharo, haven) | `engineering/deployment/local-lanes/local-lanes.md` |
| Local Compose variables | `engineering/deployment/.env.example` |
| What deploys — service, sites, settings, dev check | `engineering/deployment/deploy.yml` |
| Releases — versions, tags, verification | `engineering/scripts/scripts.md` |
| Source and provider reviews, research batches | `engineering/research/research.md` |
| Ocharo publisher and channel inventory | `engineering/research/ocharo-source-registry.md` |

## Source projects (`engineering/codebase/`)

> Individual files NOT listed — use `tree`/`find`/`grep`. Describe projects only.

### `codebase/scfd.backend-services/`
| Project | What it is |
|---|---|
| `packages/Domain` | provider-free search ranking and date enums shared by the SDK and the hosts |
| `packages/Abstractions` | the contract: `IRegistrationBroker`, the step-broker and capability seams, `Capture`, `wod.post.v1`, delivery types, the subject reads `ISubjectsBroker` |
| `packages/Module` | Form 1: the store on PostgreSQL, `AddScfd()`, the SQL migration set and boot self-test, the lane folders |
| `packages/Client` | Forms 2/3: the broker over the service's HTTP API, `AddScfdClient()` |
| `packages/Testing` | the fakes (`FakeRegistrationBroker`, `FakeSubjectsBroker`, …) and the conformance suites |
| `packages/Hosting` | shared startup, access policies and HTTP controllers both hosts compose |
| `to-extract/eca/packages/Aggregates` | the not-yet-packed ECA aggregates (`WoD.Sdk.Beta.Be.Eca.Aggregates.ToExtract`): the content publisher entities; references Eca.Abstractions |
| `to-extract/omd/packages/Abstractions` | the not-yet-packed OMD contracts (`WoD.Sdk.Beta.Be.Omd.Abstractions.ToExtract`; lead doc `to-extract/omd/omd.md`): organizations, their typed `OrganizationKey` and the brands they carry |
| `to-extract/ore/packages/Urls` | the ORE URL helpers (`WoD.Sdk.Beta.Be.Ore.Urls.ToExtract`, `UrlParts`; lead doc `to-extract/ore/ore.md`): not packed yet, used by ECA's category path parser |
| `to-extract/eca/packages/SocialMedia/*` | the packable social media contracts inside ECA (`WoD.Sdk.Beta.Be.Eca.SocialMedia.*`, one project per network; lead doc `to-extract/eca/packages/SocialMedia/social-media.md`) |
| `to-extract/eca/packages/Abstractions` | the not-yet-packed ECA contract (`WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract`), the base layer: the content publisher and content source specs, `ContentSourceKey`, the content source categories and their constants; no collection type |
| `sources/Collection` | the packable Scfd.Collection (`WoD.Sdk.Beta.Be.Scfd.Collection`), its own family after Sources: the fetching (robots, pacing, safety) and the collection brokers (`engineering/development/sources-family.md`) |
| `sources/Collection.{Abstractions,Testing}` | the Collection family's contract (the readers, fetching, collection, rendering and challenge seams, the reading pace limits) and its test kit (`FakePageFetcher`, `FakeBrowserRenderer`, `SourceCollectionBrokerConformance`) |
| `sources/Olx` | the packable OLX source (`Scfd.Sources.Olx`; `engineering/development/sources-family.md`) |
| `sources/{Source}` | the 17 named source readers (events, Telegram and the marketplace sites): adapter (`OlxAdapter` among them) and capture reader; readers only parse, brokers fetch via `IPageFetcher`, `IFetchHostGate` or collectors; the list: `engineering/architecture/package-registry.md` § Source readers |
| `sources/Instagram` | opt-in Business Discovery client and source broker, disabled by default |
| `sources/Integrations` | opt-in proxy/IP lease, supplied-session and CAPTCHA clients, disabled by default |
| `sources/Module` | source composition: the Ocharo registry, preset, provisioner and `ocharo-fashion-v1` and `ocharo-relevance-v1` filters; the marketplace sites, its profiles and provisioner |
| `service/Scfd.Api` | the deployed host: Hosting, the source readers, the Ocharo routes and the `ocharo` host verb; serves the console from `wwwroot` on the same origin as `/api` |
| `service/Scfd.{Domain,Application,Infrastructure,Persistence}` | the deployed host's private layers: source asset and media rule models, media messages and ports, handlers and the media worker, the image queue and policy repositories |
| `service/Scfd.RealEstate.Api` | the listing search host over the SCFD database (Hosting and AI); a separate process, not deployed yet |
| `tests/Scfd.Tests.{Unit,Integration,E2E,Conformance,Migrations}` | the engine test tiers |
| `tests/Scfd.Tests.Architecture` | the architecture tier: entity naming rules over the Module assembly and the EF model; no I/O |
| `tests/ScfdAdapters.Tests.{Unit,Integration}` · `tests/ScfdSources.Tests.E2E` | the source tiers: reader fixtures, pipelines over PostgreSQL, the source host and its verbs |
| `to-extract/eca/tests/Eca.Tests.{Unit,Architecture}` | the ECA tiers: the content publisher, content source and content source category declarations and their validators; the separation rules, NetArchTest layer rules and entity naming of the aggregates (no I/O) |
| `tests/Scfd.Collection.Tests.{Unit,Architecture}` | the Collection family's tiers: collection, fetching, pipelines and the OLX source; the dependency rules of the package, its contract and the OLX source (no I/O) |
| `tests/Shared` | the Testcontainers PostgreSQL server and database helpers the database tiers share |
| `tests/Contract` | golden `wod.event.v1` pull pages Events replays, written and checked by the E2E tier |
| `tools/InterfaceDocumentation` | the analyzer that checks interface implementations inherit their XML docs |
| `tools/ListingReplay` | offline replay of archived OLX rows and saved Joymee responses through the current listing mapper |
| `tools/verify-olx-live.py` | a separately requested, bounded OLX capture against a local source host |

### `codebase/scfd.frontend-services/`
| Project | What it is |
|---|---|
| `packages/fe-scfd` | `@wod-sdk-beta/fe-scfd`: `./contracts` mirror, `./kit` (`createRegistryClient`, `createScfdClient`, `createSubjectsClient`), `./admin` (`ScfdConsoleProvider` and one panel per console page) |
| `apps/web` | the console: one route per page under `AppLayout`, composing `./admin`; locally it proxies `/api` to `Scfd.Api` |
