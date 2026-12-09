namespace WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

/// <summary>Refers to one part of a subject or occurrence a feed event changes.</summary>
public enum SubjectEventUpdateType
{
    /// <summary>Refers to a change of dates.</summary>
    Dates,

    /// <summary>Refers to a change of status.</summary>
    Status,

    /// <summary>Refers to a change of place.</summary>
    Place,

    /// <summary>Refers to a change of cadence.</summary>
    Cadence,

    /// <summary>Refers to a change of price.</summary>
    Price,
}
