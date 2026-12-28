using FluentValidation;
using WoD.Sdk.Beta.Be.Scfd.Domain.Pagination.Constants;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;

internal sealed class PostSearchResultValidator : AbstractValidator<AppResult<PostSearchResult>>
{
    public PostSearchResultValidator()
    {
        RuleFor(result => result)
            .Must(result => result is not AppResult<PostSearchResult>.Success { Data: var page }
                || page.SearchId != Guid.Empty
                    && page.PageSize is >= PagingConstants.MinPageSize and <= PaginationConstants.MaxPageSize
                    && page.PageToken >= PagingConstants.FirstPageIndex
                    && page.Hits.Count <= page.PageSize
                    && page.NextPageToken == (page.HasMore ? (int?)page.PageToken + 1 : null));
    }
}
