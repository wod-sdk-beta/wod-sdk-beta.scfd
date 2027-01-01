using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Search;

internal static class PostSearchDates
{
    internal static PostSearchSortType SortBy(PostSearchCriteria query)
    {
        return query.DateFilter?.Type switch
        {
            PostSearchDateType.PostDate => PostSearchSortType.PostDate,
            PostSearchDateType.CollectedDate => PostSearchSortType.CollectedDate,
            PostSearchDateType.EventDate => PostSearchSortType.EventDate,
            _ => PostSearchSortType.Relevance,
        };
    }

    // These stable sorts preserve the caller's relevance order among matches on the same date.
    internal static IEnumerable<SearchMatch> Order(IEnumerable<SearchMatch> matches, PostSearchSortType sortBy)
    {
        return sortBy switch
        {
            PostSearchSortType.PostDate or PostSearchSortType.CollectedDate => matches.OrderByDescending(match => match.SortDate),
            PostSearchSortType.EventDate => matches.OrderBy(match => match.SortDate),
            _ => matches,
        };
    }
}
