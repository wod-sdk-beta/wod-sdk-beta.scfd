namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Budget;

/// <summary>Holds the settings for the AI spend guard.</summary>
/// <remarks>The guard compares the inference log with <see cref="LimitUsd"/>; it is off without one.</remarks>
public sealed class ProcessingBudgetOptions
{
    /// <summary>Gets or sets the hard cap for the window in USD; none turns the guard off.</summary>
    public decimal? LimitUsd { get; set; }

    /// <summary>Gets or sets the share of the hard cap at which the soft limit applies.</summary>
    public decimal SoftShare { get; set; } = 0.8m;

    /// <summary>Gets or sets the day of the month on which the monthly window starts at 00:00 UTC.</summary>
    public int CycleStartDay { get; set; } = 1;

    /// <summary>Gets or sets when a one-off window starts; it never resets. None keeps the monthly window.</summary>
    public DateTimeOffset? SinceUtc { get; set; }

    /// <summary>Gets or sets how long a reading is reused, so polling never sums the log per claim.</summary>
    public TimeSpan RefreshInterval { get; set; } = TimeSpan.FromMinutes(1);
}
