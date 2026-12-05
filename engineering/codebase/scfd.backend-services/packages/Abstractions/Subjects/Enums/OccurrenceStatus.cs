namespace WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

/// <summary>Refers to the state of one occurrence.</summary>
public enum OccurrenceStatus
{
    /// <summary>Refers to a scheduled occurrence.</summary>
    Scheduled,

    /// <summary>Refers to a cancelled occurrence.</summary>
    Cancelled,

    /// <summary>Refers to a postponed occurrence.</summary>
    Postponed,

    /// <summary>Refers to a held occurrence.</summary>
    Held,

    /// <summary>Refers to an unknown state.</summary>
    Unknown,
}
