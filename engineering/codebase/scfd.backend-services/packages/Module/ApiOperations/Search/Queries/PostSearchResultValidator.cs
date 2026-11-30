using FluentValidation;
using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Pagination.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;

internal sealed class PostSearchResultValidator : AbstractValidator<AppResult<PostSearchResult>>
{
    public PostSearchResultValidator()
    {
        RuleFor(result => result)
            .Must(result => result is not AppResult<PostSearchResult>.Success { Data: var page }
                || page.SearchId != Guid.Empty
                    && page.PageSize is >= PaginationConstants.MinPageSize and <= PaginationConstants.MaxPageSize
                    && page.PageToken >= PaginationConstants.FirstPageIndex
                    && page.Hits.Count <= page.PageSize
                    && page.NextPageToken == (page.HasMore ? (int?)page.PageToken + 1 : null));
    }
}
