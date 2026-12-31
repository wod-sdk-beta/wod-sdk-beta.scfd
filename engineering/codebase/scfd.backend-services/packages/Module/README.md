# WoD.Sdk.Beta.Be.Scfd.Module

Form 1 of SCFD: the contract's brokers in the consumer's process, over the consumer's PostgreSQL database. The
database must be PostgreSQL 19 or newer, UTF-8, and offer `pg_trgm`, in a schema on the `search_path` when it is
already installed; boot refuses it otherwise. The module keeps its own Npgsql data source (keyed `scfd`) and its own
migration set, so its history (`scfd_migration_history`, in `public`) and its tables (schema `scfd`,
`Migrations/migrations.md` § Schema) sit beside the consumer's without touching them.

```bash
dotnet add package WoD.Sdk.Beta.Be.Scfd.Module --prerelease
```

```csharp
services.AddScfd().Configure(options => options.ConnectionString = "Host=…;Database=app;…");
services.AddScfdFetching();
services.AddScfdReaders().BindGenericReaders(ContentSourceReadMethod.Feed); // the read methods the generic readers serve
services.AddScfdExtraction();
services.AddScfdPosts();
services.AddScfdDelivery();
services.AddScfdContentSources();
services.AddScfdEngine();
services.AddScfdWorker(); // omit this line when another host processes the queue
services.AddScfdContentSourceAssetWorker(); // copies post images to Files; omit it and no event carries a fileRef

var app = builder.Build();
await app.Services.MigrateScfdOnStartupAsync(); // create, check, migrate, check
```

Boot also needs a bound `IFileUploadsBroker`, because declaring a publisher uploads its logo: a service host binds the
Files client, a test host calls `AddFakeFiles()`. The same broker takes the image copies of
[`AddScfdContentSourceAssetWorker()`](Media/media.md); a pulled event then names each copy's file in `media[].fileRef`,
and the host serves it from Files. The copied images the source overview lists carry the address of SCFD's asset route, which
the module does not answer.

## Content packages

`AddScfd()` registers the store, validators and sync services. Compose the host's complete set of
[ECA declarations](../../to-extract/eca/eca.md) and source category mappings before building it.
After the store is ready, call `await app.Services.SyncScfdContentPackagesAsync(cancellationToken)` before
catalog reconciliation. The result carries a `ContentPackageSyncSummary` or one failure after a full rollback.
A publisher or source the loaded packages do not declare stays exactly as stored. See
[startup sync](ContentPackages/content-packages.md) and
[repository writes](Persistence/persistence.md#content-repositories).

## Brokers

- `IRegistrationBroker` — tenants, API keys, sources, publishers, pipelines.
- `IRunBroker` — queue, inspect, cancel and pause work, pace a host; `ScfdEngine` exposes one scheduler/claim tick
  for hosts. `GetAllAsync` reads the newest runs of several pipelines, or of all, in one statement.
- `IPostBroker` — immutable captures, deduplication, field provenance, deletion checks and reviewed merges.
- `IDeliveryBroker` — pipeline subscriptions and resumable pull events with immutable revision payloads.
- `IContentSourceOverviewBroker` — the console's per-source overview, a source's posts and a post's revisions.
- `IContentSourceDirectoryBroker` — the sources that are on and their publishers; `AddScfdContentSources()` adds both.
- `IPostTagsBroker` — the Layer 1 `post-tags` pass over the shared AI contract: `AddScfdPostTags()` and
  `AddScfdPostTagsWorker()`; post writes queue it only when `PostTagsOptions.Enabled` is set and the host composes
  the AI module. Its taxonomy is IAB Tech Lab Content Taxonomy 3.1 (CC BY 3.0).
- `IPostExtractionBroker` — Layer 2 extraction (`extract-event`, `extract-listing`) over the same AI contract:
  `AddScfdPostExtraction()` and `AddScfdPostExtractionWorker()`; done tags queue it only for the pairs
  `IPostExtractionDemand` wants (the operators' `PostExtractionOptions.Wanted`; a subscription adds none). It stores evidence-checked answers and
  never writes the post.
- `IPostReprocessingBroker` — the operators' controls over the AI passes: `AddScfdPostReprocessing()`; re-runs over
  named posts, listed sources or every source through the passes' own queue (dry runs priced from the inference log),
  their progress, and eval sets sampled from stored posts. Each source's `ModelProcessingModeType` (`off`, `manual`,
  `auto`) gates what reaches a model.
- `ISubjectBroker` — the subject layer over the stored extraction answers, no model call: `AddScfdSubjects()` and
  `AddScfdSubjectsWorker()`; a done answer queues resolution only when `SubjectOptions.Enabled` is set. Each post binds
  with a role to one event (occurrences, cadence, a predicted next run) or one listing (offers across authors and
  sites); weak matches are flagged, never merged. Every subject change appends to the subject change feed.
- `ISubjectsBroker` — the subject reads: the list by page and the search, a subject's occurrences by year, its posts per year,
  the calendar and the change feed on a replaying pull cursor; `AddScfdSubjectReads()` (also added by
  `AddScfdSubjects()`), read only.
- Fetching, readers, extraction, posts, delivery and the engine register explicitly through their `Module.*` namespaces.
- Direct HTTP obeys host policy and reports refusals. No external transport, challenge solver or model provider is bound; the post-tags and extraction passes reference the AI contract only.
- `AddScfdApiKeys()` — answers core's `ApiKey` scheme from the key table and the operator key, for a host that serves
  SCFD's HTTP API.

## Reader precedence

- the sitemap, feed, calendar, JSON-LD event and plain-page readers register in precedence order: the first reader that can read a page reads it
