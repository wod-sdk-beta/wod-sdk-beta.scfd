using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Represents one extraction answer to store: the validated answer, role and flags of a done one.</summary>
/// <remarks><c>ReadAtUtc</c> is when an operator's direct call, which has no claim, read the post.</remarks>
internal sealed record PostExtractionRecord(
    Guid PostId,
    byte[] ContentHash,
    string UseCase,
    int Revision,
    ExtractionStatus Status,
    string? Error,
    int? PromptVersion,
    string? PromptHash,
    Guid? InferenceId,
    string? Model,
    ValidatedExtraction? Answer,
    int Attempts,
    DateTimeOffset? RetryAtUtc,
    PostWorkClaim? Claim,
    DateTimeOffset? ReadAtUtc,
    long CostMicroUsd);

/// <summary>Represents what a post's newest revision changed: its text, its prices and its content's done answer.</summary>
/// <remarks><c>IsAnswerOutpriced</c> is null when the content has no done answer.</remarks>
internal sealed record PostContentUpdate(
    bool IsTextUpdated,
    bool IsPriceUpdated,
    bool? IsAnswerOutpriced)
{
    /// <summary>Gets whether the text went back to one that has its answer.</summary>
    internal bool IsTextRestored => IsTextUpdated && IsAnswerOutpriced is not null;

    /// <summary>Gets whether a listing must be extracted again for its price alone.</summary>
    internal bool IsRepriced => IsTextRestored ? IsAnswerOutpriced == true : IsPriceUpdated;
}

