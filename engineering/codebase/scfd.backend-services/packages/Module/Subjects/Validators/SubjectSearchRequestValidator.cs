using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Search.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Validators;

/// <summary>Validates the operator's subject search, which always names what to find.</summary>
internal sealed class SubjectSearchRequestValidator : AbstractValidator<SubjectSearchRequest>
{
    /// <summary>Creates the validator.</summary>
    public SubjectSearchRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(request => request.Query)
            .Must((_, query, context) =>
            {
                context.MessageFormatter.AppendArgument("MaxLength", SubjectQueryRules.MaxQueryLength);
                return !string.IsNullOrWhiteSpace(query);
            })
            .WithText(SubjectErrorTexts.QueryLength)
            .MustFitTrimmed(SubjectQueryRules.MaxQueryLength)
            .WithText(SubjectErrorTexts.QueryLength)
            .MustBeStorableText()
            .MustBeSearchableText();

        RuleFor(request => request.SubjectType)
            .MustBeSubjectType();

        RuleFor(request => request.Domain)
            .MustBeSubjectDomain();

        RuleFor(request => request.Limit)
            .InclusiveBetween(1, SubjectRouteConstants.MaxSearchLimit)
            .WithText(RequestLimitErrorTexts.OutOfRange);
    }
}
