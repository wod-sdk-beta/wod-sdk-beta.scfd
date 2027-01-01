using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Etagi;

/// <summary>Holds why the Etagi reader refuses a page.</summary>
internal static class EtagiTexts
{
    /// <summary>Holds the text for a page without its state.</summary>
    internal static readonly ErrorText StateMissing = new("etagi_pages.state_missing",
        "The Etagi page carries no readable page state.");

    /// <summary>Holds the text for an ad of another kind.</summary>
    internal static readonly ErrorText AdOtherKind = new("etagi_pages.ad_other_kind",
        "The Etagi ad is not a Tashkent apartment in the catalog's deal type.");
}
