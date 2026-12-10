namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Budget;

/// <summary>Reads how much of the AI spend limit the host has used in the current window.</summary>
/// <remarks>Hosts sharing a provider key count only their own log; set limits that add up to the credit.</remarks>
public interface IProcessingBudget
{
    /// <summary>Reads the current window's spend, reusing a recent reading.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The reading; never a failure, even when the log cannot be read.</returns>
    Task<BudgetReading> ReadAsync(CancellationToken cancellationToken = default);
}
