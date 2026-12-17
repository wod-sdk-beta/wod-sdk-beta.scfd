using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;

using WrittenRange = Result<IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
    IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>Reads what a repository's range upsert answered for the sync, one outcome per input.</summary>
internal static class ContentRangeOutcomes
{
    /// <summary>Reads the outcomes of an atomic range, in input order.</summary>
    /// <param name="written">The repository's answer.</param>
    /// <param name="inputCount">The number of inputs the range held.</param>
    /// <returns>The outcome of each input, or every failure of the range.</returns>
    /// <exception cref="InvalidOperationException">The answer holds no slot or a wrong slot count for an input.</exception>
    public static Result<IReadOnlyList<UpsertOutcomeModel<Guid>>, IReadOnlyList<RangeWriteFailureModel>> Read(
        WrittenRange written,
        int inputCount)
    {
        ArgumentNullException.ThrowIfNull(written);

        if (written is WrittenRange.Failure { Error: var failures })
            return Result<IReadOnlyList<UpsertOutcomeModel<Guid>>, IReadOnlyList<RangeWriteFailureModel>>.Fail(failures);

        var slots = ((WrittenRange.Success)written).Value;
        if (slots.Count != inputCount)
            throw new InvalidOperationException("The range answered with a slot count that differs from its input count.");

        // An atomic range completes without a failed slot; a failed one still fails the whole range.
        IReadOnlyList<RangeWriteFailureModel> failed =
            [.. slots.OfType<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>.Failure>().Select(slot => slot.Error)];
        if (failed.Count > 0)
            return Result<IReadOnlyList<UpsertOutcomeModel<Guid>>, IReadOnlyList<RangeWriteFailureModel>>.Fail(failed);

        IReadOnlyList<UpsertOutcomeModel<Guid>> outcomes =
            [.. slots.Cast<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>.Success>().Select(slot => slot.Value)];
        return Result<IReadOnlyList<UpsertOutcomeModel<Guid>>, IReadOnlyList<RangeWriteFailureModel>>.Ok(outcomes);
    }

    /// <summary>Finds the input of the first failure that names one.</summary>
    /// <typeparam name="TEntity">The range's entity.</typeparam>
    /// <param name="failures">The range's failures.</param>
    /// <param name="inputs">The range's inputs in order.</param>
    /// <returns>The input at the first indexed failure; none when no failure names an input.</returns>
    public static TEntity? FirstFailed<TEntity>(IReadOnlyList<RangeWriteFailureModel> failures, IReadOnlyList<TEntity> inputs)
        where TEntity : class =>
        failures.OfType<IndexedRangeWriteFailureModel>().FirstOrDefault() is { InputIndex: var index } && index < inputs.Count
            ? inputs[index]
            : null;
}
