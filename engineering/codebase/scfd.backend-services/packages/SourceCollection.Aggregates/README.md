# WoD.Sdk.Beta.Be.Scfd.SourceCollection.Aggregates

SCFD's internal entities, repository interfaces and row validators for source collection.
The module supplies the PostgreSQL repositories, EF mappings and startup sync.

| Area | Stored identity |
|---|---|
| Content publisher | Organization key |
| Content source | Source key under a fixed publisher, platform and address |
| Source settings | One settings row per source ID when configured |
| Source category | External member within a source |

The source and settings entities expose both ends of their relationship. Each category uses its source's
external enum and retains its identity when its route changes.

The draft [collection validator](Validators/ContentUpsertRangeValidator.cs) runs the row validators and
rejects every occurrence of a repeated candidate ID or conflict key across the full input. Category keys
combine the source key with the stored snake_case member. The validator retains the original indices and all
field errors. Publisher name ownership and immutable identity checks need database state and run separately.
The live repositories still use their existing write methods.

Consumers read the public models from `WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions`.
The aggregate types remain internal to SCFD and its test suites.
