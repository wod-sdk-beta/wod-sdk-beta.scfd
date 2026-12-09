using System.Text.Json;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Represents a post as the pass reads it: the post, the strictest model-processing mode of the sources supplying
/// its title and text, and the section hint for <c>sourceCategory</c>.</summary>
internal sealed record PostTagsSubject(PostModel Post, bool IsCurrent, ModelProcessingModeType ModeType, string? Section, string? SectionUrl = null, Guid? PostSourceId = null)
{
    /// <summary>Gets whether work nobody named may send the post to a model: every source is <c>auto</c>.</summary>
    internal bool IsAutomatic => ModeType == ModelProcessingModeType.Auto;

    /// <summary>Gets whether an operator who names the post may send it to a model: no source is <c>off</c>.</summary>
    internal bool IsExplicit => ModeType != ModelProcessingModeType.Off;

    /// <summary>Gets whether a queued row may run: an automatic one needs <c>auto</c>, an explicit one any mode but <c>off</c>.</summary>
    internal bool IsAllowed(bool explicitRow) => explicitRow ? IsExplicit : IsAutomatic;
}

/// <summary>Represents one claimed queue row; a re-run's row carries its run and whether an operator named the post.</summary>
internal sealed record PostTagsClaim(Guid PostId, byte[] ContentHash, int Attempts, Guid? RunId = null, bool IsExplicit = false);

/// <summary>Holds the pass's SQL over <c>scfd.post_work</c>, <c>scfd.post_tags</c> and <c>scfd.taxonomy_nodes</c>.</summary>
internal static class PostgresPostTagsRepository
{
    /// <summary>The condition, over post alias <c>p</c>, that the links supplying the title and text exist and that
    /// every one of their sources processes automatically (<c>auto</c>): what any queue nobody named needs. A source in
    /// <c>manual</c> or <c>off</c> mode, or one the instance turned off in its source catalog, keeps its words away from automatic work.</summary>
    internal const string AutoSql = $"""
        EXISTS(SELECT 1 FROM scfd.post_links l WHERE l.post_id=p.id AND l.id::text IN (p.field_prov->>'title',p.field_prov->>'text'))
        AND NOT EXISTS(SELECT 1 FROM scfd.post_links l JOIN scfd.post_sources s ON s.id=l.post_source_id
            WHERE l.post_id=p.id AND l.id::text IN (p.field_prov->>'title',p.field_prov->>'text')
              AND (s.model_processing_mode_type<>'auto' OR {CatalogGate.PostSourceOff}))
        """;

    /// <summary>The strictest mode, over post alias <c>p</c>, of the sources supplying the title and text: <c>off</c> when
    /// none supplies them or any is off (its mode, or the instance's catalog), <c>manual</c> when any is manual, else <c>auto</c>.</summary>
    internal const string ModeSql = $"""
        (SELECT CASE WHEN count(*)=0 OR bool_or(s.model_processing_mode_type='off' OR {CatalogGate.PostSourceOff}) THEN 'off'
                     WHEN bool_or(s.model_processing_mode_type='manual') THEN 'manual' ELSE 'auto' END
         FROM scfd.post_links l JOIN scfd.post_sources s ON s.id=l.post_source_id
         WHERE l.post_id=p.id AND l.id::text IN (p.field_prov->>'title',p.field_prov->>'text'))
        """;

    /// <summary>Reads a mode <see cref="ModeSql"/> returns.</summary>
    internal static ModelProcessingModeType ParseMode(string mode) => mode switch
    {
        "auto" => ModelProcessingModeType.Auto,
        "manual" => ModelProcessingModeType.Manual,
        _ => ModelProcessingModeType.Off,
    };

