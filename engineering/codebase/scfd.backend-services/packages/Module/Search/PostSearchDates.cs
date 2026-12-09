using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;

internal static class PostSearchDates
{
    internal static AppError? Validate(PostSearchDateFilter? dates)
    {
        if (dates is null)
            return null;
        if (dates.Type is not { } type || !Enum.IsDefined(type))
            return AppErrorFactory.Validation("Choose postDate, collectedDate or eventDate for dateFilter.type.");
        if (dates is { Start: null, End: null } || dates.Start > dates.End)
            return AppErrorFactory.Validation("A date range needs a start or end, in chronological order.");

        return null;
    }

    internal static PostSearchSortType SortBy(PostSearchCriteria query) => query.DateFilter?.Type switch
    {
        PostSearchDateType.PostDate => PostSearchSortType.PostDate,
        PostSearchDateType.CollectedDate => PostSearchSortType.CollectedDate,
        PostSearchDateType.EventDate => PostSearchSortType.EventDate,
        _ => PostSearchSortType.Relevance,
    };

    // These stable sorts preserve the caller's relevance order among matches on the same date.
    internal static IEnumerable<SearchMatch> Order(IEnumerable<SearchMatch> matches, PostSearchSortType sortBy) => sortBy switch
    {
        PostSearchSortType.PostDate or PostSearchSortType.CollectedDate => matches.OrderByDescending(match => match.SortDate),
        PostSearchSortType.EventDate => matches.OrderBy(match => match.SortDate),
        _ => matches,
    };
}
