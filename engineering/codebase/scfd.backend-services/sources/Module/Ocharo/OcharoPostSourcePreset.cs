using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Represents a preset for an Ocharo event source.</summary>
/// <param name="Key">The private adapter key.</param>
/// <param name="Name">The source display name.</param>
/// <param name="Seeds">The public listing URLs.</param>
/// <param name="Authority">The source's proximity to primary evidence.</param>
public sealed record OcharoPostSourcePreset(string Key, string Name, IReadOnlyList<string> Seeds, int Authority)
{
    /// <summary>Gets the source family.</summary>
    public PostSourceFamily Family { get; init; } = PostSourceFamily.Site;

    private static readonly IReadOnlyList<OcharoPostSourcePreset> Defaults = OcharoPostSourceRegistry.DefaultPresets();

    /// <summary>Gets the Instagram source preset.</summary>
    public static OcharoPostSourcePreset Instagram { get; } = Defaults.Single(preset => preset.Family == PostSourceFamily.Instagram);

    /// <summary>Gets the website source presets.</summary>
    public static IReadOnlyList<OcharoPostSourcePreset> All { get; } = Defaults.Where(preset => preset.Family == PostSourceFamily.Site).ToArray();
}
