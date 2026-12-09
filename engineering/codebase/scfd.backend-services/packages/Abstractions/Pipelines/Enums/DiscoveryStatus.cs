namespace WoW.Two.Sdk.Beta.Be.Scfd.Pipelines.Enums;

/// <summary>Refers to how far a discovered listing's detail capture got.</summary>
public enum DiscoveryStatus
{
    /// <summary>Refers to a listing whose detail capture is due.</summary>
    Pending,

    /// <summary>Refers to a listing whose detail was captured.</summary>
    Captured,

    /// <summary>Refers to a listing whose latest detail capture failed.</summary>
    Failed,

    /// <summary>Refers to a listing the source no longer serves.</summary>
    Gone,
}
