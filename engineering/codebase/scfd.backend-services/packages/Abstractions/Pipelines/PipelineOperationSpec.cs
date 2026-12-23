namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents the cadence of one work kind on a pipeline target.</summary>
public sealed record PipelineOperationSpec
{
    /// <summary>Gets the work kind, one that collects.</summary>
    public required WorkType Type { get; init; }

    /// <summary>Gets how the operation decides when its work is due; an adaptive cadence is not supported.</summary>
    public required ScheduleModeType ModeType { get; init; }

    /// <summary>Gets the fixed interval.</summary>
    public TimeSpan? Every { get; init; }

    /// <summary>Gets the cron expression.</summary>
    public string? Cron { get; init; }

    /// <summary>Gets the time zone of the cron expression.</summary>
    public string TimeZone { get; init; } = PipelineConstants.DefaultTimeZone;
}
