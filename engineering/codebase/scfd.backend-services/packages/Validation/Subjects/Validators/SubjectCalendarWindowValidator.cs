using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Subjects.Validators;

/// <summary>Validates a calendar window and its filters.</summary>
internal sealed class SubjectCalendarWindowValidator : AbstractValidator<SubjectCalendarWindow>
{
    /// <summary>Creates the validator.</summary>
    public SubjectCalendarWindowValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(window => window.From)
            .NotNull()
            .WithText(SubjectErrorTexts.CalendarDaysMissing);

        RuleFor(window => window.To)
            .NotNull()
            .WithText(SubjectErrorTexts.CalendarDaysMissing)
            .Must((window, to) => !(to < window.From))
            .WithText(SubjectErrorTexts.CalendarReversed)
            .Must((window, to, context) =>
            {
                context.MessageFormatter.AppendArgument("MaxDays", SubjectRouteConstants.MaxCalendarDays);
                return !(to?.DayNumber - window.From?.DayNumber > SubjectRouteConstants.MaxCalendarDays);
            })
            .WithText(SubjectErrorTexts.CalendarTooLong);

        RuleFor(window => window.Type)
            .MustBeSubjectType();

        RuleFor(window => window.Domain)
            .MustBeSubjectDomain();
    }
}
