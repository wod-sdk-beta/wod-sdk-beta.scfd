namespace Scfd.Tests.Integration.Budget;

/// <summary>A spend guard near its limit: each reservation waits, as for the calls in flight, before it is given.</summary>
internal sealed class WaitingBudget : IProcessingBudget
{
    /// <summary>Gets or sets what happens while a call waits for its reservation.</summary>
    internal Func<Task> Wait { get; set; } = () => Task.CompletedTask;

    public Task<BudgetReading> ReadAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new BudgetReading
        {
            Status = BudgetStatus.Open, WindowStartUtc = DateTimeOffset.UnixEpoch, SpentMicroUsd = 0, ReadAtUtc = DateTimeOffset.UnixEpoch,
        });
    }

    public async Task<BudgetReservation?> ReserveAsync(string useCase, CancellationToken cancellationToken = default)
    {
        await Wait();

        return new BudgetReservation(0, ended: null);
    }
}
