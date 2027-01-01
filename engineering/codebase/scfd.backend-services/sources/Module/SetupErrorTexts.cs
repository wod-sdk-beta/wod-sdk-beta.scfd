using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module;

/// <summary>Holds the error texts both product setups share.</summary>
internal static class SetupErrorTexts
{
    /// <summary>Holds the text for a source a setup needs whose package this host did not load.</summary>
    internal static readonly ErrorText PackageNotLoaded = new("content_sources.setup_package_not_loaded",
        "The content source '{key}' is not available: its package is not loaded on this host.");

    /// <summary>Holds the text for a selection whose plan target has no pipeline yet.</summary>
    internal static readonly ErrorText TargetNotPlanned = new("pipelines.target_not_planned",
        "The target '{targetKey}' of '{contentSourceKey}' has no pipeline. Start a host that registers the source's pipeline plan, then run setup again.");
}
