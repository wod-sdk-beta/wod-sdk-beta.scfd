namespace WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Refers to why a pipeline is paused.</summary>
public enum PipelinePauseReasonType
{
    /// <summary>An operator paused it.</summary>
    Operator,

    /// <summary>A hard budget cap stopped it.</summary>
    BudgetHard,

    /// <summary>The source's permission no longer allows it.</summary>
    Permission,

    /// <summary>Its last channel subscriber left and it is not pinned.</summary>
    Idle,
}
