using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Holds the name of each work kind, as an argument of another text.</summary>
public static class WorkTypeTexts
{
    /// <summary>Holds the name of capture.</summary>
    public static readonly ErrorText Capture = new("work_types.capture", "capture");

    /// <summary>Holds the name of the preview stage.</summary>
    public static readonly ErrorText PostPreviewCapture = new("work_types.post_preview_capture",
        "Post Preview Capture");

    /// <summary>Holds the name of the follow-up stage.</summary>
    public static readonly ErrorText PostFollowUpCapture = new("work_types.post_follow_up_capture",
        "Post FollowUp Capture");

    /// <summary>Holds the name of the processing stage.</summary>
    public static readonly ErrorText PostContentProcessing = new("work_types.post_content_processing",
        "Post Content Processing");

    /// <summary>Holds the name of refresh.</summary>
    public static readonly ErrorText Refresh = new("work_types.refresh", "refresh");

    /// <summary>Holds the name of the link check.</summary>
    public static readonly ErrorText Check = new("work_types.check", "check");

    /// <summary>Holds the name of the metrics read.</summary>
    public static readonly ErrorText Metrics = new("work_types.metrics", "metrics");

    /// <summary>Holds the name of the full sweep.</summary>
    public static readonly ErrorText Sweep = new("work_types.sweep", "sweep");

    /// <summary>Holds the name of a pasted link's read.</summary>
    public static readonly ErrorText Link = new("work_types.link", "link");

    /// <summary>Holds the name of a handed-over capture's intake.</summary>
    public static readonly ErrorText Intake = new("work_types.intake", "intake");

    /// <summary>Returns the name of a work kind.</summary>
    /// <param name="type">The work kind.</param>
    public static ErrorText Of(WorkType type)
    {
        return type switch
        {
            WorkType.Capture => Capture,
            WorkType.PostPreviewCapture => PostPreviewCapture,
            WorkType.PostFollowUpCapture => PostFollowUpCapture,
            WorkType.PostContentProcessing => PostContentProcessing,
            WorkType.Refresh => Refresh,
            WorkType.Check => Check,
            WorkType.Metrics => Metrics,
            WorkType.Sweep => Sweep,
            WorkType.Link => Link,
            WorkType.Intake => Intake,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "The work kind has no name."),
        };
    }
}