    /// <summary>Reads the active taxonomy as <c>key — label</c> lines in key order, so the rendered system prompt stays
    /// byte-identical between calls and the provider's prompt cache holds.</summary>
    internal static async Task<(IReadOnlySet<string> Keys, string Rendered)> ReadTaxonomyAsync(NpgsqlDataSource dataSource, CancellationToken ct)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var lines = new List<string>();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.Command(null,
            "SELECT key,label FROM scfd.taxonomy_nodes WHERE is_active ORDER BY key COLLATE \"C\"");
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            keys.Add(reader.GetString(0));
            lines.Add($"{reader.GetString(0)} — {reader.GetString(1)}");
        }

        return (keys, string.Join('\n', lines));
    }

    /// <summary>Reads a post by id, whatever its container, or null when it does not exist.</summary>
    internal static async Task<PostTagsSubject?> ReadSubjectAsync(NpgsqlDataSource dataSource, ListingFieldMaps maps, Guid postId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        bool current;
        ModelProcessingModeType mode;
        string? section, sectionUrl;
        Guid? postSourceId;
        await using (var command = connection.Command(null, $"""
                         SELECT p.merged_into IS NULL AND p.purged_at IS NULL,{ModeSql},section.name,section.url,section.post_source_id
                         FROM scfd.posts p
                         LEFT JOIN LATERAL (
                             SELECT pl.name,pl.scope->>'url' AS url,l.post_source_id FROM scfd.post_links l
                             JOIN scfd.captures c ON c.id=l.latest_capture_id AND c.captured_at=l.latest_captured_at
                             JOIN scfd.runs r ON r.id=c.run_id
                             JOIN scfd.pipelines pl ON pl.id=r.pipeline_id
                             WHERE l.post_id=p.id AND l.id::text=COALESCE(p.field_prov->>'text',p.field_prov->>'title')
                               AND COALESCE(pl.name,'')<>''
                             LIMIT 1) section ON true
                         WHERE p.id=@post
                         """, ("post", postId)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            if (!await reader.ReadAsync(ct))
                return null;

            current = reader.GetBoolean(0);
            mode = ParseMode(reader.GetString(1));
            section = reader.IsDBNull(2) ? null : reader.GetString(2);
            sectionUrl = reader.IsDBNull(3) ? null : reader.GetString(3);
            postSourceId = reader.IsDBNull(4) ? null : reader.GetGuid(4);
        }
        var post = await PostgresPostRepository.ReadPostAsync(maps, connection, null, postId, ct);

        return post is null ? null : new PostTagsSubject(post, current, mode, section, sectionUrl, postSourceId);
    }

    /// <summary>Reads the base of a post's revision from a delivered snapshot, for an eval subject that names a revision
    /// the post has moved past; null when no subscription received it.</summary>
    internal static async Task<PostEnvelope?> ReadDeliveredBaseAsync(NpgsqlDataSource dataSource, Guid postId, int revision, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var json = await connection.ScalarAsync(null, """
            SELECT (payload->'base')::text FROM scfd.subscription_event
            WHERE post_id=@post AND revision=@revision AND payload->'base' IS NOT NULL ORDER BY id LIMIT 1
            """, ct, ("post", postId), ("revision", revision));

        return json is string text ? JsonSerializer.Deserialize<PostEnvelope>(text, JsonOptionsConstants.Default) : null;
    }

    /// <summary>Claims up to <paramref name="batch"/> due posts under a lease, counting the attempt.</summary>
    internal static async Task<IReadOnlyList<PostTagsClaim>> ClaimAsync(NpgsqlDataSource dataSource, string owner, DateTimeOffset now,
        TimeSpan lease, int batch, CancellationToken ct)
    {
        var claims = new List<PostTagsClaim>();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.Command(null, """
            UPDATE scfd.post_work w SET lease_owner=@owner,lease_until=@until,attempts=w.attempts+1
            FROM (SELECT post_id FROM scfd.post_work
                  WHERE kind=@kind AND not_before<=@now AND (lease_until IS NULL OR lease_until<@now)
                  ORDER BY not_before,post_id LIMIT @batch FOR UPDATE SKIP LOCKED) due
            WHERE w.post_id=due.post_id AND w.kind=@kind
            RETURNING w.post_id,w.content_hash,w.attempts,w.run_id,w.is_explicit
            """, ("owner", owner), ("until", now + lease), ("kind", PostTagsConstants.WorkKind), ("now", now), ("batch", batch));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            claims.Add(new(reader.GetGuid(0), reader.GetFieldValue<byte[]>(1), reader.GetInt32(2),
                reader.IsDBNull(3) ? null : reader.GetGuid(3), reader.GetBoolean(4)));

        return claims;
    }

    /// <summary>Removes a claimed queue row that no longer applies: the post is gone, merged, empty or its source's mode
    /// refuses the row. A row re-queued for newer content stays, its lease released so the newer content runs next.</summary>
    internal static async Task DropAsync(NpgsqlDataSource dataSource, PostTagsClaim claim, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(null, """
            DELETE FROM scfd.post_work WHERE post_id=@post AND kind=@kind AND content_hash=@hash;
            UPDATE scfd.post_work SET lease_owner=NULL,lease_until=NULL WHERE post_id=@post AND kind=@kind
            """, ct, ("post", claim.PostId), ("kind", PostTagsConstants.WorkKind), ("hash", claim.ContentHash));
    }

    /// <summary>Queues stored posts that have no done answer for their current title and text.</summary>
    internal static async Task<int> BackfillAsync(NpgsqlDataSource dataSource, DateTimeOffset? since, int limit, Guid? postSourceId,
        DateTimeOffset now, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        string hash = PostTagsContent.SqlHash("p.base");

        return await connection.ExecuteAsync(null, $"""
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before)
            SELECT p.id,@kind,{hash},@now,@now FROM scfd.posts p
            WHERE p.merged_into IS NULL AND p.purged_at IS NULL
              AND (CAST(@since AS timestamptz) IS NULL OR p.last_updated_at>=@since)
              AND (btrim(COALESCE(p.base->>'title',''))<>'' OR btrim(COALESCE(p.base->>'text',''))<>'')
              AND (CAST(@source AS uuid) IS NULL OR EXISTS(SELECT 1 FROM scfd.post_links l
                   WHERE l.post_id=p.id AND l.post_source_id=@source AND l.retired_at IS NULL))
              AND {AutoSql}
              AND NOT EXISTS(SELECT 1 FROM scfd.post_tags t WHERE t.post_id=p.id AND t.content_hash={hash} AND t.status='done')
            ORDER BY p.last_updated_at DESC,p.id LIMIT @limit
            ON CONFLICT (post_id,kind) DO UPDATE SET content_hash=EXCLUDED.content_hash,queued_at=EXCLUDED.queued_at,
                not_before=EXCLUDED.not_before,attempts=0,last_error=NULL
            WHERE scfd.post_work.lease_owner IS NULL
            """, ct, ("kind", PostTagsConstants.WorkKind), ("now", now), ("since", since), ("source", postSourceId), ("limit", limit));
    }

    /// <summary>The condition, over a <c>scfd.post_tags</c> row, that a model gave the answer: tags a source section implies
    /// (<see cref="PostTagsConstants.RuleHashPrefix"/>) are no answer to count against attempts and cost.</summary>
    private const string ModelAnswer = "COALESCE(prompt_hash,'') NOT LIKE 'rule:%'";

    /// <summary>Counts model answers since a time: by status, subject type and primary domain, and flags by field and proposed
    /// value; never post text. Tags a rule wrote are left out.</summary>
    internal static async Task<PostTagsReportModel> CountAsync(NpgsqlDataSource dataSource, DateTimeOffset since, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var statuses = await CountByAsync(connection, $"SELECT status,count(*) FROM scfd.post_tags WHERE created_at>=@since AND {ModelAnswer} GROUP BY 1", since, ct);
        var types = await CountByAsync(connection,
            $"SELECT subject_type,count(*) FROM scfd.post_tags WHERE status='done' AND created_at>=@since AND {ModelAnswer} GROUP BY 1", since, ct);
        var domains = await CountByAsync(connection, """
            SELECT split_part(d->>'node','/',1),count(*) FROM scfd.post_tags t,jsonb_array_elements(t.domains) d
            WHERE t.status='done' AND t.created_at>=@since AND (d->>'primary')::boolean AND COALESCE(t.prompt_hash,'') NOT LIKE 'rule:%' GROUP BY 1
            """, since, ct);
        var flags = new List<PostTagsFlagCount>();
        await using (var command = connection.Command(null, """
                         SELECT f->>'field',f->>'proposed',count(*) FROM scfd.post_tags t,jsonb_array_elements(t.flags) f
                         WHERE t.status='done' AND t.created_at>=@since AND COALESCE(t.prompt_hash,'') NOT LIKE 'rule:%' GROUP BY 1,2 ORDER BY 3 DESC,1,2 LIMIT 50
                         """, ("since", since)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                flags.Add(new PostTagsFlagCount
                {
                    Field = reader.GetString(0), Proposed = reader.IsDBNull(1) ? null : reader.GetString(1), Count = reader.GetInt64(2),
                });
        var queued = (long)(await connection.ScalarAsync(null, "SELECT count(*) FROM scfd.post_work WHERE kind=@kind", ct,
            ("kind", PostTagsConstants.WorkKind)))!;

        return new PostTagsReportModel
        {
            SinceUtc = since, Statuses = statuses, SubjectTypes = types, Domains = domains, Flags = flags, Queued = queued,
        };
    }

    /// <summary>Stores a post-tags answer keyed by <c>(post_id, content_hash)</c>; a failed or unavailable answer never replaces a done one.</summary>
    internal static Task<int> UpsertAnswerAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostTagsRecord record, bool done,
        DateTimeOffset now, CancellationToken ct)
    {
        var tags = record.Tags;

        return connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.post_tags(post_id,content_hash,revision,prompt_version,prompt_hash,inference_id,model,
                subject_type,domains,topics,about,timeframe_type,items,language,confidence,title_en,flags,status,error,created_at)
            VALUES(@post,@hash,@revision,@promptVersion,@promptHash,@inference,@model,@subject,CAST(@domains AS jsonb),@topics,
                @about,@timeframe,@items,@language,@confidence,@titleEn,CAST(@flags AS jsonb),@status,@error,@now)
            ON CONFLICT (post_id,content_hash) DO UPDATE SET revision=EXCLUDED.revision,prompt_version=EXCLUDED.prompt_version,
                prompt_hash=EXCLUDED.prompt_hash,inference_id=EXCLUDED.inference_id,model=EXCLUDED.model,subject_type=EXCLUDED.subject_type,
                domains=EXCLUDED.domains,topics=EXCLUDED.topics,about=EXCLUDED.about,timeframe_type=EXCLUDED.timeframe_type,items=EXCLUDED.items,
                language=EXCLUDED.language,confidence=EXCLUDED.confidence,title_en=EXCLUDED.title_en,flags=EXCLUDED.flags,
                status=EXCLUDED.status,error=EXCLUDED.error,created_at=EXCLUDED.created_at
            WHERE scfd.post_tags.status<>'done' OR EXCLUDED.status='done'
            """, ct, ("post", record.PostId), ("hash", record.ContentHash), ("revision", record.Revision),
            ("promptVersion", record.PromptVersion), ("promptHash", record.PromptHash), ("inference", record.InferenceId), ("model", record.Model),
            ("subject", done ? tags!.SubjectType : null), ("domains", Json(done ? tags!.Domains : Array.Empty<PostTagsDomain>())),
            ("topics", done ? tags!.Topics.ToArray() : Array.Empty<string>()), ("about", tags?.About), ("timeframe", done ? tags!.Timeframe : null),
            ("items", tags?.Items), ("language", tags?.Language), ("confidence", tags?.Confidence), ("titleEn", tags?.TitleEn),
            ("flags", Json(done ? tags!.Flags : Array.Empty<PostTagsFlag>())),
            ("status", SnakeCaseEnum<ExtractionStatus>.ToText(record.Status)), ("error", record.Error), ("now", now));
    }

    /// <summary>Settles the queue row after an answer: releases its lease, then a done answer clears the row for its hash and any
    /// other outcome sets the row's retry time and error.</summary>
    internal static Task<int> SettleWorkAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostTagsRecord record, bool done,
        CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            UPDATE scfd.post_work SET lease_owner=NULL,lease_until=NULL WHERE post_id=@post AND kind=@kind;
            DELETE FROM scfd.post_work WHERE post_id=@post AND kind=@kind AND content_hash=@hash AND @done;
            UPDATE scfd.post_work SET not_before=COALESCE(CAST(@retry AS timestamptz),not_before),last_error=@error
            WHERE post_id=@post AND kind=@kind AND content_hash=@hash AND NOT @done
            """, ct, ("post", record.PostId), ("kind", PostTagsConstants.WorkKind), ("hash", record.ContentHash), ("done", done),
            ("retry", record.RetryAtUtc), ("error", record.Error));

    /// <summary>Reads the done answers a resolve writes back: the tags for the post's current title and text, else the
    /// newest, so tags stay on the post until a new answer replaces them; and the done <c>extract-event</c> answer about
    /// the same content as those tags. Only an identified, dated event about the current content can supply a missing
    /// post kind.</summary>
    internal static async Task<(StoredPostTags? Tags, StoredEventExtraction? Event)> ReadStoredAnswersAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, Guid postId, byte[] contentHash, CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT t.subject_type,t.domains::text,t.topics,t.title_en,t.confidence,t.prompt_version,t.model,
                e.post_id IS NOT NULL,e.answer->>'formatType',(e.answer->'occurrences'->0)::text,t.timeframe_type,t.prompt_hash,
                COALESCE(e.content_hash=@hash AND e.role IN ('announcement','update','report')
                    AND (NULLIF(btrim(e.answer->'name'->>'en'),'') IS NOT NULL
                        OR NULLIF(btrim(e.answer->'name'->>'original'),'') IS NOT NULL),false)
            FROM scfd.post_tags t
            LEFT JOIN scfd.post_extractions e ON e.post_id=t.post_id AND e.content_hash=t.content_hash
                AND e.use_case=@useCase AND e.status='done' AND t.subject_type='event'
            WHERE t.post_id=@post AND t.status='done' ORDER BY t.content_hash=@hash DESC,t.created_at DESC LIMIT 1
            """, ("post", postId), ("hash", contentHash), ("useCase", PostExtractionConstants.EventUseCase));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return (null, null);

        var tags = new StoredPostTags(reader.GetString(0), Read(reader.GetString(1), new List<PostTagsDomain>()),
            reader.GetFieldValue<string[]>(2), reader.IsDBNull(3) ? null : reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetDecimal(4), reader.IsDBNull(5) ? null : reader.GetInt32(5),
            reader.IsDBNull(6) ? null : reader.GetString(6), reader.IsDBNull(10) ? null : reader.GetString(10),
            reader.IsDBNull(11) || !reader.GetString(11).StartsWith(PostTagsConstants.RuleHashPrefix, StringComparison.Ordinal)
                ? null : reader.GetString(11)[PostTagsConstants.RuleHashPrefix.Length..]);
        return (tags, StoredEventExtraction.Read(reader.GetBoolean(7), reader.IsDBNull(8) ? null : reader.GetString(8),
            reader.IsDBNull(9) ? null : reader.GetString(9), reader.GetBoolean(12)));
    }

    /// <summary>Reads what extraction takes from a done tags answer — subject type, domains, about, timeframe and English
    /// title — as one comparable text, or null when the content has no done answer.</summary>
    internal static async Task<string?> ReadExtractionInputsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId,
        byte[] contentHash, CancellationToken ct) =>
        await connection.ScalarAsync(transaction, """
            SELECT jsonb_build_array(subject_type,domains,about,timeframe_type,title_en)::text FROM scfd.post_tags
            WHERE post_id=@post AND content_hash=@hash AND status='done'
            """, ct, ("post", postId), ("hash", contentHash)) as string;

    /// <summary>Reads whether the post's content has a done answer, a model's or a rule's.</summary>
    internal static async Task<bool> HasDoneAnswerAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, byte[] contentHash,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction,
            "SELECT 1 FROM scfd.post_tags WHERE post_id=@post AND content_hash=@hash AND status='done'", ct,
            ("post", postId), ("hash", contentHash)) is not null;

    /// <summary>Writes the done, model-less tags the post's source sections imply for its content; a done answer is never replaced.</summary>
    internal static Task<int> UpsertImpliedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, byte[] contentHash,
        int bump, string subjectType, StoredPostTags stored, DateTimeOffset now, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.post_tags(post_id,content_hash,revision,prompt_hash,subject_type,domains,topics,timeframe_type,flags,status,created_at)
            SELECT p.id,@hash,p.revision+@bump,@rule,@subject,CAST(@domains AS jsonb),ARRAY[]::text[],@timeframe,'[]'::jsonb,'done',@now
            FROM scfd.posts p WHERE p.id=@post
            ON CONFLICT (post_id,content_hash) DO UPDATE SET revision=EXCLUDED.revision,prompt_version=NULL,prompt_hash=EXCLUDED.prompt_hash,
                inference_id=NULL,model=NULL,subject_type=EXCLUDED.subject_type,domains=EXCLUDED.domains,topics=EXCLUDED.topics,about=NULL,
                timeframe_type=EXCLUDED.timeframe_type,items=NULL,language=NULL,confidence=NULL,title_en=NULL,flags=EXCLUDED.flags,status='done',
                error=NULL,created_at=EXCLUDED.created_at
            WHERE scfd.post_tags.status<>'done'
            """, ct, ("post", postId), ("hash", contentHash), ("bump", bump),
            ("rule", PostTagsConstants.RuleHashPrefix + PostTagsConstants.SectionRule), ("subject", subjectType),
            ("domains", Json(stored.Domains)), ("timeframe", stored.Timeframe), ("now", now));

    /// <summary>Reads whether the content's done answer is a rule's: its <c>prompt_hash</c> starts with <see cref="PostTagsConstants.RuleHashPrefix"/>.</summary>
    internal static async Task<bool> IsRuleTaggedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, byte[] contentHash,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction, """
            SELECT 1 FROM scfd.post_tags WHERE post_id=@post AND content_hash=@hash AND status='done' AND left(prompt_hash,5)=@rule
            """, ct, ("post", postId), ("hash", contentHash), ("rule", PostTagsConstants.RuleHashPrefix)) is not null;

    /// <summary>Queues post-tags for the post when its content has no done answer and every source supplying its title and text
    /// processes automatically; a waiting row takes the newer content and starts its attempts over.</summary>
    internal static Task<int> QueueAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, byte[] contentHash,
        DateTimeOffset now, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, $"""
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before)
            SELECT p.id,@kind,@hash,@now,@now FROM scfd.posts p
            WHERE p.id=@post AND p.merged_into IS NULL AND p.purged_at IS NULL
              AND NOT EXISTS(SELECT 1 FROM scfd.post_tags t WHERE t.post_id=p.id AND t.content_hash=@hash AND t.status='done')
              AND {AutoSql}
            ON CONFLICT (post_id,kind) DO UPDATE SET content_hash=EXCLUDED.content_hash,queued_at=EXCLUDED.queued_at,
                not_before=EXCLUDED.not_before,attempts=0,last_error=NULL
            WHERE scfd.post_work.content_hash<>EXCLUDED.content_hash
            """, ct, ("kind", PostTagsConstants.WorkKind), ("hash", contentHash), ("now", now), ("post", postId));

    /// <summary>Serializes a validated answer's domains or flags for a jsonb column.</summary>
    internal static string Json<T>(T value) => StoreJson.Write(value);

    /// <summary>Reads a jsonb column written by <see cref="Json{T}"/>.</summary>
    internal static T Read<T>(string json, T fallback) where T : class => StoreJson.Read(json, fallback);

    private static async Task<IReadOnlyDictionary<string, long>> CountByAsync(NpgsqlConnection connection, string sql, DateTimeOffset since, CancellationToken ct)
    {
        var counts = new SortedDictionary<string, long>(StringComparer.Ordinal);
        await using var command = connection.Command(null, sql, ("since", since));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts[reader.IsDBNull(0) ? "none" : reader.GetString(0)] = reader.GetInt64(1);

        return counts;
    }

    /// <summary>Gets an element as compact JSON for printing.</summary>
    internal static JsonElement Element<T>(T value) => JsonSerializer.SerializeToElement(value, PostTagsDefinition.Wire);
}
