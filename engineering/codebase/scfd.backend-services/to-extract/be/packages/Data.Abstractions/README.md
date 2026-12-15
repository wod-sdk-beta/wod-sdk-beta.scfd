# Range upsert contracts

`WoD.Sdk.Beta.Be.Data.Abstractions.ToExtract` stages the [range upsert design](../../../../../../planning/version-track/v0.4/upsert-range.md).
This draft defines the repository API. Existing repositories keep their current write paths.

## Results

Both methods on `IUpsertRangeRepository<TEntity, TId>` take the same ordered inputs and per-call options.
`UpsertRangeAsync` returns the stored entity. `UpsertRangeReturningIdsAsync` returns its stored ID.
Each successful item carries `Inserted`, `Updated` or `Unchanged`. A key match can return a different ID
from the proposed insert ID. An unchanged row keeps its audit timestamps.

- A completed range returns one result per original input, in order. Completion can include rejected items.
- An atomic failure returns a nonempty list of all known failures. Preserve earlier validation errors
  and discard provisional successes. A caller-owned transaction determines the final commit.
- `InputIndex` starts at zero and survives filtering and grouping. Validation always identifies an input.
  A write failure uses a null index when the store cannot identify one item. Preserve the original error.
- Check option support before reading inputs. Validation and writing default to `Atomic` independently.
  Validate all inputs and reject every member of a repeated key group before writing. With `PerItem`
  validation, only valid items reach the write stage. An empty set of valid inputs issues no writes.
  SCFD also rejects every occurrence of a repeated nonempty candidate ID, even across distinct keys.

## Extraction

Move the data contracts into Core's `src/Data/Abstractions/` and `RangeProcessingMethod` into
`src/Abstractions/Foundation/Ranges/`. The draft references the published data contracts for
`IEntityWithId<TId>` and the staged kernel for the processing enum. Keep provider implementations separate.
Migrate Core's single-row outcome and its consumers together when extracting the shared types.
