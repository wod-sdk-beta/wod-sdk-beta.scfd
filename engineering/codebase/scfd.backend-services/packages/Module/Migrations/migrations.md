# Migrations/

The embedded `scfd` migration set: one `NNN-name/{Apply,Rollback}.sql` pair per change. The first 19 files make the whole
store, one part of the schema each, so the folder names say what the store holds. A local start applies pending files. A
deployed host only checks the level, after the `migrate` job has applied them.

## Schema

- SCFD's tables live in the Postgres schema `scfd` under plain names (`scfd.posts`), beside a Form 1 consumer's own
  tables, and every statement names them with it. `pg_trgm`'s functions go unqualified, so the role's `search_path` must
  reach their schema. The migrator's journal is `public.scfd_migration_history`.
- The SQL is the source. The EF context (`Persistence/ScfdDbContext`) maps over it and never creates anything.
- Ids are UUIDv7. Times are `timestamptz`; a new statement passes them from `IUtcClock`, never `now()`. An enum column is a
  native enum type or text with a check, as its file says.
- Reference rows every environment needs (retention, check and image policies, the taxonomy) are upserts in the file that
  makes their table.

| File | What it makes |
|---|---|
| `001-access` | the schema, `pg_trgm`, tenants and their API keys |
| `002-content-publishers` | who publishes what SCFD reads, with each publisher's texts in other languages |
| `003-content-sources` | the sources, their settings, categories and catalog switch, the retention and check policies |
| `004-source-images` | the image policy and the private copies of source images |
| `005-hosts` | what pipelines share about a web host: state, lanes, validators |
| `006-pipelines` | the standing reads of a source and their schedules |
| `007-posts` | the canonical post, its text per locale, its revisions |
| `008-post-links` | a post at one address of one source, and the pipelines that found it there |
| `009-post-duplicates` | copies between links, merges and pairs an operator keeps apart |
| `010-runs` | runs, their queued work, attempts and catalog pages, and the notice a run's change sends |
| `011-discoveries` | what a listing showed before its own page was read |
| `012-captures` | a link's dated answers (one partition per month), their readings and processing results |
| `013-link-checks` | when a link is looked at again, each look and each change of state |
| `014-post-search` | the terms a search matches and ranks by, and the results it pages through |
| `015-taxonomy` | the category tree posts are tagged against, with its rows and their labels in other languages |
| `016-post-processing` | the work models do over posts and their answers: runs, tags, extractions |
| `017-subjects` | the real things posts are about, their names, occurrences, relations and events |
| `018-delivery` | subscriptions, selectors, the event log tenants read and how far each was read |
| `019-resource-usage` | what each counted or paid unit was spent on |

`012-captures` makes no month: a host asks `scfd.ensure_capture_partitions` for this month and the next ones at start and
daily, by its own clock. Rows written before any host has started need that call first.

## The next migration

- **Number**: the next free one. Never edit, rename or renumber a file that a kept database has applied; the journal holds
  its checksum, and every later run refuses.
- **One vector per file**: one change of one part, named after it (`020-post-language`). A table goes with its keys,
  indexes and reference rows.
- **Every statement can run again**: `IF NOT EXISTS`, `CREATE OR REPLACE`, `ON CONFLICT`, or a check in a `DO` block.
  Pending files commit together in one transaction up to the next one headed `-- @no-transaction`; that one runs alone
  and bare, which `CREATE INDEX CONCURRENTLY` needs, and an interrupted run starts it again.
- **Rollback is the inverse**: the schema returns to the level below. Rows a rollback cannot bring back are listed in
  `Snapshots/rollbacks.txt`.
- **Names**: `pk_` `fk_` `ck_` `ux_` `ix_` `trg_` and the table's name, then the column or target
  (`fk_runs_pipeline`, `ck_runs_status`). Never leave a name to Postgres.
- **Lint**: `Scfd.Tests.Migrations` runs the SDK's lint. A file only expands and takes no long lock on a table that
  stands. An exception says why: `-- lint-allow: <rule> <reason>`.
- **A file that drops, renames or narrows** also carries `-- @contract since=vX.Y.Z`, the first release that no longer
  reads what it removes. The migrator records it, and an older release refuses to start on that schema.
- **A renamed member of a stored type** needs, in this order: a migration that rewrites every jsonb column holding it, then
  its line in `tests/Scfd.Tests.Architecture/Persistence/Snapshots/stored-members.txt`, whose test fails until both exist.
- **Snapshots**: `SchemaFingerprintTests` holds the schema as text, `SchemaRollbackTests` what each rollback loses over
  standing rows, `EfModelCatalogTests` the EF model against the catalog. Renew the two files from
  `scfd.backend-services` and review their diff:
  `SCFD_WRITE_SCHEMA=1 dotnet test tests/Scfd.Tests.Migrations --filter "FullyQualifiedName~Migrations.Schema"`.
  Give a new table or column its rows in the row seed under `Seeds/`, or its rollback proves nothing.
- With the file go its label and tables in `tests/Shared/ScfdTestMigrations.cs` and its line in the table above.

## A store of an earlier release

This set shares no file with the one before it, so nothing upgrades. `Store/StoreMigrationRunnerService` sees such a store by
its journal (`001-baseline`), or by tables that stand without one, and makes every migrate verb and host start refuse it
before a write. [Start a new store](../../../../../deployment/deployment.md#start-a-new-store) has the way over, with or without the rows.
