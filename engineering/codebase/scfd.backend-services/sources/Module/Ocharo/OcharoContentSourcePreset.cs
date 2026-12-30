using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Represents a preset for an Ocharo event source.</summary>
/// <param name="Key">The private adapter key.</param>
/// <param name="Name">The source display name.</param>
/// <param name="Seeds">The public listing URLs.</param>
public sealed record OcharoContentSourcePreset(
    string Key,
    string Name,
    IReadOnlyList<string> Seeds)
{
    /// <summary>Gets the platform of the sources the preset declares.</summary>
    public PlatformInstanceType PlatformInstanceType { get; init; } = PlatformInstanceType.Other;

    /// <summary>Gets the way the preset's sources are read.</summary>
    public ContentSourceReadMethod ReadMethod { get; init; } = ContentSourceReadMethod.Page;

    private static readonly IReadOnlyList<OcharoContentSourcePreset> Defaults = OcharoContentSourceRegistry.DefaultPresets();

    /// <summary>Gets the Instagram source preset.</summary>
    public static OcharoContentSourcePreset Instagram { get; } = Defaults.Single(preset => preset.PlatformInstanceType == PlatformInstanceType.Instagram);

    /// <summary>Gets the website source presets: the sites a reader serves by page or sitemap, not the feeds.</summary>
    public static IReadOnlyList<OcharoContentSourcePreset> All { get; } =
        Defaults.Where(preset => preset.PlatformInstanceType == PlatformInstanceType.Other && preset.ReadMethod != ContentSourceReadMethod.Feed).ToArray();
}
