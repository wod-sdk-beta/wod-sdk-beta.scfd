using Npgsql;
using NpgsqlTypes;
using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;

internal sealed partial class PostSearchStore
{
    private static readonly string WithEventDate = $"""
        JOIN LATERAL (
            SELECT min(span.starts) AS starts
            FROM harvest_search_event_spans(p.base->'dates', (
                SELECT x.answer->'occurrences'
                FROM harvest_post_extractions x
                WHERE x.container_id = p.container_id AND x.post_id = p.id AND x.use_case = 'extract-event'
                  AND x.status = 'done' AND x.role IN ('announcement', 'update', 'report')
                  AND x.content_hash = {PostTagsContent.SqlHash("p.base")}
            )) span
            WHERE (@dateStart IS NULL OR span.ends >= @dateStart)
              AND (@dateEnd IS NULL OR span.starts <= @dateEnd)
        ) matching_event ON matching_event.starts IS NOT NULL
        """;

    private static string DateJoin(PostSearchSort sort) => sort == PostSearchSort.EventDate ? WithEventDate : "";

    private static string DateFilter(PostSearchSort sort) => sort switch
    {
        PostSearchSort.PostDate => TimestampFilter("p.published_at"),
        PostSearchSort.HarvestDate => TimestampFilter("p.first_seen_at"),
        PostSearchSort.EventDate => "AND (p.kind = 'event' OR t.entity_type = 'event')",
        _ => "",
    };

    private static string TimestampFilter(string timestamp) => $"""
        AND {timestamp} IS NOT NULL
        AND (@dateStart IS NULL OR {timestamp} >= (@dateStart::timestamp AT TIME ZONE 'UTC'))
        AND (@dateEnd IS NULL OR {timestamp} < ((@dateEnd + 1)::timestamp AT TIME ZONE 'UTC'))
        """;

    private static string SortDate(PostSearchSort sort) => sort switch
    {
        PostSearchSort.PostDate => "p.published_at",
        PostSearchSort.HarvestDate => "p.first_seen_at",
        PostSearchSort.EventDate => "(matching_event.starts::timestamp AT TIME ZONE 'UTC')",
        _ => "NULL::timestamptz",
    };

    private static string DateOrder(PostSearchSort sort) => sort switch
    {
        PostSearchSort.PostDate or PostSearchSort.HarvestDate => "sort_date DESC NULLS LAST, ",
        PostSearchSort.EventDate => "sort_date ASC NULLS LAST, ",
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
