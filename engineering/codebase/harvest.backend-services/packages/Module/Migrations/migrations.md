# Migrations/

The module's schema: the embedded migration set `harvest`, one `NNN-name/{Apply,Rollback}.sql` pair per change, applied
in order by the be sdk's bespoke migrator when a host boots (`MigrateHarvestOnStartupAsync`). Never edit an applied
pair; a change takes the next free number. Source readers add no schema.

- A file runs in one transaction unless headed `-- @no-transaction`, which `CREATE INDEX CONCURRENTLY` needs. Either
  way every statement can run again, so a rerun after an interrupted run finishes the rest.
- `Harvest.Tests.Migrations` applies the set to a fresh database, checks it is idempotent, rolls it back and applies it
  again, checks the shapes the lanes rely on, and runs the be sdk lint on every file after 010. The lint wants a file
  to expand only, unless the file says why (`-- lint-allow: <rule> <reason>`), and lock-safe changes on existing tables.
- The EF context (`Persistence/HarvestDbContext`) maps over the SQL in the same schema and never creates it.

## Schema

- SCFD's tables live in the Postgres schema `scfd` under plain names: `scfd.subscriptions`, `scfd.posts`, and
  `scfd.captures` with its partitions (`scfd.captures_default`, `scfd.captures_y2026m11`). The identity sequences and the
  functions moved too (`scfd.ensure_capture_partitions`, `scfd.search_terms`). Code and SQL name every object
  schema-qualified and never rely on `search_path`. Decided 2026-11-28; migration `032-scfd-schema` made the move.
- Why: SCFD can be embedded in a product's own database (Form 1), and REMI shares SCFD's Postgres. `harvest_` is the
  package's old code name and only told SCFD's tables apart inside `public`; a schema keeps SCFD apart in a shared
  database.
- Constraint and index names keep the old prefix: `pk_harvest_*`, `ix_harvest_*`, `ux_harvest_*`, `ck_harvest_*`,
  `fk_harvest_*`, and Postgres's own `harvest_*_pkey`. They moved with their tables, and 032 renames none of them.
- The migrator's history stays in `public.harvest_migration_history` and `public.harvest_migration_history_events`. The
  migrator reads that history before it runs 032, so moving it would lose the record of what was applied.
- A new table is created as `scfd.<plain name>`. The unified listings table will be `scfd.residential`; it does not
  exist yet.
- No plain name is a Postgres reserved word, so every object kept its old name minus `harvest_`.
