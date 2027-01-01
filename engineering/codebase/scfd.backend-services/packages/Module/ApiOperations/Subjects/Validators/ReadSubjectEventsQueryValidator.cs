using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;
using WoD.Sdk.Beta.Be.Scfd.Subjects;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Validators;

/// <summary>Validates a read of the change feed, which names no target.</summary>
internal sealed class ReadSubjectEventsQueryValidator : AbstractValidator<ReadSubjectEventsQuery>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="page">The rules of what was sent.</param>
    public ReadSubjectEventsQueryValidator(FluentValidation.IValidator<SubjectFeedPage> page)
    {
        this.RuleForPayload(query => query.Page, page);
    }
}
