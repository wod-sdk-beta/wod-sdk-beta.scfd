using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;

/// <summary>Represents which posts a re-run or sample reads: named posts, listed sources or all sources.</summary>
internal sealed record RerunScope(
    IReadOnlyList<Guid>? PostIds,
    IReadOnlyList<Guid>? ContentSourceIds,
    DateTimeOffset? SinceUtc,
    int? PromptBefore)
{
    /// <summary>Gets whether an operator named the posts: extraction takes any post tagged with its type.</summary>
    internal bool IsNamed => PostIds is { Count: > 0 };

    /// <summary>Gets whether an operator named the posts or sources: a <c>manual</c> source's posts run.</summary>
    internal bool IsExplicit => IsNamed || ContentSourceIds is { Count: > 0 };

    /// <summary>Gets the scope's name: <c>posts</c>, <c>sources</c> or <c>all</c>.</summary>
    internal string Name => IsNamed ? PostReprocessingConstants.PostsScope
        : ContentSourceIds is { Count: > 0 } ? PostReprocessingConstants.ContentSourcesScope : PostReprocessingConstants.AllScope;
}

/// <summary>Represents one post a run's scope holds: its revision and content as found, and its sources' mode.</summary>
internal sealed record ScopedPost(
    Guid PostId,
    int Revision,
    byte[] ContentHash,
    ModelProcessingModeType ModeType);

/// <summary>Represents one post a sample drew: its id, revision and, when asked for, its current done answer.</summary>
internal sealed record SampledPost(
    Guid PostId,
    int Revision,
    string? Current);

/// <summary>Accesses re-runs and eval samples of processed posts.</summary>
internal static class PostgresReprocessingRepository
{
    /// <summary>Counts each kind's parked rows at the end of <c>ix_post_work_due</c>, where they sit.</summary>
    /// <remarks>No worker removes a parked row whose post was merged, purged or edited since, so it is left out here.</remarks>
    internal static readonly string ParkedSql = $"""
        SELECT k.kind,(SELECT count(*) FROM scfd.post_work w JOIN scfd.posts p ON p.id=w.post_id
            WHERE w.kind=k.kind AND w.{PostgresPostWorkRepository.ParkedSql} AND p.merged_into IS NULL AND p.purged_at IS NULL
              AND w.content_hash={PostTagsContent.SqlHash("p.base")})
        FROM unnest(CAST(@kinds AS text[])) k(kind)
        """;

    /// <summary>Counts the posts parked in each use case's queue, over every run and none.</summary>
    internal static async Task<IReadOnlyDictionary<string, long>> ReadParkedCountsAsync(NpgsqlDataSource dataSource, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var parked = await connection.ReadAllAsync(null, ParkedSql, reader => (Kind: reader.GetString(0), Count: reader.GetInt64(1)), ct,
            ("kinds", PostReprocessingConstants.UseCases.ToArray()));

        return new SortedDictionary<string, long>(parked.ToDictionary(row => row.Kind, row => row.Count), StringComparer.Ordinal);
    }

    /// <summary>Reads the use cases a run asked for and whether it named posts; none for an unknown run.</summary>
    internal static async Task<(IReadOnlyList<string> UseCases, bool IsNamed)> ReadAskedUseCasesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid runId,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, "SELECT use_cases,scope FROM scfd.processing_runs WHERE id=@run",
            ("run", runId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? (reader.GetFieldValue<string[]>(0), reader.GetString(1) == PostReprocessingConstants.PostsScope) : ([], false);
    }

