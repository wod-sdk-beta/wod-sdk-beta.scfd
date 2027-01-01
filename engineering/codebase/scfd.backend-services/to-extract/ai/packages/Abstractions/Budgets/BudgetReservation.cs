namespace WoD.Sdk.Beta.Be.Ai.Budgets;

/// <summary>Represents a call's hold on the spend limit, from before it starts until it ends.</summary>
/// <remarks>Disposing it unsettled, as after a failure or a cancellation, gives the whole hold back.</remarks>
/// <param name="expectedMicroUsd">The cost held, in micro-USD.</param>
/// <param name="ended">Takes the call's cost once, when the hold ends; none when nothing is held.</param>
public sealed class BudgetReservation(long expectedMicroUsd, Action<long>? ended) : IDisposable
{
    private Action<long>? _ended = ended;

    /// <summary>Gets the cost held in micro-USD; 0 when the guard has nothing to expect it from.</summary>
    public long ExpectedMicroUsd { get; } = expectedMicroUsd;

    /// <summary>Ends the hold and counts what the call cost; a second end does nothing.</summary>
    /// <param name="costMicroUsd">The cost of every attempt in micro-USD; 0 for a stored answer.</param>
    public void Settle(long costMicroUsd)
    {
        Interlocked.Exchange(ref _ended, null)?.Invoke(costMicroUsd);
    }

    /// <inheritdoc />
    /// <remarks>Ends the hold without a cost, unless it was settled.</remarks>
    public void Dispose()
    {
        Settle(0);
    }
}
