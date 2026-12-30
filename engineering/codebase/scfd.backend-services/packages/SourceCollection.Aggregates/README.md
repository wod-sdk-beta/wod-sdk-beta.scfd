# WoD.Sdk.Beta.Be.Scfd.SourceCollection.Aggregates

SCFD's internal entities, repository interfaces and row validators for source collection.
The module supplies the PostgreSQL repositories, EF mappings and startup sync.

| Area | Stored identity |
|---|---|
| Content publisher | Organization key |
| Publisher's text | Publisher and language |
| Content source | Source key under a fixed publisher, platform and address |
| Source settings | One settings row per source ID when configured |
| Source category | External member within a source |

The source and settings entities expose both ends of their relationship. Each category uses its source's
external enum and retains its identity when its route changes.

The row validators share the [SDK key rule](../../to-extract/be/packages/Core/Foundation/Validation/Formats/KeyValidationExtensions.cs).
Staged Core supplies the [range validator](../../to-extract/be/packages/Core/Data/Ranges/UpsertRangeValidator.cs).

The publisher, source and category repositories extend the staged
[range upsert contract](../../to-extract/be/packages/Data.Abstractions/Repositories/IUpsertRangeRepository.cs) and return stored IDs.
Besides the source contract, this project references only the core package, staged Core and the staged data contracts.

Consumers read the public models from `WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions`.
The aggregate types remain internal to SCFD and its test suites.
