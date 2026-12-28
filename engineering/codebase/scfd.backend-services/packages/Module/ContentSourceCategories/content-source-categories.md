# Content source categories

A [content package](../ContentPackages/content-packages.md) binds a source key to its external category enum and names
that enum's category set.
Each member produces a `ContentSourceCategoryEntity<TExternal>` in `scfd.content_source_categories`.
The row references its source by ID and key. `external_key` stores the member name in snake_case.
The source and member identify the row. Its route can change without changing the row ID.
Retired members keep their rows. Internal mappings stay in the declarations.

The [startup sync](../ContentPackages/content-packages.md) proposes a row for every member of every bound enum under
the accepted source's stored id. A member its declaration gives no route gets a row without one, so the route it held
is free for another member; a retired member without a route is left out, and its stored row keeps the route. `SyncAsync`
upserts the range once and counts `Inserted` as added and `Updated` as a changed route or a newly recorded set key. A binding whose source the source range did
not accept fails the sync at the `Categories` stage. The sync deletes no row.

## Category set

Every row stores the binding's `CategorySetKey` in `category_set_key`. The key names what the source's member names
mean, and it outlives a rename of the enum. A write is refused with `CategorySetChanged`, before any row is written, when
the source's rows hold another key; the sync then fails at the `Categories` stage and the host does not start. Rows stored
before `112` hold none and take the declared key at their next sync.

[PostgresContentSourceCategoryRepository](Repositories/PostgresContentSourceCategoryRepository.cs) limits reads,
counts and existence checks to the sources the [EF model](../Persistence/persistence.md) maps. With no bindings,
reads are empty. A write for an unmapped source or a mismatched enum fails validation.

Migration 091 keeps member uniqueness immediate and defers route uniqueness per source until commit. This lets
`UpsertRangeAsync` swap two routes or release one to a new member within a transaction.
A duplicate final route fails the commit. The sync catches the server's rejection of
`ux_content_source_categories_source_route` at its own commit and reports it at the `Commit` stage.
