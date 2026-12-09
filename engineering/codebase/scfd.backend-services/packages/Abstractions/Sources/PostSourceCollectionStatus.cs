namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Refers to where a source's collecting stands, decided in this order.</summary>
public enum PostSourceCollectionStatus
{
    /// <summary>One of its runs is queued or running.</summary>
    Collecting,

    /// <summary>At least one section is collecting and nothing needs attention.</summary>
    Healthy,

    /// <summary>Its host is paused, has failed three or more times in a row, or its last Post FollowUp Capture failed.</summary>
    NeedsAttention,

    /// <summary>No section is collecting.</summary>
    Idle,
}
