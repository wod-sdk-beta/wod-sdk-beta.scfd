# WoD.Sdk.Beta.Be.Scfd.Abstractions

The SCFD contract. A product's Domain and Application projects reference this package only; its composition root
picks an implementation:

- `WoD.Sdk.Beta.Be.Scfd.Module` — Form 1, in process, over the product's own PostgreSQL database.
- `WoD.Sdk.Beta.Be.Scfd.Client` — Forms 2 and 3, over the running SCFD service.

The capability seams (fetching, challenge detection, rendering) and reader output (`Capture`, `ICaptureReader`) come from
the registry-neutral `WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions`, and the source category trees from
`WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract`; this package depends on both.

| Namespace | Holds |
|---|---|
| `Registration` | `IRegistrationBroker` — tenants, API keys, sources, publishers, pipelines — its routes and errors |
| `Tenants` · `Sources` · `Pipelines` | the registry's models, posture switches, capability policy, schedules, step overrides |
| `Errors` | the languages SCFD answers in and `ScfdErrorText`, the declaration of an error's text; how errors are declared, built and moved: [errors](Errors/errors.md) |
| `Localization` | `ScfdLocalizedText`, the declaration of a label or description in every language; where each text comes from: [texts in the reader's language](Localization/localized-texts.md) |
| `Steps` | the step-broker contract source adapters implement: `ISourceAdapter`, `IStepBroker`, `IStepContext`, requirements, outcomes; `SourceReaderBinding`, which source a reader serves |
| `Extraction` | `IPostExtractor` and the base envelope `wod.post.v1` (`PostEnvelope`) |
| `Sources` | `IContentSourceOverviewBroker` for the console, post and revision reads, `IContentSourceDirectoryBroker` for the sources that are on, and the host's `ContentSourceRegistration` |
| `Sources`, `ContentPublishers.Models` | [SourceCollection.Abstractions](../SourceCollection.Abstractions/README.md) supplies the source and publisher models, status and policies |
| `Posts` · `Runs` · `Delivery` | link and post states, post revisions, run vocabulary, subscriptions, events and the cursor page; the routes, query names and request bodies of posts, runs and subscriptions (`PostRouteConstants`, `RunRouteConstants`, `DeliveryRouteConstants`), which the service and the client share |
| `Subjects` | `ISubjectsBroker` — subjects searched with their years, a subject's occurrences by year, its posts per year, the calendar and the subject change feed — its routes, rules and errors |
| `Search` · `Serialization` | the post and real-estate search queries, results and routes; the enum JSON converters |

## Source rules

### Catalog

- `IContentSourceCatalog` is code and data of the image, never of one instance: its entries are the same everywhere, and the instance's database records which are on (`scfd.catalog_sources`)
- `FindContentSourcesAsync` finds the stored sources of its entries by key, else by type and address; it reads and writes nothing else
- `SetUpAsync` records nothing on failure; a provisioner calls `IContentSourceCatalogRecords.RecordSetUpAsync` after a successful setup (`ocharo setup`, `marketplace setup`)
- `RecordSetUpAsync` stamps the entry key on every source that carries none, then writes an `on` record changed by `setup` when the entry has none, or, with `overrideOff`, when it is off; an entry already on keeps its record
- the record belongs to the instance, not to a tenant
- `ContentSourceCatalogConstants` holds the reason a run, a capture write or a resume is refused for a source the instance turned off
- `ContentSourceRouteConstants.Catalog` lists every registered entry and whether it is on; an entry's key follows the route (`api/content-sources/catalog/{key}`)

### Pipeline plans

- `PipelinePlanDeclaration` is what a source's adapter declares to collect: one target per pipeline, each with its start URL, limits and cadence. The startup sync writes it into the pipeline and schedule rows and leaves what an operator set
- it holds no switch: turning a pipeline, a schedule or a stage on or off is the operator's
- one plan per source, and a loaded package declares the source; the same instance registered twice counts once, and the registration order never matters
- a target key is lowercase snake_case of 1–64 characters, unique in its source, stored as declared and never renamed or reused
- a selection states one or more members and no two targets of a plan select the same; a different selection takes a new key
- `ExternalCategoryKey` is the snake_case name of a member of the category enum the package binds to the source, the `external_key` of the category's stored row
- a target's URL is an absolute https URL on the source's host, and no two targets of a plan start from the same one
- a target declares one or more operations, one per kind: capture, check, refresh, Post Preview Capture or Post FollowUp Capture, on a manual, interval or cron cadence
- names, limits and cadences pass the rules `DeclarePipelineAsync` applies, each cadence as if it were turned on

### Model processing and implied tags

- `ModelProcessingModeType.Off`: nothing from the source is ever sent to a model -- no queue, no operator run, no eval item
- `Manual`: nothing queues on its own; an operator run that names the posts or lists the source, an eval item, or a Post Content Processing stage started by hand may send its posts to a model
- `Auto`: post writes queue model processing, and scheduled Post Content Processing stages may use a model
- `IContentSourceSectionCatalog` implied tags are written by the host in code on every post the section supplies, so a post whose title and text come only from such sections needs no tagging call
- an implied tag's node is a key of the host's taxonomy; a host whose taxonomy lacks it ignores the declaration and tags the post as usual

### Summary and overview

- `ContentSourceSummaryRules` is shared by the module and its consumer fakes; `ContentSourceOverviewBrokerConformance` ties every form to it
- details runs (`ContentSourceCollectionSelection.DetailsTypes`): `Capture` discovers and then captures each item, `PostFollowUpCapture` captures the pending listings of the discovery index
- only details runs cover a source's posts; a source's last and last successful Post FollowUp Capture are the newest of them
- a disabled stage runs neither by schedule nor by hand, so the summary leaves it out
- a late schedule is not attention; the console's header shows it
- `ContentSourceOverviewModel.Status` weighs `ContentSourceSummaryRules.IsAttentionNeeded`, so the overview and the summary agree
- `IContentSourceOverviewBroker` fails with `Validation` for a malformed request and `NotFound` for an unknown reference; the HTTP form adds `Unauthorized`, `Forbidden` and `ExternalUnavailable`
- `ContentSourceRouteConstants.Runs` pages a source's runs across its pipelines by keyset, read with `pipelineId`,
  `isAttentionNeeded`, `from`, `to`, `pageToken` and `pageSize`

### Post queries

- `ContentSourcePostQuerySelection` is the filter engine both tabs share: search, any-of filters per key, facet counts that exclude their own selection, the three orders and a cursor bound to the normalized request
- a post is added whole and returned by `Complete` with its counted language, category label and event timing; the store counts facts and reads the page's posts alone
- the processed `type` facet lists the post kinds, then `ContentSourceProcessedQuery`'s tags-only subject types
- `ProcessedEvidenceModel.Field` is the field's JSON path as the flags name it: `occurrences[0]`, `prices[1]`,
  `registration.opens`, `registration.deadline`, `price`, `rentalTerms.deposit`, `space.level`, `languages`, or an event's
  `name`, `place`, `formatType`, `accessType` or `status`
- `Value` is set for a field the extraction summary does not carry (registration dates, rental terms); none for an occurrence or a price
- `CertaintyType` is `stated` or `estimated` for an occurrence, `present`, `absent` or `conflict` for a rental term,
  `stated` for the languages; none for any other field
- `ProcessedPassModel.InferenceId` is the AI module's inference id, the answer's run in the inference log; none for a form with no inference log
- `Attempts` holds every attempt the inference log has for the pass over the post revision the answer is about, oldest first: failed calls and earlier re-runs beside the attempt whose id is `InferenceId`; eval calls are left out; empty for a rule's answer or without a log

```bash
dotnet add package WoD.Sdk.Beta.Be.Scfd.Abstractions --prerelease
```
