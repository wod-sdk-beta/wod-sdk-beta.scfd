using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Subjects.Validators;

/// <summary>Validates which of a subject's posts a caller asks for.</summary>
internal sealed class SubjectPostsPageValidator : AbstractValidator<SubjectPostsPage>
{
    /// <summary>Creates the validator.</summary>
    public SubjectPostsPageValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(page => page.Year)
            .MustBeSubjectYear();

        RuleFor(page => page.Role)
            .Must((_, role, context) =>
            {
                context.MessageFormatter.AppendArgument("Roles", SubjectQueryRules.RoleNames);
                return SubjectQueryRules.TryRead<SubjectRoleType>(role, out var _);
            })
            .WithText(SubjectErrorTexts.RoleUnknown);

        RuleFor(page => page.Limit)
            .InclusiveBetween(1, SubjectRouteConstants.MaxPostsLimit)
            .WithText(RequestLimitErrorTexts.OutOfRange);
    }
}
