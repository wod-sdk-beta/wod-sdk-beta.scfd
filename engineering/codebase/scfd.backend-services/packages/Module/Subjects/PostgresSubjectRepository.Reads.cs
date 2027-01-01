using System.Globalization;
using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Represents one subject a search keeps, before its years and counts are read.</summary>
internal sealed record SubjectHit(
    Guid Id,
    string SubjectType,
    string Name,
    string[] Aliases,
    string? PrimaryDomain,
    SubjectStatus Status,
    string Cadence,
    DateTimeOffset LastSeenAt,
    decimal? Score);

/// <summary>Represents a subject's counts across its occurrences and surviving posts, and when those went.</summary>
internal sealed record SubjectCounts(
    long Occurrences,
    DateOnly? Predicted,
    long Posts,
    long ContentSources,
    DateTimeOffset? GoneAt);

/// <summary>Accesses what the product and the operator see of the subjects, and the change feed.</summary>
internal static partial class PostgresSubjectRepository
{
    /// <summary>Joins a relation <c>r</c> to its surviving post <c>p</c>.</summary>
    private const string LivePost = "JOIN scfd.posts p ON p.id=r.post_id AND p.merged_into IS NULL AND p.purged_at IS NULL";

    /// <summary>The first year of an occurrence <c>o</c>.</summary>
    private const string FirstYear = "CAST(extract(year FROM o.starts) AS integer)";

    /// <summary>The last year of an occurrence <c>o</c>; one without an end date ends in the year it starts.</summary>
    private const string LastYear = "CAST(extract(year FROM COALESCE(o.ends,o.starts)) AS integer)";

    /// <summary>The year a post <c>p</c> is from: its posted year, else its first-seen year.</summary>
    /// <remarks>The key of <c>ix_posts_year</c>; another wording of it would open every post's document.</remarks>
    private const string OwnYear = """
        COALESCE(CASE WHEN p.base->'postedAt'->>'value' ~ '^[0-9]{4}' THEN CAST(left(p.base->'postedAt'->>'value',4) AS integer) END,
            CAST(extract(year FROM p.first_seen_at AT TIME ZONE 'UTC') AS integer))
        """;

    /// <summary>The year a relation is about: its occurrence's first year, else <see cref="OwnYear"/>.</summary>
    private const string PostYear = $"COALESCE({FirstYear},{OwnYear})";

    /// <summary>The last year a relation is about: its occurrence's, else <see cref="PostYear"/>.</summary>
    private const string PostLastYear = $"COALESCE({LastYear},{PostYear})";

    /// <summary>Whether a day of an occurrence <c>o</c> falls in <c>@year</c>.</summary>
    private const string InYear = "o.starts<make_date(@year+1,1,1) AND COALESCE(o.ends,o.starts)>=make_date(@year,1,1)";

    /// <summary>Selects the subjects of <c>@year</c>: by an occurrence, a post of one, or a post without one.</summary>
    internal const string YearSubjectsSql = $"""
        SELECT o.subject_id FROM scfd.subject_occurrences o WHERE {InYear}
        UNION ALL
        SELECT r.subject_id FROM scfd.subject_occurrences o JOIN scfd.subject_relations r ON r.occurrence_id=o.id {LivePost} WHERE {InYear}
        UNION ALL
        SELECT r.subject_id FROM scfd.subject_relations r {LivePost} WHERE r.occurrence_id IS NULL AND {OwnYear}=@year
        """;

    /// <summary>The domain filter over a primary-domain column: equal, or under it.</summary>
    private const string DomainFilter =
        "(CAST(@domain AS text) IS NULL OR {0}=@domain OR left({0},length(@domain)+1)=@domain || '/')";

    /// <summary>Holds the columns <see cref="Occurrence"/> reads, for an occurrence aliased <c>o</c>.</summary>
    private const string ShownOccurrenceColumns = "o.id,o.label,o.starts,o.ends,o.precision_level,o.certainty_type,o.is_predicted,o.status,o.place::text";

