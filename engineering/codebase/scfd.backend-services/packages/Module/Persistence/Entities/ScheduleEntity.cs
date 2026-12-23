using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;

/// <summary>Maps a row of <c>scfd.schedules</c>.</summary>
internal sealed class ScheduleEntity
{
    public const string TableName = "schedules";

    public required Guid Id { get; set; }


    public required Guid PipelineId { get; set; }

    public required WorkType Type { get; set; }

    public required ScheduleModeType ModeType { get; set; }

    public TimeSpan? EveryInterval { get; set; }

    public TimeSpan? MaxInterval { get; set; }

    public string? Cron { get; set; }

    public required string TimeZone { get; set; }

    public TimeOnly? WindowStart { get; set; }

    public TimeOnly? WindowEnd { get; set; }

    public required bool IsEnabled { get; set; }

    /// <summary>Gets or sets when an operator turned the row off; null while it is on or when no operator did.</summary>
    public DateTimeOffset? TurnedOffAt { get; set; }

    public string? StageOptions { get; set; }

    public DateTimeOffset? NextDueAt { get; set; }

    public DateTimeOffset? LastQueuedAt { get; set; }

    public required DateTimeOffset CreatedAt { get; set; }
}
