namespace WoW.Two.Sdk.Beta.Be.Harvest.Sources;

/// <summary>Refers to what on a source needs the operator, as the source summary reports it.</summary>
public enum SourceAttentionKind
{
    /// <summary>A stage's last run failed (danger), or was cancelled or interrupted (warning).</summary>
    StageFailed,

    /// <summary>A scheduled stage's next run is due more than one interval ago (warning).</summary>
    StageOverdue,

    /// <summary>A harvest stage has discovered items waiting and its last run did not complete (warning).</summary>
    Backlog,

    /// <summary>The source's host failed in a row: a warning from one failure, danger from three.</summary>
    ConsecutiveFailures,

    /// <summary>The source's host is paused (warning).</summary>
    HostPaused,

    /// <summary>The host refused or challenged a run after the source's last successful harvest (danger).</summary>
    Refusal,

    /// <summary>Runs of the last seven days need attention (warning).</summary>
    RunsNeedAttention,
}