    /// <summary>Reads a subject, following merges to the one that stays; null when there is no such subject.</summary>
    internal static async Task<SubjectEntity?> ReadSurvivorAsync(
        NpgsqlConnection connection,
        Guid subjectId,
        CancellationToken ct)
    {
        var subject = await ReadSubjectAsync(connection, null, subjectId, ct);
        for (int hop = 0; subject?.MergedInto is { } into && hop < 10; hop++)
            subject = await ReadSubjectAsync(connection, null, into, ct);

        return subject is { MergedInto: null } ? subject : null;
    }

    /// <summary>Finds the open subjects by name and alias similarity, best first; else newest, after a position.</summary>
    /// <remarks>A year keeps the subjects <see cref="ReadYearsAsync"/> lists it for, before the limit cuts.</remarks>
    internal static async Task<List<SubjectHit>> SearchAsync(
        NpgsqlConnection connection,
        IReadOnlyList<string> keys,
        string? text,
        int? year,
        string? subjectType,
        string? domain,
        int limit,
        DateTimeOffset? afterSeen,
        Guid afterSubject,
        CancellationToken ct)
    {
        // Under a filter many close names can still leave the page short, and the search would pay for them twice.
        if (text is not null && year is null && subjectType is null && domain is null
            && await HitsAsync(connection, keys, text, null, null, null, limit, null, default, PostgresSubjectNameRepository.CloseFloor, ct) is var close
            && close.Count == limit)
            return close;

        return await HitsAsync(connection, keys, text, year, subjectType, domain, limit, afterSeen, afterSubject, PostgresSubjectNameRepository.SearchFloor, ct);
    }

    /// <summary>Reads the best subjects that score <paramref name="floor"/> or more, or the newest without a text.</summary>
    private static async Task<List<SubjectHit>> HitsAsync(
        NpgsqlConnection connection,
        IReadOnlyList<string> keys,
        string? text,
        int? year,
        string? subjectType,
        string? domain,
        int limit,
        DateTimeOffset? afterSeen,
        Guid afterSubject,
        double floor,
        CancellationToken ct)
    {
        var hits = new List<SubjectHit>();
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await PostgresSubjectNameRepository.SetFloorAsync(connection, transaction, floor, ct);
        var (score, matches) = text is null
            ? ("CAST(NULL AS real)", "")
            : ("m.score", $"JOIN ({PostgresSubjectNameRepository.SearchMatchesSql}) m ON m.subject_id=e.id");
        await using var command = connection.Command(transaction, $"""
            SELECT e.id,e.subject_type,e.name,e.aliases,e.primary_domain,e.status,e.cadence_type,e.last_seen_at,{score} AS score
            FROM scfd.subjects e {matches}
            WHERE e.merged_into IS NULL AND (CAST(@type AS text) IS NULL OR e.subject_type=@type)
              AND {string.Format(CultureInfo.InvariantCulture, DomainFilter, "e.primary_domain")}
              AND (CAST(@year AS integer) IS NULL OR e.id IN ({YearSubjectsSql}))
              AND (CAST(@seen AS timestamptz) IS NULL OR e.last_seen_at<=@seen AND (e.last_seen_at<@seen OR e.id>@after))
            ORDER BY score DESC NULLS LAST,e.last_seen_at DESC,e.id LIMIT @limit
            """, ("keys", keys.ToArray()), ("text", text), ("year", year), ("type", subjectType), ("domain", domain), ("seen", afterSeen),
            ("after", afterSubject), ("limit", limit));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            hits.Add(new SubjectHit(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetFieldValue<string[]>(3),
                reader.IsDBNull(4) ? null : reader.GetString(4), SubjectJson.Read<SubjectStatus>(reader.GetString(5)), reader.GetString(6), reader.GetFieldValue<DateTimeOffset>(7),
                reader.IsDBNull(8) ? null : Math.Round((decimal)reader.GetFloat(8), 3)));

        return hits;
    }

