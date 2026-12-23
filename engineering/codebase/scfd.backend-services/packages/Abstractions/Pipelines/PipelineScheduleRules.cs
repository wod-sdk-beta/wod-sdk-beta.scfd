using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Judges a pipeline's schedule rows by what they state; pure.</summary>
/// <remarks>The module and the fake share it; what needs a cron parser or a registry comes from the caller.</remarks>
internal static class PipelineScheduleRules
{
    /// <summary>Holds the refusal of a section that schedules capture beside a stage that does its work.</summary>
    internal const string PathConflictMessage = "A section runs either capture or the Post Preview Capture and Post FollowUp Capture stages.";

    /// <summary>Returns the first problem of the rows, or null.</summary>
    /// <param name="schedules">The rows.</param>
    /// <param name="hasProcessor">Tells whether a capture processor other than the default one is registered.</param>
    /// <param name="canReadCron">Tells whether a cron expression of five or six fields parses.</param>
    /// <param name="checkFirstSlot">Returns the problem of a row that would never fall due, or null.</param>
    /// <param name="disabledStages">The stages stored as turned off, which a row without the switch keeps.</param>
    internal static AppError? Validate(IReadOnlyList<ScheduleDeclaration> schedules, Func<string, bool> hasProcessor, Func<string?, bool> canReadCron,
        Func<ScheduleDeclaration, AppError?> checkFirstSlot, IReadOnlySet<WorkType>? disabledStages)
    {
        var kinds = new HashSet<WorkType>();
        bool scheduledCapture = false;
        bool scheduledStages = false;
        foreach (var schedule in schedules)
        {
            if (!PipelineConstants.SchedulableTypes.Contains(schedule.Type))
                return RegistrationErrors.Invalid($"A schedule row cannot run '{schedule.Type}'; declare a sweep as Post Preview Capture, refresh and check rows.");
            if (!kinds.Add(schedule.Type))
                return RegistrationErrors.Invalid($"A pipeline holds one schedule row per kind; '{schedule.Type}' repeats.");
            if (ValidateSpec(schedule, canReadCron) is { } specError)
                return specError;

            if (schedule.Stage is { } stage)
            {
                if (stage.CatalogUrl is not null)
                    return RegistrationErrors.Invalid("Discovery entry points come from the content source catalog.");
                if (schedule.Type == WorkType.PostFollowUpCapture && stage.BatchSize is < 1 or > PipelineConstants.MaxPostFollowUpCaptureBatch)
                    return RegistrationErrors.Invalid($"The Post FollowUp Capture batch size must be 1–{PipelineConstants.MaxPostFollowUpCaptureBatch}.");
                if (schedule.Type == WorkType.PostContentProcessing && stage.BatchSize is < 1 or > PipelineConstants.MaxItemsCap)
                    return RegistrationErrors.Invalid($"The Post Content Processing batch size must be 1–{PipelineConstants.MaxItemsCap}.");
                if (schedule.Type is not (WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture or WorkType.PostContentProcessing)
                    || ((stage.TitleContains is not null || stage.PublishedSinceUtc is not null || stage.Model is not null || stage.Processor is not null
                        || stage.PromptVersion is not null)
                        && schedule.Type != WorkType.PostContentProcessing)
                    || (stage.WalkType is not null && schedule.Type != WorkType.PostPreviewCapture)
                    || (stage.Parallel is not null && schedule.Type != WorkType.PostFollowUpCapture)
                    || (stage.GapMs is not null && schedule.Type is not (WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture)))
                    return RegistrationErrors.Invalid("These stage settings do not apply to this work kind.");
                if (stage.GapMs is < 0 or > PipelineConstants.MaxGapMs)
                    return RegistrationErrors.Invalid($"The request gap must be 0–{PipelineConstants.MaxGapMs} ms.");
                if (stage.Parallel is < 1 or > PipelineConstants.MaxParallel)
                    return RegistrationErrors.Invalid($"Parallel fetches must be 1–{PipelineConstants.MaxParallel}.");
                if (stage.TitleContains is { Length: > 200 } || stage.Model is { Length: > 100 } || stage.Processor is { Length: > 100 })
                    return RegistrationErrors.Invalid("A stage setting is too long.");
                if (stage.PromptVersion is <= 0)
                    return RegistrationErrors.Invalid("The prompt version must be a positive integer.");
                if (stage.Processor is { } processor && processor != ICaptureProcessor.DefaultKey && !hasProcessor(processor))
                    return RegistrationErrors.Invalid("Select a registered capture processor.");
                if ((stage.Processor ?? ICaptureProcessor.DefaultKey) == ICaptureProcessor.DefaultKey
                    && (!string.IsNullOrWhiteSpace(stage.Model) || stage.PromptVersion is not null))
                    return RegistrationErrors.Invalid("The saved-reading processor does not use a model; select a model processor.");
            }

            if (!TimeZoneInfo.TryFindSystemTimeZoneById(schedule.TimeZone, out _))
                return RegistrationErrors.Invalid($"'{schedule.TimeZone}' is not a known time zone.");
            if (schedule.Window is { } window && window.Start == window.End)
                return RegistrationErrors.Invalid("A schedule window must not open and close at the same time.");
            if (checkFirstSlot(schedule) is { } slotError)
                return slotError;

            if (schedule.IsEnabled && schedule.ModeType != ScheduleModeType.Manual)
            {
                scheduledCapture |= schedule.Type == WorkType.Capture;
                scheduledStages |= schedule.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture
                    && !(schedule.Stage?.IsDisabled ?? disabledStages?.Contains(schedule.Type) ?? false);
            }
        }

        return scheduledCapture && scheduledStages ? RegistrationErrors.Invalid(PathConflictMessage) : null;
    }