/// <summary>Holds the extraction's SQL over <c>scfd.post_extractions</c>, its work kinds and the done tags.</summary>
internal static class PostgresPostExtractionRepository
{
    /// <summary>Reads the done tags for a post's content, or null when that content has none.</summary>
    internal static async Task<ExtractionTags?> ReadTagsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid postId,
        byte[] contentHash,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT subject_type,domains::text,about,timeframe_type,title_en FROM scfd.post_tags
            WHERE post_id=@post AND content_hash=@hash AND status='done'
            """, ("post", postId), ("hash", contentHash));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        return new ExtractionTags(reader.GetString(0), StoreJson.Read(reader, 1, new List<PostTagsDomain>()),
            reader.IsDBNull(2) ? null : reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4));
    }

    /// <summary>Reads the done tags for a post's content over a connection of its own.</summary>
    internal static async Task<ExtractionTags?> ReadTagsAsync(
        NpgsqlDataSource dataSource,
        Guid postId,
        byte[] contentHash,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);

        return await ReadTagsAsync(connection, null, postId, contentHash, ct);
    }

    /// <summary>Reads the done listing answer about a post's content, or null when that content has none.</summary>
    internal static async Task<PostExtractionRecord?> ReadDoneListingAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        byte[] contentHash,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT revision,prompt_version,model,role,answer::text,flags::text FROM scfd.post_extractions
            WHERE post_id=@post AND content_hash=@hash AND use_case=@useCase AND status='done'
            """, ("post", postId), ("hash", contentHash), ("useCase", PostExtractionConstants.ListingUseCase));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct)) return null;

        return new PostExtractionRecord(postId, contentHash, PostExtractionConstants.ListingUseCase, reader.GetInt32(0), ExtractionStatus.Done,
            Error: null, reader.IsDBNull(1) ? null : reader.GetInt32(1), PromptHash: null, InferenceId: null, reader.IsDBNull(2) ? null : reader.GetString(2),
            new ValidatedExtraction(StoreJson.Deserialize<JsonElement>(reader, 4, JsonSerializerOptions.Default), reader.GetString(3), StoreJson.Read(reader, 5, new List<PostTagsFlag>())),
            Attempts: 1, RetryAtUtc: null, Claim: null, ReadAtUtc: null, CostMicroUsd: 0);
    }

    /// <summary>Reads what the post's newest revision changed for its extraction and subject.</summary>
    /// <remarks>A listing answer is outpriced when the price moved after it and is not the one it states.</remarks>
    internal static async Task<PostContentUpdate> ReadContentUpdateAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        byte[] contentHash,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT r.updated_fields && ARRAY['title','text'],'prices'=ANY(r.updated_fields),
                (SELECT bool_or(e.use_case=@listing
                    AND EXISTS(SELECT 1 FROM scfd.post_revisions m WHERE m.post_id=p.id AND m.revision>e.revision AND 'prices'=ANY(m.updated_fields))
                    AND NOT jsonb_path_exists(p.base,'$.prices[*] ? (@.amount == $amount)',
                        jsonb_build_object('amount',e.answer->'price'->'amount')))
                 FROM scfd.post_extractions e WHERE e.post_id=p.id AND e.content_hash=@hash AND e.status='done')
            FROM scfd.posts p JOIN scfd.post_revisions r ON r.post_id=p.id AND r.revision=p.revision WHERE p.id=@post
            """, ("post", postId), ("hash", contentHash), ("listing", PostExtractionConstants.ListingUseCase));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct)
            ? new(reader.GetBoolean(0), reader.GetBoolean(1), reader.IsDBNull(2) ? null : reader.GetBoolean(2)) : new(false, false, null);
    }

    /// <summary>Queues one use case for a post's content inside a post write's transaction.</summary>
    internal static Task<int> QueueAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        byte[] contentHash,
        string useCase,
        DateTimeOffset now,
        CancellationToken ct,
        Guid? runId = null,
        bool explicitRow = false,
        bool force = false) =>
        connection.ExecuteAsync(transaction, $"""
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before,run_id,is_explicit)
            SELECT p.id,@kind,@hash,@now,@now,CAST(@run AS uuid),@explicit FROM scfd.posts p
            WHERE p.id=@post AND p.merged_into IS NULL AND p.purged_at IS NULL
              AND (@force OR NOT EXISTS(SELECT 1 FROM scfd.post_extractions e
                  WHERE e.post_id=p.id AND e.content_hash=@hash AND e.use_case=@kind AND e.status='done'))
              AND (@explicit AND {PostgresPostTagsRepository.ModeSql}<>'off' OR NOT @explicit AND {PostgresPostTagsRepository.AutoSql})
            ON CONFLICT (post_id,kind) DO UPDATE SET content_hash=EXCLUDED.content_hash,
                queued_at=GREATEST(EXCLUDED.queued_at,scfd.post_work.queued_at+interval '1 microsecond'),
                not_before=EXCLUDED.not_before,attempts=0,last_error=NULL,run_id=COALESCE(EXCLUDED.run_id,scfd.post_work.run_id),
                is_explicit=scfd.post_work.is_explicit OR EXCLUDED.is_explicit
            WHERE scfd.post_work.content_hash<>EXCLUDED.content_hash OR scfd.post_work.lease_owner IS NOT NULL OR @force
            """, ct, ("kind", useCase), ("hash", contentHash), ("now", now), ("post", postId),
            ("run", runId), ("explicit", explicitRow), ("force", force));

    /// <summary>Stores an answer and settles its queue row inside the caller's transaction.</summary>
    /// <returns>Whether the answer was stored: a done one stays over a failure and over an older revision's.</returns>
    internal static async Task<bool> WriteAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PostExtractionRecord record,
        DateTimeOffset now,
        bool queueSubjects,
        CancellationToken ct)
    {
        bool done = record.Status == ExtractionStatus.Done && record.Answer is not null;
        bool isStored = await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.post_extractions(post_id,content_hash,use_case,revision,prompt_version,prompt_hash,
                inference_id,model,role,answer,flags,status,error,attempts,created_at,updated_at)
            SELECT p.id,@hash,@useCase,@revision,@promptVersion,@promptHash,@inference,@model,@role,
                CAST(@answer AS jsonb),CAST(@flags AS jsonb),@status,@error,@attempts,@now,@now
            FROM scfd.posts p WHERE p.id=@post
            ON CONFLICT (post_id,content_hash,use_case) DO UPDATE SET revision=EXCLUDED.revision,
                prompt_version=EXCLUDED.prompt_version,prompt_hash=EXCLUDED.prompt_hash,inference_id=EXCLUDED.inference_id,
                model=EXCLUDED.model,role=EXCLUDED.role,answer=EXCLUDED.answer,flags=EXCLUDED.flags,status=EXCLUDED.status,
                error=EXCLUDED.error,attempts=EXCLUDED.attempts,updated_at=EXCLUDED.updated_at
            WHERE scfd.post_extractions.status<>'done'
               OR EXCLUDED.status='done' AND EXCLUDED.revision>=scfd.post_extractions.revision
            """, ct, ("post", record.PostId), ("hash", record.ContentHash), ("useCase", record.UseCase), ("revision", record.Revision), ("promptVersion", record.PromptVersion), ("promptHash", record.PromptHash),
            ("inference", record.InferenceId), ("model", record.Model), ("role", done ? record.Answer!.Role : null),
            ("answer", done ? record.Answer!.Answer.GetRawText() : null),
            ("flags", PostgresPostTagsRepository.Json(done ? record.Answer!.Flags : Array.Empty<PostTagsFlag>())), ("status", SnakeCaseEnum<ExtractionStatus>.ToText(record.Status)),
            ("error", record.Error), ("attempts", Math.Max(1, record.Attempts)), ("now", now)) > 0;
        await (record.Claim is { } claim
            ? PostgresPostWorkRepository.SettleAsync(connection, transaction, claim, record.RetryAtUtc, record.Error, ct)
            : PostgresPostWorkRepository.SettleUnclaimedAsync(connection, transaction, record.PostId, record.UseCase, record.ContentHash,
                record.ReadAtUtc ?? now, record.RetryAtUtc, record.Error, ct));
        if (isStored && done && queueSubjects)
            await PostgresSubjectRepository.QueueAsync(connection, transaction, record.PostId, record.ContentHash, now, record.Claim?.RunId, force: false, ct);

        return isStored;
    }

    /// <summary>The <c>WITH</c> term that holds the wanted pairs of <c>@types</c> and <c>@domains</c>.</summary>
    private const string WantedSql = "WITH wanted AS (SELECT * FROM unnest(CAST(@types AS text[]),CAST(@domains AS text[])) AS w(subject_type,domain))";

    /// <summary>The posts <c>p</c>, with tags <c>t</c>, that match a wanted pair and have no done answer.</summary>
    private static readonly string WantedPostsSql = $"""
        FROM scfd.posts p JOIN scfd.post_tags t ON t.post_id=p.id AND t.content_hash={PostTagsContent.SqlHash("p.base")} AND t.status='done'
        WHERE p.merged_into IS NULL AND p.purged_at IS NULL AND (CAST(@since AS timestamptz) IS NULL OR p.last_updated_at>=@since)
          AND {PostgresPostTagsRepository.AutoSql}
          AND EXISTS(SELECT 1 FROM wanted w,jsonb_array_elements(t.domains) d WHERE w.subject_type=t.subject_type
              AND (d->>'node'=w.domain OR left(d->>'node',length(w.domain)+1)=w.domain || '/'))
          AND NOT EXISTS(SELECT 1 FROM scfd.post_extractions e WHERE e.post_id=p.id AND e.content_hash=t.content_hash
              AND e.use_case='extract-' || t.subject_type AND e.status='done')
        """;

    /// <summary>Queues stored posts whose done tags match a wanted pair and that have no done answer.</summary>
    internal static async Task<int> BackfillAsync(
        NpgsqlDataSource dataSource,
        IReadOnlyList<PostExtractionWant> wanted,
        DateTimeOffset? since,
        int limit,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);

        return await PostgresPostWorkRepository.QueueMissingAsync(connection, await FindMissingAsync(connection, wanted, since, limit, ct), now, ct);
    }

    /// <summary>Finds the newest posts whose done tags match a wanted pair and that have no done answer.</summary>
    private static async Task<IReadOnlyList<MissingPostWork>> FindMissingAsync(
        NpgsqlConnection connection,
        IReadOnlyList<PostExtractionWant> wanted,
        DateTimeOffset? since,
        int limit,
        CancellationToken ct)
    {
        if (wanted.Count == 0)
            return [];

        await using var command = connection.Command(null, $"""
            {WantedSql}
            SELECT p.id,p.revision,'extract-' || t.subject_type,t.content_hash {WantedPostsSql}
            ORDER BY p.last_updated_at DESC,p.id LIMIT @limit
            """, ("types", wanted.Select(want => want.SubjectType).ToArray()), ("domains", wanted.Select(want => want.Domain).ToArray()),
            ("since", since?.ToUniversalTime()), ("limit", limit));
        // It reads every tagged post, and nothing would queue them again after a timeout.
        command.CommandTimeout = 0;
        await using var reader = await command.ExecuteReaderAsync(ct);
        var missing = new List<MissingPostWork>();
        while (await reader.ReadAsync(ct))
            missing.Add(new(reader.GetGuid(0), reader.GetInt32(1), reader.GetString(2), reader.GetFieldValue<byte[]>(3)));

        return missing;
    }

    /// <summary>Counts answers since a time per use case, and the queue; never post text.</summary>
    internal static async Task<Dictionary<string, PostExtractionUseCaseReport>> CountAsync(
        NpgsqlDataSource dataSource,
        DateTimeOffset since,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var statuses = await CountByAsync(connection, """
            SELECT use_case,status,count(*) FROM scfd.post_extractions WHERE updated_at>=@since GROUP BY 1,2
            """, since, ct);
        var roles = await CountByAsync(connection, """
            SELECT use_case,role,count(*) FROM scfd.post_extractions WHERE status='done' AND updated_at>=@since GROUP BY 1,2
            """, since, ct);
        var flags = PostExtractionConstants.UseCases.ToDictionary(useCase => useCase, _ => new List<PostTagsFlagCount>(), StringComparer.Ordinal);
        await using (var command = connection.Command(null, """
                         SELECT e.use_case,f->>'field',f->>'proposed',count(*) FROM scfd.post_extractions e,jsonb_array_elements(e.flags) f
                         WHERE e.status='done' AND e.updated_at>=@since GROUP BY 1,2,3 ORDER BY 4 DESC,1,2,3 LIMIT 100
                         """, ("since", since)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                if (flags.TryGetValue(reader.GetString(0), out var list))
                    list.Add(new PostTagsFlagCount
                    {
                        Field = reader.GetString(1), Proposed = reader.IsDBNull(2) ? null : reader.GetString(2), Count = reader.GetInt64(3),
                    });
        var queued = new Dictionary<string, long>(StringComparer.Ordinal);
        await using (var command = connection.Command(null, "SELECT kind,count(*) FROM scfd.post_work WHERE kind=ANY(@kinds) GROUP BY 1",
                         ("kinds", PostExtractionConstants.UseCases.ToArray())))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                queued[reader.GetString(0)] = reader.GetInt64(1);

        return PostExtractionConstants.UseCases.ToDictionary(useCase => useCase, useCase => new PostExtractionUseCaseReport
        {
            Statuses = statuses.GetValueOrDefault(useCase) ?? new SortedDictionary<string, long>(StringComparer.Ordinal),
            Roles = roles.GetValueOrDefault(useCase) ?? new SortedDictionary<string, long>(StringComparer.Ordinal),
            Flags = flags[useCase],
            Queued = queued.GetValueOrDefault(useCase),
        }, StringComparer.Ordinal);
    }

    private static async Task<Dictionary<string, SortedDictionary<string, long>>> CountByAsync(
        NpgsqlConnection connection,
        string sql,
        DateTimeOffset since,
        CancellationToken ct)
    {
        var counts = new Dictionary<string, SortedDictionary<string, long>>(StringComparer.Ordinal);
        await using var command = connection.Command(null, sql, ("since", since));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            if (!counts.TryGetValue(reader.GetString(0), out var byValue))
                counts[reader.GetString(0)] = byValue = new SortedDictionary<string, long>(StringComparer.Ordinal);
            byValue[reader.IsDBNull(1) ? "none" : reader.GetString(1)] = reader.GetInt64(2);
        }

        return counts;
    }
}