    /// <summary>Reads the years each subject has an occurrence or a surviving post in, earliest first.</summary>
    /// <remarks>An occurrence that runs into a later year counts in each of its years, and so do its posts.</remarks>
    internal static async Task<Dictionary<Guid, List<SubjectYearSummaryModel>>> ReadYearsAsync(
        NpgsqlConnection connection,
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct)
    {
        var years = ids.ToDictionary(id => id, _ => new List<SubjectYearSummaryModel>());

        if (ids.Count == 0)
            return years;

        await using var command = connection.Command(null, $"""
            SELECT subject_id,year,CAST(sum(occurrences) AS bigint),bool_or(predicted),CAST(sum(posts) AS bigint) FROM (
                SELECT o.subject_id,held.year,count(*) FILTER (WHERE NOT o.is_predicted) AS occurrences,
                    bool_or(o.is_predicted) AS predicted,CAST(0 AS bigint) AS posts
                FROM scfd.subject_occurrences o CROSS JOIN LATERAL generate_series({FirstYear},{LastYear}) held(year)
                WHERE o.subject_id=ANY(@ids) GROUP BY 1,2
                UNION ALL
                SELECT r.subject_id,held.year,CAST(0 AS bigint),false,count(*)
                FROM scfd.subject_relations r {LivePost} LEFT JOIN scfd.subject_occurrences o ON o.id=r.occurrence_id
                CROSS JOIN LATERAL generate_series({PostYear},{PostLastYear}) held(year)
                WHERE r.subject_id=ANY(@ids) GROUP BY 1,2) y
            GROUP BY 1,2 ORDER BY 1,2
            """, ("ids", ids.ToArray()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            years[reader.GetGuid(0)].Add(new SubjectYearSummaryModel
            {
                Year = reader.GetInt32(1), Occurrences = reader.GetInt64(2), IsPredicted = reader.GetBoolean(3), Posts = reader.GetInt64(4),
            });

        return years;
    }

    /// <summary>Counts a subject's real occurrences, predicted start, surviving posts and their sources.</summary>
    /// <remarks>The subject is gone while every surviving post is, from the last one found gone.</remarks>
    internal static async Task<Dictionary<Guid, SubjectCounts>> ReadCountsAsync(
        NpgsqlConnection connection,
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct)
    {
        var counts = new Dictionary<Guid, SubjectCounts>();

        if (ids.Count == 0)
            return counts;

        await using var command = connection.Command(null, $"""
            SELECT e.id,
                (SELECT count(*) FROM scfd.subject_occurrences o WHERE o.subject_id=e.id AND NOT o.is_predicted),
                (SELECT min(o.starts) FROM scfd.subject_occurrences o WHERE o.subject_id=e.id AND o.is_predicted),
                held.posts,
                (SELECT count(DISTINCT l.content_source_id) FROM scfd.subject_relations r {LivePost}
                    JOIN scfd.post_links l ON l.post_id=r.post_id WHERE r.subject_id=e.id),
                held.gone_at
            FROM unnest(CAST(@ids AS uuid[])) e(id)
            CROSS JOIN LATERAL (
                SELECT count(*) AS posts,CASE WHEN bool_and(p.status='gone') THEN max(p.state_since) END AS gone_at
                FROM scfd.subject_relations r {LivePost} WHERE r.subject_id=e.id) held
            """, ("ids", ids.ToArray()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts[reader.GetGuid(0)] = new SubjectCounts(reader.GetInt64(1), reader.IsDBNull(2) ? null : reader.GetFieldValue<DateOnly>(2),
                reader.GetInt64(3), reader.GetInt64(4), reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5));

        return counts;
    }

    /// <summary>Reads one page of a subject's surviving posts, newest posted first, after a position.</summary>
    /// <returns>Up to <paramref name="limit"/> posts with each one's sort key.</returns>
    internal static async Task<List<(SubjectPostModel Post, string SortKey)>> ReadPostPageAsync(
        NpgsqlConnection connection,
        Guid subjectId,
        int? year,
        string? role,
        int limit,
        string? afterKey,
        Guid afterPost,
        CancellationToken ct)
    {
        var posts = new List<(SubjectPostModel, string)>();
        await using var command = connection.Command(null, $"""
            SELECT * FROM (
                SELECT r.post_id,r.role_type,r.updates,r.occurrence_id,{PostYear} AS year,p.base->>'title' AS title,l.url,l.content_source_id,
                    s.name AS source,p.base->'postedAt'->>'value' AS posted,p.first_seen_at,r.created_at,
                    COALESCE(NULLIF(p.base->'postedAt'->>'value',''),to_char(p.first_seen_at AT TIME ZONE 'UTC','YYYY-MM-DD"T"HH24:MI:SS'))
                        COLLATE "C" AS sort_key,{PostLastYear} AS last_year
                FROM scfd.subject_relations r {LivePost}
                LEFT JOIN scfd.subject_occurrences o ON o.id=r.occurrence_id
                LEFT JOIN LATERAL (SELECT l.content_source_id,l.url FROM scfd.post_links l WHERE l.post_id=p.id
                    ORDER BY COALESCE(l.id::text=COALESCE(p.field_prov->>'title',p.field_prov->>'text'),false) DESC,l.retired_at IS NULL DESC,
                        l.first_seen_at,l.id LIMIT 1) l ON true
                LEFT JOIN scfd.content_sources s ON s.id=l.content_source_id
                WHERE r.subject_id=@subject AND (CAST(@role AS text) IS NULL OR r.role_type=@role)) x
            WHERE (CAST(@year AS integer) IS NULL OR @year BETWEEN x.year AND x.last_year)
              AND (CAST(@key AS text) IS NULL OR (x.sort_key,x.post_id) < (CAST(@key AS text) COLLATE "C",@post))
            ORDER BY x.sort_key DESC,x.post_id DESC LIMIT @limit
            """, ("subject", subjectId), ("role", role), ("year", year), ("key", afterKey), ("post", afterPost), ("limit", limit));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            posts.Add((new SubjectPostModel
            {
                PostId = reader.GetGuid(0), RoleType = SubjectJson.Read<SubjectRoleType>(reader.GetString(1)),
                Updates = [.. reader.GetFieldValue<string[]>(2).Select(SubjectJson.Read<SubjectPostUpdateType>)],
                OccurrenceId = reader.IsDBNull(3) ? null : reader.GetGuid(3), Year = reader.GetInt32(4), Title = Text(reader, 5),
                Link = Text(reader, 6), ContentSourceId = reader.IsDBNull(7) ? null : reader.GetGuid(7), ContentSource = Text(reader, 8),
                PostedAt = Text(reader, 9), FirstSeenAtUtc = reader.GetFieldValue<DateTimeOffset>(10), BoundAtUtc = reader.GetFieldValue<DateTimeOffset>(11),
            }, reader.GetString(12)));

        return posts;
    }

    /// <summary>Reads the occurrences of the open subjects that overlap a window, earliest first.</summary>
    internal static async Task<List<SubjectCalendarEntryModel>> ReadCalendarAsync(
        NpgsqlConnection connection,
        DateOnly from,
        DateOnly to,
        string? subjectType,
        string? domain,
        CancellationToken ct)
    {
        var entries = new List<SubjectCalendarEntryModel>();
        await using var command = connection.Command(null, $"""
            SELECT {ShownOccurrenceColumns},e.id,e.subject_type,e.name,e.primary_domain,e.cadence_type,
                (SELECT count(*) FROM scfd.subject_relations r {LivePost} WHERE r.occurrence_id=o.id)
            FROM scfd.subject_occurrences o JOIN scfd.subjects e ON e.id=o.subject_id
            WHERE e.merged_into IS NULL AND (CAST(@type AS text) IS NULL OR e.subject_type=@type)
              AND {string.Format(CultureInfo.InvariantCulture, DomainFilter, "e.primary_domain")}
              AND o.starts<=@to
              AND COALESCE(o.ends,CASE o.precision_level
                  WHEN 'year' THEN make_date(CAST(extract(year FROM o.starts) AS integer),12,31)
                  WHEN 'month' THEN CAST(date_trunc('month',CAST(o.starts AS timestamp)) + interval '1 month' - interval '1 day' AS date)
                  ELSE o.starts END)>=@from
            ORDER BY o.starts,e.name,o.id
            """, ("type", subjectType), ("domain", domain), ("from", from), ("to", to));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            entries.Add(new SubjectCalendarEntryModel
            {
                Occurrence = Occurrence(reader), SubjectId = reader.GetGuid(9), SubjectType = SubjectJson.Read<SubjectType>(reader.GetString(10)), Name = reader.GetString(11),
                PrimaryDomain = Text(reader, 12), CadenceType = SubjectJson.Read<CadenceType>(reader.GetString(13)), Posts = reader.GetInt64(14),
            });

        return entries;
    }

    /// <summary>Reads committed change events below the snapshot horizon after a position, in log order.</summary>
    /// <returns>Up to <paramref name="limit"/> events with positions, and the last position below the horizon.</returns>
    internal static async Task<(
        List<(ulong TransactionId, long RowId, SubjectEvent Event)> Events,
        (ulong TransactionId, long RowId)? Last
    )> ReadFeedAsync(
        NpgsqlConnection connection,
        ulong afterTransaction,
        long afterRow,
        int limit,
        string? subjectType,
        string? domain,
        CancellationToken ct)
    {
        var events = new List<(ulong, long, SubjectEvent)>();
        (ulong, long)? last = null;
        // One statement, so the page and the last position come from the same snapshot and no late commit falls between them.
        await using var command = connection.Command(null, $"""
            SELECT last.tx::text,last.id,page.* FROM (
                SELECT e.tx,e.id FROM scfd.subject_events e
                WHERE e.tx < pg_snapshot_xmin(pg_current_snapshot()) AND (e.tx,e.id) > (CAST(@tx AS xid8),@row)
                ORDER BY e.tx DESC,e.id DESC LIMIT 1) last
            LEFT JOIN LATERAL (
                SELECT e.tx AS position,e.tx::text AS tx,e.id,e.event_id,e.type,e.occurred_at,e.subject_id,e.subject_type,e.domain,e.occurrence_id,
                    e.post_id,e.payload::text
                FROM scfd.subject_events e
                WHERE e.tx < pg_snapshot_xmin(pg_current_snapshot())
                  AND (e.tx,e.id) > (CAST(@tx AS xid8),@row)
                  AND (CAST(@type AS text) IS NULL OR e.subject_type=@type)
                  AND {string.Format(CultureInfo.InvariantCulture, DomainFilter, "e.domain")}
                ORDER BY e.tx,e.id LIMIT @limit) page ON true
            ORDER BY page.position,page.id
            """, ("tx", afterTransaction.ToString(CultureInfo.InvariantCulture)), ("row", afterRow), ("type", subjectType),
            ("domain", domain), ("limit", limit));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            last = (ulong.Parse(reader.GetString(0), CultureInfo.InvariantCulture), reader.GetInt64(1));

            if (reader.IsDBNull(3))
                break;

            var payload = StoreJson.Deserialize<EventPayload>(reader, 13, SubjectJson.Options) ?? new EventPayload();
            events.Add((ulong.Parse(reader.GetString(3), CultureInfo.InvariantCulture), reader.GetInt64(4), new SubjectEvent
            {
                EventId = reader.GetGuid(5), Type = SubjectJson.Read<SubjectEventType>(reader.GetString(6)), OccurredAtUtc = reader.GetFieldValue<DateTimeOffset>(7),
                SubjectId = reader.GetGuid(8), SubjectType = SubjectJson.Read<SubjectType>(reader.GetString(9)), PrimaryDomain = Text(reader, 10),
                OccurrenceId = reader.IsDBNull(11) ? null : reader.GetGuid(11), PostId = reader.IsDBNull(12) ? null : reader.GetGuid(12),
                Name = payload.Name ?? "", Status = payload.Status ?? SubjectStatus.Active, CadenceType = payload.CadenceType ?? CadenceType.Unknown, Occurrence = payload.Occurrence,
                Previous = payload.Previous, Updates = payload.Updates ?? [], RelatedSubjectId = payload.RelatedSubjectId,
                ReplacesOccurrenceId = payload.ReplacesOccurrenceId,
            }));
        }

        return (events, last);
    }

    /// <summary>Reads an occurrence from <see cref="ShownOccurrenceColumns"/>.</summary>
    private static OccurrenceModel Occurrence(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetGuid(0), Label = reader.GetString(1), Starts = reader.GetFieldValue<DateOnly>(2),
        Ends = reader.IsDBNull(3) ? null : reader.GetFieldValue<DateOnly>(3), PrecisionLevel = SubjectJson.Read<DatePrecisionLevel>(reader.GetString(4)), CertaintyType = SubjectJson.Read<DateCertaintyType>(reader.GetString(5)),
        IsPredicted = reader.GetBoolean(6), Status = SubjectJson.Read<OccurrenceStatus>(reader.GetString(7)), Place = reader.IsDBNull(8) ? null : SubjectEventLog.Place(SubjectJson.Object(reader, 8)),
    };

    private static string? Text(NpgsqlDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    /// <summary>Reads the labels of taxonomy nodes by key, in every language they have.</summary>
    internal static async Task<Dictionary<string, LocalizedText>> ReadDomainLabelsAsync(
        NpgsqlConnection connection,
        IEnumerable<string?> nodes,
        CancellationToken ct)
    {
        var labels = new Dictionary<string, LocalizedText>(StringComparer.Ordinal);
        string[] keys = [.. nodes.OfType<string>().Distinct(StringComparer.Ordinal)];

        if (keys.Length == 0)
            return labels;

        await using var command = connection.Command(null, """
            SELECT n.key,n.label,(SELECT jsonb_object_agg(l.language,l.label)::text FROM scfd.taxonomy_node_labels l WHERE l.node_key=n.key)
            FROM scfd.taxonomy_nodes n WHERE n.key=ANY(@keys)
            """, ("keys", keys));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            labels.Add(reader.GetString(0), Text(reader, 2) is { } texts
                ? new LocalizedText(reader.GetString(1), JsonSerializer.Deserialize<Dictionary<string, string>>(texts)!)
                : reader.GetString(1));

        return labels;
    }

    /// <summary>Reads a subject's relations with the source that published each post, earliest first.</summary>
    internal static async Task<List<SubjectRelationModel>> ReadRelationsAsync(
        NpgsqlConnection connection,
        Guid subjectId,
        CancellationToken ct)
    {
        var relations = new List<SubjectRelationModel>();
        await using var command = connection.Command(null, """
            SELECT r.post_id,r.role_type,r.updates,r.occurrence_id,r.confidence,r.offer::text,r.created_at,
                (SELECT s.name FROM scfd.post_links l JOIN scfd.content_sources s ON s.id=l.content_source_id
                 WHERE l.post_id=r.post_id ORDER BY l.retired_at IS NULL DESC,l.first_seen_at,l.id LIMIT 1)
            FROM scfd.subject_relations r WHERE r.subject_id=@subject ORDER BY r.created_at,r.post_id
            """, ("subject", subjectId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            relations.Add(new SubjectRelationModel
            {
                PostId = reader.GetGuid(0), Role = reader.GetString(1), Updates = reader.GetFieldValue<string[]>(2),
                OccurrenceId = reader.IsDBNull(3) ? null : reader.GetGuid(3), Confidence = reader.GetDecimal(4),
                Offer = reader.IsDBNull(5) ? null : StoreJson.Deserialize<JsonElement>(reader, 5, JsonSerializerOptions.Default),
                CreatedAtUtc = reader.GetFieldValue<DateTimeOffset>(6), ContentSource = reader.IsDBNull(7) ? null : reader.GetString(7),
            });

        return relations;
    }

    /// <summary>Finds open subjects whose name or an alias is similar to the query keys or text.</summary>
    internal static async Task<List<SubjectSearchHitModel>> SearchAsync(
        NpgsqlDataSource dataSource,
        IReadOnlyList<string> keys,
        string text,
        string? subjectType,
        string? domain,
        int limit,
        CancellationToken ct)
    {
        var hits = new List<SubjectSearchHitModel>();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await PostgresSubjectNameRepository.SetFloorAsync(connection, transaction, PostgresSubjectNameRepository.SearchFloor, ct);
        await using var command = connection.Command(transaction, $"""
            SELECT e.id,e.subject_type,e.name,e.primary_domain,e.cadence_type,e.status,m.score,
                (SELECT array_agg(DISTINCT CAST(extract(year FROM o.starts) AS integer) ORDER BY CAST(extract(year FROM o.starts) AS integer))
                 FROM scfd.subject_occurrences o WHERE o.subject_id=e.id AND NOT o.is_predicted) AS years,
                (SELECT min(o.starts) FROM scfd.subject_occurrences o WHERE o.subject_id=e.id AND o.is_predicted) AS predicted,
                (SELECT count(*) FROM scfd.subject_relations r WHERE r.subject_id=e.id) AS posts
            FROM ({PostgresSubjectNameRepository.SearchMatchesSql}) m JOIN scfd.subjects e ON e.id=m.subject_id
            WHERE e.merged_into IS NULL AND (CAST(@type AS text) IS NULL OR e.subject_type=@type)
              AND (CAST(@domain AS text) IS NULL OR e.primary_domain=@domain OR left(e.primary_domain,length(@domain)+1)=@domain || '/')
            ORDER BY m.score DESC,e.name,e.id LIMIT @limit
            """, ("keys", keys.ToArray()), ("text", text), ("type", subjectType), ("domain", domain), ("limit", limit));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            hits.Add(new SubjectSearchHitModel
            {
                Id = reader.GetGuid(0), SubjectType = reader.GetString(1), Name = reader.GetString(2),
                PrimaryDomain = reader.IsDBNull(3) ? null : reader.GetString(3), Cadence = reader.GetString(4), Status = SubjectJson.Read<SubjectStatus>(reader.GetString(5)),
                Score = Math.Round((decimal)reader.GetFloat(6), 3), Years = reader.IsDBNull(7) ? [] : reader.GetFieldValue<int[]>(7),
                Predicted = reader.IsDBNull(8) ? null : reader.GetFieldValue<DateOnly>(8), Posts = reader.GetInt64(9),
            });

        return hits;
    }

    /// <summary>Counts subjects, occurrences, relations, open flags and the queue; never post text.</summary>
    internal static async Task<SubjectReportModel> CountAsync(NpgsqlDataSource dataSource, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var flags = new List<SubjectFlagCount>();
        await using (var command = connection.Command(null, """
                         SELECT field,reason,count(*) FROM scfd.subject_flags WHERE resolved_at IS NULL GROUP BY 1,2 ORDER BY 3 DESC,1,2
                         """))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                flags.Add(new SubjectFlagCount { Field = reader.GetString(0), Reason = reader.GetString(1), Count = reader.GetInt64(2) });

        return new SubjectReportModel
        {
            Types = await CountByAsync(connection, "SELECT subject_type,count(*) FROM scfd.subjects WHERE merged_into IS NULL GROUP BY 1", ct),
            Cadences = await CountByAsync(connection,
                "SELECT cadence_type,count(*) FROM scfd.subjects WHERE merged_into IS NULL AND subject_type='event' GROUP BY 1", ct),
            Statuses = await CountByAsync(connection, "SELECT status,count(*) FROM scfd.subjects WHERE merged_into IS NULL GROUP BY 1", ct),
            Occurrences = await CountByAsync(connection,
                "SELECT CASE WHEN is_predicted THEN 'predicted' ELSE status END,count(*) FROM scfd.subject_occurrences GROUP BY 1", ct),
            Roles = await CountByAsync(connection, "SELECT role_type,count(*) FROM scfd.subject_relations GROUP BY 1", ct),
            Flags = flags,
            Merged = (long)(await connection.ScalarAsync(null, "SELECT count(*) FROM scfd.subjects WHERE merged_into IS NOT NULL", ct))!,
            KeptApart = (long)(await connection.ScalarAsync(null, "SELECT count(*) FROM scfd.subject_keep_apart", ct))!,
            Queued = (long)(await connection.ScalarAsync(null, "SELECT count(*) FROM scfd.post_work WHERE kind=@kind", ct,
                ("kind", SubjectConstants.WorkKind)))!,
        };
    }

    private static async Task<SortedDictionary<string, long>> CountByAsync(
        NpgsqlConnection connection,
        string sql,
        CancellationToken ct)
    {
        var counts = new SortedDictionary<string, long>(StringComparer.Ordinal);
        await using var command = connection.Command(null, sql);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts[reader.GetString(0)] = reader.GetInt64(1);

        return counts;
    }

    /// <summary>Represents the stored payload of a change event.</summary>
    private sealed record EventPayload
    {
        public string? Name { get; init; }
        public SubjectStatus? Status { get; init; }
        public CadenceType? CadenceType { get; init; }
        public OccurrenceModel? Occurrence { get; init; }
        public OccurrenceModel? Previous { get; init; }
        public SubjectEventUpdateType[]? Updates { get; init; }
        public Guid? RelatedSubjectId { get; init; }
        public Guid? ReplacesOccurrenceId { get; init; }
    }
}
