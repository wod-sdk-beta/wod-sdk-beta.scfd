# WoW2.Sdk.Beta.Be.Scfd.Abstractions

The SCFD contract. A product's Domain and Application projects reference this package only; its composition root
picks an implementation:

- `WoW2.Sdk.Beta.Be.Scfd.Module` — Form 1, in process, over the product's own PostgreSQL database.
- `WoW2.Sdk.Beta.Be.Scfd.Client` — Forms 2 and 3, over the running SCFD service.

The capability seams (fetching, challenge detection, rendering), reader output (`Capture`, `ICaptureReader`) and
source category trees come from the registry-neutral `WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions`, which this package
depends on.

| Namespace | Holds |
|---|---|
| `Registration` | `IRegistrationBroker` — tenants, API keys, containers, sources, pipelines — its routes and errors |
| `Tenants` · `Containers` · `Sources` · `Pipelines` | the registry's models, posture switches, capability policy, schedules, step overrides |
| `Steps` | the step-broker contract source adapters implement: `ISourceAdapter`, `IStepBroker`, `IStepContext`, requirements, outcomes |
| `Extraction` | `IPostExtractor` and the base envelope `wow2.post.v1` (`PostEnvelope`) |
| `Sources` | `IPostSourceOverviewBroker` — the console's per-source overview, a source's posts and a post's revisions — and post publishers |
| `PostPublishers` | `PostPublisherModel` — a stored post publisher; its spec and bounds come from `Scfd.Sources.Abstractions` |
| `Posts` · `Runs` · `Delivery` | link and post states, post revisions, run vocabulary, subscriptions, events and the cursor page |
| `Subjects` | `ISubjectsBroker` — subjects searched with their years, a subject's occurrences by year, its posts per year, the calendar and the subject change feed — its routes, rules and errors |

```bash
dotnet add package WoW2.Sdk.Beta.Be.Scfd.Abstractions --prerelease
```