    /// <summary>Records a run before its rows queue.</summary>
    internal static Task InsertRunAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        IReadOnlyList<string> useCases,
        RerunScope scope,
        string? requestedBy,
        DateTimeOffset now,
        CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.processing_runs(id,use_cases,scope,content_source_ids,post_ids,since,prompt_before,requested_by,created_at)
            VALUES(@run,@useCases,@scope,@sources,@posts,@since,@before,@by,@now)
            """, ct, ("run", runId), ("useCases", useCases.ToArray()), ("scope", scope.Name), ("sources", (scope.ContentSourceIds ?? []).ToArray()),
            ("posts", (scope.PostIds ?? []).ToArray()), ("since", scope.SinceUtc), ("before", scope.PromptBefore), ("by", requestedBy), ("now", now));

    /// <summary>Stores the counts a run queued with.</summary>
    internal static Task SaveCountsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        IReadOnlyDictionary<string, PostRerunCounts> counts,
        CancellationToken ct) =>
        connection.ExecuteAsync(transaction, "UPDATE scfd.processing_runs SET counts=CAST(@counts AS jsonb) WHERE id=@run", ct,
            ("run", runId), ("counts", PostgresPostTagsRepository.ToJson(counts)));

    /// <summary>Finds the posts a run's scope holds for one use case, whatever their sources' mode; no lock.</summary>
    internal static async Task<IReadOnlyList<ScopedPost>> ReadScopedPostsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        RerunScope scope,
        string useCase,
        IReadOnlyList<PostExtractionWant> wanted,
        CancellationToken ct)
    {
        string hash = PostTagsContent.SqlHash("p.base");
        bool tagging = useCase == PostTagsConstants.UseCase;
        var parameters = new List<(string, object?)>
        {
            ("kind", useCase), ("since", scope.SinceUtc),
            ("posts", scope.PostIds is { Count: > 0 } posts ? posts.ToArray() : null), ("sources", scope.ContentSourceIds is { Count: > 0 } sources ? sources.ToArray() : null),
            ("before", scope.PromptBefore),
        };
        string join = "", demand = "", before;
        if (tagging)
        {
            before = $"""
                AND (CAST(@before AS integer) IS NULL OR EXISTS(SELECT 1 FROM scfd.post_tags x
                    WHERE x.post_id=p.id AND x.content_hash={hash} AND x.status='done' AND x.prompt_version<CAST(@before AS integer)))
                """;
        }
        else
        {
            parameters.Add(("subjectType", useCase == PostExtractionConstants.EventUseCase
                ? PostExtractionConstants.EventType : PostExtractionConstants.ListingType));
            join = $"JOIN scfd.post_tags t ON t.post_id=p.id AND t.content_hash={hash} AND t.status='done' AND t.subject_type=@subjectType";
            before = $"""
                AND (CAST(@before AS integer) IS NULL OR EXISTS(SELECT 1 FROM scfd.post_extractions e WHERE e.post_id=p.id
                    AND e.content_hash={hash} AND e.use_case=@kind AND e.status='done' AND e.prompt_version<CAST(@before AS integer)))
                """;
            if (!scope.IsNamed)
            {
                parameters.Add(("types", wanted.Select(want => want.SubjectType).ToArray()));
                parameters.Add(("domains", wanted.Select(want => want.Domain).ToArray()));
                demand = """
                    AND EXISTS(SELECT 1 FROM unnest(CAST(@types AS text[]),CAST(@domains AS text[]))
                        AS w(subject_type,domain),
                        jsonb_array_elements(t.domains) d WHERE w.subject_type=t.subject_type
                        AND (d->>'node'=w.domain OR left(d->>'node',length(w.domain)+1)=w.domain || '/'))
                    """;
            }
        }

        return await connection.ReadAllAsync(transaction, $"""
            SELECT p.id,p.revision,{hash},{PostgresPostTagsRepository.ModeSql} FROM scfd.posts p {join}
            WHERE p.merged_into IS NULL AND p.purged_at IS NULL
              AND (btrim(COALESCE(p.base->>'title',''))<>'' OR btrim(COALESCE(p.base->>'text',''))<>'')
              AND (CAST(@posts AS uuid[]) IS NULL OR p.id=ANY(CAST(@posts AS uuid[])))
              AND (CAST(@sources AS uuid[]) IS NULL OR EXISTS(SELECT 1 FROM scfd.post_links l
                   WHERE l.post_id=p.id AND l.content_source_id=ANY(CAST(@sources AS uuid[])) AND l.retired_at IS NULL))
              AND (CAST(@since AS timestamptz) IS NULL OR p.last_updated_at>=@since)
              {demand} {before}
            """, reader => new ScopedPost(reader.GetGuid(0), reader.GetInt32(1), reader.GetFieldValue<byte[]>(2), PostgresPostTagsRepository.ToProcessingMode(reader.GetString(3))),
            ct, [.. parameters]);
    }

    /// <summary>Queues one use case's found posts in a run and counts them; the caller holds the posts lock.</summary>
    /// <remarks>Tags read the text a post has now; an extraction needs the tags of the text it was found by.</remarks>
    /// <returns>The counts, and the posts queued.</returns>
    internal static async Task<(PostRerunCounts Counts, IReadOnlyList<Guid> Queued)> QueueAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        RerunScope scope,
        string useCase,
        IReadOnlyList<ScopedPost> found,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var eligible = found.Where(post => post.ModeType == ModelProcessingModeType.Auto || post.ModeType == ModelProcessingModeType.Manual && scope.IsExplicit).ToList();
        var queued = await connection.ReadAllAsync(transaction, $"""
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before,run_id,is_explicit)
            SELECT p.id,@kind,CASE WHEN p.revision=f.revision THEN f.hash ELSE {PostTagsContent.SqlHash("p.base")} END,@now,@now,@run,@explicit
            FROM unnest(@posts,@revisions,@hashes) AS f(post_id,revision,hash) JOIN scfd.posts p ON p.id=f.post_id
            WHERE p.merged_into IS NULL AND p.purged_at IS NULL
              AND (p.revision=f.revision OR @kind='{PostTagsConstants.WorkKind}' OR {PostTagsContent.SqlHash("p.base")}=f.hash)
            ON CONFLICT (post_id,kind) DO UPDATE SET content_hash=EXCLUDED.content_hash,queued_at=EXCLUDED.queued_at,
                not_before=EXCLUDED.not_before,attempts=0,last_error=NULL,run_id=EXCLUDED.run_id,is_explicit=EXCLUDED.is_explicit
            WHERE scfd.post_work.lease_owner IS NULL OR scfd.post_work.lease_until<@now
            RETURNING post_id
            """, reader => reader.GetGuid(0), ct, ("kind", useCase), ("run", runId), ("explicit", scope.IsExplicit), ("now", now),
            ("posts", eligible.Select(post => post.PostId).ToArray()), ("revisions", eligible.Select(post => post.Revision).ToArray()), ("hashes", eligible.Select(post => post.ContentHash).ToArray()));
        long inFlight = eligible.Count - queued.Count, refused = found.Count(post => post.ModeType == ModelProcessingModeType.Off);
        long manual = found.Count - eligible.Count - refused, notEligible = scope.IsNamed ? Math.Max(0, scope.PostIds!.Count - found.Count) : 0;

        return (new PostRerunCounts
        {
            Queued = queued.Count, InFlight = inFlight, Manual = manual, NotEligible = notEligible,
            Skipped = inFlight + manual + notEligible, Refused = refused,
        }, queued);
    }

    /// <summary>Reads a run's record: scope, filters, who asked, when and its counts; null when unknown.</summary>
    internal static async Task<(
        string Scope,
        string[] UseCases,
        DateTimeOffset? Since,
        int? PromptBefore,
        string? By,
        DateTimeOffset At,
        SortedDictionary<string, PostRerunCounts> Counts
    )?> ReadRunAsync(
            NpgsqlDataSource dataSource,
            Guid runId,
            CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.Command(null, """
            SELECT scope,use_cases,since,prompt_before,requested_by,created_at,counts::text FROM scfd.processing_runs WHERE id=@run
            """, ("run", runId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        return (reader.GetString(0), reader.GetFieldValue<string[]>(1), reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
            reader.IsDBNull(3) ? null : reader.GetInt32(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetFieldValue<DateTimeOffset>(5),
            StoreJson.Read(reader, 6, new SortedDictionary<string, PostRerunCounts>(StringComparer.Ordinal)));
    }

    /// <summary>Counts a run's queued rows by kind: waiting, held by a worker, and retrying with last errors.</summary>
    internal static async Task<IReadOnlyDictionary<string, PostRerunProgress>> ReadProgressAsync(
        NpgsqlDataSource dataSource,
        Guid runId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var errors = new Dictionary<string, Dictionary<string, long>>(StringComparer.Ordinal);
        await using (var command = connection.Command(null, $"""
                         SELECT kind,last_error,count(*) FROM scfd.post_work
                         WHERE run_id=@run AND last_error IS NOT NULL AND NOT {PostgresPostWorkRepository.ParkedSql}
                             AND (lease_owner IS NULL OR lease_until<@now)
                         GROUP BY 1,2 ORDER BY 3 DESC,2 LIMIT 50
                         """, ("run", runId), ("now", now)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
            {
                if (!errors.TryGetValue(reader.GetString(0), out var byError))
                    errors[reader.GetString(0)] = byError = new Dictionary<string, long>(StringComparer.Ordinal);
                byError[reader.GetString(1)] = reader.GetInt64(2);
            }

        var parked = new Dictionary<string, List<PostRerunParkedPost>>(StringComparer.Ordinal);
        await using (var command = connection.Command(null, $"""
                         SELECT kind,post_id,attempts,last_error FROM (
                             SELECT kind,post_id,attempts,last_error,row_number() OVER (PARTITION BY kind ORDER BY queued_at,post_id) AS place
                             FROM scfd.post_work WHERE run_id=@run AND {PostgresPostWorkRepository.ParkedSql}) p
                         WHERE place<=50 ORDER BY kind,place
                         """, ("run", runId)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
            {
                if (!parked.TryGetValue(reader.GetString(0), out var posts))
                    parked[reader.GetString(0)] = posts = [];
                posts.Add(new PostRerunParkedPost { PostId = reader.GetGuid(1), FailureCount = reader.GetInt32(2), Reason = reader.GetString(3) });
            }

        var progress = new SortedDictionary<string, PostRerunProgress>(StringComparer.Ordinal);
        await using (var command = connection.Command(null, $"""
                         SELECT kind,
                             count(*) FILTER (WHERE (lease_owner IS NULL OR lease_until<@now) AND last_error IS NULL),
                             count(*) FILTER (WHERE lease_owner IS NOT NULL AND lease_until>=@now),
                             count(*) FILTER (WHERE (lease_owner IS NULL OR lease_until<@now) AND last_error IS NOT NULL
                                 AND NOT {PostgresPostWorkRepository.ParkedSql}),
                             count(*) FILTER (WHERE {PostgresPostWorkRepository.ParkedSql})
                         FROM scfd.post_work WHERE run_id=@run GROUP BY kind
                         """, ("run", runId), ("now", now)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                progress[reader.GetString(0)] = new PostRerunProgress
                {
                    Waiting = reader.GetInt64(1), Running = reader.GetInt64(2), Retrying = reader.GetInt64(3),
                    Errors = errors.GetValueOrDefault(reader.GetString(0)) ?? new Dictionary<string, long>(),
                    Parked = reader.GetInt64(4), ParkedPosts = parked.GetValueOrDefault(reader.GetString(0)) ?? [],
                };

        return progress;
    }

    /// <summary>Draws a seeded sample of current posts for an eval set; the same seed draws the same sample.</summary>
    internal static async Task<IReadOnlyList<SampledPost>> ReadSampleAsync(
        NpgsqlDataSource dataSource,
        string useCase,
        IReadOnlyList<Guid> contentSourceIds,
        DateTimeOffset? since,
        int sample,
        int seed,
        bool current,
        CancellationToken ct)
    {
        string hash = PostTagsContent.SqlHash("p.base");
        bool tagging = useCase == PostTagsConstants.UseCase;
        var parameters = new List<(string, object?)>
        {
            ("sources", contentSourceIds.Count > 0 ? contentSourceIds.ToArray() : null), ("since", since), ("sample", sample), ("seed", seed.ToString("D")),
        };
        string join, expected;
        if (tagging)
        {
            // numeric(4,3) confidence read as a double is 0.93, not 0.930, so the scorer's text comparison matches.
            join = $"LEFT JOIN scfd.post_tags c ON c.post_id=p.id AND c.content_hash={hash} AND c.status='done'";
            expected = """
                CASE WHEN c.post_id IS NULL THEN NULL ELSE jsonb_build_object('subjectType',c.subject_type,'domains',c.domains,
                    'topics',to_jsonb(c.topics),'about',c.about,'timeframeType',c.timeframe_type,'items',c.items,'language',c.language,
                    'confidence',c.confidence::double precision,'titleEn',c.title_en,'flags',c.flags)::text END
                """;
        }
        else
        {
            parameters.Add(("kind", useCase));
            parameters.Add(("subjectType", useCase == PostExtractionConstants.EventUseCase
                ? PostExtractionConstants.EventType : PostExtractionConstants.ListingType));
            join = $"""
                JOIN scfd.post_tags t ON t.post_id=p.id AND t.content_hash={hash} AND t.status='done' AND t.subject_type=@subjectType
                LEFT JOIN scfd.post_extractions c ON c.post_id=p.id AND c.content_hash={hash} AND c.use_case=@kind AND c.status='done'
                """;
            expected = "c.answer::text";
        }

        await using var connection = await dataSource.OpenConnectionAsync(ct);

        return await connection.ReadAllAsync(null, $"""
            SELECT p.id,p.revision,{expected} FROM scfd.posts p {join}
            WHERE p.merged_into IS NULL AND p.purged_at IS NULL
              AND (btrim(COALESCE(p.base->>'title',''))<>'' OR btrim(COALESCE(p.base->>'text',''))<>'')
              AND {PostgresPostTagsRepository.ModeSql}<>'off'
              AND (CAST(@sources AS uuid[]) IS NULL OR EXISTS(SELECT 1 FROM scfd.post_links l
                   WHERE l.post_id=p.id AND l.content_source_id=ANY(CAST(@sources AS uuid[])) AND l.retired_at IS NULL))
              AND (CAST(@since AS timestamptz) IS NULL OR p.last_updated_at>=@since)
              {(current ? "AND c.post_id IS NOT NULL" : "")}
            ORDER BY md5(@seed || p.id::text),p.id LIMIT @sample
            """, reader => new SampledPost(reader.GetGuid(0), reader.GetInt32(1), reader.IsDBNull(2) ? null : reader.GetString(2)), ct, [.. parameters]);
    }
}
