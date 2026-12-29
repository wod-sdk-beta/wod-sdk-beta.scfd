using WoD.Sdk.Beta.Be.Foundation.Paging.Models;
using WoD.Sdk.Beta.Be.Scfd.Domain.Pagination.Constants;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Search.Models;

/// <summary>Binds the search query string, including repeated source and publisher IDs.</summary>
public class PostSearchParameters
{

    /// <inheritdoc cref="PostSearchQuery.SearchText"/>
    public string? SearchText { get; set; }

    /// <inheritdoc cref="PostSearchQuery.ModeType"/>
    public PostSearchModeType? ModeType { get; set; }

    /// <inheritdoc cref="PostSearchSourceFilter.IncludeContentSourceIds"/>
    public Guid[] IncludeContentSourceIds { get; set; } = [];

    /// <inheritdoc cref="PostSearchSourceFilter.ExcludeContentSourceIds"/>
    public Guid[] ExcludeContentSourceIds { get; set; } = [];

    /// <inheritdoc cref="PostSearchSourceFilter.IncludeContentPublisherIds"/>
    public Guid[] IncludeContentPublisherIds { get; set; } = [];

    /// <inheritdoc cref="PostSearchSourceFilter.ExcludeContentPublisherIds"/>
    public Guid[] ExcludeContentPublisherIds { get; set; } = [];

    /// <inheritdoc cref="PostSearchQuery.Tag"/>
    public string? Tag { get; set; }

    /// <inheritdoc cref="PostSearchQuery.DateFilter"/>
    public PostSearchDateFilter? DateFilter { get; set; }

    /// <summary>Gets or sets the page size. Omission uses five or the saved search's page size.</summary>
    public int? PageSize { get; set; }

    /// <summary>Gets or sets the zero-based page index. Omission reads page zero.</summary>
    public int? PageToken { get; set; }

    /// <inheritdoc cref="PostSearchQuery.SearchId"/>
    public Guid? SearchId { get; set; }

    /// <inheritdoc cref="PostSearchQuery.ShouldIncludeAnswer"/>
    public bool ShouldIncludeAnswer { get; set; }
}

internal static class PostSearchParametersExtensions
{
    internal static IQuery<AppResult<PostSearchResult>> ToQuery(
        this PostSearchParameters parameters,
        Caller? caller,
        bool hasRepeatedDateFields,
        PostSearchType? kind = null,
        RealEstateSearchFilter? realEstate = null)
    {
        var contentSourceFilter = new PostSearchSourceFilter
        {
            IncludeContentSourceIds = parameters.IncludeContentSourceIds,
            ExcludeContentSourceIds = parameters.ExcludeContentSourceIds,
            IncludeContentPublisherIds = parameters.IncludeContentPublisherIds,
            ExcludeContentPublisherIds = parameters.ExcludeContentPublisherIds,
        };

        var pageToken = parameters.PageToken ?? PagingConstants.FirstPageIndex;

        if (parameters.SearchId is { } searchId)
        {
            return new PostSearchReadSavedPageQuery
            {
                Page = new PostSearchSavedPage
                {
                    SearchId = searchId,
                    PageToken = pageToken,
                    PageSize = parameters.PageSize,
                    HasInitialSearchInputs = PostSearchQueryMapping.HasInitialSearchInputs(parameters.SearchText,
                        parameters.ModeType, kind, parameters.Tag, parameters.DateFilter, parameters.ShouldIncludeAnswer,
                        contentSourceFilter) || realEstate?.TransactionType is not null || realEstate?.PropertyUseType is not null,
                    HasRepeatedDateFields = hasRepeatedDateFields,
                },
                ListingType = realEstate?.Type,
                Caller = caller,
            };
        }

        return new PostSearchStartQuery
        {
            
            SearchText = parameters.SearchText ?? string.Empty,
            ModeType = parameters.ModeType ?? PostSearchModeType.Text,
            ContentSourceFilter = contentSourceFilter,
            Type = kind,
            Tag = parameters.Tag,
            DateFilter = parameters.DateFilter,
            RealEstate = realEstate,
            Pagination = new IndexedPaginationModel
            {
                PageIndex = pageToken,
                PageSize = parameters.PageSize ?? PaginationConstants.DefaultPageSize,
            },
            ShouldIncludeAnswer = parameters.ShouldIncludeAnswer,
            Caller = caller,
            HasRepeatedDateFields = hasRepeatedDateFields,
        };
    }
}
