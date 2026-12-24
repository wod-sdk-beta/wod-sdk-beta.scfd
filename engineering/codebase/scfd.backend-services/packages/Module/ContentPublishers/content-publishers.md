# Content publishers

[`ContentPublisherEntity`](../../SourceCollection.Aggregates/ContentPublishers/Entities/ContentPublisherEntity.cs)
maps to `scfd.content_publishers`. Its [repository interface](../../SourceCollection.Aggregates/ContentPublishers/Repositories/IContentPublisherRepository.cs) and
[PostgreSQL implementation](Repositories/PostgresContentPublisherRepository.cs) serve the [startup sync](../ContentPackages/content-packages.md),
which is the one writer, and the registration broker's reads. The publisher keeps its `OrganizationKey` and ID. Sync can change its name,
description and logo. PostgreSQL enforces unique keys and case-insensitive names. A row says what is stored: a
publisher whose package this host does not load keeps its row and stays readable.

## Startup sync

[ContentPublisherSyncService](Services/ContentPublisherSyncService.cs) serves the [startup sync](../ContentPackages/content-packages.md)
in two steps. Each takes the declared publisher specs from the coordinator's one snapshot.

- `UploadLogosAsync` runs before the transaction. It keeps a stored logo whose SHA-256 matches and uploads when the
  publisher is new, the hash differs or Files answers `AppErrorType.FileNotFound`. Another lookup failure stops
  the sync at the `Logos` stage without an upload. It restores a deleted file before keeping its id, and a failed
  restore stops at the same stage.
- `SyncAsync` proposes one row per declared publisher, with a fresh version 7 candidate id, upserts the range once
  and returns each key's stored id with the counts. `Inserted` is added and `Updated` is updated. An absent publisher is
  never written, and an empty declaration makes no call.

## Logo upload

A publisher's logo is required (`logo_file_id` is NOT NULL since migration 085), and SCFD keeps no store of its own for
it: the Files SDK's `IFileUploadsBroker` is the seam, and only a non-null file id is kept. `UploadLogosAsync` uploads the
logo as a public file named `{key}.svg`. Its idempotency key is the publisher key plus the logo's SHA-256, so a replayed
sync gets the same file back from Files. A file that comes back with another SHA-256 fails the sync with a conflict that
names it; its key stays taken until Files purges that file. A file that comes back deleted is restored. A failed upload
stops the sync before any write.

**Orphan race.** An upload survives a later rollback, and two hosts that sync a publisher with different logos at once can
both upload; the file the stored row does not name stays in Files with no reference. SCFD does not clean the orphan up.

`IFileUploadsBroker` and `IFileStoreBroker` are required dependencies of the sync. `Scfd.Api` and `Scfd.RealEstate.Api`
bind the Files client from `Scfd:Assets:Files` (Hosting's store setup); a test host calls `AddFakeFiles()` from
`WoD.Sdk.Beta.Be.Files.Testing`. `MigrateScfdOnStartupAsync` and `VerifyScfdStoreAsync` refuse a host that binds no
`IFileUploadsBroker`, with a message that names the setting.

Only the startup sync writes publishers, and the repository's `UpsertRangeAsync` is its one write. The registration
broker maps each stored publisher to `ContentPublisherDto`. The API returns that same shape from `GET api/content-publishers`.
Its `logoFileId` is the required Files identifier. An ID-to-URL mapping without a per-request Files call is pending.

See [the publisher concept and registration flow](../../../../../development/source-catalog.md#publisher-registration-today)
for the current wiring and the publisher ownership and logo designs.
