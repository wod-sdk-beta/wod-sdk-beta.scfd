using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;

/// <summary>Maps a row of <c>scfd.pipelines</c>.</summary>
internal sealed class PipelineEntity
{
    public const string TableName = "pipelines";

    public required Guid Id { get; set; }


    public required Guid ContentSourceId { get; set; }

    public required string ScopeKey { get; set; }

    /// <summary>Gets or sets the jsonb scope as declared.</summary>
    public required string Scope { get; set; }

    public string? Name { get; set; }

    /// <summary>Gets or sets the key of the plan target the pipeline collects; null for one no plan declared.</summary>
    public string? TargetKey { get; set; }

    /// <summary>Gets or sets the jsonb plan target as last applied; a stored value that differs is the operator's.</summary>
    public string? Plan { get; set; }

    public required PipelineStatus Status { get; set; }

    public PipelinePauseReasonType? PauseReasonType { get; set; }

    public required DateTimeOffset StateSince { get; set; }

    public required bool IsPinned { get; set; }

    public required AiModeType AiModeType { get; set; }

    /// <summary>Gets or sets the jsonb per-run limits.</summary>
    public required string Limits { get; set; }

    /// <summary>Gets or sets the jsonb step overrides, by step key.</summary>
    public required string StepOverrides { get; set; }

    public string? CreatedBy { get; set; }

    public required DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets the pipeline's failed-run threshold; null uses the host's, 0 never turns it off.</summary>
    public int? AutoOffAfter { get; set; }

    /// <summary>Gets or sets when the failure count starts: runs queued before it never count.</summary>
    public DateTimeOffset? FailuresSince { get; set; }

    /// <summary>Gets or sets when the collecting schedules were last turned off automatically.</summary>
    public DateTimeOffset? AutoOffAt { get; set; }

    /// <summary>Gets or sets the run that reached the count.</summary>
    public Guid? AutoOffRunId { get; set; }

    /// <summary>Gets or sets the failed runs in a row the turn-off took.</summary>
    public int? AutoOffFailures { get; set; }

    /// <summary>Gets or sets the fetch outcome, else the status, of the run that reached the count.</summary>
    public string? AutoOffReason { get; set; }
}
