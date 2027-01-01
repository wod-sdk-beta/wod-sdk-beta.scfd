using System.Data.Common;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;

namespace WoD.Sdk.Beta.Be.Data.Postgres.Repositories;

/// <summary>Reads the results of a range's upsert and readback commands.</summary>
/// <typeparam name="TEntity">The range's entity.</typeparam>
/// <typeparam name="TKey">The entity's unique key.</typeparam>
/// <param name="rows">The eligible rows in order.</param>
/// <param name="inputIndices">Each eligible row's position in the original range.</param>
internal sealed class UpsertRangeResultReader<TEntity, TKey>(
    IReadOnlyList<TEntity> rows,
    IReadOnlyList<int> inputIndices)
    where TEntity : class, IHasKey<TKey>
    where TKey : notnull
{
    /// <summary>Reads both results and pairs every written row with its input.</summary>
    /// <param name="reader">The reader, on the upsert's result with the readback's result next.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>One outcome per input, or the failures of a range the readback does not confirm.</returns>
    public async Task<WrittenRangeModel> ReadAsync(DbDataReader reader, CancellationToken cancellationToken)
    {
        // Paired by the stored id: an update keeps it, so it can differ from the proposed one.
        Dictionary<Guid, UpsertActionType> actions = [];
        var isConfirmed = true;
        while (await reader.ReadAsync(cancellationToken))
        {
            var action = reader.GetBoolean(1) ? UpsertActionType.Inserted : UpsertActionType.Updated;
            isConfirmed &= actions.TryAdd(reader.GetGuid(0), action);
        }

        await reader.NextResultAsync(cancellationToken);
        List<(int InputIndex, UpsertOutcomeModel<Guid> Outcome)> outcomes = new(rows.Count);
        List<RangeWriteFailureModel> failures = [];
        var position = 0;
        for (; await reader.ReadAsync(cancellationToken); position++)
        {
            if (position == rows.Count || reader.GetInt64(0) != position)
            {
                isConfirmed = false;
                break;
            }

            var isStored = !await reader.IsDBNullAsync(1, cancellationToken);
            var storedId = isStored ? reader.GetGuid(1) : Guid.Empty;
            var isWritten = actions.Remove(storedId, out var action);
            if (!isStored || !reader.GetBoolean(2))
            {
                var error = UpsertRangeErrors.StoredRowDiffers(typeof(TEntity).Name, rows[position].Key);
                failures.Add(RangeWriteFailureModel.Write(error, inputIndices[position]));
                continue;
            }

            outcomes.Add((inputIndices[position], new UpsertOutcomeModel<Guid>
            {
                ActionType = isWritten ? action : UpsertActionType.Unchanged,
                StoredValue = storedId,
            }));
        }

        // Every written row belongs to one input, and every input has one row in the readback.
        if (!isConfirmed || position != rows.Count || actions.Count > 0)
            failures.Add(RangeWriteFailureModel.Write(UpsertRangeErrors.UnexpectedRows(typeof(TEntity).Name)));

        return new WrittenRangeModel { Outcomes = outcomes, Failures = failures };
    }
}
