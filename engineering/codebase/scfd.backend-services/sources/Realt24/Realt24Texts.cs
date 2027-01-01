using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Realt24;

/// <summary>Holds why the Realt24 reader refuses a page.</summary>
internal static class Realt24Texts
{
    /// <summary>Holds the text for a page without its state.</summary>
    internal static readonly ErrorText StateMissing = new("realt24_pages.state_missing",
        "The Realt24 page carries no readable __NEXT_DATA__.");

    /// <summary>Holds the text for an ad of another kind.</summary>
    internal static readonly ErrorText AdOtherKind = new("realt24_pages.ad_other_kind",
        "The Realt24 ad is not a Tashkent apartment for rent or sale.");
}
