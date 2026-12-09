# Catalog/

The instance's source catalog: which registered sources (the Ocharo registry's publishers, the marketplace sites) this
instance turns on (`engineering/development/source-catalog.md`). The image ships every entry; the instance's database
records the choice, and an off source never schedules, captures, is processed by a model or delivers. Nothing is deleted.

| Implements (Abstractions) | Over |
|---|---|
| `Sources.IPostSourceCatalog` (declared by `sources/Module`) · `IPostSourceCatalogRecords` → `PostgresPostSourceCatalogRepository` · `CatalogPostSourceModel` | `scfd.catalog_sources`, `scfd.post_sources.catalog_key` (migration `019-source-catalog`) |

- Table: `scfd.catalog_sources` (`key` pk, `is_turned_on`, `updated_at`, `updated_by`), one record per entry the instance decided
  on. No record and no stamped source is `new`; a stamped source with no record reads `on`.
- Gate fragment: `CatalogGate.PostSourceOff` (alias `s`) / `Off(alias)` is `EXISTS(… is_turned_on = false for the source's
  catalog_key)`; every gate reads it when it acts: `ScfdEngine` (candidates, claim), `RunPlanner.QueueAsync` and the resume in
  `ModuleRunBroker` (`source-turned-off`), `SaveCaptureAsync`, `PostgresPostTagsRepository.AutoSql`/`ModeSql`, `DeliveryEventWriter.AppendOneAsync`
  (`PostOff`: every link an off source) and the section reconcile. `PostSourceModel.IsTurnedOn` carries it; the overview omits off sources.
- `PostSourceCatalogBroker` lists entries with their record and stamped sources, and switches one: on sets a `new` entry up first
  (schedules and model processing off; a failure is a `Conflict` and the record stays), off writes the record. A switch takes the
  scheduler lock the master pause takes.
- Boot: `ReconcileScfdPostSourceCatalogAsync` stamps the sources each catalog finds, writes `off` / `unregistered` for a stamped key
  that no catalog offers any more (a source no longer registered) and `on` / `existing` for the other stamped keys with no record;
  an existing record never changes, and a rerun changes nothing. An unregistered source is off by the gate above: it never
  schedules, captures or delivers, and nothing is deleted.
