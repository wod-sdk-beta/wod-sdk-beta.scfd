namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Holds the limits of pipeline declarations.</summary>
public static class PipelineConstants
{
    /// <summary>Holds the scope key of a pipeline over the whole source.</summary>
    public const string WholeScopeKey = "*";

    /// <summary>Holds the time zone schedules read in unless they state one.</summary>
    public const string DefaultTimeZone = "Asia/Tashkent";

    /// <summary>Holds the most listing pages a filtered run may read.</summary>
    public const int MaxPagesCap = 100;

    /// <summary>Holds the most items a filtered run may capture.</summary>
    public const int MaxItemsCap = 2000;

    /// <summary>Holds the most items a Post FollowUp Capture stage's batch may hold.</summary>
    public const int MaxPostFollowUpCaptureBatch = 500;

    /// <summary>Holds the most parallel fetches a Post FollowUp Capture stage may run.</summary>
    public const int MaxParallel = 16;

    /// <summary>Holds the maximum stage request gap in milliseconds.</summary>
    public const int MaxGapMs = 60000;

    /// <summary>Holds the longest allowed display name length.</summary>
    public const int MaxNameLength = 200;

    /// <summary>Holds the longest allowed canonical scope key length.</summary>
    public const int MaxScopeKeyLength = 2000;

    /// <summary>Holds the most items one provider page may ask for.</summary>
    public const int MaxPageSize = 1000;

    /// <summary>Holds the most steps a pipeline may override.</summary>
    public const int MaxSteps = 100;

    /// <summary>Holds the longest cron expression.</summary>
    public const int MaxCronLength = 500;

    /// <summary>Holds the longest title filter of a processing stage.</summary>
    public const int MaxTitleFilterLength = 200;

    /// <summary>Holds the longest processor key or model route of a processing stage.</summary>
    public const int MaxStageKeyLength = 100;

    /// <summary>Gets the shortest schedule interval, per kind in <see cref="MinIntervalFor"/>.</summary>
    public static TimeSpan MinInterval { get; } = TimeSpan.FromMinutes(5);

    /// <summary>Gets the shortest interval a Post FollowUp Capture schedule may run at.</summary>
    public static TimeSpan MinPostFollowUpCaptureInterval { get; } = TimeSpan.FromSeconds(15);

    /// <summary>Gets the shortest interval a schedule of a kind may run at.</summary>
    /// <param name="kind">The schedule's work kind.</param>
    /// <returns>The shortest interval for the kind.</returns>
    public static TimeSpan MinIntervalFor(WorkType kind)
    {
        return kind == WorkType.PostFollowUpCapture ? MinPostFollowUpCaptureInterval : MinInterval;
    }

    /// <summary>Gets the work kinds a schedule row may run.</summary>
    public static IReadOnlyList<WorkType> SchedulableTypes { get; } =
        [WorkType.Capture, WorkType.PostPreviewCapture, WorkType.Refresh, WorkType.Check, WorkType.Metrics, WorkType.PostFollowUpCapture, WorkType.PostContentProcessing];
}