    /// <summary>Returns a stage's new settings, still turned off when they leave the switch out and it was.</summary>
    internal static PipelineStageOptions KeepSwitch(PipelineStageOptions stated, PipelineStageOptions? stored) =>
        stated with { IsDisabled = stated.IsDisabled ?? stored?.IsDisabled };

    /// <summary>Names a schedule kind in messages: a stage by its full name, any other kind in lower case.</summary>
    internal static string KindName(WorkType kind) => kind switch
    {
        WorkType.PostPreviewCapture => "Post Preview Capture",
        WorkType.PostFollowUpCapture => "Post FollowUp Capture",
        WorkType.PostContentProcessing => "Post Content Processing",
        _ => kind.ToString().ToLowerInvariant(),
    };

    private static AppError? ValidateSpec(ScheduleDeclaration schedule, Func<string?, bool> canReadCron) => schedule.ModeType switch
    {
        ScheduleModeType.Interval when schedule.Every is not { } every || every < PipelineConstants.MinIntervalFor(schedule.Type) =>
            RegistrationErrors.Invalid(schedule.Type == WorkType.PostFollowUpCapture
                ? $"A Post FollowUp Capture interval schedule runs every {PipelineConstants.MinPostFollowUpCaptureInterval.TotalSeconds:0} seconds or more."
                : $"An interval schedule runs every {PipelineConstants.MinInterval.TotalMinutes:0} minutes or more."),
        ScheduleModeType.Interval when schedule.Cron is not null => RegistrationErrors.Invalid("An interval schedule takes no cron expression."),
        ScheduleModeType.Cron when schedule.Cron?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length is not (5 or 6) =>
            RegistrationErrors.Invalid("A cron schedule needs a five- or six-field cron expression."),
        ScheduleModeType.Cron when !canReadCron(schedule.Cron) =>
            RegistrationErrors.Invalid($"The {KindName(schedule.Type)} schedule's cron expression '{schedule.Cron}' cannot be read."),
        ScheduleModeType.Cron when schedule.Every is not null => RegistrationErrors.Invalid("A cron schedule takes no interval."),
        ScheduleModeType.Adaptive when schedule.Every is not { } min || min < PipelineConstants.MinIntervalFor(schedule.Type)
                                   || schedule.MaxEvery is not { } max || max < min =>
            RegistrationErrors.Invalid(schedule.Type == WorkType.PostFollowUpCapture
                ? "An adaptive schedule needs a shortest interval of at least fifteen seconds and a longest at or above it."
                : "An adaptive schedule needs a shortest interval of at least five minutes and a longest at or above it."),
        _ => null,
    };
}
