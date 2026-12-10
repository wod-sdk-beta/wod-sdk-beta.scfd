namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Refers to how a broker reads a registry's pages.</summary>
public enum SourceCollectionModeType
{
    /// <summary>A direct, paced fetch read by the registry's reader; no browser, no script execution.</summary>
    Static,

    /// <summary>A browser render behind the same host gate, read by the same reader.</summary>
    BrowserRendered,
}
