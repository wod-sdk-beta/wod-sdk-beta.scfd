# WoD.Sdk.Beta.Be.Eca.Persistence

The EF repositories of the ECA aggregates (content publishers, content sources, content source categories) over the
consumer's own `DbContext`.

## Composition

Call `modelBuilder.ApplyEcaConfigurations(mapCategories)` in `OnModelCreating`. A host with no category type
passes `false`. Otherwise the host maps each closed `ContentSourceCategoryEntity<TExternal>` with its source key
as the discriminator. `AddEcaPersistence<TContext>()` registers the three repositories and their validators.
Earlier repository registrations take precedence.

The category repository filters reads, counts and existence checks to the mapped source keys. A host with
no category mappings gets empty reads. Writes for an unmapped source fail validation before reaching EF.

## Writes

- Repositories return detached rows. Create with foreign keys. Save related rows through their own repositories.
- `EfContentRepository<TEntity>` validates the batch and checks every identity before changing a row.
  Each repository copies its allowed fields to the stored rows. A settings update leaves its loaded source alone.
- A failed validation returns `ValidationError`. Repeated row IDs, unknown update IDs and identity changes
  fail the entire batch. A retry reads fresh values even after the caller rolls back an earlier save.
- Writes save immediately. A caller changing several aggregates opens a transaction and owns the commit.
  Finish unrelated pending changes before calling a repository.
- The store enforces unique members and unique routes per source. SCFD migration 091 checks routes at commit,
  allowing members to exchange routes or release a route to a new member in one transaction. A duplicate
  final route fails the commit. The external member constraint remains immediate.

The shared `ContentRepositoryConformance` checks in SCFD's integration tests exercise all three repositories
against PostgreSQL. Provider-specific tests cover host composition, rollback, swaps and settings ownership.
