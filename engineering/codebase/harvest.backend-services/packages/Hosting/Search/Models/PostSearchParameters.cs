using WoW.Two.Sdk.Beta.Be.Foundation.Paging.Models;
using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Pagination.Constants;
using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Queries;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Search.Models;

/// <summary>Binds the search query string, including repeated source and group IDs.</summary>
public class PostSearchParameters
{
    /// <inheritdoc cref="PostSearchQuery.ContainerId"/>
    public Guid ContainerId { get; set; }

    /// <inheritdoc cref="PostSearchQuery.SearchText"/>
    public string? SearchText { get; set; }

    /// <inheritdoc cref="PostSearchQuery.Mode"/>
    public PostSearchMode? Mode { get; set; }

    /// <inheritdoc cref="PostSearchSourceFilter.IncludeSourceIds"/>
    public Guid[] IncludeSourceIds { get; set; } = [];

    /// <inheritdoc cref="PostSearchSourceFilter.ExcludeSourceIds"/>
    public Guid[] ExcludeSourceIds { get; set; } = [];

    /// <inheritdoc cref="PostSearchSourceFilter.IncludeSourceGroupIds"/>
    public Guid[] IncludeSourceGroupIds { get; set; } = [];

    /// <inheritdoc cref="PostSearchSourceFilter.ExcludeSourceGroupIds"/>
    public Guid[] ExcludeSourceGroupIds { get; set; } = [];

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

    /// <inheritdoc cref="PostSearchQuery.IncludeAnswer"/>
    public bool IncludeAnswer { get; set; }
}

internal static class PostSearchParametersExtensions
{
    internal static IQuery<AppResult<PostSearchResult>> ToQuery(
        this PostSearchParameters parameters,
        Caller? caller,
        bool hasRepeatedDateFields,
        PostSearchKind? kind = null,
        RealEstateSearchFilter? realEstate = null)
    {
        var sourceFilter = new PostSearchSourceFilter
        {
            IncludeSourceIds = parameters.IncludeSourceIds,
            ExcludeSourceIds = parameters.ExcludeSourceIds,
            IncludeSourceGroupIds = parameters.IncludeSourceGroupIds,
            ExcludeSourceGroupIds = parameters.ExcludeSourceGroupIds,
        };

        var pageToken = parameters.PageToken ?? PaginationConstants.FirstPageIndex;

        if (parameters.SearchId is { } searchId)
        {
            return new PostSearchReadSavedPageQuery
            {
                ContainerId = parameters.ContainerId,
                SearchId = searchId,
                PageToken = pageToken,
                PageSize = parameters.PageSize,
                ListingType = realEstate?.Type,
                Caller = caller,
                HasInitialSearchInputs = PostSearchQueryMapping.HasInitialSearchInputs(parameters.SearchText,
                    parameters.Mode, kind, parameters.Tag, parameters.DateFilter, parameters.IncludeAnswer, sourceFilter)
                    || realEstate?.Transaction is not null || realEstate?.PropertyUse is not null,
                HasRepeatedDateFields = hasRepeatedDateFields,
            };
        }

        return new PostSearchStartQuery
        {
            ContainerId = parameters.ContainerId,
            SearchText = parameters.SearchText ?? string.Empty,
            Mode = parameters.Mode ?? PostSearchMode.Text,
            SourceFilter = sourceFilter,
            Kind = kind,
            Tag = parameters.Tag,
            DateFilter = parameters.DateFilter,
            RealEstate = realEstate,
            Pagination = new IndexedPaginationModel
            {
                PageIndex = pageToken,
                PageSize = parameters.PageSize ?? PaginationConstants.DefaultPageSize,
            },
            IncludeAnswer = parameters.IncludeAnswer,
            Caller = caller,
            HasRepeatedDateFields = hasRepeatedDateFields,
        };
    }
}
