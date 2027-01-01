using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Accesses what an event match compares: the cited post text and nearby event subjects.</summary>
internal static class PostgresEventMatchRepository
{
    /// <summary>Holds the longest allowed evidence text length, in characters.</summary>
    internal const int EvidenceLimit = 450;

    private const int ResultLimit = 3;

    /// <summary>Holds the name similarity that makes an event a candidate with no other evidence.</summary>
    private const double NameFloor = 0.45;

    /// <summary>Reads whether every source supplying a post's title and text is on.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="postId">The post.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>Whether they are; false for a post no source supplies.</returns>
    internal static async Task<bool> HasContentSourcesOnAsync(
        NpgsqlConnection connection,
        Guid postId,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(null,
            $"SELECT {PostgresPostTagsRepository.ContentSourcesOnSql} FROM scfd.posts p WHERE p.id=@post", ct, ("post", postId)) is true;
    }

    /// <summary>Reads the start of a post's text, the length of two evidence texts.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="postId">The post.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>The text's start, or null when the post has none.</returns>
    internal static async Task<string?> ReadPostTextAsync(
        NpgsqlConnection connection,
        Guid postId,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(null, "SELECT left(base->>'text',@limit) FROM scfd.posts WHERE id=@post",
            ct, ("limit", EvidenceLimit * 2), ("post", postId)) as string;
    }

