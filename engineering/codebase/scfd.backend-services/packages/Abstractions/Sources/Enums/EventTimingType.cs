namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

/// <summary>Refers to where an event stands against the time it is read.</summary>
public enum EventTimingType
{
    /// <summary>Refers to an event that has not started.</summary>
    Upcoming,

    /// <summary>Refers to an event that has started and not ended.</summary>
    Ongoing,

    /// <summary>Refers to an event that has ended.</summary>
    Finished,

    /// <summary>Refers to an event that has started and states no end.</summary>
    EndUnknown,

    /// <summary>Refers to an event that states no start and has not ended.</summary>
    Undated,
}
