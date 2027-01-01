using System.Linq.Expressions;
using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Pipelines.Validators;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines.Extensions;

/// <summary>Validates the list of a pipeline's schedule rows.</summary>
internal static class ScheduleValidationExtensions
{
    /// <summary>Validates each row, one row per work kind, and one way to capture.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="validator">The validator of the type that holds the rows.</param>
    /// <param name="schedules">The member that holds the rows.</param>
    /// <param name="capabilities">What the host that runs the pipeline offers.</param>
    internal static void RuleForSchedules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, IEnumerable<ScheduleDeclaration>>> schedules,
        IPipelineCapabilities capabilities)
    {
        validator
            .RuleFor(schedules)
            .NotNull()
            .MustHaveAtMost(PipelineConstants.SchedulableTypes.Count)
            .DependentRules(() =>
            {
                // A list rule that stops leaves out the rows after the first broken one.
                validator.RuleForEach(schedules)
                    .Cascade(CascadeMode.Continue)
                    .NotNull()
                    .SetValidator(new ScheduleDeclarationValidator(capabilities));

                validator.RuleFor(schedules)
                    .Custom(ReportRepeats);

                validator.RuleFor(schedules)
                    .Must(rows => !(rows.Any(IsCapture) && rows.Any(IsStage)))
                    .WithText(PipelineErrorTexts.SchedulePathsConflict);
            });
    }

    private static void ReportRepeats<T>(IEnumerable<ScheduleDeclaration> rows, ValidationContext<T> context)
    {
        var types = new HashSet<WorkType>();
        foreach (var (index, row) in rows.Index())
            if (row is not null && !types.Add(row.Type))
                context.AddFailure($"{context.PropertyPath}[{index}].{nameof(row.Type)}", ScheduleErrorTexts.TypeRepeated, ("Type", NameOf(row.Type)));
    }

    /// <summary>Returns the name of a work kind, or the number itself when no member has it.</summary>
    internal static object NameOf(WorkType type)
    {
        return Enum.IsDefined(type) ? WorkTypeTexts.Of(type) : type;
    }

    private static bool IsCapture(ScheduleDeclaration? row)
    {
        return IsLive(row) && row!.Type == WorkType.Capture;
    }

    private static bool IsStage(ScheduleDeclaration? row)
    {
        return IsLive(row)
            && row!.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture && row.Stage?.IsDisabled is not true;
    }

    private static bool IsLive(ScheduleDeclaration? row)
    {
        return row is { IsEnabled: true } && row.ModeType != ScheduleModeType.Manual;
    }
}
