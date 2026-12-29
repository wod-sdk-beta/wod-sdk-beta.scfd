using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Domain.Pagination.Constants;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Models;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Validators;

/// <summary>Validates a read of a saved search's page.</summary>
internal sealed class PostSearchSavedPageValidator : AbstractValidator<PostSearchSavedPage>
{
    /// <summary>Creates the validator.</summary>
    public PostSearchSavedPageValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(page => page.HasRepeatedDateFields)
            .Equal(false)
            .WithText(PostSearchErrorTexts.DateFilterRepeated)
            .OverridePropertyName("dateFilter");

        RuleFor(page => page.SearchId)
            .NotEmpty();

        RuleFor(page => page.HasInitialSearchInputs)
            .Equal(false)
            .WithText(PostSearchErrorTexts.SavedPageTakesNoFilters)
            .OverridePropertyName(nameof(PostSearchSavedPage.SearchId));

        RuleFor(page => page.PageToken)
            .GreaterThanOrEqualTo(PagingConstants.FirstPageIndex);

        RuleFor(page => page.PageSize)
            .InclusiveBetween(PagingConstants.MinPageSize, PaginationConstants.MaxPageSize);
    }
}
