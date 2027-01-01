using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds what a run and its steps say about how they went.</summary>
internal static class RunStepTexts
{
    /// <summary>Holds the text for two sentences said one after the other.</summary>
    internal static readonly ErrorText Pair = new("runs.sentence_pair", "{first} {second}");

    /// <summary>Holds the text for an attempt whose worker stopped renewing its lease.</summary>
    internal static readonly ErrorText LeaseExpired = new("steps.lease_expired", "Worker lease expired.");

    /// <summary>Holds the text for an attempt its run's cancellation ended.</summary>
    internal static readonly ErrorText RunCancelled = new("steps.run_cancelled", "Run cancelled");

    /// <summary>Holds the text for an attempt its run's end left open.</summary>
    internal static readonly ErrorText RunEnded = new("steps.run_ended", "Run ended.");

    /// <summary>Holds the text for a run that reached a limit.</summary>
    internal static readonly ErrorText LimitReached = new("runs.limit_reached", "Run limit reached.");

    /// <summary>Holds the text for a run that waits for its provider.</summary>
    internal static readonly ErrorText CooldownPaused = new("runs.cooldown_paused",
        "Capture resumes after the provider cooldown.");

    /// <summary>Holds the text for an item claimed too often without an end.</summary>
    internal static readonly ErrorText ClaimedOut = new("steps.claimed_out",
        "The item was claimed {count} times without finishing; it is not claimed again.");

    /// <summary>Holds the text for a run's stored settings that do not read.</summary>
    internal static readonly ErrorText SettingsUnreadable = new("runs.settings_unreadable",
        "The run's frozen settings could not be read ({exception}).");

    /// <summary>Holds the text for a member of a run's stored settings that does not read.</summary>
    internal static readonly ErrorText SettingsUnreadableAt = new("runs.settings_unreadable_at",
        "The run's frozen settings could not be read ({exception} at {path}).");

    /// <summary>Holds the text for a run's stored settings with a part missing.</summary>
    internal static readonly ErrorText SettingsIncomplete = new("runs.settings_incomplete",
        "The run's frozen settings could not be read (the document is incomplete).");

    /// <summary>Holds the text for an item's stored plan that does not read.</summary>
    internal static readonly ErrorText PlanUnreadable = new("steps.plan_unreadable",
        "The item's step plan could not be read ({exception}).");

    /// <summary>Holds the text for a member of an item's stored plan that does not read.</summary>
    internal static readonly ErrorText PlanUnreadableAt = new("steps.plan_unreadable_at",
        "The item's step plan could not be read ({exception} at {path}).");

    /// <summary>Holds the text for an item's stored plan with a part missing.</summary>
    internal static readonly ErrorText PlanIncomplete = new("steps.plan_incomplete",
        "The item's step plan could not be read (the document is incomplete).");

    /// <summary>Holds the text for a link another run checked first.</summary>
    internal static readonly ErrorText LinkCheckedSince = new("steps.link_checked_since",
        "The link was checked after this item was queued; nothing was requested.");

    /// <summary>Holds the text for a listing another run took over.</summary>
    internal static readonly ErrorText ListingTakenOver = new("steps.listing_taken_over",
        "Another run took this listing over; nothing was requested.");

    /// <summary>Holds the text for a step this host has no code for.</summary>
    internal static readonly ErrorText BrokerMissing = new("steps.broker_missing",
        "No broker is registered for the frozen step.");

    /// <summary>Holds the text for a step that needs a browser no host has.</summary>
    internal static readonly ErrorText RendererMissing = new("steps.renderer_missing",
        "No browser renderer is registered.");

    /// <summary>Holds the text for a page that needs a browser no host has.</summary>
    internal static readonly ErrorText RendererUnbound = new("steps.renderer_unbound",
        "This page needs the unbound browser renderer.");

    /// <summary>Holds the text for a listing whose page gave nothing to store.</summary>
    internal static readonly ErrorText CaptureMissing = new("steps.capture_missing",
        "The listing did not yield a capture.");

    /// <summary>Holds the text for a step that took too long.</summary>
    internal static readonly ErrorText StepTimedOut = new("steps.timed_out",
        "The step exceeded its claim time budget.");

    /// <summary>Holds the text for a step that failed on its content.</summary>
    internal static readonly ErrorText StepUnreadable = new("steps.unreadable",
        "The step could not read its content. See the host log.");

    /// <summary>Holds the text for a processing step that took too long.</summary>
    internal static readonly ErrorText ProcessingTimedOut = new("steps.processing_timed_out",
        "Processing exceeded the claim time budget.");

    /// <summary>Holds the text for a processing result that does not read.</summary>
    internal static readonly ErrorText ProcessingUnreadable = new("steps.processing_unreadable",
        "The processing result could not be read ({exception}).");

    /// <summary>Holds the text for data the database refused.</summary>
    internal static readonly ErrorText DataRejected = new("steps.data_rejected",
        "The store rejected the data ({exception}).");

    /// <summary>Holds the text for a detail found gone.</summary>
    internal static readonly ErrorText MarkedGone = new("steps.marked_gone", "Marked the detail as gone.");

    /// <summary>Holds the text for a result a full run did not save.</summary>
    internal static readonly ErrorText LimitBeforeSaving = new("steps.limit_before_saving",
        "The run reached its limit before saving.");

    /// <summary>Holds the text for the captures the store refused.</summary>
    internal static readonly ErrorText CapturesRefused = new("steps.captures_refused", "Refused {count}: {captures}.");

    /// <summary>Holds the text for an operation its step's end cut short.</summary>
    internal static readonly ErrorText OperationInterrupted = new("steps.operation_interrupted",
        "The operation was interrupted.");

    /// <summary>Holds the text for an operation its attempt left open.</summary>
    internal static readonly ErrorText OperationLeftOpen = new("steps.operation_left_open",
        "The attempt ended during this operation.");

    /// <summary>Holds the text for a document that is no JSON from a place on.</summary>
    internal static readonly ErrorText JsonInvalidAt = new("steps.json_invalid_at",
        "Invalid JSON at line {line}, byte {offset}.");

    /// <summary>Holds the text for a document of another shape.</summary>
    internal static readonly ErrorText JsonShapeWrong = new("steps.json_shape_wrong",
        "The JSON did not match the expected shape.");

    /// <summary>Holds the text for a source that is not registered any more.</summary>
    internal static readonly ErrorText SourceMissing = new("steps.source_missing", "The source is unavailable.");

    /// <summary>Holds the text for a capture a newer one replaced.</summary>
    internal static readonly ErrorText CaptureOutdated = new("steps.capture_outdated",
        "The source has a newer capture.");
}
