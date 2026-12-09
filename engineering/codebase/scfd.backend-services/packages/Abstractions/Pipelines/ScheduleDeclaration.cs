namespace WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents the schedule specification for a pipeline work kind.</summary>
public sealed record ScheduleDeclaration
{
    /// <summary>Gets the scheduled work kind.</summary>
    public required WorkType Type { get; init; }

    /// <summary>Gets how the row decides when its work is due.</summary>
    public required ScheduleModeType ModeType { get; init; }

    /// <summary>Gets the fixed interval or the lower bound of the adaptive interval.</summary>
    public TimeSpan? Every { get; init; }

    /// <summary>Gets the upper bound of the adaptive interval.</summary>
    public TimeSpan? MaxEvery { get; init; }

    /// <summary>Gets the cron expression.</summary>
    public string? Cron { get; init; }

    /// <summary>Gets the time zone of the cron expression and daily window.</summary>
    public string TimeZone { get; init; } = PipelineConstants.DefaultTimeZone;

    /// <summary>Gets the daily window the work may run in; any time when null.</summary>
    public ScheduleWindow? Window { get; init; }

    /// <summary>Gets whether the row is live.</summary>
    public bool IsEnabled { get; init; } = true;

    /// <summary>Gets the independent settings for a discovery, Post FollowUp Capture or processing stage.</summary>
    public PipelineStageOptions? Stage { get; init; }
}
