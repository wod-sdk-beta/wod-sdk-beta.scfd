namespace WoD.Sdk.Beta.Be.Scfd.Runs.Enums;

/// <summary>Refers to what became of a listing a run was asked to collect.</summary>
public enum RunSectionStatus
{
    /// <summary>Refers to a listing the run is still collecting, or has yet to reach.</summary>
    Pending,

    /// <summary>Refers to a listing read whole: every item queued for it was read and no limit cut its walk.</summary>
    Read,

    /// <summary>Refers to a listing not read whole; the run's reason and the page's outcome say why.</summary>
    Stopped,

    /// <summary>Refers to a listing of which nothing was read, refused by the host or a rule.</summary>
    Refused,

    /// <summary>Refers to a listing the run ended without asking for.</summary>
    NotReached,
}
