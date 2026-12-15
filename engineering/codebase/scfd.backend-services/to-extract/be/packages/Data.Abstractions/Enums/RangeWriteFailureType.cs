namespace WoD.Sdk.Beta.Be.Data.Abstractions;

/// <summary>Refers to the stage that detected a range write failure.</summary>
public enum RangeWriteFailureType
{
    /// <summary>Refers to rejecting an input during validation.</summary>
    Validation,

    /// <summary>Refers to a failure detected while persisting validated inputs.</summary>
    Write,
}
