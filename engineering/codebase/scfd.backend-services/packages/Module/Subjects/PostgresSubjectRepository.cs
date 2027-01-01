using System.Text.Json.Nodes;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Accesses subjects with their occurrences, relations, pairs kept apart and flags.</summary>
internal static partial class PostgresSubjectRepository
{
    private const string SubjectColumns = """
        e.id,e.subject_type,e.name,e.name_key,e.aliases,e.alias_keys,e.primary_domain,e.facts::text,e.status,e.cadence_type,
        e.cadence_confidence,e.first_seen_at,e.last_seen_at,e.merged_into,e.created_at,e.updated_at
        """;

    private const string OccurrenceColumns =
        "o.id,o.subject_id,o.label,o.starts,o.ends,o.precision_level,o.certainty_type,o.is_predicted,o.status,o.place::text,o.history::text,"
        + "o.created_at,o.updated_at";

    /// <summary>Serializes resolution and operator changes.</summary>
    internal static Task LockAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken ct)
    {
        return connection.ScalarAsync(transaction, AdvisoryLocks.LockSubjects,
            ct);
    }

    /// <summary>Reads a post's existing bindings for one use case.</summary>
    internal static async Task<List<SubjectBinding>> ReadBindingsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        string useCase,
        CancellationToken ct)
    {
        var bindings = new List<SubjectBinding>();
        await using var command = connection.Command(transaction, $"""
            SELECT r.subject_id,r.occurrence_id,r.content_hash,r.updated_at,{WasAwaySql}
            FROM scfd.subject_relations r WHERE r.post_id=@post AND r.use_case=@useCase ORDER BY r.created_at,r.subject_id
            """, ("post", postId), ("useCase", useCase));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            bindings.Add(new(reader.GetGuid(0), reader.IsDBNull(1) ? null : reader.GetGuid(1), reader.GetFieldValue<byte[]>(2),
                reader.GetFieldValue<DateTimeOffset>(3), reader.GetBoolean(4)));

        return bindings;
    }

    /// <summary>Reads the subjects kept apart from any of <paramref name="subjectIds"/>.</summary>
    internal static async Task<HashSet<Guid>> ReadKeptApartAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        IReadOnlyCollection<Guid> subjectIds,
        CancellationToken ct)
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
    internal static async Task<bool> WasKeptApartAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid left,
        Guid right,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction, """
            SELECT 1 FROM scfd.subject_keep_apart WHERE left_subject_id=LEAST(@left,@right)
              AND right_subject_id=GREATEST(@left,@right)
            """, ct, ("left", left), ("right", right)) is not null;
    }

    /// <summary>Keeps two subjects apart; a pair already kept apart is left as it is.</summary>
    /// <returns>The number of pairs written: one for a new pair, zero for an existing one.</returns>
    internal static Task<int> KeepApartAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid left,
        Guid right,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subject_keep_apart(left_subject_id,right_subject_id,created_at)
            VALUES(LEAST(@left,@right),GREATEST(@left,@right),@now) ON CONFLICT DO NOTHING
            """, ct, ("left", left), ("right", right), ("now", now));
    }

    /// <summary>Reads the lower of two subject ids, the one a kept-apart pair stores first.</summary>
    internal static async Task<Guid> ReadLowerIdAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid left,
        Guid right,
        CancellationToken ct)
    {
        return (Guid)(await connection.ScalarAsync(transaction,
            "SELECT LEAST(CAST(@left AS uuid),CAST(@right AS uuid))",
            ct, ("left", left), ("right", right)))!;
    }

    /// <summary>Points the relations of a folded occurrence at the occurrence that replaces it.</summary>
    internal static Task<int> RepointRelationsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid fromOccurrence,
        Guid toOccurrence,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, "UPDATE scfd.subject_relations SET occurrence_id=@to WHERE occurrence_id=@from",
            ct, ("from", fromOccurrence), ("to", toOccurrence));
    }

    /// <summary>Moves a merged subject's relations to its target, dropping posts the target already has.</summary>
    /// <returns>The number of relation rows the move deleted and updated.</returns>
    internal static Task<int> MoveRelationsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid fromId,
        Guid intoId,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            DELETE FROM scfd.subject_relations WHERE subject_id=@from AND post_id IN (SELECT post_id FROM scfd.subject_relations WHERE subject_id=@into);
            UPDATE scfd.subject_relations SET subject_id=@into WHERE subject_id=@from
            """, ct, ("from", fromId), ("into", intoId));
    }

    /// <summary>Repoints open flags, kept-apart pairs and earlier merges from a merged subject to its target.</summary>
    internal static Task<int> RedirectMergedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid fromId,
        Guid intoId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            UPDATE scfd.subject_flags SET candidate_id=@into WHERE candidate_id=@from;
            INSERT INTO scfd.subject_keep_apart(left_subject_id,right_subject_id,created_at)
            SELECT LEAST(@into,other),GREATEST(@into,other),@now FROM (
                SELECT CASE WHEN left_subject_id=@from THEN right_subject_id ELSE left_subject_id END AS other FROM scfd.subject_keep_apart
                WHERE (left_subject_id=@from OR right_subject_id=@from)) pairs
            WHERE other<>@into ON CONFLICT DO NOTHING;
            DELETE FROM scfd.subject_keep_apart WHERE (left_subject_id=@from OR right_subject_id=@from);
            UPDATE scfd.subjects SET merged_into=@into,updated_at=@now WHERE merged_into=@from
            """, ct, ("from", fromId), ("into", intoId), ("now", now));
    }

    /// <summary>Reads open events with a passed prediction, or not settled since a post of theirs went.</summary>
    /// <remarks>Every settlement saves the event; the five minutes cover one that ran while the post went.</remarks>
    internal static async Task<List<Guid>> ReadStaleEventsAsync(
        NpgsqlDataSource dataSource,
        DateOnly today,
        CancellationToken ct)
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

    /// <summary>Reads every offer of a listing with its post, least recently updated first.</summary>
    internal static async Task<List<(Guid PostId, JsonObject Offer)>> ReadOffersAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid subjectId,
        CancellationToken ct)
    {
        var offers = new List<(Guid, JsonObject)>();
        await using var command = connection.Command(transaction, """
            SELECT post_id,offer::text FROM scfd.subject_relations WHERE subject_id=@subject AND offer IS NOT NULL ORDER BY updated_at,post_id
            """, ("subject", subjectId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            offers.Add((reader.GetGuid(0), SubjectJson.Object(reader, 1)));

        return offers;
    }

    /// <summary>Reads a subject, or null.</summary>
    internal static async Task<SubjectEntity?> ReadSubjectAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid subjectId,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, $"SELECT {SubjectColumns} FROM scfd.subjects e WHERE e.id=@id",
            ("id", subjectId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? ReadSubject(reader) : null;
    }

    /// <summary>Reads a subject's occurrences, earliest first.</summary>
    internal static async Task<List<OccurrenceEntity>> ReadOccurrencesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid subjectId,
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
                Place = reader.IsDBNull(9) ? null : SubjectJson.Object(reader, 9), History = SubjectJson.Array(reader, 10),
                CreatedAt = reader.GetFieldValue<DateTimeOffset>(11), UpdatedAt = reader.GetFieldValue<DateTimeOffset>(12),
            });

        return occurrences;
    }

    /// <summary>Inserts or updates a subject row.</summary>
    internal static Task SaveSubjectAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        SubjectEntity subject,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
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
    }

    /// <summary>Writes the occurrence changes: inserts the added, updates the changed, deletes the removed.</summary>
    internal static async Task SaveOccurrenceRangeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        IEnumerable<OccurrenceEntity> occurrences,
        OccurrenceChanges changes,
        DateTimeOffset now,
        CancellationToken ct)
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
    internal static async Task<List<Guid>> BindAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        SubjectPost post,
        string useCase,
        Guid subjectId,
        Guid? occurrenceId,
        string role,
        IReadOnlyList<string> updates,
        JsonObject? offer,
        decimal confidence,
        DateTimeOffset now,
        CancellationToken ct)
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
    internal static Task<int> RebindAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        Guid subjectId,
        Guid? occurrenceId,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            UPDATE scfd.subject_relations SET occurrence_id=CAST(@occurrence AS uuid)
            WHERE post_id=@post AND subject_id=@subject AND occurrence_id IS DISTINCT FROM CAST(@occurrence AS uuid)
            """, ct, ("post", postId), ("subject", subjectId), ("occurrence", occurrenceId));
    }

    /// <summary>Drops a post's bindings of one use case and closes its open flags.</summary>
    /// <returns>The subjects whose binding was dropped.</returns>
    internal static async Task<List<Guid>> UnbindAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        string useCase,
        DateTimeOffset now,
        CancellationToken ct)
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

    /// <summary>Records an unsure resolution for review; the post's existing bindings stay.</summary>
    internal static Task FlagAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        SubjectPost post,
        string useCase,
        string field,
        string reason,
        Guid? candidateId,
        decimal? confidence,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subject_flags(post_id,content_hash,use_case,field,reason,candidate_id,confidence,created_at)
            VALUES(@post,@hash,@useCase,@field,@reason,@candidate,@confidence,@now)
            ON CONFLICT (post_id,content_hash,use_case,field) DO UPDATE SET reason=EXCLUDED.reason,candidate_id=EXCLUDED.candidate_id,
                confidence=EXCLUDED.confidence,created_at=EXCLUDED.created_at,resolved_at=NULL
            """, ct, ("post", post.PostId), ("hash", post.ContentHash), ("useCase", useCase), ("field", field), ("reason", reason), ("candidate", candidateId), ("confidence", confidence), ("now", now));
    }

    private static SubjectEntity ReadSubject(NpgsqlDataReader reader)
    {
        return new()
        {
            Id = reader.GetGuid(0), SubjectType = reader.GetString(1), Name = reader.GetString(2),
            NameKey = reader.GetString(3), Aliases = [.. reader.GetFieldValue<string[]>(4)], AliasKeys = [.. reader.GetFieldValue<string[]>(5)],
            PrimaryDomain = reader.IsDBNull(6) ? null : reader.GetString(6), Facts = SubjectJson.Object(reader, 7),
            Status = SubjectJson.Read<SubjectStatus>(reader.GetString(8)), Cadence = reader.GetString(9), CadenceConfidence = reader.GetDecimal(10),
            FirstSeenAt = reader.GetFieldValue<DateTimeOffset>(11),
            LastSeenAt = reader.GetFieldValue<DateTimeOffset>(12),
            MergedInto = reader.IsDBNull(13) ? null : reader.GetGuid(13), CreatedAt = reader.GetFieldValue<DateTimeOffset>(14),
            UpdatedAt = reader.GetFieldValue<DateTimeOffset>(15),
        };
    }
}
