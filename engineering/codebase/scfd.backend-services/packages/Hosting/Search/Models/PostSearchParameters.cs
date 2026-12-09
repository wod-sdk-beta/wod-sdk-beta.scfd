using WoW.Two.Sdk.Beta.Be.Foundation.Paging.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Pagination.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Search.Models;

/// <summary>Binds the search query string, including repeated source and publisher IDs.</summary>
public class PostSearchParameters
{

    /// <inheritdoc cref="PostSearchQuery.SearchText"/>
    public string? SearchText { get; set; }

    /// <inheritdoc cref="PostSearchQuery.ModeType"/>
    public PostSearchModeType? ModeType { get; set; }

    /// <inheritdoc cref="PostSearchSourceFilter.IncludePostSourceIds"/>
    public Guid[] IncludePostSourceIds { get; set; } = [];

    /// <inheritdoc cref="PostSearchSourceFilter.ExcludePostSourceIds"/>
    public Guid[] ExcludePostSourceIds { get; set; } = [];

    /// <inheritdoc cref="PostSearchSourceFilter.IncludePostPublisherIds"/>
    public Guid[] IncludePostPublisherIds { get; set; } = [];

    /// <inheritdoc cref="PostSearchSourceFilter.ExcludePostPublisherIds"/>
    public Guid[] ExcludePostPublisherIds { get; set; } = [];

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
        var postSourceFilter = new PostSearchSourceFilter
        {
            IncludePostSourceIds = parameters.IncludePostSourceIds,
            ExcludePostSourceIds = parameters.ExcludePostSourceIds,
            IncludePostPublisherIds = parameters.IncludePostPublisherIds,
            ExcludePostPublisherIds = parameters.ExcludePostPublisherIds,
        };

        var pageToken = parameters.PageToken ?? PaginationConstants.FirstPageIndex;

        if (parameters.SearchId is { } searchId)
        {
            return new PostSearchReadSavedPageQuery
            {
                
                SearchId = searchId,
                PageToken = pageToken,
                PageSize = parameters.PageSize,
                ListingType = realEstate?.Type,
                Caller = caller,
                HasInitialSearchInputs = PostSearchQueryMapping.HasInitialSearchInputs(parameters.SearchText,
                    parameters.ModeType, kind, parameters.Tag, parameters.DateFilter, parameters.ShouldIncludeAnswer, postSourceFilter)
                    || realEstate?.TransactionType is not null || realEstate?.PropertyUseType is not null,
                HasRepeatedDateFields = hasRepeatedDateFields,
            };
        }

        return new PostSearchStartQuery
        {
            
            SearchText = parameters.SearchText ?? string.Empty,
            ModeType = parameters.ModeType ?? PostSearchModeType.Text,
            PostSourceFilter = postSourceFilter,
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
