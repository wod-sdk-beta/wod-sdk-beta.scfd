namespace WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

/// <summary>Refers to how often a subject recurs.</summary>
public enum CadenceType
{
    /// <summary>Refers to once a year.</summary>
    Annual,

    /// <summary>Refers to twice a year.</summary>
    Semiannual,

    /// <summary>Refers to four times a year.</summary>
    Quarterly,

    /// <summary>Refers to once a month.</summary>
    Monthly,

    /// <summary>Refers to no fixed rhythm.</summary>
    Irregular,

    /// <summary>Refers to a rhythm not yet known.</summary>
    Unknown,
}
