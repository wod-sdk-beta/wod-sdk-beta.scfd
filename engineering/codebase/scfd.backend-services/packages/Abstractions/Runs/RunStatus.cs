namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Refers to where a run stands; only a <see cref="Completed"/> enumeration may infer absence.</summary>
public enum RunStatus
{
    /// <summary>Waiting to start.</summary>
    Queued,

    /// <summary>Its work items are being claimed.</summary>
    Running,

    /// <summary>The source ran out of reachable results.</summary>
    Completed,

    /// <summary>A limit, a block or failures ended it early.</summary>
    Partial,

    /// <summary>It failed without a result: a run that captures saved no item, any other finished none.</summary>
    Failed,

    /// <summary>A person cancelled it.</summary>
    Cancelled,

    /// <summary>Its lease lapsed with no planner left.</summary>
    Interrupted,

    /// <summary>Waiting on a budget, a person or a permission; not terminal.</summary>
    Paused,
}
