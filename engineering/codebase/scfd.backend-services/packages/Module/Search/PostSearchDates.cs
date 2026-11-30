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

    internal static PostSearchSort SortBy(PostSearchCriteria query) => query.DateFilter?.Type switch
    {
        PostSearchDateType.PostDate => PostSearchSort.PostDate,
        PostSearchDateType.CollectedDate => PostSearchSort.CollectedDate,
        PostSearchDateType.EventDate => PostSearchSort.EventDate,
        _ => PostSearchSort.Relevance,
    };

    // These stable sorts preserve the caller's relevance order among matches on the same date.
    internal static IEnumerable<SearchMatch> Order(IEnumerable<SearchMatch> matches, PostSearchSort sortBy) => sortBy switch
    {
        PostSearchSort.PostDate or PostSearchSort.CollectedDate => matches.OrderByDescending(match => match.SortDate),
        PostSearchSort.EventDate => matches.OrderBy(match => match.SortDate),
        _ => matches,
    };
}
