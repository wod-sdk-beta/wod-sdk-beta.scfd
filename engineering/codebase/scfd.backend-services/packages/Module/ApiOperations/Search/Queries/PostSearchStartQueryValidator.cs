using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Domain.Pagination.Constants;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Scfd.Search.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Search.Validators;
using WoD.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;

/// <summary>Validates a new search; its field paths are the query parameters' names.</summary>
/// <seealso cref="PostSearchSourceFilterValidator"/>
/// <seealso cref="RealEstateSearchFilterValidator"/>
/// <seealso cref="PostSearchDateFilterValidator"/>
internal sealed class PostSearchStartQueryValidator : AbstractValidator<PostSearchStartQuery>
{
    /// <summary>Creates the validator.</summary>
    public PostSearchStartQueryValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(query => query.HasRepeatedDateFields)
            .Equal(false)
            .WithText(PostSearchErrorTexts.DateFilterRepeated)
            .OverridePropertyName("dateFilter");

        RuleFor(query => query.Pagination.PageSize)
            .InclusiveBetween(PagingConstants.MinPageSize, PaginationConstants.MaxPageSize)
            .OverridePropertyName(nameof(PostSearchQuery.PageSize));

        RuleFor(query => query.Pagination.PageIndex)
            .GreaterThanOrEqualTo(PagingConstants.FirstPageIndex)
            .Equal(PagingConstants.FirstPageIndex)
            .WithText(PostSearchErrorTexts.NewSearchPageToken)
            .OverridePropertyName(nameof(PostSearchQuery.PageToken));

        RuleFor(query => query.ContentSourceFilter)
            .NotNull()
            .SetValidator(new PostSearchSourceFilterValidator())
            .OverridePropertyName(string.Empty);

        // A listing search may browse by its filters alone; every other one reads a text.
        RuleFor(query => query.SearchText)
            .NotEmpty()
            .When(query => query.RealEstate is null || query.ModeType != PostSearchModeType.Text, ApplyConditionTo.CurrentValidator)
            .MaximumLength(PostSearchQuery.MaxSearchTextLength)
            .MustBeStorableText()
            .MustBeSearchableText();

        RuleFor(query => query.ModeType)
            .IsInEnum();

        RuleFor(query => query.ShouldIncludeAnswer)
            .Must((query, isIncluded) => !isIncluded || query.ModeType == PostSearchModeType.Ai)
            .WithText(PostSearchErrorTexts.AnswersNeedAiMode);

        RuleFor(query => query.RealEstate!)
            .SetValidator(new RealEstateSearchFilterValidator())
            .OverridePropertyName(string.Empty);

        // A repeated date field leaves the date filter half read, so only the repeat is named.
        RuleFor(query => query.DateFilter)
            .Must(dates => dates?.Type != PostSearchDateType.EventDate)
            .WithText(PostSearchErrorTexts.ListingEventDate)
            .When(query => query.RealEstate is not null && !query.HasRepeatedDateFields)
            .OverridePropertyName("DateFilter.Type");

        RuleFor(query => query.Type)
            .IsInEnum()
            .WithText(PostSearchErrorTexts.KindInvalid);

        RuleFor(query => query.Tag)
            .MaximumLength(PostSearchQuery.MaxTagLength)
            .MustBeStorableText();

        RuleFor(query => query.DateFilter!)
            .SetValidator(new PostSearchDateFilterValidator())
            .When(query => !query.HasRepeatedDateFields);
    }
}
