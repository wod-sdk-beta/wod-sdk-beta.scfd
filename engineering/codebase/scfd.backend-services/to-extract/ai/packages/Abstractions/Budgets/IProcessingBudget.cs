namespace WoD.Sdk.Beta.Be.Ai.Budgets;

/// <summary>Reads how much of the AI spend limit the host has used in the current window, and holds calls to it.</summary>
/// <remarks>Hosts sharing a provider key count only their own log; set limits that add up to the credit.</remarks>
public interface IProcessingBudget
{
    /// <summary>Reads the current window's spend, reusing a recent reading.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The reading; never a failure, even when the log cannot be read.</returns>
    Task<BudgetReading> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>Holds a call's expected cost against the limit, waiting while the calls in flight fill what is left.</summary>
    /// <remarks>By default holds nothing and only refuses at the hard limit.</remarks>
    /// <param name="useCase">The use case the call runs.</param>
    /// <param name="cancellationToken">The token that cancels the wait.</param>
    /// <returns>The reservation to settle or dispose when the call ends; null at the hard limit.</returns>
    async Task<BudgetReservation?> ReserveAsync(string useCase, CancellationToken cancellationToken = default)
    {
        return (await ReadAsync(cancellationToken)).Status == BudgetStatus.Hard
            ? null
            : new BudgetReservation(0, ended: null);
    }
}
