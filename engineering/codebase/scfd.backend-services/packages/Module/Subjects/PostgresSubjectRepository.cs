using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Holds the subject layer's SQL: its tables and the <c>subject-resolve</c> queue kind.</summary>
internal static class PostgresSubjectRepository
{
    private const string SubjectColumns = """
        e.id,e.subject_type,e.name,e.name_key,e.aliases,e.alias_keys,e.primary_domain,e.facts::text,e.status,e.cadence_type,
        e.cadence_confidence,e.first_seen_at,e.last_seen_at,e.merged_into,e.created_at,e.updated_at
        """;

    private const string OccurrenceColumns =
        "o.id,o.subject_id,o.label,o.starts,o.ends,o.precision_level,o.certainty_type,o.is_predicted,o.status,o.place::text,o.history::text,"
        + "o.created_at,o.updated_at";

    /// <summary>Joins as <c>told</c> when a post told a text, as <c>earlier</c> the answer of its text before it.</summary>
    /// <remarks>Its columns are <see cref="ToldColumns"/>; a revision older than the text hashes counts for no text.</remarks>
    private static string ToldJoin(string postId, string contentHash) => $"""
        -- A page tells a text when it changes to it. A post of several pages, or one that was ever merged, also changes its text when
        -- another page takes its turn: that repeats old words, so its text is told when it, or a post merged into it, first showed it.
        LEFT JOIN LATERAL (
            SELECT v.post_id,v.at,o.first_seen_at,o.base->'postedAt'->>'value' AS posted_at,
                CASE WHEN EXISTS(SELECT 1 FROM scfd.post_extractions a WHERE a.post_id=v.post_id AND a.use_case='extract-event' AND a.status='done'
                    AND a.content_hash<>v.content_hash AND a.created_at<=v.at) THEN v.at END AS edited_at
            FROM (SELECT {postId} AS id UNION ALL SELECT m.loser_id FROM scfd.post_merges m WHERE m.survivor_id={postId} AND m.undone_at IS NULL) shower
            JOIN scfd.posts o ON o.id=shower.id
            JOIN scfd.post_revisions v ON v.post_id=shower.id
            WHERE v.content_hash={contentHash} AND v.updated_fields && ARRAY['title','text','{PostRevisionConstants.Created}']
            ORDER BY CASE WHEN (SELECT count(*) FROM scfd.post_links l WHERE l.post_id={postId})>1
                    OR EXISTS(SELECT 1 FROM scfd.post_merges m WHERE {postId} IN (m.survivor_id,m.loser_id)) THEN v.at END,
                v.at DESC
            LIMIT 1) told ON true
        LEFT JOIN LATERAL (
            SELECT a.role,a.answer::text AS answer FROM scfd.post_extractions a
            WHERE a.post_id={postId} AND a.use_case='extract-event' AND a.status='done' AND a.content_hash<>{contentHash}
                AND (told.post_id<>{postId} OR a.created_at<=told.at)
            ORDER BY a.created_at DESC LIMIT 1) earlier ON true
        """;

    /// <summary>Holds the columns <see cref="ReadTelling"/> reads, for a post aliased <c>p</c>.</summary>
    private const string ToldColumns = """
        COALESCE(told.first_seen_at,p.first_seen_at),CASE WHEN told.post_id IS NULL THEN p.base->'postedAt'->>'value' ELSE told.posted_at END,
        told.edited_at,earlier.role,earlier.answer
        """;

