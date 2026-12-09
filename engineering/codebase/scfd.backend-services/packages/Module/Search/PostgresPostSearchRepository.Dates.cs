using Npgsql;
using NpgsqlTypes;
using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;

internal sealed partial class PostgresPostSearchRepository
{
    private static readonly string WithEventDate = $"""
        JOIN LATERAL (
            SELECT min(span.starts) AS starts
            FROM scfd.search_event_spans(p.base->'dates', (
                SELECT x.answer->'occurrences'
                FROM scfd.post_extractions x
                WHERE x.post_id = p.id AND x.use_case = 'extract-event'
                  AND x.status = 'done' AND x.role IN ('announcement', 'update', 'report')
                  AND x.content_hash = {PostTagsContent.SqlHash("p.base")}
            )) span
            WHERE (@dateStart IS NULL OR span.ends >= @dateStart)
              AND (@dateEnd IS NULL OR span.starts <= @dateEnd)
        ) matching_event ON matching_event.starts IS NOT NULL
        """;

    private static string DateJoin(PostSearchSortType sort) => sort == PostSearchSortType.EventDate ? WithEventDate : "";

    private static string DateFilter(PostSearchSortType sort) => sort switch
    {
        PostSearchSortType.PostDate => TimestampFilter("p.published_at"),
        PostSearchSortType.CollectedDate => TimestampFilter("p.first_seen_at"),
        PostSearchSortType.EventDate => "AND (p.kind = 'event' OR t.subject_type = 'event')",
        _ => "",
    };

    private static string TimestampFilter(string timestamp) => $"""
        AND {timestamp} IS NOT NULL
        AND (@dateStart IS NULL OR {timestamp} >= (@dateStart::timestamp AT TIME ZONE 'UTC'))
        AND (@dateEnd IS NULL OR {timestamp} < ((@dateEnd + 1)::timestamp AT TIME ZONE 'UTC'))
        """;

    private static string SortDate(PostSearchSortType sort) => sort switch
    {
        PostSearchSortType.PostDate => "p.published_at",
        PostSearchSortType.CollectedDate => "p.first_seen_at",
        PostSearchSortType.EventDate => "(matching_event.starts::timestamp AT TIME ZONE 'UTC')",
        _ => "NULL::timestamptz",
    };

    private static string DateOrder(PostSearchSortType sort) => sort switch
    {
        PostSearchSortType.PostDate or PostSearchSortType.CollectedDate => "sort_date DESC NULLS LAST, ",
        PostSearchSortType.EventDate => "sort_date ASC NULLS LAST, ",
        _ => "",
    };

    private static void AddDateParameters(NpgsqlCommand command, PostSearchCriteria query)
    {
        if (query.DateFilter is not { } dates)
            return;

        command.Parameters.AddWithValue("dateStart", NpgsqlDbType.Date, (object?)dates.Start ?? DBNull.Value);
        command.Parameters.AddWithValue("dateEnd", NpgsqlDbType.Date, (object?)dates.End ?? DBNull.Value);
    }
}
