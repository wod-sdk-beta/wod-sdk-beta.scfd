using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Holds the error texts of the source catalog.</summary>
public static class ContentSourceCatalogErrorTexts
{
    /// <summary>Holds the text for an unknown catalog entry.</summary>
    public static readonly ErrorText EntryNotFound = new("content_source_catalog.entry_not_found",
        "No catalog entry has the key '{key}'.");

    /// <summary>Holds the text for work refused because the source is turned off.</summary>
    public static readonly ErrorText TurnedOff = new("content_sources.turned_off",
        $"{ContentSourceCatalogConstants.TurnedOffReason}: The source is turned off on this instance.");
}
