using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Data.Ranges;

/// <summary>Creates range upsert results for the entity projection and the identifier projection.</summary>
/// <remarks>Invalid arguments throw and never become a failed result; each list must ascend by input index.</remarks>
public static class UpsertRangeResultFactory
{
    /// <summary>Creates the completed range with exactly one result per input, in input order.</summary>
    /// <typeparam name="TStored">The stored entity type or its identifier type.</typeparam>
    /// <param name="inputCount">The number of inputs in the original range.</param>
    /// <param name="outcomes">The successful inputs with their original positions, strictly ascending.</param>
    /// <param name="failures">The indexed failures of the other inputs, strictly ascending by input index.</param>
    /// <param name="options">The range's policies; an atomic stage completes with no failure of its own.</param>
    /// <returns>The completed range, a private read-only copy that is empty for an empty range.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A count, index, kind or policy is out of range or undefined.</exception>
    /// <exception cref="ArgumentNullException">A list, outcome, stored value, failure or error is null.</exception>
    /// <exception cref="ArgumentException">An index repeats or descends, a slot is missing, or a failure is atomic.</exception>
    public static Result<
        IReadOnlyList<Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>>,
        IReadOnlyList<RangeWriteFailureModel>
    > Complete<TStored>(
        int inputCount,
        IReadOnlyList<(int InputIndex, UpsertOutcomeModel<TStored> Outcome)> outcomes,
        IReadOnlyList<IndexedRangeWriteFailureModel> failures,
        UpsertRangeOptions options = default)
        where TStored : notnull
    {
        ArgumentOutOfRangeException.ThrowIfNegative(inputCount);
        ArgumentNullException.ThrowIfNull(outcomes);
        ArgumentNullException.ThrowIfNull(failures);
        CheckOptions(options);

        var previous = -1;
        foreach (var (inputIndex, outcome) in outcomes)
        {
            CheckIndex(inputIndex, inputCount, ref previous, nameof(outcomes));
            CheckOutcome(outcome, nameof(outcomes));
        }

        previous = -1;
        foreach (var failure in failures)
        {
            CheckFailure(failure, nameof(failures));
            CheckIndex(failure.InputIndex, inputCount, ref previous, nameof(failures));
        }

        if ((long)outcomes.Count + failures.Count < inputCount)
            throw new ArgumentException("Every input needs an outcome or a failure.", nameof(inputCount));

        var slots = new Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>[inputCount];
        foreach (var (inputIndex, outcome) in outcomes)
            slots[inputIndex] = Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>.Ok(outcome);

        foreach (var failure in failures)
        {
            if (slots[failure.InputIndex] is not null)
                throw new ArgumentException(
                    $"Input index {failure.InputIndex} has an outcome and a failure.", nameof(failures));

            var method = failure.Type == RangeWriteFailureType.Validation
                ? options.ValidationProcessingMethod : options.WriteProcessingMethod;
            if (method == RangeProcessingMethod.Atomic)
                throw new ArgumentException(
                    $"An atomic range cannot complete with the failure at input index {failure.InputIndex}.", nameof(failures));

            slots[failure.InputIndex] =
                Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>.Fail(failure);
        }

        return Result<IReadOnlyList<Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>>,
            IReadOnlyList<RangeWriteFailureModel>>.Ok(Array.AsReadOnly(slots));
    }

    /// <summary>Creates the failed range with its indexed failures in input order, then its range-wide failures.</summary>
    /// <typeparam name="TStored">The stored entity type or its identifier type.</typeparam>
    /// <param name="inputCount">The number of inputs in the original range.</param>
    /// <param name="failures">The nonempty causes, indexed ones strictly ascending first.</param>
    /// <returns>The failed range, a private read-only copy of the causes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A count or index is out of range, or a kind is undefined.</exception>
    /// <exception cref="ArgumentNullException">The list, a failure or an error is null.</exception>
    /// <exception cref="ArgumentException">The list is empty or its indexes are repeated or out of order.</exception>
    public static Result<
        IReadOnlyList<Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>>,
        IReadOnlyList<RangeWriteFailureModel>
    > Fail<TStored>(
        int inputCount,
        IReadOnlyList<RangeWriteFailureModel> failures)
        where TStored : notnull
    {
        ArgumentOutOfRangeException.ThrowIfNegative(inputCount);
        ArgumentNullException.ThrowIfNull(failures);

        var copy = failures.ToArray();
        if (copy.Length == 0)
            throw new ArgumentException("A failed range needs at least one failure.", nameof(failures));

        var previous = -1;
        var rangeWide = false;
        foreach (var failure in copy)
        {
            CheckFailure(failure, nameof(failures));
            if (failure is not IndexedRangeWriteFailureModel indexed)
            {
                rangeWide = true;
                continue;
            }

            if (rangeWide)
                throw new ArgumentException(
                    $"Indexed failure {indexed.InputIndex} follows a range-wide failure.", nameof(failures));

            CheckIndex(indexed.InputIndex, inputCount, ref previous, nameof(failures));
        }

        return Result<IReadOnlyList<Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>>,
            IReadOnlyList<RangeWriteFailureModel>>.Fail(Array.AsReadOnly(copy));
    }

    private static void CheckOptions(UpsertRangeOptions options)
    {
        if (!Enum.IsDefined(options.ValidationProcessingMethod) || !Enum.IsDefined(options.WriteProcessingMethod))
            throw new ArgumentOutOfRangeException(nameof(options), "The range has an undefined policy.");
    }

    private static void CheckIndex(
        int inputIndex,
        int inputCount,
        ref int previous,
        string paramName)
    {
        if ((uint)inputIndex >= (uint)inputCount)
            throw new ArgumentOutOfRangeException(
                paramName, inputIndex, $"Input index {inputIndex} is outside the {inputCount} inputs.");

        if (inputIndex <= previous)
            throw new ArgumentException($"Input index {inputIndex} repeats or does not ascend.", paramName);

        previous = inputIndex;
    }

    private static void CheckOutcome<TStored>(UpsertOutcomeModel<TStored>? outcome, string paramName)
        where TStored : notnull
    {
        ArgumentNullException.ThrowIfNull(outcome, paramName);
        if (outcome.StoredValue is null)
            throw new ArgumentNullException(paramName, "An outcome has no stored value.");

        if (!Enum.IsDefined(outcome.ActionType))
            throw new ArgumentOutOfRangeException(
                paramName, outcome.ActionType, "An outcome has an undefined action.");
    }

    private static void CheckFailure(RangeWriteFailureModel? failure, string paramName)
    {
        ArgumentNullException.ThrowIfNull(failure, paramName);
        if (failure.Error is null)
            throw new ArgumentNullException(paramName, "A failure has no error.");

        if (!Enum.IsDefined(failure.Type))
            throw new ArgumentOutOfRangeException(
                paramName, failure.Type, "A failure has an undefined type.");
    }
}
