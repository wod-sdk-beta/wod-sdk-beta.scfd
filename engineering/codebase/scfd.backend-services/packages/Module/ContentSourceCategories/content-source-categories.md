# Content source categories

A [content package](../ContentPackages/content-packages.md) binds a source key to its external category enum.
Each routed member produces a `ContentSourceCategoryEntity<TExternal>` in `scfd.content_source_categories`.
The row references its source by ID and key. `external_key` stores the member name in snake_case.
The source and member identify the row. Its route can change without changing the row ID.
Retired members keep their rows. Internal mappings stay in the declarations.

The [startup sync](../ContentPackages/content-packages.md) proposes a row for every routed member of every
bound enum, retired members included, under the accepted source's stored id. `ApplyAsync` upserts the range once and
counts `Inserted` as added and `Updated` as a route update. A binding whose source the source range did
not accept fails the sync at the `Categories` stage. The sync deletes no row.

[PostgresContentSourceCategoryRepository](Repositories/PostgresContentSourceCategoryRepository.cs) limits reads,
counts and existence checks to the sources the [EF model](../Persistence/persistence.md) maps. With no bindings,
reads are empty. A write for an unmapped source or a mismatched enum fails validation.

Migration 091 keeps member uniqueness immediate and defers route uniqueness per source until commit. This lets
`UpdateRangeAsync` and `UpsertRangeAsync` swap two routes or release one to a new member within a transaction.
A duplicate final route fails the commit. The sync catches the server's rejection of
`ux_content_source_categories_source_route` at its own commit and reports it at the `Commit` stage.
