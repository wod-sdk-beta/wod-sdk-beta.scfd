namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Refers to a pipeline's lifecycle.</summary>
public enum PipelineStatus
{
    /// <summary>Suggested, not yet approved or declared.</summary>
    Proposed,

    /// <summary>Scheduled and running.</summary>
    Active,

    /// <summary>Stopped for a reason in <see cref="PipelinePauseReasonType"/>.</summary>
    Paused,

    /// <summary>Closed; its posts follow their retention.</summary>
    Archived,
}
