using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Search.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Subjects.Validators;

/// <summary>Validates a subject search.</summary>
internal sealed class SubjectSearchPageValidator : AbstractValidator<SubjectSearchPage>
{
    /// <summary>Creates the validator.</summary>
    public SubjectSearchPageValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(page => page.SearchText)
            .MustFitTrimmed(SubjectQueryRules.MaxQueryLength)
            .WithText(SubjectErrorTexts.QueryLength)
            .MustBeStorableText()
            .MustBeSearchableText()
            .OverridePropertyName(SubjectRouteConstants.QueryParameter);

        RuleFor(page => page.Year)
            .MustBeSubjectYear();

        RuleFor(page => page.Type)
            .MustBeSubjectType();

        RuleFor(page => page.Domain)
            .MustBeSubjectDomain();

        RuleFor(page => page.Limit)
            .InclusiveBetween(1, SubjectRouteConstants.MaxSearchLimit)
            .WithText(RequestLimitErrorTexts.OutOfRange);

        RuleFor(page => page.Cursor)
            .Must((page, cursor) => string.IsNullOrEmpty(cursor) || SubjectQueryRules.Text(page.SearchText) is null)
            .WithText(SubjectErrorTexts.CursorWithQuery)
            .Must(cursor => SubjectListCursor.TryDecode(cursor, out _, out _))
            .WithText(SubjectErrorTexts.CursorInvalid);
    }
}
