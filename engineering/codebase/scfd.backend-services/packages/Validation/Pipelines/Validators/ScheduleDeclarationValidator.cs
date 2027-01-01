using System.Linq.Expressions;
using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Time.Parsers;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Pipelines.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines.Validators;

/// <summary>Validates one schedule row with its stage settings.</summary>
internal sealed class ScheduleDeclarationValidator : AbstractValidator<ScheduleDeclaration>
{
    private static readonly WorkType[] Stages = [WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture, WorkType.PostContentProcessing];

    /// <summary>Creates the validator.</summary>
    /// <param name="capabilities">What the host that runs the pipeline offers.</param>
    public ScheduleDeclarationValidator(IPipelineCapabilities capabilities)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(row => row.Type)
            .Must((_, type, context) =>
            {
                context.MessageFormatter.AppendArgument("Type", ScheduleValidationExtensions.NameOf(type));
                return PipelineConstants.SchedulableTypes.Contains(type);
            })
            .WithText(ScheduleErrorTexts.TypeUnschedulable)
            .DependentRules(() =>
            {
                RuleForCadence(capabilities);
                When(row => row.Stage is not null, () => RuleForStage(capabilities));
            });

        RuleFor(row => row.TimeZone)
            .Must((_, zone, context) =>
            {
                context.MessageFormatter.AppendArgument("TimeZone", zone);
                return IsZone(zone);
            })
            .WithText(ScheduleErrorTexts.TimeZoneUnknown);

