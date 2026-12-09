using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;

/// <summary>Projects SCFD broker inputs into the application search requests.</summary>
internal static class PostSearchQueryMapping
{
    internal static bool HasInitialSearchInputs(string? searchText, PostSearchModeType? mode, PostSearchType? kind,
        string? tag, PostSearchDateFilter? dateFilter, bool includeAnswer, PostSearchSourceFilter postSourceFilter) =>
        searchText is not null || mode.HasValue || kind.HasValue || tag is not null || dateFilter is not null || includeAnswer
        || postSourceFilter is not
        {
            IncludePostSourceIds.Count: 0,
            ExcludePostSourceIds.Count: 0,
            IncludePostPublisherIds.Count: 0,
            ExcludePostPublisherIds.Count: 0,
        };
}
