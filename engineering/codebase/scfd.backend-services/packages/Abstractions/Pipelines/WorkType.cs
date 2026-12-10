namespace WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Refers to a kind of work a pipeline does; each names a step plan its adapter declares.</summary>
public enum WorkType
{
    /// <summary>Legacy: list through the listing path, then capture each item.</summary>
    Capture,

    /// <summary>The Post Preview Capture stage: capture what the source's list or feed shows.</summary>
    PostPreviewCapture,

    /// <summary>Re-capture the known frontier, least recently captured first.</summary>
    Refresh,

    /// <summary>A whole-site pass: an enumeration, a refresh and a check, as three schedule rows.</summary>
    Sweep,

    /// <summary>Probe whether known posts still exist.</summary>
    Check,

    /// <summary>Snapshot counters outside the content hash.</summary>
    Metrics,

    /// <summary>Capture one submitted URL; never scheduled.</summary>
    Link,

    /// <summary>Consented submissions; never scheduled.</summary>
    Intake,

    /// <summary>The Post FollowUp Capture stage: capture the rest of each partially previewed post; optional.</summary>
    PostFollowUpCapture,

    /// <summary>The Post Content Processing stage: run the configured processor over saved captures.</summary>
    PostContentProcessing,
}
