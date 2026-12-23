namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;

/// <summary>Refers to the stage of a content package sync that stopped it.</summary>
internal enum ContentPackageSyncStageType
{
    /// <summary>The registered declarations break a composition rule.</summary>
    Composition,

    /// <summary>A logo lookup or upload failed, before the transaction.</summary>
    Logos,

    /// <summary>The publisher range failed.</summary>
    Publishers,

    /// <summary>The source range failed, or a source has no accepted publisher.</summary>
    Sources,

    /// <summary>The category range failed, or a binding has no accepted source.</summary>
    Categories,

    /// <summary>A hook rejected the applied writes: a stored source has no settings.</summary>
    Settings,

    /// <summary>A plan target could not be applied: its route, selection or adapter forbids it.</summary>
    PipelinePlans,

    /// <summary>The server rejected the commit for a deferred constraint.</summary>
    Commit,
}
