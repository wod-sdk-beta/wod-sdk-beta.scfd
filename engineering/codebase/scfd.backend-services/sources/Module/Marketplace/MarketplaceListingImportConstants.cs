namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Holds the limits of a submitted listing.</summary>
internal static class MarketplaceListingImportConstants
{
    /// <summary>Holds the longest original listing ID, once trimmed.</summary>
    internal const int MaxExternalIdLength = 128;

    /// <summary>Holds the longest listing or image address.</summary>
    internal const int MaxUrlLength = 2048;

    /// <summary>Holds the longest title, once trimmed.</summary>
    internal const int MaxTitleLength = 500;

    /// <summary>Holds the longest description.</summary>
    internal const int MaxDescriptionLength = 24000;

    /// <summary>Holds the longest price text.</summary>
    internal const int MaxPriceTextLength = 128;

    /// <summary>Holds the longest city, district or seller name.</summary>
    internal const int MaxLabelLength = 256;

    /// <summary>Holds the most image addresses.</summary>
    internal const int MaxImages = 30;

    /// <summary>Holds the most attributes.</summary>
    internal const int MaxAttributes = 40;

    /// <summary>Holds the longest attribute name.</summary>
    internal const int MaxAttributeNameLength = 100;

    /// <summary>Holds the longest attribute value.</summary>
    internal const int MaxAttributeValueLength = 500;
}
