namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

/// <summary>Refers to how far a model pass over a post got.</summary>
public enum ExtractionStatus
{
    /// <summary>Refers to a pass that kept its answer.</summary>
    Done,

    /// <summary>Refers to a pass whose call or answer failed.</summary>
    Failed,

    /// <summary>Refers to a pass that could not be made.</summary>
    Unavailable,
}
