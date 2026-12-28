namespace WoD.Sdk.Beta.Be.Ai.Budgets;

/// <summary>Says how a pass that calls a model behaves at the current spend.</summary>
public enum BudgetStatus
{
    /// <summary>No limit is set, or the host composes no inference log: nothing changes.</summary>
    Off,

    /// <summary>The spend is under the soft threshold: every pass runs as configured.</summary>
    Open,

    /// <summary>The spend reached the soft threshold: a call tries only the last (cheapest) configured route.</summary>
    Soft,

    /// <summary>The spend reached the limit: no call may start.</summary>
    Hard,
}

/// <summary>Represents one reading of the AI spend against its limit in the current window.</summary>
/// <remarks>Amounts are micro-USD, with the same figures in USD (four places) beside them for people.</remarks>
public sealed record BudgetReading
{
    /// <summary>Gets what the passes do at this spend.</summary>
    public required BudgetStatus Status { get; init; }

    /// <summary>Gets when the window started (UTC).</summary>
    public required DateTimeOffset WindowStartUtc { get; init; }

    /// <summary>Gets when the monthly window ends (UTC); none for a one-off window.</summary>
    public DateTimeOffset? WindowEndUtc { get; init; }

    /// <summary>Gets the hard cap in micro-USD; none when no limit is set.</summary>
    public long? LimitMicroUsd { get; init; }

    /// <summary>Gets the soft threshold in micro-USD; none when no limit is set.</summary>
    public long? SoftMicroUsd { get; init; }

    /// <summary>Gets the cost in micro-USD of every inference in the window, evals included.</summary>
    /// <remarks>It holds the calls settled since the log was summed; <see cref="Rows"/> takes them at the next sum.</remarks>
    public required long SpentMicroUsd { get; init; }

    /// <summary>Gets the micro-USD spend the window reaches at the pace so far; none for a one-off window.</summary>
    public long? ProjectedMicroUsd { get; init; }

    /// <summary>Gets when the log was summed (UTC); a reading kept after a failed read keeps its old time.</summary>
    public required DateTimeOffset ReadAtUtc { get; init; }

    /// <summary>Gets the window's attempts made while their model had no price; none when not known.</summary>
    /// <remarks>They count as free, and a price added since does not change that.</remarks>
    public long? UnpricedCalls { get; init; }

    /// <summary>Gets whether an unreadable log with no earlier reading made the guard fail closed.</summary>
    public bool HasReadFailed { get; init; }

    /// <summary>Gets the window's attempts and cost per use case and model, in key order.</summary>
    public IReadOnlyList<BudgetUsageModel> Rows { get; init; } = [];

    /// <summary>Gets <see cref="SpentMicroUsd"/> in USD, four places.</summary>
    public decimal SpentUsd => Usd(SpentMicroUsd);

    /// <summary>Gets <see cref="LimitMicroUsd"/> in USD, four places.</summary>
    public decimal? LimitUsd => LimitMicroUsd is { } micro ? Usd(micro) : null;

    /// <summary>Gets <see cref="SoftMicroUsd"/> in USD, four places.</summary>
    public decimal? SoftUsd => SoftMicroUsd is { } micro ? Usd(micro) : null;

    /// <summary>Gets <see cref="ProjectedMicroUsd"/> in USD, four places.</summary>
    public decimal? ProjectedUsd => ProjectedMicroUsd is { } micro ? Usd(micro) : null;

    /// <summary>Picks the routes a call may try: all until the soft threshold, then only the last.</summary>
    /// <param name="models">The configured routes, each <c>{provider}/{model}</c>, in order.</param>
    /// <returns>The routes for the runner; <paramref name="models"/> itself with one route or when not soft.</returns>
    public IReadOnlyList<string> Routes(IReadOnlyList<string> models)
    {
        ArgumentNullException.ThrowIfNull(models);

        return Status == BudgetStatus.Soft && models.Count > 1 ? [models[^1]] : models;
    }

    private static decimal Usd(long microUsd)
    {
        long units = (long)Math.Round(Math.Abs(microUsd) / 100m, MidpointRounding.AwayFromZero);
        return new decimal((int)units, (int)(units >> 32), 0, microUsd < 0, 4);
    }
}

/// <summary>Represents the attempts and cost of one use case on one model in the window.</summary>
public sealed record BudgetUsageModel
{
    /// <summary>Gets the use case key.</summary>
    public required string UseCase { get; init; }

    /// <summary>Gets the route, <c>{provider}/{model}</c>.</summary>
    public required string Model { get; init; }

    /// <summary>Gets the attempts, failed ones included.</summary>
    public long Attempts { get; init; }

    /// <summary>Gets the cost in micro-USD.</summary>
    public long CostMicroUsd { get; init; }
}
