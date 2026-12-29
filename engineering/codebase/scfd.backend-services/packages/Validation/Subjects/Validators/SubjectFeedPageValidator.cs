using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Subjects.Validators;

/// <summary>Validates which changes of the subject feed a caller asks for.</summary>
internal sealed class SubjectFeedPageValidator : AbstractValidator<SubjectFeedPage>
{
    /// <summary>Creates the validator.</summary>
    public SubjectFeedPageValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(page => page.Type)
            .MustBeSubjectType();

        RuleFor(page => page.Domain)
            .MustBeSubjectDomain();

        RuleFor(page => page.Limit)
            .InclusiveBetween(1, SubjectRouteConstants.MaxEventsLimit)
            .WithText(RequestLimitErrorTexts.OutOfRange);
    }
}
