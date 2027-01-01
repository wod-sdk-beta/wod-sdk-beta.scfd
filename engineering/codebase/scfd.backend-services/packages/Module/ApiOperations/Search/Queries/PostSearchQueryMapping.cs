using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;

/// <summary>Projects SCFD broker inputs into the application search requests.</summary>
internal static class PostSearchQueryMapping
{
    internal static bool HasInitialSearchInputs(
        string? searchText,
        PostSearchModeType? mode,
        PostSearchType? kind,
        string? tag,
        PostSearchDateFilter? dateFilter,
        bool includeAnswer,
        PostSearchSourceFilter contentSourceFilter)
    {
        return searchText is not null || mode.HasValue || kind.HasValue || tag is not null || dateFilter is not null || includeAnswer
            || contentSourceFilter is not
            {
                IncludeContentSourceIds.Count: 0,
                ExcludeContentSourceIds.Count: 0,
                IncludeContentPublisherIds.Count: 0,
                ExcludeContentPublisherIds.Count: 0,
            };
    }
}
