using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Holds the texts of a schedule row's rules, its stage settings included.</summary>
public static class ScheduleErrorTexts
{
    /// <summary>Holds the text for a work kind no row may run.</summary>
    public static readonly ErrorText TypeUnschedulable = new("schedules.type_unschedulable",
        "A schedule row cannot run '{Type}'; declare a sweep as Post Preview Capture, refresh and check rows.");

    /// <summary>Holds the text for a second row of one work kind.</summary>
    public static readonly ErrorText TypeRepeated = new("schedules.type_repeated",
        "A pipeline holds one schedule row per kind; '{Type}' repeats.");

    /// <summary>Holds the text for an interval shorter than its kind's floor.</summary>
    public static readonly ErrorText IntervalTooShort = new("schedules.interval_too_short",
        "An interval schedule runs every {MinMinutes} minutes or more.");

    /// <summary>Holds the text for a follow-up interval shorter than its floor.</summary>
    public static readonly ErrorText FollowUpIntervalTooShort = new("schedules.follow_up_interval_too_short",
        "A Post FollowUp Capture interval schedule runs every {MinSeconds} seconds or more.");

    /// <summary>Holds the text for a shortest adaptive interval under its kind's floor.</summary>
    public static readonly ErrorText AdaptiveIntervalTooShort = new("schedules.adaptive_interval_too_short",
        "An adaptive schedule needs a shortest interval of at least {MinMinutes} minutes.");

    /// <summary>Holds the text for a follow-up's shortest adaptive interval under its floor.</summary>
    public static readonly ErrorText FollowUpAdaptiveIntervalTooShort = new("schedules.follow_up_adaptive_interval_too_short",
        "An adaptive schedule needs a shortest interval of at least {MinSeconds} seconds.");

    /// <summary>Holds the text for a longest adaptive interval that is missing or under the shortest.</summary>
    public static readonly ErrorText AdaptiveRangeInverted = new("schedules.adaptive_range_inverted",
        "An adaptive schedule needs a longest interval at or above its shortest one.");

    /// <summary>Holds the text for a cron expression on an interval row.</summary>
    public static readonly ErrorText IntervalWithCron = new("schedules.interval_with_cron",
        "An interval schedule takes no cron expression.");

    /// <summary>Holds the text for an interval on a cron row.</summary>
    public static readonly ErrorText CronWithInterval = new("schedules.cron_with_interval",
        "A cron schedule takes no interval.");

    /// <summary>Holds the text for a cron expression without five or six fields.</summary>
    public static readonly ErrorText CronFieldsMissing = new("schedules.cron_fields_missing",
        "A cron schedule needs a five- or six-field cron expression.");

    /// <summary>Holds the text for a cron expression that does not parse.</summary>
    public static readonly ErrorText CronUnreadable = new("schedules.cron_unreadable",
        "The {Kind} schedule's cron expression '{Cron}' cannot be read.");

    /// <summary>Holds the text for a cron expression with no occurrence.</summary>
    public static readonly ErrorText CronNeverDue = new("schedules.cron_never_due",
        "The {Kind} schedule never falls due: its cron expression '{Cron}' names no time that occurs.");

    /// <summary>Holds the text for a cron expression with no occurrence inside the daily window.</summary>
    public static readonly ErrorText CronOutsideWindow = new("schedules.cron_outside_window",
        "The {Kind} schedule never falls due: its cron expression '{Cron}' names no time inside its daily window.");

    /// <summary>Holds the text for an interval that leaves the row no time to run.</summary>
    public static readonly ErrorText IntervalNeverDue = new("schedules.interval_never_due",
        "The {Kind} schedule never falls due: its interval is too long.");

    /// <summary>Holds the text for an unknown time zone.</summary>
    public static readonly ErrorText TimeZoneUnknown = new("schedules.time_zone_unknown",
        "'{TimeZone}' is not a known time zone.");

    /// <summary>Holds the text for a daily window of no length.</summary>
    public static readonly ErrorText WindowEmpty = new("schedules.window_empty",
        "A schedule window must not open and close at the same time.");

    /// <summary>Holds the text for a setting of another work kind's stage.</summary>
    public static readonly ErrorText StageSettingForeign = new("schedules.stage_setting_foreign",
        "These stage settings do not apply to this work kind.");

    /// <summary>Holds the text for a stage that names its own catalog address.</summary>
    public static readonly ErrorText StageCatalogStated = new("schedules.stage_catalog_stated",
        "Discovery entry points come from the content source catalog.");

    /// <summary>Holds the text for a follow-up batch outside its range.</summary>
    public static readonly ErrorText FollowUpBatchOutOfRange = new("schedules.follow_up_batch_out_of_range",
        "The Post FollowUp Capture batch size must be {From}–{To}.");

    /// <summary>Holds the text for a processing batch outside its range.</summary>
    public static readonly ErrorText ProcessingBatchOutOfRange = new("schedules.processing_batch_out_of_range",
        "The Post Content Processing batch size must be {From}–{To}.");

    /// <summary>Holds the text for a request gap outside its range.</summary>
    public static readonly ErrorText GapOutOfRange = new("schedules.gap_out_of_range",
        "The request gap must be {From}–{To} ms.");

    /// <summary>Holds the text for a number of parallel fetches outside its range.</summary>
    public static readonly ErrorText ParallelOutOfRange = new("schedules.parallel_out_of_range",
        "Parallel fetches must be {From}–{To}.");

    /// <summary>Holds the text for a prompt version of zero or less.</summary>
    public static readonly ErrorText PromptVersionNotPositive = new("schedules.prompt_version_not_positive",
        "The prompt version must be a positive integer.");

    /// <summary>Holds the text for a processor the host does not have.</summary>
    public static readonly ErrorText ProcessorUnknown = new("schedules.processor_unknown",
        "Select a registered capture processor.");

    /// <summary>Holds the text for a model given to the processor that uses none.</summary>
    public static readonly ErrorText ModelUnused = new("schedules.model_unused",
        "The saved-reading processor does not use a model; select a model processor.");
}