        RuleFor(row => row.Window)
            .Must(window => window is null || window.Start != window.End)
            .WithText(ScheduleErrorTexts.WindowEmpty);
    }

    private void RuleForCadence(IPipelineCapabilities capabilities)
    {
        When(row => row.ModeType == ScheduleModeType.Interval, () =>
        {
            RuleFor(row => row.Every)
                .Must(IsAtOrAboveFloor)
                .WithText(ScheduleErrorTexts.IntervalTooShort)
                .When(row => row.Type != WorkType.PostFollowUpCapture, ApplyConditionTo.CurrentValidator)
                .Must(IsAtOrAboveFloor)
                .WithText(ScheduleErrorTexts.FollowUpIntervalTooShort)
                .Must((row, _, context) => HasSlot(row, context, capabilities))
                .WithText(ScheduleErrorTexts.IntervalNeverDue);

            RuleFor(row => row.Cron)
                .Null()
                .WithText(ScheduleErrorTexts.IntervalWithCron);
        });

        When(row => row.ModeType == ScheduleModeType.Adaptive, () =>
        {
            RuleFor(row => row.Every)
                .Must(IsAtOrAboveFloor)
                .WithText(ScheduleErrorTexts.AdaptiveIntervalTooShort)
                .When(row => row.Type != WorkType.PostFollowUpCapture, ApplyConditionTo.CurrentValidator)
                .Must(IsAtOrAboveFloor)
                .WithText(ScheduleErrorTexts.FollowUpAdaptiveIntervalTooShort)
                .Must((row, _, context) => HasSlot(row, context, capabilities))
                .WithText(ScheduleErrorTexts.IntervalNeverDue);

            RuleFor(row => row.MaxEvery)
                .Must((row, longest) => longest is not null && (row.Every is null || longest >= row.Every))
                .WithText(ScheduleErrorTexts.AdaptiveRangeInverted);
        });

        When(row => row.ModeType == ScheduleModeType.Cron, () =>
        {
            RuleFor(row => row.Cron)
                .Must(cron => cron?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length is 5 or 6)
                .WithText(ScheduleErrorTexts.CronFieldsMissing)
                .MustFitTrimmed(PipelineConstants.MaxCronLength)
                .Must((row, cron, context) =>
                {
                    NameRow(row, context);
                    return CronExpressions.TryParse(cron, out _);
                })
                .WithText(ScheduleErrorTexts.CronUnreadable)
                .Must((row, _, context) => row.Window is not null || HasSlot(row, context, capabilities))
                .WithText(ScheduleErrorTexts.CronNeverDue)
                .Must((row, _, context) => row.Window is null || HasSlot(row, context, capabilities))
                .WithText(ScheduleErrorTexts.CronOutsideWindow);

            RuleFor(row => row.Every)
                .Null()
                .WithText(ScheduleErrorTexts.CronWithInterval);
        });
    }

    private void RuleForStage(IPipelineCapabilities capabilities)
    {
        RuleFor(row => row.Stage!.CatalogUrl)
            .Null()
            .WithText(ScheduleErrorTexts.StageCatalogStated);

        RuleFor(row => row.Stage)
            .Must((row, _) => Stages.Contains(row.Type))
            .WithText(ScheduleErrorTexts.StageSettingForeign)
            .DependentRules(() => RuleForStageSettings(capabilities));
    }

    private void RuleForStageSettings(IPipelineCapabilities capabilities)
    {
        RuleFor(row => row.Stage!.BatchSize)
            .InclusiveBetween(1, PipelineConstants.MaxPostFollowUpCaptureBatch)
            .WithText(ScheduleErrorTexts.FollowUpBatchOutOfRange)
            .When(row => row.Type == WorkType.PostFollowUpCapture, ApplyConditionTo.CurrentValidator)
            .InclusiveBetween(1, PipelineConstants.MaxItemsCap)
            .WithText(ScheduleErrorTexts.ProcessingBatchOutOfRange)
            .When(row => row.Type == WorkType.PostContentProcessing, ApplyConditionTo.CurrentValidator);

        RuleForSetting(row => row.Stage!.WalkType, WorkType.PostPreviewCapture);

        RuleForSetting(row => row.Stage!.GapMs, WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture)
            .InclusiveBetween(0, PipelineConstants.MaxGapMs)
            .WithText(ScheduleErrorTexts.GapOutOfRange);

        RuleForSetting(row => row.Stage!.Parallel, WorkType.PostFollowUpCapture)
            .InclusiveBetween(1, PipelineConstants.MaxParallel)
            .WithText(ScheduleErrorTexts.ParallelOutOfRange);

        RuleForSetting(row => row.Stage!.PublishedSinceUtc, WorkType.PostContentProcessing);

        RuleForSetting(row => row.Stage!.TitleContains, WorkType.PostContentProcessing)
            .MaximumLength(PipelineConstants.MaxTitleFilterLength)
            .MustBeStorableText();

        RuleForSetting(row => row.Stage!.Processor, WorkType.PostContentProcessing)
            .MaximumLength(PipelineConstants.MaxStageKeyLength)
            .Must(processor => processor is null or ICaptureProcessor.DefaultKey || capabilities.HasProcessor(processor))
            .WithText(ScheduleErrorTexts.ProcessorUnknown);

        RuleForSetting(row => row.Stage!.Model, WorkType.PostContentProcessing)
            .MaximumLength(PipelineConstants.MaxStageKeyLength)
            .MustBeStorableText()
            .Must((row, model) => string.IsNullOrWhiteSpace(model) || !IsDefaultProcessor(row))
            .WithText(ScheduleErrorTexts.ModelUnused);

        RuleForSetting(row => row.Stage!.PromptVersion, WorkType.PostContentProcessing)
            .GreaterThan(0)
            .WithText(ScheduleErrorTexts.PromptVersionNotPositive)
            .Must((row, version) => version is null || !IsDefaultProcessor(row))
            .WithText(ScheduleErrorTexts.ModelUnused);
    }

    /// <summary>Starts the rule of a setting that only some work kinds take.</summary>
    private IRuleBuilderOptions<ScheduleDeclaration, TSetting> RuleForSetting<TSetting>(
        Expression<Func<ScheduleDeclaration, TSetting>> setting,
        params WorkType[] types)
    {
        return RuleFor(setting)
            .Must((row, value) => value is null || types.Contains(row.Type))
            .WithText(ScheduleErrorTexts.StageSettingForeign);
    }

    private static bool IsDefaultProcessor(ScheduleDeclaration row)
    {
        return (row.Stage!.Processor ?? ICaptureProcessor.DefaultKey) == ICaptureProcessor.DefaultKey;
    }

    private static bool IsZone(string? zone)
    {
        return zone is not null && TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _);
    }

    /// <summary>Whether an interval keeps its kind's floor, which the rule's text names.</summary>
    private static bool IsAtOrAboveFloor(
        ScheduleDeclaration row,
        TimeSpan? every,
        ValidationContext<ScheduleDeclaration> context)
    {
        var floor = PipelineConstants.MinIntervalFor(row.Type);
        context.MessageFormatter.AppendArgument("MinMinutes", (int)floor.TotalMinutes).AppendArgument("MinSeconds", (int)floor.TotalSeconds);
        return every >= floor;
    }

    /// <summary>Whether the row falls due; a row another rule refuses passes.</summary>
    private static bool HasSlot(
        ScheduleDeclaration row,
        ValidationContext<ScheduleDeclaration> context,
        IPipelineCapabilities capabilities)
    {
        NameRow(row, context);
        return !IsZone(row.TimeZone) || row.Window is { } window && window.Start == window.End || capabilities.HasSlot(row);
    }

    private static void NameRow(ScheduleDeclaration row, ValidationContext<ScheduleDeclaration> context)
    {
        context.MessageFormatter.AppendArgument("Kind", WorkTypeTexts.Of(row.Type)).AppendArgument("Cron", row.Cron);
    }
}
