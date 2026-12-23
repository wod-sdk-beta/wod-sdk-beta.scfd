namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Refers to what a new subscriber's log starts with.</summary>
public enum BackfillModeType
{
    /// <summary>A replay of the pipeline's live and suspect posts; the default.</summary>
    Live,

    /// <summary>Nothing: new events only.</summary>
    None,

    /// <summary>Posts seen since a date.</summary>
    Since,
}