    /// <summary>Finds the event subjects closest to a post's evidence, best first.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="postId">The post the evidence came from; subjects the post was kept apart from are skipped.</param>
    /// <param name="evidence">The post's evidence.</param>
    /// <param name="alternate">A further name to match, or null.</param>
    /// <param name="today">The day a candidate's nearest run is counted from when the evidence names no date.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>At most three subjects; none without a name key or if a source of one is turned off.</returns>
    internal static async Task<EventMatchModel[]> ReadMatchesAsync(
        NpgsqlConnection connection,
        Guid postId,
        EventMatchEvidence evidence,
        string? alternate,
        DateOnly today,
        CancellationToken ct)
    {
        string[] keys = [.. new[] { evidence.Name, evidence.OriginalName, alternate }.Select(SubjectNames.Key)
            .Where(key => key.Length > 0).Distinct(StringComparer.Ordinal)];

        if (keys.Length == 0)
            return [];

        DateOnly? start = SubjectDates.Parse(evidence.StartsOn, ToPrecision(evidence.StartsOn));
        DateOnly? end = SubjectDates.Parse(evidence.EndsOn, ToPrecision(evidence.EndsOn)) ?? start;
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await PostgresSubjectNameRepository.SetFloorAsync(connection, transaction, NameFloor, ct);
        await using var command = connection.Command(transaction, $"""
            WITH near AS (
              SELECT subject_id FROM ({PostgresSubjectNameRepository.KeyMatchesSql}) named
              UNION
              SELECT o.subject_id FROM scfd.subject_occurrences o
              WHERE NOT o.is_predicted AND o.starts<=CAST(@end AS date) AND COALESCE(o.ends,o.starts)>=CAST(@start AS date)
              UNION
              SELECT e.id FROM scfd.subjects e WHERE e.facts->'registration'->>'link'=@registration
            ), ranked AS MATERIALIZED (
              SELECT e.*, GREATEST(
                (SELECT max(similarity(e.name_key,k)) FROM unnest(CAST(@keys AS text[])) k),
                COALESCE((SELECT max(similarity(a,k)) FROM unnest(e.alias_keys) a,unnest(CAST(@keys AS text[])) k),0)
              ) AS name_score, o.starts, o.ends, o.exact_dates, o.same_venue,
              CAST(@organizer AS text) IS NOT NULL AND lower(trim(e.facts->>'organizer'))=lower(trim(@organizer)) AS same_organizer,
              CAST(@registration AS text) IS NOT NULL AND e.facts->'registration'->>'link'=@registration AS same_registration
              FROM near JOIN scfd.subjects e ON e.id=near.subject_id
              LEFT JOIN LATERAL (
                SELECT o.starts,o.ends,
                  CAST(@start AS date) IS NOT NULL AND o.starts<=CAST(@end AS date)
                    AND COALESCE(o.ends,o.starts)>=CAST(@start AS date) AS exact_dates,
                  CAST(@venue AS text) IS NOT NULL
                    AND lower(trim(COALESCE(o.place->>'venue',e.facts->'place'->>'venue','')))=lower(trim(@venue)) AS same_venue
                FROM scfd.subject_occurrences o WHERE o.subject_id=e.id AND NOT o.is_predicted
                ORDER BY exact_dates DESC,same_venue DESC,
                  abs(o.starts-COALESCE(CAST(@start AS date),CAST(@today AS date))),o.id LIMIT 1
              ) o ON true
              WHERE e.subject_type='event' AND e.merged_into IS NULL
                AND NOT EXISTS (
                  SELECT 1 FROM scfd.subject_relations b
                  JOIN scfd.subject_keep_apart k ON k.left_subject_id=LEAST(b.subject_id,e.id) AND k.right_subject_id=GREATEST(b.subject_id,e.id)
                  WHERE b.post_id=@post AND b.use_case='extract-event')
            )
            SELECT q.id,q.name,q.aliases,q.facts->>'organizer',q.facts->'place'->>'venue',
              q.facts->'place'->>'city',q.facts->>'formatType',q.starts::text,q.ends::text,
              q.updated_at,q.name_score,(
                SELECT left(p.base->>'text',@limitText) FROM scfd.subject_relations b JOIN scfd.posts p
                  ON p.id=b.post_id
                WHERE b.subject_id=q.id AND b.post_id<>@post
                  AND p.merged_into IS NULL AND p.purged_at IS NULL
                ORDER BY (b.role_type='announcement') DESC,b.created_at DESC,b.post_id LIMIT 1),
              EXISTS (SELECT 1 FROM scfd.subject_relations b JOIN scfd.posts p ON p.id=b.post_id
                WHERE b.subject_id=q.id AND p.merged_into IS NULL AND p.purged_at IS NULL)
              AND NOT EXISTS (SELECT 1 FROM scfd.subject_relations b JOIN scfd.posts p ON p.id=b.post_id
                WHERE b.subject_id=q.id AND b.post_id<>@post AND p.merged_into IS NULL AND p.purged_at IS NULL
                  AND NOT ({PostgresPostTagsRepository.ContentSourcesOnSql}))
            FROM ranked q WHERE q.name_score>=@floor OR (q.exact_dates AND (q.same_venue OR q.same_organizer)) OR q.same_registration
            ORDER BY COALESCE(q.same_registration,false) DESC,(q.name_score>=.9) DESC,
                COALESCE((q.exact_dates AND (q.same_venue OR q.same_organizer)),false) DESC,
                q.name_score DESC,q.last_seen_at DESC,q.id LIMIT @limit
            """, ("post", postId), ("keys", keys), ("start", start), ("end", end), ("today", today),
            ("venue", evidence.Venue), ("organizer", evidence.Organizer), ("registration", evidence.RegistrationUrl),
            ("floor", NameFloor), ("limit", ResultLimit), ("limitText", EvidenceLimit * 2));
        var results = new List<EventMatchModel>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            // The names and places come from every post of the subject, and a partial list would mislead the advice.
            if (!reader.GetBoolean(12))
                return [];

            var candidate = new EventMatchCandidate(reader.GetGuid(0), ToClippedText(reader.GetString(1))!,
                [.. reader.GetFieldValue<string[]>(2).Take(2).Select(alias => ToClippedText(alias)!)],
                ReadOptionalString(reader, 3), ReadOptionalString(reader, 4), ReadOptionalString(reader, 5),
                ReadOptionalString(reader, 6), ReadOptionalString(reader, 7), ReadOptionalString(reader, 8),
                PostTagsContent.Cut(PhoneScrub.Apply(ReadOptionalString(reader, 11)), EvidenceLimit));
            results.Add(new EventMatchModel { Candidate = candidate, UpdatedAt = reader.GetFieldValue<DateTimeOffset>(9), NameScore = reader.GetFloat(10) });
        }

        return [.. results];
    }

    /// <summary>Trims a text and cuts it to the longest a name or alias may be in an advice.</summary>
    /// <param name="value">The text, or null.</param>
    /// <returns>The clipped text, or null.</returns>
    internal static string? ToClippedText(string? value)
    {
        return SubjectJson.Clip(value?.Trim(), 160);
    }

    private static string? ReadOptionalString(NpgsqlDataReader reader, int ordinal)
    {
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    private static string ToPrecision(string? date)
    {
        return date?.Length switch { 4 => "year", 7 => "month", _ => "day" };
    }
}
