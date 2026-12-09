using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Represents one claimed queue row; its lease owner and the queue time it was claimed at fence its settle.</summary>
internal sealed record SubjectClaim(Guid PostId, byte[] ContentHash, int Attempts, string Owner, DateTimeOffset QueuedAt);

/// <summary>Holds the subject layer's SQL over <c>scfd.subjects</c>, <c>scfd.subject_occurrences</c>,
/// <c>scfd.subject_relations</c>, <c>scfd.subject_keep_apart</c>, <c>scfd.subject_flags</c> and the
/// <c>subject-resolve</c> kind of <c>scfd.post_work</c>.</summary>
internal static class PostgresSubjectRepository
{
    private const string SubjectColumns = """
        e.id,e.subject_type,e.name,e.name_key,e.aliases,e.alias_keys,e.primary_domain,e.facts::text,e.status,e.cadence_type,
        e.cadence_confidence,e.first_seen_at,e.last_seen_at,e.merged_into,e.created_at,e.updated_at
        """;

    private const string OccurrenceColumns =
        "o.id,o.subject_id,o.label,o.starts,o.ends,o.precision_level,o.certainty_type,o.is_predicted,o.status,o.place::text,o.history::text,"
        + "o.created_at,o.updated_at";

    /// <summary>Serializes resolution and operator changes within a container.</summary>
    internal static Task LockAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken ct) =>
        connection.ScalarAsync(transaction, AdvisoryLocks.LockSubjects,
            ct);

    /// <summary>Reads a post as resolution needs it, or null when it does not exist.</summary>
    internal static async Task<SubjectPost?> ReadPostAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid postId, CancellationToken ct)
    {
        await using var command = connection.Command(transaction, $"""
            SELECT p.merged_into IS NULL AND p.purged_at IS NULL,{PostTagsContent.SqlHash("p.base")},p.first_seen_at,
                p.last_updated_at,p.base->'postedAt'->>'value',l.post_source_id,COALESCE(s.display_name,s.handle),l.external_key,l.url,
                COALESCE(NULLIF(btrim(p.base->'author'->>'url'),''),NULLIF(btrim(p.base->'author'->>'handle'),''),
                    NULLIF(btrim(p.base->'author'->>'name'),''))
            FROM scfd.posts p
            LEFT JOIN LATERAL (SELECT l.post_source_id,l.external_key,l.url FROM scfd.post_links l WHERE l.post_id=p.id
                ORDER BY COALESCE(l.id::text=COALESCE(p.field_prov->>'title',p.field_prov->>'text'),false) DESC,l.retired_at IS NULL DESC,l.first_seen_at,l.id
                LIMIT 1) l ON true
            LEFT JOIN scfd.post_sources s ON s.id=l.post_source_id
            WHERE p.id=@post
            """, ("post", postId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        Guid? source = reader.IsDBNull(5) ? null : reader.GetGuid(5);
        string? author = reader.IsDBNull(9) ? null : reader.GetString(9);
        return new SubjectPost(postId, reader.GetFieldValue<byte[]>(1), reader.GetBoolean(0),
            reader.GetFieldValue<DateTimeOffset>(2), reader.GetFieldValue<DateTimeOffset>(3), PostedOn(reader.IsDBNull(4) ? null : reader.GetString(4)),
            source, reader.IsDBNull(6) ? null : reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7),
            reader.IsDBNull(8) ? null : reader.GetString(8), source is { } id && author is not null ? AuthorKey(id, author) : null);
    }

    /// <summary>Hashes an author's url, handle or name on one source, so offers compare authors without keeping them.</summary>
    internal static string AuthorKey(Guid postSourceId, string author) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{postSourceId:D}\u001f{author.Trim().ToLowerInvariant()}")))[..32];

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
            SELECT subject_id,occurrence_id,content_hash FROM scfd.subject_relations WHERE post_id=@post AND use_case=@useCase
            ORDER BY created_at,subject_id
            """, ("post", postId), ("useCase", useCase));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            bindings.Add(new(reader.GetGuid(0), reader.IsDBNull(1) ? null : reader.GetGuid(1), reader.GetFieldValue<byte[]>(2)));

        return bindings;
    }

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

    /// <summary>Moves the relations of a merged-away subject to its target, dropping those of posts the target already has.</summary>
    /// <returns>The number of relation rows the move deleted and updated.</returns>
    internal static Task<int> MoveRelationsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid fromId, Guid intoId,
        CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            DELETE FROM scfd.subject_relations WHERE subject_id=@from AND post_id IN (SELECT post_id FROM scfd.subject_relations WHERE subject_id=@into);
            UPDATE scfd.subject_relations SET subject_id=@into WHERE subject_id=@from
            """, ct, ("from", fromId), ("into", intoId));

    /// <summary>Repoints what still names a merged-away subject at its target: open flags, kept-apart pairs and earlier merges.</summary>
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

    /// <summary>Reads the open event subjects with a stored prediction that lies before <paramref name="today"/>, in id order.</summary>
    internal static async Task<List<Guid>> ReadStalePredictionsAsync(NpgsqlDataSource dataSource, DateOnly today, CancellationToken ct)
    {
        var stale = new List<Guid>();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.Command(null, """
            SELECT DISTINCT o.subject_id FROM scfd.subject_occurrences o JOIN scfd.subjects e ON e.id=o.subject_id
            WHERE o.is_predicted AND o.starts<@today AND e.merged_into IS NULL AND e.subject_type=@type
            ORDER BY o.subject_id
            """, ("today", today), ("type", SubjectConstants.EventType));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            stale.Add(reader.GetGuid(0));

        return stale;
    }

    /// <summary>Reads open event subjects of a container whose name or an alias is similar to one of the keys, with the
    /// best trigram similarity, at least <paramref name="floor"/>, best first.</summary>
    internal static async Task<List<(SubjectEntity Subject, double Score)>> ReadEventCandidatesAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, IReadOnlyList<string> keys, double floor, CancellationToken ct)
    {
        var candidates = new List<(SubjectEntity, double)>();
        await using var command = connection.Command(transaction, $"""
            SELECT * FROM (
                SELECT {SubjectColumns},GREATEST(
                    (SELECT max(similarity(e.name_key,k)) FROM unnest(CAST(@keys AS text[])) k),
                    COALESCE((SELECT max(similarity(a,k)) FROM unnest(e.alias_keys) a,unnest(CAST(@keys AS text[])) k),0)) AS score
                FROM scfd.subjects e
                WHERE e.subject_type='event' AND e.merged_into IS NULL) c
            WHERE c.score>=@floor ORDER BY c.score DESC,c.last_seen_at DESC LIMIT 20
            """, ("keys", keys.ToArray()), ("floor", (float)Math.Max(0, floor - 0.2)));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            candidates.Add((ReadSubject(reader), reader.GetFloat(16)));

        return candidates;
    }

    /// <summary>Reads open listing subjects of a container that could offer the same thing: the same offer type and
    /// city where both are known, most recently seen first.</summary>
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
    internal static async Task<Guid?> ReadListingByLinkAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid? postSourceId, string? externalKey, Guid postId, CancellationToken ct)
    {
        if (postSourceId is null || externalKey is null)
            return null;

        return await connection.ScalarAsync(transaction, """
            SELECT r.subject_id FROM scfd.subject_relations r JOIN scfd.subjects e ON e.id=r.subject_id
            WHERE r.offer->>'postSourceId'=@source AND r.offer->>'externalKey'=@key AND r.post_id<>@post
              AND e.merged_into IS NULL
            ORDER BY r.created_at LIMIT 1
            """, ct, ("source", postSourceId.Value.ToString("D")), ("key", externalKey), ("post", postId)) as Guid?;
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

    /// <summary>Reads every offer of a listing with its post, least recently updated first, so each author's last offer is
    /// the one they updated last.</summary>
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

    /// <summary>Writes the occurrences that changed: inserts those <paramref name="changes"/> added, updates those it changed,
    /// deletes those it removed.</summary>
    internal static async Task SaveOccurrencesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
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

    /// <summary>Binds a post to a subject, or updates its binding, and drops the post's other bindings for the use case.</summary>
    internal static async Task BindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, SubjectPost post, string useCase, Guid subjectId,
        Guid? occurrenceId, string role, IReadOnlyList<string> updates, JsonObject? offer, decimal confidence, DateTimeOffset now, CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subject_relations(post_id,subject_id,content_hash,use_case,occurrence_id,role_type,updates,offer,confidence,
                created_at,updated_at)
            VALUES(@post,@subject,@hash,@useCase,@occurrence,@role,@updates,CAST(@offer AS jsonb),@confidence,@now,@now)
            ON CONFLICT (post_id,subject_id) DO UPDATE SET content_hash=EXCLUDED.content_hash,use_case=EXCLUDED.use_case,
                occurrence_id=EXCLUDED.occurrence_id,role_type=EXCLUDED.role_type,updates=EXCLUDED.updates,offer=EXCLUDED.offer,
                confidence=EXCLUDED.confidence,updated_at=EXCLUDED.updated_at;
            DELETE FROM scfd.subject_relations WHERE post_id=@post AND use_case=@useCase AND subject_id<>@subject;
            UPDATE scfd.subject_flags SET resolved_at=@now WHERE post_id=@post AND use_case=@useCase AND resolved_at IS NULL
            """, ct, ("post", post.PostId), ("subject", subjectId), ("hash", post.ContentHash), ("useCase", useCase),
            ("occurrence", occurrenceId), ("role", role), ("updates", updates.ToArray()), ("offer", offer?.ToJsonString()),
            ("confidence", confidence), ("now", now));
    }

    /// <summary>Records an unsure resolution for review; the post's existing bindings stay.</summary>
    internal static Task FlagAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, SubjectPost post, string useCase, string field,
        string reason, Guid? candidateId, decimal? confidence, DateTimeOffset now, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subject_flags(post_id,content_hash,use_case,field,reason,candidate_id,confidence,created_at)
            VALUES(@post,@hash,@useCase,@field,@reason,@candidate,@confidence,@now)
            ON CONFLICT (post_id,content_hash,use_case,field) DO UPDATE SET reason=EXCLUDED.reason,candidate_id=EXCLUDED.candidate_id,
                confidence=EXCLUDED.confidence,created_at=EXCLUDED.created_at,resolved_at=NULL
            """, ct, ("post", post.PostId), ("hash", post.ContentHash), ("useCase", useCase), ("field", field), ("reason", reason), ("candidate", candidateId), ("confidence", confidence), ("now", now));

    /// <summary>Queues a post's resolution for its content inside the extraction's transaction; a waiting row takes newer
    /// content and starts its attempts over.</summary>
    /// <remarks>
    ///   - a <paramref name="runId"/> (a re-run) re-arms the row even for the same content and stamps the run, so the re-run's
    ///     answer is resolved and the run's progress waits for it
    ///   - a row a worker holds keeps its lease; the re-queue moves <c>queued_at</c> past the claimed one, so the worker's
    ///     settle leaves the row for the next claim
    /// </remarks>
    internal static Task<int> QueueAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId,
        byte[] contentHash, DateTimeOffset now, CancellationToken ct, Guid? runId = null) =>
        connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before,run_id)
            SELECT p.id,@kind,@hash,@now,@now,CAST(@run AS uuid) FROM scfd.posts p
            WHERE p.id=@post AND p.merged_into IS NULL AND p.purged_at IS NULL
            ON CONFLICT (post_id,kind) DO UPDATE SET content_hash=EXCLUDED.content_hash,
                queued_at=GREATEST(EXCLUDED.queued_at,scfd.post_work.queued_at+interval '1 microsecond'),
                not_before=EXCLUDED.not_before,attempts=0,last_error=NULL,run_id=COALESCE(EXCLUDED.run_id,scfd.post_work.run_id)
            WHERE scfd.post_work.content_hash<>EXCLUDED.content_hash OR CAST(@run AS uuid) IS NOT NULL
            """, ct, ("kind", SubjectConstants.WorkKind), ("hash", contentHash), ("now", now), ("post", postId),
            ("run", runId));

    /// <summary>Claims up to <paramref name="batch"/> due resolutions under a lease, counting the attempt.</summary>
    internal static async Task<IReadOnlyList<SubjectClaim>> ClaimAsync(NpgsqlDataSource dataSource, string owner, DateTimeOffset now, TimeSpan lease,
        int batch, CancellationToken ct)
    {
        var claims = new List<SubjectClaim>();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.Command(null, """
            UPDATE scfd.post_work w SET lease_owner=@owner,lease_until=@until,attempts=w.attempts+1
            FROM (SELECT post_id FROM scfd.post_work
                  WHERE kind=@kind AND not_before<=@now AND (lease_until IS NULL OR lease_until<@now)
                  ORDER BY not_before,post_id LIMIT @batch FOR UPDATE SKIP LOCKED) due
            WHERE w.post_id=due.post_id AND w.kind=@kind
            RETURNING w.post_id,w.content_hash,w.attempts,w.queued_at
            """, ("owner", owner), ("until", now + lease), ("kind", SubjectConstants.WorkKind), ("now", now), ("batch", batch));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            claims.Add(new(reader.GetGuid(0), reader.GetFieldValue<byte[]>(1), reader.GetInt32(2), owner,
                reader.GetFieldValue<DateTimeOffset>(3)));

        return claims;
    }

    /// <summary>Settles a claimed row while the claim still holds it: a finished or moot resolution deletes it, a failure sets
    /// the retry time and error, and the lease is released. A row re-queued during the claim (a later <c>queued_at</c>) stays,
    /// released; a row another worker re-claimed after the lease ran out is left alone.</summary>
    internal static async Task SettleAsync(NpgsqlDataSource dataSource, SubjectClaim claim, bool done, DateTimeOffset? retryAt, string? error,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(null, """
            DELETE FROM scfd.post_work WHERE post_id=@post AND kind=@kind AND lease_owner=@owner AND queued_at=@queued
                AND content_hash=@hash AND @done;
            UPDATE scfd.post_work SET not_before=COALESCE(CAST(@retry AS timestamptz),not_before),last_error=@error
            WHERE post_id=@post AND kind=@kind AND lease_owner=@owner AND queued_at=@queued AND content_hash=@hash AND NOT @done;
            UPDATE scfd.post_work SET lease_owner=NULL,lease_until=NULL WHERE post_id=@post AND kind=@kind AND lease_owner=@owner
            """, ct, ("post", claim.PostId), ("kind", SubjectConstants.WorkKind), ("hash", claim.ContentHash), ("done", done),
            ("retry", retryAt), ("error", error), ("owner", claim.Owner), ("queued", claim.QueuedAt));
    }

    /// <summary>Queues stored posts whose current content has a done extraction answer and neither a relation nor a flag
    /// for it; a waiting row is re-armed unless a worker holds it.</summary>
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
                (SELECT COALESCE(s.display_name,s.handle) FROM scfd.post_links l JOIN scfd.post_sources s ON s.id=l.post_source_id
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
                CreatedAtUtc = reader.GetFieldValue<DateTimeOffset>(6), PostSource = reader.IsDBNull(7) ? null : reader.GetString(7),
            });

        return relations;
    }

    /// <summary>Finds open subjects whose name or an alias is similar to the query keys or text.</summary>
    internal static async Task<List<SubjectSearchHitModel>> SearchAsync(NpgsqlDataSource dataSource, IReadOnlyList<string> keys, string text,
        string? subjectType, string? domain, int limit, CancellationToken ct)
    {
        var hits = new List<SubjectSearchHitModel>();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.Command(null, """
            SELECT * FROM (
                SELECT e.id,e.subject_type,e.name,e.primary_domain,e.cadence_type,e.status,GREATEST(
                    COALESCE((SELECT max(GREATEST(similarity(e.name_key,k),word_similarity(k,e.name_key))) FROM unnest(CAST(@keys AS text[])) k),0),
                    COALESCE((SELECT max(GREATEST(similarity(a,k),word_similarity(k,a))) FROM unnest(e.alias_keys) a,unnest(CAST(@keys AS text[])) k),0),
                    similarity(lower(e.name),lower(@text)),
                    COALESCE((SELECT max(similarity(lower(a),lower(@text))) FROM unnest(e.aliases) a),0)) AS score,
                    (SELECT array_agg(DISTINCT CAST(extract(year FROM o.starts) AS integer) ORDER BY CAST(extract(year FROM o.starts) AS integer))
                     FROM scfd.subject_occurrences o WHERE o.subject_id=e.id AND NOT o.is_predicted) AS years,
                    (SELECT min(o.starts) FROM scfd.subject_occurrences o WHERE o.subject_id=e.id AND o.is_predicted) AS predicted,
                    (SELECT count(*) FROM scfd.subject_relations r WHERE r.subject_id=e.id) AS posts
                FROM scfd.subjects e
                WHERE e.merged_into IS NULL AND (CAST(@type AS text) IS NULL OR e.subject_type=@type)
                  AND (CAST(@domain AS text) IS NULL OR e.primary_domain=@domain OR left(e.primary_domain,length(@domain)+1)=@domain || '/')) h
            WHERE h.score>=0.35 ORDER BY h.score DESC,h.name,h.id LIMIT @limit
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

    private static DateOnly? PostedOn(string? value)
    {
        if (value is not { Length: >= 10 })
            return null;

        return DateOnly.TryParseExact(value[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    }
}
