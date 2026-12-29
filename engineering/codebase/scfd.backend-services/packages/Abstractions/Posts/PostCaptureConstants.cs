namespace WoD.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Holds the most a pushed capture, envelope or link observation may carry.</summary>
/// <remarks>In-host readers pass the same rules, so a bound below what a page can hold would lose its post.</remarks>
public static class PostCaptureConstants
{
    /// <summary>The bytes of an indexed text its index always holds; a longer one is held when it compresses.</summary>
    public const int IndexedBytes = 2600;

    /// <summary>The longest source-local or origin key: past it no real address compresses enough for its index.</summary>
    public const int MaxKeyLength = 8192;

    /// <summary>The longest language code: it is indexed, and a character takes up to three bytes.</summary>
    public const int MaxLanguageLength = IndexedBytes / 3;

    /// <summary>The largest body in bytes: the most a page fetch may be configured to read.</summary>
    public const int MaxBodyBytes = 100 * 1024 * 1024;

    /// <summary>The longest text that is not indexed, an address included: no page holds more characters than bytes.</summary>
    public const int MaxTextLength = MaxBodyBytes;

    /// <summary>The most items of one list: the largest page holds fewer links, each at least ten bytes.</summary>
    public const int MaxItems = MaxBodyBytes / 10;
}
