using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;

using RangeRead = Result<IReadOnlyList<UpsertOutcomeModel<Guid>>, IReadOnlyList<RangeWriteFailureModel>>;
using WrittenRange = Result<IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
    IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>Writes a sync's range and reads what the repository answered, one outcome per input.</summary>
internal static class ContentRangeOutcomes
{
    /// <summary>Upserts a vector's rows in one atomic range; an empty range makes no call.</summary>
    /// <typeparam name="TEntity">The range's entity.</typeparam>
    /// <param name="repository">The repository that writes the range.</param>
    /// <param name="inputs">The range's rows in order.</param>
    /// <param name="stageType">The stage a rejected range stops the sync at.</param>
    /// <param name="keysOf">Selects the keys a rejected row is reported under.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns>The stored ids and changes, or the stage's failure under the first failed input's keys.</returns>
    public static async Task<Result<ContentRangeSyncOutcome>> UpsertRangeAsync<TEntity>(
        IUpsertRangeRepository<TEntity, Guid> repository,
        IReadOnlyList<TEntity> inputs,
        ContentPackageSyncStageType stageType,
        Func<TEntity, (ContentSourceKey? Source, OrganizationKey? Publisher)> keysOf,
        CancellationToken cancellationToken = default)
        where TEntity : class, IEntity
    {
        if (inputs.Count == 0)
            return Result<ContentRangeSyncOutcome>.Ok(new());

        var read = Read(await repository.UpsertRangeAsync(inputs, UpsertRangeOptions.Default, cancellationToken), inputs.Count);
        if (read is RangeRead.Failure { Error: var failures })
        {
            var keys = FirstFailed(failures, inputs) is { } failed ? keysOf(failed) : default;

            return Result<ContentRangeSyncOutcome>.Fail(
                ContentPackageSyncErrors.RangeFailed(stageType, failures, keys.Source, keys.Publisher));
        }

        var outcomes = ((RangeRead.Success)read).Value;

        return Result<ContentRangeSyncOutcome>.Ok(new()
        {
            StoredIds = [.. outcomes.Select(outcome => outcome.StoredValue)],
            InsertedIds =
                [.. outcomes.Where(outcome => outcome.ActionType == UpsertActionType.Inserted).Select(outcome => outcome.StoredValue)],
            Updated = outcomes.Count(outcome => outcome.ActionType == UpsertActionType.Updated),
        });
    }

    /// <summary>Reads the outcomes of an atomic range, in input order.</summary>
    /// <param name="written">The repository's answer.</param>
    /// <param name="inputCount">The number of inputs the range held.</param>
    /// <returns>The outcome of each input, or every failure of the range.</returns>
    /// <exception cref="InvalidOperationException">The answer holds no slot or a wrong slot count for an input.</exception>
    public static RangeRead Read(WrittenRange written, int inputCount)
    {
        ArgumentNullException.ThrowIfNull(written);

        if (written is WrittenRange.Failure { Error: var failures })
            return RangeRead.Fail(failures);

        var slots = ((WrittenRange.Success)written).Value;
        if (slots.Count != inputCount)
            throw new InvalidOperationException("The range answered with a slot count that differs from its input count.");

        // An atomic range completes without a failed slot; a failed one still fails the whole range.
        IReadOnlyList<RangeWriteFailureModel> failed =
            [.. slots.OfType<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>.Failure>().Select(slot => slot.Error)];
        if (failed.Count > 0)
            return RangeRead.Fail(failed);

        return RangeRead.Ok(
            [.. slots.Cast<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>.Success>().Select(slot => slot.Value)]);
    }

    private static TEntity? FirstFailed<TEntity>(IReadOnlyList<RangeWriteFailureModel> failures, IReadOnlyList<TEntity> inputs)
        where TEntity : class
    {
        return failures.OfType<IndexedRangeWriteFailureModel>().FirstOrDefault() is { InputIndex: var index } && index < inputs.Count
            ? inputs[index]
            : null;
    }
}
