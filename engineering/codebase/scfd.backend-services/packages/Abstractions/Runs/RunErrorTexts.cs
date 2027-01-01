using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Holds the texts of <see cref="RunErrors"/> and of a run no adapter can work.</summary>
public static class RunErrorTexts
{
    /// <summary>Holds the text for an unknown run.</summary>
    public static readonly ErrorText NotFound = new("runs.not_found", "The run was not found.");

    /// <summary>Holds the text for a malformed or foreign page token.</summary>
    /// <remarks>The key is older than the dotted form and stays, because clients read it.</remarks>
    public static readonly ErrorText PageTokenInvalid = new(RunErrors.PageTokenInvalidKey,
        "The page token is not valid; start again from the first page.");

    /// <summary>Holds the text for a range whose start is not before its end.</summary>
    public static readonly ErrorText RangeInvalid = new("runs.range_invalid",
        "The range's from must come before its to.");

    /// <summary>Holds the text for a list that names too many pipelines.</summary>
    public static readonly ErrorText TooManyPipelines = new("runs.too_many_pipelines",
        "Name at most {max} pipelines, or none to read them all.");

    /// <summary>Holds the text for a page of attempts outside its bounds.</summary>
    public static readonly ErrorText AttemptPageInvalid = new("runs.attempt_page_invalid",
        "Use a page size of 1–200 and a nonnegative offset.");

    /// <summary>Holds the text for a work kind that is not a member of the enum.</summary>
    public static readonly ErrorText WorkKindUnknown = new("runs.work_kind_unknown", "Unknown work kind.");

    /// <summary>Holds the text for a reading pace outside its bounds.</summary>
    public static readonly ErrorText ReadingPaceOutOfRange = new("content_sources.reading_pace_out_of_range",
        "The reading pace must be {From}–{To} ms.");

    /// <summary>Holds the text for a source address its adapter cannot give.</summary>
    public static readonly ErrorText SourceAddressInvalid = new("content_sources.address_invalid",
        "The adapter's source address is invalid.");

    /// <summary>Holds the text for a source that cannot be read now.</summary>
    public static readonly ErrorText SourceUnavailable = new("content_sources.unavailable",
        "The source is not available for fetching.");

    /// <summary>Holds the text for a source that is only imported into.</summary>
    public static readonly ErrorText SourceImportOnly = new("content_sources.import_only",
        "An import source takes submitted listings and has nothing to read.");

    /// <summary>Holds the text for a source whose package this host does not carry.</summary>
    public static readonly ErrorText SourcePackageNotLoaded = new("content_sources.package_not_loaded",
        "This host has not loaded the package of the source.");

    /// <summary>Holds the text for a pipeline that is not active.</summary>
    public static readonly ErrorText PipelineInactive = new("pipelines.inactive", "The pipeline is not active.");

    /// <summary>Holds the text for a pause or resume the source's status forbids.</summary>
    public static readonly ErrorText PipelineStateLocked = new("pipelines.state_locked",
        "The pipeline cannot change state with its current source status.");

    /// <summary>Holds the text for a pipeline URL outside its source's host.</summary>
    public static readonly ErrorText PipelineUrlOffHost = new("pipelines.url_off_host",
        "The pipeline URL must remain on its registered source host.");

    /// <summary>Holds the text for a stage that is turned off.</summary>
    public static readonly ErrorText StageDisabled = new("pipelines.stage_disabled", "This stage is disabled.");

    /// <summary>Holds the text for a capture run with no work due.</summary>
    public static readonly ErrorText NothingToCollect = new("runs.nothing_to_collect", "Nothing is due to collect.");

    /// <summary>Holds the text for a processing run with no work due.</summary>
    public static readonly ErrorText NothingToProcess = new("runs.nothing_to_process", "Nothing is due to process.");

    /// <summary>Holds the text for a work kind no adapter of this host offers.</summary>
    public static readonly ErrorText KindUnsupported = new("runs.kind_unsupported",
        "No registered adapter offers this work kind.");
}
