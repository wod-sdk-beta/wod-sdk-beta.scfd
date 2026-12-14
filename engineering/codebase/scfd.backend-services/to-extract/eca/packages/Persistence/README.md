# WoD.Sdk.Beta.Be.Eca.Persistence

The EF repositories of the ECA aggregates (content publishers, content sources, content source categories) over the
consumer's own `DbContext`.

- `OnModelCreating` calls `modelBuilder.ApplyEcaConfigurations(mapCategories)`; a model with no category type passes
  `false`, and the consumer maps each source's closed `ContentSourceCategoryEntity<TExternal>` itself.
- `AddEcaPersistence<TContext>()` registers `IContentPublisherRepository`, `IContentSourceRepository` and
  `IContentSourceCategoryRepository` over `TContext`, with their validators; a consumer's earlier registration wins.
- Every create and update runs the entity's validator first and returns its `ValidationError` without writing; a batch
  validates every entity before it writes any. Categories are never deleted.
- Writes save at once (the sdk's eager `EfRepository`); a use-case that writes several aggregates opens its own unit.
