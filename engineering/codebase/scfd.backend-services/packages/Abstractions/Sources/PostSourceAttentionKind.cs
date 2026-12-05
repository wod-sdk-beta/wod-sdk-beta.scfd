namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Refers to what on a source needs the operator, as the source summary reports it.</summary>
public enum PostSourceAttentionKind
{
    /// <summary>A stage's last run failed (danger); a cancelled or interrupted run raises none.</summary>
    StageFailed,

    /// <summary>A Post FollowUp Capture stage has discovered items waiting and its last run did not complete (warning).</summary>
    Backlog,

    /// <summary>The source's host failed in a row: a warning from one failure, danger from three.</summary>
    ConsecutiveFailures,

    /// <summary>The source's host is paused (warning).</summary>
    HostPaused,

    /// <summary>The host refused or challenged a run after the source's last successful Post FollowUp Capture (danger).</summary>
    Refusal,

    /// <summary>Runs of the last seven days need attention (warning).</summary>
    RunsNeedAttention,
}
