using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;
using WoD.Sdk.Beta.Be.Scfd.Subjects;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Validators;

/// <summary>Validates a subject search, which names no target.</summary>
internal sealed class SearchSubjectsQueryValidator : AbstractValidator<SearchSubjectsQuery>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="page">The rules of what was sent.</param>
    public SearchSubjectsQueryValidator(FluentValidation.IValidator<SubjectSearchPage> page)
    {
        this.RuleForPayload(query => query.Page, page);
    }
}