    /// <summary>Serializes resolution and operator changes.</summary>
    internal static Task LockAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken ct) =>
        connection.ScalarAsync(transaction, AdvisoryLocks.LockSubjects,
            ct);

    /// <summary>Reads a post as resolution needs it, or null when it does not exist.</summary>
    internal static async Task<SubjectPost?> ReadPostAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid postId, CancellationToken ct)
    {
        await using var command = connection.Command(transaction, $"""
            SELECT p.merged_into IS NULL AND p.purged_at IS NULL,{PostTagsContent.SqlHash("p.base")},p.first_seen_at,
                p.last_updated_at,p.base->'postedAt'->>'value',l.content_source_id,s.name,l.external_key,l.url,
                COALESCE(NULLIF(btrim(p.base->'author'->>'url'),''),NULLIF(btrim(p.base->'author'->>'handle'),''),
                    NULLIF(btrim(p.base->'author'->>'name'),'')),{ToldColumns}
            FROM scfd.posts p
            LEFT JOIN LATERAL (SELECT l.content_source_id,l.external_key,l.url FROM scfd.post_links l WHERE l.post_id=p.id
                ORDER BY COALESCE(l.id::text=COALESCE(p.field_prov->>'title',p.field_prov->>'text'),false) DESC,l.retired_at IS NULL DESC,l.first_seen_at,l.id
                LIMIT 1) l ON true
            LEFT JOIN scfd.content_sources s ON s.id=l.content_source_id
            {ToldJoin("p.id", PostTagsContent.SqlHash("p.base"))}
            WHERE p.id=@post
            """, ("post", postId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        Guid? source = reader.IsDBNull(5) ? null : reader.GetGuid(5);
        string? author = reader.IsDBNull(9) ? null : reader.GetString(9);
        return new SubjectPost(postId, reader.GetFieldValue<byte[]>(1), reader.GetBoolean(0),
            reader.GetFieldValue<DateTimeOffset>(2), reader.GetFieldValue<DateTimeOffset>(3), reader.IsDBNull(4) ? null : reader.GetString(4),
            ReadTelling(reader, 10), source, reader.IsDBNull(6) ? null : reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7),
            reader.IsDBNull(8) ? null : reader.GetString(8), source is { } id && author is not null ? AuthorKey(id, author) : null);
    }

    /// <summary>Hashes an author's url, handle or name on a source, so authors compare without being stored.</summary>
    internal static string AuthorKey(Guid contentSourceId, string author) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{contentSourceId:D}\u001f{author.Trim().ToLowerInvariant()}")))[..32];

    /// <summary>Reads the done extraction answers for a post's content, event first.</summary>
    internal static async Task<List<SubjectAnswer>> ReadAnswersAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid postId,
        byte[] contentHash, CancellationToken ct)
    {
        var answers = new List<SubjectAnswer>();
        await using var command = connection.Command(transaction, """
            SELECT use_case,role,answer::text,updated_at FROM scfd.post_extractions
            WHERE post_id=@post AND content_hash=@hash AND status='done' ORDER BY use_case
            """, ("post", postId), ("hash", contentHash));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            answers.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetFieldValue<DateTimeOffset>(3)));

        return answers;
    }

    /// <summary>Reads a post's existing bindings for one use case.</summary>
    internal static async Task<List<SubjectBinding>> ReadBindingsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId,
        string useCase, CancellationToken ct)
    {
        var bindings = new List<SubjectBinding>();
        await using var command = connection.Command(transaction, """
            SELECT r.subject_id,r.occurrence_id,r.content_hash,r.updated_at,
                EXISTS(SELECT 1 FROM scfd.post_merges m WHERE m.loser_id=r.post_id AND m.undone_at>r.updated_at)
            FROM scfd.subject_relations r WHERE r.post_id=@post AND r.use_case=@useCase ORDER BY r.created_at,r.subject_id
            """, ("post", postId), ("useCase", useCase));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            bindings.Add(new(reader.GetGuid(0), reader.IsDBNull(1) ? null : reader.GetGuid(1), reader.GetFieldValue<byte[]>(2),
                reader.GetFieldValue<DateTimeOffset>(3), reader.GetBoolean(4)));

        return bindings;
    }

    /// <summary>Reads what an event's live posts state.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The caller's transaction.</param>
    /// <param name="subjectId">The event.</param>
    /// <param name="exceptPostId">A post to leave out, if any.</param>
    /// <param name="ct">The token that cancels the read.</param>
    internal static async Task<List<EventStatement>> ReadStatementsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid subjectId,
        Guid? exceptPostId, CancellationToken ct)
    {
        var statements = new List<EventStatement>();
        await using var command = connection.Command(transaction, $"""
            SELECT r.post_id,r.occurrence_id,COALESCE(x.role,r.role_type),x.answer::text,p.first_seen_at,p.base->'postedAt'->>'value',
                {ToldColumns}
            FROM scfd.subject_relations r
            JOIN scfd.posts p ON p.id=r.post_id AND p.merged_into IS NULL AND p.purged_at IS NULL
            LEFT JOIN scfd.post_extractions x ON x.post_id=r.post_id AND x.content_hash=r.content_hash AND x.use_case=r.use_case AND x.status='done'
            {ToldJoin("r.post_id", "r.content_hash")}
            WHERE r.subject_id=@subject AND r.post_id IS DISTINCT FROM CAST(@except AS uuid)
            ORDER BY r.created_at,r.post_id
            """, ("subject", subjectId), ("except", exceptPostId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var (postId, telling) = (reader.GetGuid(0), ReadTelling(reader, 6));
            var (firstSeenAt, postedAt) = (reader.GetFieldValue<DateTimeOffset>(4), reader.IsDBNull(5) ? null : reader.GetString(5));
            statements.Add(EventStatement.Told(postId, reader.IsDBNull(1) ? null : reader.GetGuid(1), reader.GetString(2),
                    reader.IsDBNull(3) ? null : PostExtractionDefinitions.Parse<ExtractEventAnswer>(reader.GetString(3)), telling)
                .After(EventStatement.ToldEarlier(postId, null, telling, firstSeenAt, postedAt)));
        }

        return statements;
    }

    /// <summary>Reads <see cref="ToldColumns"/> from the column at <paramref name="start"/>.</summary>
    private static SubjectTelling ReadTelling(NpgsqlDataReader reader, int start) => new(reader.GetFieldValue<DateTimeOffset>(start),
        reader.IsDBNull(start + 1) ? null : reader.GetString(start + 1), reader.IsDBNull(start + 2) ? null : reader.GetFieldValue<DateTimeOffset>(start + 2),
        reader.IsDBNull(start + 3) ? null : reader.GetString(start + 3), reader.IsDBNull(start + 4) ? null : reader.GetString(start + 4));

    /// <summary>Reads the subjects kept apart from any of <paramref name="subjectIds"/>.</summary>
    internal static async Task<HashSet<Guid>> ReadKeptApartAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, IReadOnlyCollection<Guid> subjectIds, CancellationToken ct)
    {
        var apart = new HashSet<Guid>();

        if (subjectIds.Count == 0)
            return apart;

        await using var command = connection.Command(transaction, """
            SELECT CASE WHEN left_subject_id=ANY(@ids) THEN right_subject_id ELSE left_subject_id END FROM scfd.subject_keep_apart
            WHERE (left_subject_id=ANY(@ids) OR right_subject_id=ANY(@ids))
            """, ("ids", subjectIds.ToArray()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            apart.Add(reader.GetGuid(0));

        return apart;
    }

    /// <summary>Whether two subjects are kept apart.</summary>
    internal static async Task<bool> WasKeptApartAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid left,
        Guid right, CancellationToken ct) =>
        await connection.ScalarAsync(transaction, """
            SELECT 1 FROM scfd.subject_keep_apart WHERE left_subject_id=LEAST(@left,@right)
              AND right_subject_id=GREATEST(@left,@right)
            """, ct, ("left", left), ("right", right)) is not null;

    /// <summary>Keeps two subjects apart; a pair already kept apart is left as it is.</summary>
    /// <returns>The number of pairs written: one for a new pair, zero for an existing one.</returns>
    internal static Task<int> KeepApartAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid left, Guid right,
        DateTimeOffset now, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subject_keep_apart(left_subject_id,right_subject_id,created_at)
            VALUES(LEAST(@left,@right),GREATEST(@left,@right),@now) ON CONFLICT DO NOTHING
            """, ct, ("left", left), ("right", right), ("now", now));

    /// <summary>Reads the lower of two subject ids, the one a kept-apart pair stores first.</summary>
    internal static async Task<Guid> LowerOfAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid left, Guid right,
        CancellationToken ct) =>
        (Guid)(await connection.ScalarAsync(transaction, "SELECT LEAST(CAST(@left AS uuid),CAST(@right AS uuid))",
            ct, ("left", left), ("right", right)))!;

    /// <summary>Points the relations of a folded occurrence at the occurrence that replaces it.</summary>
    internal static Task<int> RepointRelationsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid fromOccurrence,
        Guid toOccurrence, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, "UPDATE scfd.subject_relations SET occurrence_id=@to WHERE occurrence_id=@from",
            ct, ("from", fromOccurrence), ("to", toOccurrence));

    /// <summary>Moves a merged subject's relations to its target, dropping posts the target already has.</summary>
    /// <returns>The number of relation rows the move deleted and updated.</returns>
    internal static Task<int> MoveRelationsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid fromId, Guid intoId,
        CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            DELETE FROM scfd.subject_relations WHERE subject_id=@from AND post_id IN (SELECT post_id FROM scfd.subject_relations WHERE subject_id=@into);
            UPDATE scfd.subject_relations SET subject_id=@into WHERE subject_id=@from
            """, ct, ("from", fromId), ("into", intoId));

    /// <summary>Repoints open flags, kept-apart pairs and earlier merges from a merged subject to its target.</summary>
    internal static Task<int> RedirectMergedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid fromId, Guid intoId,
        DateTimeOffset now, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            UPDATE scfd.subject_flags SET candidate_id=@into WHERE candidate_id=@from;
            INSERT INTO scfd.subject_keep_apart(left_subject_id,right_subject_id,created_at)
            SELECT LEAST(@into,other),GREATEST(@into,other),@now FROM (
                SELECT CASE WHEN left_subject_id=@from THEN right_subject_id ELSE left_subject_id END AS other FROM scfd.subject_keep_apart
                WHERE (left_subject_id=@from OR right_subject_id=@from)) pairs
            WHERE other<>@into ON CONFLICT DO NOTHING;
            DELETE FROM scfd.subject_keep_apart WHERE (left_subject_id=@from OR right_subject_id=@from);
            UPDATE scfd.subjects SET merged_into=@into,updated_at=@now WHERE merged_into=@from
            """, ct, ("from", fromId), ("into", intoId), ("now", now));

    /// <summary>Reads open events with a passed prediction, or not settled since a post of theirs went.</summary>
    /// <remarks>Every settlement saves the event; the five minutes cover one that ran while the post went.</remarks>
    internal static async Task<List<Guid>> ReadStaleEventsAsync(NpgsqlDataSource dataSource, DateOnly today, CancellationToken ct)
    {
        var stale = new List<Guid>();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.Command(null, """
            SELECT e.id FROM scfd.subjects e WHERE e.merged_into IS NULL AND e.subject_type=@type
              AND (EXISTS(SELECT 1 FROM scfd.subject_occurrences o WHERE o.subject_id=e.id AND o.is_predicted AND o.starts<@today)
                OR EXISTS(SELECT 1 FROM scfd.subject_relations r JOIN scfd.posts p ON p.id=r.post_id
                    WHERE r.subject_id=e.id AND (p.merged_into IS NOT NULL OR p.purged_at IS NOT NULL)
                      AND GREATEST(p.last_updated_at,p.purged_at)>=e.updated_at-interval '5 minutes'))
            ORDER BY e.id
            """, ("today", today), ("type", SubjectConstants.EventType));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            stale.Add(reader.GetGuid(0));

        return stale;
    }

    /// <summary>Reads open event subjects similar to a key by <paramref name="floor"/> or more, best first.</summary>
    internal static async Task<List<(SubjectEntity Subject, double Score)>> ReadEventCandidatesAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, IReadOnlyList<string> keys, double floor, CancellationToken ct)
    {
        var candidates = new List<(SubjectEntity, double)>();
        float least = (float)Math.Max(0, floor - 0.2);
        await PostgresSubjectNameRepository.SetFloorAsync(connection, transaction, least, ct);
        // At a floor of zero every open event is a candidate, one that shares no letters included.
        await using var command = connection.Command(transaction, $"""
            SELECT {SubjectColumns},c.score FROM (
                SELECT subject_id,max(score) AS score FROM (
                    {PostgresSubjectNameRepository.KeyMatchesSql}
                    UNION ALL SELECT id,0 FROM scfd.subjects WHERE @floor<=0) found
                GROUP BY subject_id) c
            JOIN scfd.subjects e ON e.id=c.subject_id
            WHERE e.subject_type='event' AND e.merged_into IS NULL
            ORDER BY c.score DESC,e.last_seen_at DESC,e.id LIMIT 20
            """, ("keys", keys.ToArray()), ("floor", least));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            candidates.Add((ReadSubject(reader), reader.GetFloat(16)));

        return candidates;
    }

    /// <summary>Reads open listing subjects that could offer the same thing, most recently seen first.</summary>
    internal static async Task<List<SubjectEntity>> ReadListingCandidatesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        string? offerType, string? cityKey, CancellationToken ct)
    {
        var candidates = new List<SubjectEntity>();
        await using var command = connection.Command(transaction, $"""
            SELECT {SubjectColumns} FROM scfd.subjects e
            WHERE e.subject_type='listing' AND e.merged_into IS NULL
              AND (CAST(@offer AS text) IS NULL OR e.facts->>'offerType' IS NULL OR e.facts->>'offerType'=@offer)
              AND (CAST(@city AS text) IS NULL OR e.facts->'location'->>'cityKey' IS NULL OR e.facts->'location'->>'cityKey'=@city)
            ORDER BY e.last_seen_at DESC,e.id LIMIT 500
            """, ("offer", offerType), ("city", cityKey));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            candidates.Add(ReadSubject(reader));

        return candidates;
    }

    /// <summary>Reads the open listing an ad's source and external key already offer on, or null.</summary>
    internal static async Task<Guid?> ReadListingByLinkAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid? contentSourceId, string? externalKey, Guid postId, CancellationToken ct)
    {
        if (contentSourceId is null || externalKey is null)
            return null;

        return await connection.ScalarAsync(transaction, """
            SELECT r.subject_id FROM scfd.subject_relations r JOIN scfd.subjects e ON e.id=r.subject_id
            WHERE r.offer->>'contentSourceId'=@source AND r.offer->>'externalKey'=@key AND r.post_id<>@post
              AND e.merged_into IS NULL
            ORDER BY r.created_at LIMIT 1
            """, ct, ("source", contentSourceId.Value.ToString("D")), ("key", externalKey), ("post", postId)) as Guid?;
    }

    /// <summary>Reads which of <paramref name="subjectIds"/> hold an offer from <paramref name="authorKey"/>.</summary>
    internal static async Task<HashSet<Guid>> ReadAuthoredAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        IReadOnlyCollection<Guid> subjectIds, string? authorKey, CancellationToken ct)
    {
        var authored = new HashSet<Guid>();

        if (authorKey is null || subjectIds.Count == 0)
            return authored;

        await using var command = connection.Command(transaction, """
            SELECT DISTINCT subject_id FROM scfd.subject_relations WHERE subject_id=ANY(@ids) AND offer->>'authorKey'=@author
            """, ("ids", subjectIds.ToArray()), ("author", authorKey));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            authored.Add(reader.GetGuid(0));

        return authored;
    }

    /// <summary>Reads every offer of a listing with its post, least recently updated first.</summary>
    internal static async Task<List<(Guid PostId, JsonObject Offer)>> ReadOffersAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid subjectId, CancellationToken ct)
    {
        var offers = new List<(Guid, JsonObject)>();
        await using var command = connection.Command(transaction, """
            SELECT post_id,offer::text FROM scfd.subject_relations WHERE subject_id=@subject AND offer IS NOT NULL ORDER BY updated_at,post_id
            """, ("subject", subjectId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            offers.Add((reader.GetGuid(0), SubjectJson.Object(reader.GetString(1))));

        return offers;
    }

    /// <summary>Reads a subject, or null.</summary>
    internal static async Task<SubjectEntity?> ReadSubjectAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid subjectId, CancellationToken ct)
    {
        await using var command = connection.Command(transaction, $"SELECT {SubjectColumns} FROM scfd.subjects e WHERE e.id=@id",
            ("id", subjectId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? ReadSubject(reader) : null;
    }

    /// <summary>Reads a subject's occurrences, earliest first.</summary>
    internal static async Task<List<OccurrenceEntity>> ReadOccurrencesAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid subjectId,
        CancellationToken ct)
    {
        var occurrences = new List<OccurrenceEntity>();
        await using var command = connection.Command(transaction,
            $"SELECT {OccurrenceColumns} FROM scfd.subject_occurrences o WHERE o.subject_id=@subject ORDER BY o.starts,o.id", ("subject", subjectId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            occurrences.Add(new OccurrenceEntity
            {
                Id = reader.GetGuid(0), SubjectId = reader.GetGuid(1), Label = reader.GetString(2), Starts = reader.GetFieldValue<DateOnly>(3),
                Ends = reader.IsDBNull(4) ? null : reader.GetFieldValue<DateOnly>(4), Precision = reader.GetString(5),
                Certainty = reader.GetString(6), IsPredicted = reader.GetBoolean(7), Status = SubjectJson.Read<OccurrenceStatus>(reader.GetString(8)),
                Place = reader.IsDBNull(9) ? null : SubjectJson.Object(reader.GetString(9)), History = SubjectJson.Array(reader.GetString(10)),
                CreatedAt = reader.GetFieldValue<DateTimeOffset>(11), UpdatedAt = reader.GetFieldValue<DateTimeOffset>(12),
            });

        return occurrences;
    }

    /// <summary>Inserts or updates a subject row.</summary>
    internal static Task SaveSubjectAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, SubjectEntity subject, DateTimeOffset now,
        CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subjects(id,subject_type,name,name_key,aliases,alias_keys,primary_domain,facts,status,cadence_type,
                cadence_confidence,first_seen_at,last_seen_at,merged_into,created_at,updated_at)
            VALUES(@id,@type,@name,@key,@aliases,@aliasKeys,@domain,CAST(@facts AS jsonb),@status,@cadence,@confidence,@first,@last,
                @merged,@now,@now)
            ON CONFLICT (id) DO UPDATE SET name=EXCLUDED.name,name_key=EXCLUDED.name_key,aliases=EXCLUDED.aliases,
                alias_keys=EXCLUDED.alias_keys,primary_domain=EXCLUDED.primary_domain,facts=EXCLUDED.facts,status=EXCLUDED.status,
                cadence_type=EXCLUDED.cadence_type,cadence_confidence=EXCLUDED.cadence_confidence,first_seen_at=EXCLUDED.first_seen_at,
                last_seen_at=EXCLUDED.last_seen_at,merged_into=EXCLUDED.merged_into,updated_at=EXCLUDED.updated_at
            """, ct, ("id", subject.Id), ("type", subject.SubjectType), ("name", subject.Name),
            ("key", subject.NameKey), ("aliases", subject.Aliases.ToArray()), ("aliasKeys", subject.AliasKeys.ToArray()),
            ("domain", subject.PrimaryDomain), ("facts", subject.Facts.ToJsonString()), ("status", SubjectJson.Wire(subject.Status)), ("cadence", subject.Cadence),
            ("confidence", subject.CadenceConfidence), ("first", subject.FirstSeenAt), ("last", subject.LastSeenAt), ("merged", subject.MergedInto),
            ("now", now));

    /// <summary>Writes the occurrence changes: inserts the added, updates the changed, deletes the removed.</summary>
    internal static async Task SaveOccurrenceRangeAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        IEnumerable<OccurrenceEntity> occurrences, OccurrenceChanges changes, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var occurrence in occurrences.Where(changes.IsDeleted))
            await connection.ExecuteAsync(transaction, "DELETE FROM scfd.subject_occurrences WHERE id=@id", ct, ("id", occurrence.Id));
        foreach (var occurrence in occurrences.Where(changes.IsWritten))
            await connection.ExecuteAsync(transaction, """
                INSERT INTO scfd.subject_occurrences(id,subject_id,label,starts,ends,precision_level,certainty_type,is_predicted,status,place,history,
                    created_at,updated_at)
                VALUES(@id,@subject,@label,@starts,@ends,@precision,@certainty,@predicted,@status,CAST(@place AS jsonb),CAST(@history AS jsonb),
                    @now,@now)
                ON CONFLICT (id) DO UPDATE SET subject_id=EXCLUDED.subject_id,label=EXCLUDED.label,starts=EXCLUDED.starts,ends=EXCLUDED.ends,
                    precision_level=EXCLUDED.precision_level,certainty_type=EXCLUDED.certainty_type,is_predicted=EXCLUDED.is_predicted,status=EXCLUDED.status,
                    place=EXCLUDED.place,history=EXCLUDED.history,updated_at=EXCLUDED.updated_at
                """, ct, ("id", occurrence.Id), ("subject", occurrence.SubjectId), ("label", occurrence.Label), ("starts", occurrence.Starts),
                ("ends", occurrence.Ends), ("precision", occurrence.Precision), ("certainty", occurrence.Certainty),
                ("predicted", occurrence.IsPredicted), ("status", SubjectJson.Wire(occurrence.Status)), ("place", occurrence.Place?.ToJsonString()),
                ("history", occurrence.History.ToJsonString()), ("now", now));
    }

    /// <summary>Binds or rebinds a post to a subject, dropping its other bindings its current answers replace.</summary>
    /// <returns>The subjects whose binding was dropped.</returns>
    internal static async Task<List<Guid>> BindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, SubjectPost post, string useCase, Guid subjectId,
        Guid? occurrenceId, string role, IReadOnlyList<string> updates, JsonObject? offer, decimal confidence, DateTimeOffset now, CancellationToken ct)
    {
        var left = new List<Guid>();
        await using var command = connection.Command(transaction, """
            INSERT INTO scfd.subject_relations(post_id,subject_id,content_hash,use_case,occurrence_id,role_type,updates,offer,confidence,
                created_at,updated_at)
            VALUES(@post,@subject,@hash,@useCase,@occurrence,@role,@updates,CAST(@offer AS jsonb),@confidence,@now,@now)
            ON CONFLICT (post_id,subject_id) DO UPDATE SET content_hash=EXCLUDED.content_hash,use_case=EXCLUDED.use_case,
                occurrence_id=EXCLUDED.occurrence_id,role_type=EXCLUDED.role_type,updates=EXCLUDED.updates,offer=EXCLUDED.offer,
                confidence=EXCLUDED.confidence,updated_at=EXCLUDED.updated_at;
            DELETE FROM scfd.subject_relations r WHERE r.post_id=@post AND r.subject_id<>@subject
                AND (r.use_case=@useCase OR r.content_hash<>@hash AND NOT EXISTS(SELECT 1 FROM scfd.post_extractions x WHERE x.post_id=@post
                    AND x.content_hash=@hash AND x.use_case=r.use_case AND x.status='done'))
                RETURNING r.subject_id;
            UPDATE scfd.subject_flags SET resolved_at=@now WHERE post_id=@post AND use_case=@useCase AND resolved_at IS NULL
            """, ("post", post.PostId), ("subject", subjectId), ("hash", post.ContentHash), ("useCase", useCase),
            ("occurrence", occurrenceId), ("role", role), ("updates", updates.ToArray()), ("offer", offer?.ToJsonString()),
            ("confidence", confidence), ("now", now));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            left.Add(reader.GetGuid(0));

        return left;
    }

    /// <summary>Points a bound post at the run it is about now; its binding is as old as before.</summary>
    internal static Task<int> RebindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, Guid subjectId, Guid? occurrenceId,
        CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            UPDATE scfd.subject_relations SET occurrence_id=CAST(@occurrence AS uuid)
            WHERE post_id=@post AND subject_id=@subject AND occurrence_id IS DISTINCT FROM CAST(@occurrence AS uuid)
            """, ct, ("post", postId), ("subject", subjectId), ("occurrence", occurrenceId));

    /// <summary>Drops a post's bindings of one use case and closes its open flags.</summary>
    /// <returns>The subjects whose binding was dropped.</returns>
    internal static async Task<List<Guid>> UnbindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, string useCase,
        DateTimeOffset now, CancellationToken ct)
    {
        var left = new List<Guid>();
        await using var command = connection.Command(transaction, """
            DELETE FROM scfd.subject_relations WHERE post_id=@post AND use_case=@useCase RETURNING subject_id;
            UPDATE scfd.subject_flags SET resolved_at=@now WHERE post_id=@post AND use_case=@useCase AND resolved_at IS NULL
            """, ("post", postId), ("useCase", useCase), ("now", now));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            left.Add(reader.GetGuid(0));

        return left;
    }

    /// <summary>Whether a post has a binding or open flag of some use cases, or a resolution that may make one.</summary>
    /// <remarks>One statement: a worker's binding is committed before its queue row goes, so one of the two shows.</remarks>
    internal static async Task<bool> IsBoundOrQueuedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, string[] useCases,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction, """
            SELECT 1 WHERE EXISTS(SELECT 1 FROM scfd.subject_relations WHERE post_id=@post AND use_case=ANY(@useCases))
                OR EXISTS(SELECT 1 FROM scfd.subject_flags WHERE post_id=@post AND use_case=ANY(@useCases) AND resolved_at IS NULL)
                OR EXISTS(SELECT 1 FROM scfd.post_work WHERE post_id=@post AND kind=@kind)
            """, ct, ("post", postId), ("useCases", useCases), ("kind", SubjectConstants.WorkKind)) is not null;

    /// <summary>Records an unsure resolution for review; the post's existing bindings stay.</summary>
    internal static Task FlagAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, SubjectPost post, string useCase, string field,
        string reason, Guid? candidateId, decimal? confidence, DateTimeOffset now, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subject_flags(post_id,content_hash,use_case,field,reason,candidate_id,confidence,created_at)
            VALUES(@post,@hash,@useCase,@field,@reason,@candidate,@confidence,@now)
            ON CONFLICT (post_id,content_hash,use_case,field) DO UPDATE SET reason=EXCLUDED.reason,candidate_id=EXCLUDED.candidate_id,
                confidence=EXCLUDED.confidence,created_at=EXCLUDED.created_at,resolved_at=NULL
            """, ct, ("post", post.PostId), ("hash", post.ContentHash), ("useCase", useCase), ("field", field), ("reason", reason), ("candidate", candidateId), ("confidence", confidence), ("now", now));

    /// <summary>Queues a post's resolution inside the caller's transaction, if the content is still current.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The caller's transaction.</param>
    /// <param name="postId">The post.</param>
    /// <param name="contentHash">The hash of its title and text.</param>
    /// <param name="now">The queue time.</param>
    /// <param name="runId">The re-run that asks, if any; it re-arms the row, and the run's progress waits for it.</param>
    /// <param name="force">Whether to re-arm a waiting row of the same content; one a worker holds always is.</param>
    /// <param name="ct">The token that cancels the write.</param>
    /// <returns>The number of rows queued or re-armed.</returns>
    internal static Task<int> QueueAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId,
        byte[] contentHash, DateTimeOffset now, Guid? runId, bool force, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, $"""
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before,run_id)
            SELECT p.id,@kind,@hash,@now,@now,CAST(@run AS uuid) FROM scfd.posts p
            WHERE p.id=@post AND p.merged_into IS NULL AND p.purged_at IS NULL AND {PostTagsContent.SqlHash("p.base")}=@hash
            ON CONFLICT (post_id,kind) DO UPDATE SET content_hash=EXCLUDED.content_hash,
                queued_at=GREATEST(EXCLUDED.queued_at,scfd.post_work.queued_at+interval '1 microsecond'),
                not_before=EXCLUDED.not_before,attempts=0,last_error=NULL,run_id=COALESCE(EXCLUDED.run_id,scfd.post_work.run_id)
            WHERE scfd.post_work.content_hash<>EXCLUDED.content_hash OR scfd.post_work.lease_owner IS NOT NULL OR CAST(@run AS uuid) IS NOT NULL OR @force
            """, ct, ("kind", SubjectConstants.WorkKind), ("hash", contentHash), ("now", now), ("post", postId),
            ("run", runId), ("force", force));

    /// <summary>Queues posts with a done answer and no relation or flag; a waiting row is re-armed.</summary>
    internal static async Task<int> BackfillAsync(NpgsqlDataSource dataSource, DateTimeOffset? since, int limit, DateTimeOffset now, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        string hash = PostTagsContent.SqlHash("p.base");

        return await connection.ExecuteAsync(null, $"""
            WITH due AS (
                SELECT p.id,{hash} AS content_hash,max(x.updated_at) AS answered FROM scfd.posts p
                JOIN scfd.post_extractions x ON x.post_id=p.id AND x.content_hash={hash} AND x.status='done'
                WHERE p.merged_into IS NULL AND p.purged_at IS NULL
                  AND (CAST(@since AS timestamptz) IS NULL OR x.updated_at>=@since)
                  AND NOT EXISTS(SELECT 1 FROM scfd.subject_relations r WHERE r.post_id=p.id AND r.content_hash=x.content_hash AND r.use_case=x.use_case)
                  AND NOT EXISTS(SELECT 1 FROM scfd.subject_flags f WHERE f.post_id=p.id AND f.content_hash=x.content_hash AND f.use_case=x.use_case)
                  AND NOT EXISTS(SELECT 1 FROM scfd.post_tags t WHERE t.post_id=p.id AND t.content_hash=x.content_hash AND t.status='done'
                      AND t.subject_type<>'event' AND x.use_case<>'extract-' || t.subject_type)
                GROUP BY p.id,{hash}
                ORDER BY answered DESC,p.id LIMIT @limit)
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before)
            SELECT id,@kind,content_hash,@now,@now FROM due
            ON CONFLICT (post_id,kind) DO UPDATE SET content_hash=EXCLUDED.content_hash,queued_at=EXCLUDED.queued_at,
                not_before=EXCLUDED.not_before,attempts=0,last_error=NULL
            WHERE scfd.post_work.lease_owner IS NULL
            """, ct, ("kind", SubjectConstants.WorkKind), ("since", since), ("limit", limit), ("now", now));
    }

    /// <summary>Reads a subject's relations with the source that published each post, earliest first.</summary>
    internal static async Task<List<SubjectRelationModel>> ReadRelationsAsync(NpgsqlConnection connection, Guid subjectId, CancellationToken ct)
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
                Offer = reader.IsDBNull(5) ? null : System.Text.Json.JsonDocument.Parse(reader.GetString(5)).RootElement.Clone(),
                CreatedAtUtc = reader.GetFieldValue<DateTimeOffset>(6), ContentSource = reader.IsDBNull(7) ? null : reader.GetString(7),
            });

        return relations;
    }

    /// <summary>Finds open subjects whose name or an alias is similar to the query keys or text.</summary>
    internal static async Task<List<SubjectSearchHitModel>> SearchAsync(NpgsqlDataSource dataSource, IReadOnlyList<string> keys, string text,
        string? subjectType, string? domain, int limit, CancellationToken ct)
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

    private static async Task<SortedDictionary<string, long>> CountByAsync(NpgsqlConnection connection, string sql, CancellationToken ct)
    {
        var counts = new SortedDictionary<string, long>(StringComparer.Ordinal);
        await using var command = connection.Command(null, sql);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts[reader.GetString(0)] = reader.GetInt64(1);

        return counts;
    }

    private static SubjectEntity ReadSubject(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetGuid(0), SubjectType = reader.GetString(1), Name = reader.GetString(2),
        NameKey = reader.GetString(3), Aliases = [.. reader.GetFieldValue<string[]>(4)], AliasKeys = [.. reader.GetFieldValue<string[]>(5)],
        PrimaryDomain = reader.IsDBNull(6) ? null : reader.GetString(6), Facts = SubjectJson.Object(reader.GetString(7)),
        Status = SubjectJson.Read<SubjectStatus>(reader.GetString(8)), Cadence = reader.GetString(9), CadenceConfidence = reader.GetDecimal(10),
        FirstSeenAt = reader.GetFieldValue<DateTimeOffset>(11), LastSeenAt = reader.GetFieldValue<DateTimeOffset>(12),
        MergedInto = reader.IsDBNull(13) ? null : reader.GetGuid(13), CreatedAt = reader.GetFieldValue<DateTimeOffset>(14),
        UpdatedAt = reader.GetFieldValue<DateTimeOffset>(15),
    };
}
