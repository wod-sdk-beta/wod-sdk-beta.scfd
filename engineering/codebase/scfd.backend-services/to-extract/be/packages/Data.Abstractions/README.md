# Range upsert contracts

`WoD.Sdk.Beta.Be.Data.Abstractions.ToExtract` stages the
[range upsert design](../../../../../../planning/version-track/v0.4/upsert-range.md).
This draft defines the repository API. Existing repositories keep their current write paths.

## Results

`IUpsertRangeRepository<TEntity, TStored>` exposes one `UpsertRangeAsync` method. Each repository selects
the stored value in its contract. Use `TEntity` for the stored entity or its identifier type for the stored ID.
SCFD's planned publisher, source and category repositories use only `Guid` for `TStored`.

Each successful item carries the stored value and `Inserted`, `Updated` or `Unchanged`. A key match can
return a different ID from the proposed insert ID. An unchanged row keeps its audit timestamps.

- A completed range returns one result per original input, in order. Completion can include rejected items.
  Each rejection is an `IndexedRangeWriteFailureModel`. Its zero-based `InputIndex` matches the item's
  original position even after filtering or grouping.
- An atomic failure returns a nonempty list of all known failures. Preserve earlier validation errors
  and discard provisional successes. A caller-owned transaction determines the final commit.
  This list can mix indexed failures with a `RangeWriteFailureModel` for a write that cannot be attributed
  to one input. Only the indexed subtype carries `InputIndex`. Both preserve the original `AppError`.
- Use `Validation(inputIndex, error)` for validation, `Write(error, inputIndex)` for an identified item
  and `Write(error)` for an unattributed write failure.
- Check option support before reading inputs. Validation and writing default to `Atomic` independently.
  Validate all inputs and reject every member of a repeated key group before writing. With `PerItem`
  validation, only valid items reach the write stage. An empty set of valid inputs issues no writes.
  SCFD also rejects every occurrence of a repeated nonempty candidate ID, even across distinct keys.

## Extraction

Move the data contracts into Core's `src/Data/Abstractions/` and `RangeProcessingMethod` into
`src/Abstractions/Foundation/Ranges/`. The draft references the published data contracts for
`IEntity` and the staged kernel for the processing enum. Keep provider implementations separate.
Migrate Core's single-row outcome and its consumers together when extracting the shared types.
