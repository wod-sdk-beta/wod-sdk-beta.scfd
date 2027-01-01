using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the texts of the engine's own refusals.</summary>
internal static class EngineErrorTexts
{
    /// <summary>Holds the text for a capture processor that is not registered.</summary>
    internal static readonly ErrorText ProcessorMissing = new("capture_processors.unavailable",
        "The capture processor is unavailable.");

    /// <summary>Holds the text for a processor that cannot serve the source.</summary>
    internal static readonly ErrorText ProcessorUnsupported = new("capture_processors.source_unsupported",
        "This processor does not support the selected source.");

    /// <summary>Holds the text for a source without model processing.</summary>
    internal static readonly ErrorText ModelProcessingOff = new("content_sources.model_processing_off",
        "Model processing is disabled for this source.");

    /// <summary>Holds the text for a source whose model processing starts by hand.</summary>
    internal static readonly ErrorText ModelProcessingManual = new("content_sources.model_processing_manual",
        "Model processing is manual for this source: start the Post Content Processing stage by hand.");

    /// <summary>Holds the text for a host the engine never planned work for.</summary>
    internal static readonly ErrorText HostUnknown = new("hosts.not_found",
        "No host '{host}': the engine has planned no work for it.");

    /// <summary>Holds the text for a lane the host does not have.</summary>
    internal static readonly ErrorText LaneUnknown = new("hosts.lane_not_found", "Host '{host}' has no lane '{lane}'.");

    /// <summary>Holds the text for a failure count outside its bounds.</summary>
    internal static readonly ErrorText AutoOffCountOutOfRange = new("pipelines.auto_off_count_out_of_range",
        "The count must be between {From} and {To}.");

    /// <summary>Holds the text for a stage write without a stage.</summary>
    internal static readonly ErrorText StageMissing = new("pipelines.stage_required",
        "Select a stage and provide its settings.");

    /// <summary>Holds the text for a pipeline without a discovery catalog.</summary>
    internal static readonly ErrorText CatalogMissing = new("pipelines.catalog_missing",
        "This pipeline has no published discovery catalog.");

    /// <summary>Holds the text for a cursor of another list or none at all.</summary>
    internal static readonly ErrorText DiscoveryCursorInvalid = new("discoveries.cursor_invalid",
        "The cursor is malformed or belongs to another section's list: pass the previous page's next value.");
}
