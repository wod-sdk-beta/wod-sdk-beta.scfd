using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Ocharo;

/// <summary>A reviewed public directory to register for Ocharo's candidate stream.</summary>
/// <param name="Key">The private adapter key.</param>
/// <param name="Name">The source display name.</param>
/// <param name="Seeds">Exact public listing URLs; no inferred pagination.</param>
/// <param name="Authority">Evidence proximity, rather than a claim of access or accuracy.</param>
public sealed record OcharoPostSourcePreset(string Key, string Name, IReadOnlyList<string> Seeds, int Authority)
{
    /// <summary>The source family; each opt-in Instagram account is registered as its own publisher source.</summary>
    public PostSourceFamily Family { get; init; } = PostSourceFamily.Site;

    private static readonly IReadOnlyList<OcharoPostSourcePreset> Defaults = OcharoPostSourceRegistry.DefaultPresets();

    /// <summary>The original opt-in publisher profiles, selected from the source registry.</summary>
    public static OcharoPostSourcePreset Instagram { get; } = Defaults.Single(preset => preset.Family == PostSourceFamily.Instagram);

    /// <summary>The website presets used by callers that do not select publishers.</summary>
    public static IReadOnlyList<OcharoPostSourcePreset> All { get; } = Defaults.Where(preset => preset.Family == PostSourceFamily.Site).ToArray();
}
