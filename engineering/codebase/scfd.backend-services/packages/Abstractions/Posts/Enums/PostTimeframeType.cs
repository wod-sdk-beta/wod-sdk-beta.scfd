namespace WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;

/// <summary>Refers to when a post's subject happens relative to its publication.</summary>
public enum PostTimeframeType
{
    /// <summary>Refers to a subject still to come.</summary>
    Upcoming,

    /// <summary>Refers to a subject under way.</summary>
    Ongoing,

    /// <summary>Refers to a subject that is over.</summary>
    Past,

    /// <summary>Refers to a subject with no date.</summary>
    Evergreen,

    /// <summary>Refers to a timeframe the model could not tell.</summary>
    Unsure,
}
