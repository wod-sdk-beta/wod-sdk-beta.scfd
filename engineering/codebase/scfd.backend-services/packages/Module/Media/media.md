# Media/

Copies the images of the sources' posts, and the icons of their websites, to Files, so that a pulled event names the copy
(`media[].fileRef`, `../Delivery/delivery.md`). The rules -- which images, from which hosts, how often, what each outcome
means -- are in `engineering/deployment/deployment.md` § Private source media.

`AddScfdContentSourceAssetWorker()` turns it on, in the service and in a host of the module alone. Without it nothing is
queued or fetched, and `fileRef` stays null.

| Here | Holds |
|---|---|
| `ContentSourceAssetWorker` | the pass: queue what is missing, claim one job, fetch it, upload it, record the outcome |
| `PostgresContentSourceAssetRepository` | the queue, over `scfd.source_assets` |
| `PostgresContentSourceImagePolicyRepository` | the presets and the cutoff, over `scfd.source_image_policy` |
| `ContentSourceMediaRules` | the image hosts each source's adapter declares |
| `ContentSourceAssetDestination` | the hosts one copy may come from |

- It needs `AddScfd()`, `AddScfdFetching()`, a bound `IFileUploadsBroker` (the boot asks for one anyway) and a synced content
  package: it works on the sources in `EligibleContentSources` alone. `ScfdEngineOptions.Enabled` turns it off with the engine.
- No platform is named here. A source's package registers its platform's `SignedMediaHosts`; the images of a source on such
  a platform come from those hosts alone, without a robots read. Without the package the source counts as any website, whose
  images come from its own host and its declared domains.
- The cutoff, `collect_after`, is the time on SCFD's clock when the first host started on an empty store.
  `MigrateScfdOnStartupAsync` sets it, and so does the worker's pass, for a store that the `migrate` verb made. When posts
  came first, the first of them is the cutoff.
- The source overview gives a copied image and icon the address of SCFD's asset route (`../Sources/sources.md`), which only
  `Scfd.Api` answers.
