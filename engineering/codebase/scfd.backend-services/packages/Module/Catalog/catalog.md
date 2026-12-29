# Catalog/

The instance's source catalog: which registered sources (the Ocharo registry's publishers, the marketplace sites) this
instance turns on (`engineering/development/source-catalog.md`). The image ships every entry; the instance's database
records the choice, and an off source never schedules, captures, is processed by a model or delivers. Nothing is deleted.

| Implements (Abstractions) | Over |
|---|---|
| `Sources.IContentSourceCatalog` (implemented by `sources/Module`) · `IContentSourceCatalogRecords` → `PostgresContentSourceCatalogRepository` · `CatalogContentSourceModel` | `scfd.catalog_sources`, `scfd.content_source_settings.catalog_key` (migration `003-content-sources`) |

- Table: `scfd.catalog_sources` (`key` pk, `is_turned_on`, `updated_at`, `updated_by`), one record per entry the instance decided
  on. No record and no stamped source is `new`; a stamped source with no record reads `on`. For the gate a source with no `catalog_key`, or an entry with no record, is on.
  `updated_by` is an Identity subject, `operator-key`, `setup`, `existing` or `unregistered`.
- Gate fragment: `CatalogGate.ContentSourceOff` (alias `s`) / `Off(alias)` is `EXISTS(… is_turned_on = false for the source's
  catalog_key)`; every gate reads it when it acts: `ScfdEngine` (candidates, claim), `RunScheduler`, `RunPlanner.QueueAsync`
  and the resume in `ModuleRunBroker` (`source-turned-off`), `SaveCaptureAsync`, `PostgresPostTagsRepository.AutoSql`/`ModeSql`,
  `PostgresSubscriptionRepository.AppendEventAsync` (`PostOff`: every link an off source), the delivery backfill, post search, the
  image queue (`PostgresContentSourceAssetRepository`) and the section reconcile. `ContentSourceModel.IsTurnedOn` carries it; the overview omits off sources.
- `ContentSourceCatalogBroker` lists entries (every registered `IContentSourceCatalog`'s, merged with the records and stamped sources;
  none registered, the list is empty) and switches one. An entry is `new` with no record and no source set up, `on` with a
  record that is on or with no record and a source set up, `off` with a record that is off.
- Switching: on sets a `new` entry, or an `off` one that never set anything up, up first through its catalog (schedules and
  model processing off; a failure is a `Conflict` and the record stays); an `off` entry that has sources sets nothing up and
  resumes as it was. Off writes the record and nothing else (a `new` entry gets an off record, nothing is set up). A write that
  keeps the value keeps its time and author. A switch takes the scheduler lock.
- Boot: `ReconcileScfdContentSourceCatalogAsync` takes the sources the host's sync accepted and does nothing for none. It stamps
  the accepted sources each catalog finds, writes `off` / `unregistered` for an accepted source's stamped key that no catalog
  offers and `on` / `existing` for its other stamped keys with no record; a key only an absent source carries gets no record,
  an existing record never changes, and a rerun changes nothing. The `unregistered` pass runs first, so the `existing` pass
  finds its record. An unregistered source is off by the gate above: it never schedules, captures or delivers, and nothing is deleted.
