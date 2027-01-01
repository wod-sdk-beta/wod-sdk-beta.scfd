using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;
using WoD.Sdk.Beta.Be.Scfd.Subjects;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Validators;

/// <summary>Validates a calendar read, which names no target.</summary>
internal sealed class ReadSubjectCalendarQueryValidator : AbstractValidator<ReadSubjectCalendarQuery>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="window">The rules of what was sent.</param>
    public ReadSubjectCalendarQueryValidator(FluentValidation.IValidator<SubjectCalendarWindow> window)
    {
        this.RuleForPayload(query => query.Window, window);
    }
}
