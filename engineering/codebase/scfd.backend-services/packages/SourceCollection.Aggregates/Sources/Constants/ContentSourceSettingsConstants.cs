namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Constants;

/// <summary>Holds what the content source settings table takes.</summary>
internal static class ContentSourceSettingsConstants
{
    /// <summary>The longest catalog key.</summary>
    public const int MaxCatalogKeyLength = 200;

    /// <summary>Gets the retention classes the store seeds; a settings row names one of them.</summary>
    public static IReadOnlySet<string> RetentionClasses { get; } =
        new HashSet<string>(StringComparer.Ordinal) { "standard", "youtube", "meta", "x", "telegram", "intake" };
}
