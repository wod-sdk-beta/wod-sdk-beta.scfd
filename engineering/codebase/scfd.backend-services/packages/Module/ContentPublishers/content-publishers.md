# Content publishers

ECA's `IContentPublisherRepository` (`to-extract/eca/packages/Persistence`) owns lookup and writes on `scfd.content_publishers`. The registration broker
validates the supplied spec before writing. PostgreSQL arbitrates concurrent declarations with the unique key
and case-insensitive name indexes. A repeat of a held key returns the stored publisher; a new key under a name another key holds is refused with `Conflict`.
Host sync will use the owning registry's key for updates.

## Declare: upload, then insert

A publisher's logo is required (`logo_file_id` is NOT NULL since migration 085), and SCFD keeps no store of its own for
it: the Files SDK's `IFileUploadsBroker` is the seam, and only a non-null file id is kept.

1. `ModuleRegistrationBroker.DeclareContentPublisherAsync` validates the spec.
2. `FindAsync` looks for a holder of the spec's key or name (the key's holder first). The key's holder is returned as stored (a holder of the name under another key is refused with
   `ContentPublisherNameTaken`), with its logo: the first insert is the only write of the logo. A later declare with another logo neither uploads nor
   replaces it. Detecting a changed logo is a separate, queued analysis (backlog: publisher logo sync).
3. With no holder, the broker uploads `spec.Logo` through `IFileUploadsBroker.UploadAsync` as a public file named
   `{key}.svg`. Its idempotency key is the publisher key plus the logo's SHA-256, so a retried first declare gets the
   same file back from Files.
4. If the upload fails, the declare returns that failure and inserts nothing.
5. `GetOrCreateAsync` inserts the row with the file's id in `logo_file_id` (`ON CONFLICT DO NOTHING`) and reads the holder.

**Orphan race.** Two first declares of one publisher with different logos can both upload before either inserts; the unique
index lets one insert win, and the other's file stays in Files with no reference. Two declares of the same logo share one
file through the idempotency key. SCFD does not clean the orphan up or lock around the upload.

`IFileUploadsBroker` is a required dependency of the registration broker. `Scfd.Api` and `Scfd.RealEstate.Api` bind the
Files client from `Scfd:Assets:Files` (Hosting's store setup); a test host calls `AddFakeFiles()` from
`WoD.Sdk.Beta.Be.Files.Testing`. `MigrateScfdOnStartupAsync` and `VerifyScfdStoreAsync` refuse a host that binds none,
with a message that names the setting.

Ocharo and marketplace supply publisher specs to the in-process declaration interface. The API serves
`ContentPublisherModel` through `GET api/content-publishers`; its `logoFileId` is the Files identifier of the logo and is
never null. Queued: an id-to-URL mapping with no per-request Files call.

See [the publisher concept and registration flow](../../../../../development/source-catalog.md#publisher-registration-today)
for the current wiring and the publisher ownership and logo designs.
