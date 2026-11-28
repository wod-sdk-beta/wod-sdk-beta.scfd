using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Queries;

/// <summary>Projects SCFD broker inputs into the application search requests.</summary>
internal static class PostSearchQueryMapping
{
    internal static bool HasInitialSearchInputs(string? searchText, PostSearchMode? mode, PostSearchKind? kind,
        string? tag, PostSearchDateFilter? dateFilter, bool includeAnswer, PostSearchSourceFilter sourceFilter) =>
        searchText is not null || mode.HasValue || kind.HasValue || tag is not null || dateFilter is not null || includeAnswer
        || sourceFilter is not
        {
            IncludeSourceIds.Count: 0,
            ExcludeSourceIds.Count: 0,
            IncludeSourceGroupIds.Count: 0,
            ExcludeSourceGroupIds.Count: 0,
        };
}
