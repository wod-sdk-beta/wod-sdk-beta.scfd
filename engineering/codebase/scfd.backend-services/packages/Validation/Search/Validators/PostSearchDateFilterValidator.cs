using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Search.Validators;

/// <summary>Validates the date range of a new search.</summary>
internal sealed class PostSearchDateFilterValidator : AbstractValidator<PostSearchDateFilter>
{
    /// <summary>Creates the validator.</summary>
    public PostSearchDateFilterValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(dates => dates.Type)
            .Must(type => type is { } value && Enum.IsDefined(value))
            .WithText(PostSearchErrorTexts.DateTypeUnknown);

        RuleFor(dates => dates.Start)
            .Must((dates, start) => start is not null || dates.End is not null)
            .WithText(PostSearchErrorTexts.DateRangeEmpty);

        RuleFor(dates => dates.End)
            .Must((dates, end) => !(end < dates.Start))
            .WithText(PostSearchErrorTexts.DateRangeReversed);
    }
}
