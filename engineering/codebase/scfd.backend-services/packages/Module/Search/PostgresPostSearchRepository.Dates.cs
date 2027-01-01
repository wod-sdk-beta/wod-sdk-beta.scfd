using Npgsql;
using NpgsqlTypes;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Search;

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

    private static string BuildDateJoinSql(PostSearchSortType sort)
    {
        return sort == PostSearchSortType.EventDate ? WithEventDate : "";
    }

    private static string BuildDateFilterSql(PostSearchSortType sort)
    {
        return sort switch
        {
            PostSearchSortType.PostDate => BuildTimestampFilterSql("p.published_at"),
            PostSearchSortType.CollectedDate => BuildTimestampFilterSql("p.first_seen_at"),
            PostSearchSortType.EventDate => "AND (p.kind = 'event' OR t.subject_type = 'event')",
            _ => "",
        };
    }

    private static string BuildTimestampFilterSql(string timestamp)
    {
        return
            $"""
            AND {timestamp} IS NOT NULL
            AND (@dateStart IS NULL OR {timestamp} >= (@dateStart::timestamp AT TIME ZONE 'UTC'))
            AND (@dateEnd IS NULL OR {timestamp} < ((@dateEnd + 1)::timestamp AT TIME ZONE 'UTC'))
            """;
    }

    private static string BuildSortDateSql(PostSearchSortType sort)
    {
        return sort switch
        {
            PostSearchSortType.PostDate => "p.published_at",
            PostSearchSortType.CollectedDate => "p.first_seen_at",
            PostSearchSortType.EventDate => "(matching_event.starts::timestamp AT TIME ZONE 'UTC')",
            _ => "NULL::timestamptz",
        };
    }

    private static string BuildDateOrderSql(PostSearchSortType sort)
    {
        return sort switch
        {
            PostSearchSortType.PostDate or PostSearchSortType.CollectedDate => "sort_date DESC NULLS LAST, ",
            PostSearchSortType.EventDate => "sort_date ASC NULLS LAST, ",
            _ => "",
        };
    }

    private static void AddDateParameters(NpgsqlCommand command, PostSearchCriteria query)
    {
        if (query.DateFilter is not { } dates)
            return;

        command.Parameters.AddWithValue("dateStart", NpgsqlDbType.Date, (object?)dates.Start ?? DBNull.Value);
        command.Parameters.AddWithValue("dateEnd", NpgsqlDbType.Date, (object?)dates.End ?? DBNull.Value);
    }
}
