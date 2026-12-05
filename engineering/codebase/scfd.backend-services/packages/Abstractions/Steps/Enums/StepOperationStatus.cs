namespace WoW.Two.Sdk.Beta.Be.Scfd.Steps.Enums;

/// <summary>Refers to how an operation inside a work item ended.</summary>
public enum StepOperationStatus
{
    /// <summary>Refers to an operation that finished.</summary>
    Completed,

    /// <summary>Refers to an operation that did not succeed.</summary>
    Failed,

    /// <summary>Refers to an operation that was not carried out.</summary>
    Skipped,

    /// <summary>Refers to an operation cut off before it finished.</summary>
    Interrupted,
}
