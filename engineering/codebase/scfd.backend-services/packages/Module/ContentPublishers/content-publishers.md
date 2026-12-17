# Content publishers

[`ContentPublisherEntity`](../../SourceCollection.Aggregates/ContentPublishers/Entities/ContentPublisherEntity.cs)
maps to `scfd.content_publishers`. Its [repository interface](../../SourceCollection.Aggregates/ContentPublishers/Repositories/IContentPublisherRepository.cs) and
[PostgreSQL implementation](Repositories/PostgresContentPublisherRepository.cs) serve both [startup sync](../ContentPackages/content-packages.md)
and the registration broker. The publisher keeps its `OrganizationKey` and ID. Sync can change its name,
description, logo and registration status. PostgreSQL enforces unique keys and case-insensitive names.

## Startup sync

[ContentPublisherSyncService](Services/ContentPublisherSyncService.cs) serves the [startup sync](../ContentPackages/content-packages.md)
in three steps. Each takes the declared publisher specs from the coordinator's one snapshot.

- `UploadLogosAsync` runs before the transaction. It keeps a stored logo whose SHA-256 matches and uploads when the
  publisher is new, the hash differs or Files answers `AppErrorType.FileNotFound`. Another lookup failure stops
  the sync at the `Logos` stage without an upload.
- `PlanAsync` proposes one row per declared publisher, with a fresh version 7 candidate id, and lists the declared
  keys stored with `IsRegistered = false`.
- `ApplyAsync` upserts the range once and returns each key's stored id with the counts. `Inserted` is added,
  `Updated` of a listed key is restored and any other `Updated` is updated. An absent publisher is never written.

## Declare: upload, then insert

A publisher's logo is required (`logo_file_id` is NOT NULL since migration 085), and SCFD keeps no store of its own for
it: the Files SDK's `IFileUploadsBroker` is the seam, and only a non-null file id is kept.

1. `ModuleRegistrationBroker.DeclareContentPublisherAsync` looks up the key, then the name.
2. A held key returns the stored publisher and logo. Another key holding the name returns
   `ContentPublisherNameTaken`. A change to an existing logo belongs to package sync.
3. With no holder, the broker uploads `spec.Logo` through `IFileUploadsBroker.UploadAsync` as a public file named
   `{key}.svg`. Its idempotency key is the publisher key plus the logo's SHA-256, so a retried first declare gets the
   same file back from Files.
4. If the upload fails, the declare returns that failure and inserts nothing.
5. `CreateAsync` saves the row with its logo ID. After a concurrent unique violation, the broker reads the
   winner and applies the same key and name checks.

**Orphan race.** Two first declares of one publisher with different logos can both upload before either inserts; the unique
index lets one insert win, and the other's file stays in Files with no reference. Two declares of the same logo share one
file through the idempotency key. SCFD does not clean the orphan up or lock around the upload.

`IFileUploadsBroker` is a required dependency of the registration broker. `Scfd.Api` and `Scfd.RealEstate.Api` bind the
Files client from `Scfd:Assets:Files` (Hosting's store setup); a test host calls `AddFakeFiles()` from
`WoD.Sdk.Beta.Be.Files.Testing`. `MigrateScfdOnStartupAsync` and `VerifyScfdStoreAsync` refuse a host that binds none,
with a message that names the setting.

Ocharo and marketplace supply publisher specs to the in-process declaration interface. The registration broker
maps each stored publisher to `ContentPublisherDto`. The API returns that same shape from `GET api/content-publishers`.
Its `logoFileId` is the required Files identifier. An ID-to-URL mapping without a per-request Files call is pending.

See [the publisher concept and registration flow](../../../../../development/source-catalog.md#publisher-registration-today)
for the current wiring and the publisher ownership and logo designs.
