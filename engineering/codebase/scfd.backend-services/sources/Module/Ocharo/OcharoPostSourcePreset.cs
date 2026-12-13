using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Represents a preset for an Ocharo event source.</summary>
/// <param name="Key">The private adapter key.</param>
/// <param name="Name">The source display name.</param>
/// <param name="Seeds">The public listing URLs.</param>
public sealed record OcharoPostSourcePreset(string Key, string Name, IReadOnlyList<string> Seeds)
{
    /// <summary>Gets the type of the sources the preset declares.</summary>
    public PostSourceType Type { get; init; } = PostSourceType.Web;

    /// <summary>Gets the way the preset's sources are read.</summary>
    public ContentSourceReadMethod ReadMethod { get; init; } = ContentSourceReadMethod.Page;

    private static readonly IReadOnlyList<OcharoPostSourcePreset> Defaults = OcharoPostSourceRegistry.DefaultPresets();

    /// <summary>Gets the Instagram source preset.</summary>
    public static OcharoPostSourcePreset Instagram { get; } = Defaults.Single(preset => preset.Type == PostSourceType.Instagram);

    /// <summary>Gets the website source presets: the sites a reader serves by page or sitemap, not the feeds.</summary>
    public static IReadOnlyList<OcharoPostSourcePreset> All { get; } =
        Defaults.Where(preset => preset.Type == PostSourceType.Web && preset.ReadMethod != ContentSourceReadMethod.Feed).ToArray();
}
