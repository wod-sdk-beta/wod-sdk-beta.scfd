using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Pipelines.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Accesses catalog checkpoints and listing identities that outlive a run.</summary>
internal static class PostgresDiscoveryRepository
{
    /// <summary>Holds the consecutive detail fetch failure count that parks a discovery.</summary>
    internal const int DetailAttemptLimit = 8;

    /// <summary>Holds the retry delay after the first failed detail fetch.</summary>
    internal static readonly TimeSpan FirstDetailRetry = TimeSpan.FromMinutes(5);

    /// <summary>Holds the maximum retry delay after a failed detail fetch.</summary>
    internal static readonly TimeSpan MaxDetailRetry = TimeSpan.FromHours(24);

    /// <summary>Holds how long a listing found gone waits before a catalog that still lists it wakes it.</summary>
    internal static readonly TimeSpan GoneDetailRetry = TimeSpan.FromHours(24);

    // The waits after failures 1 to DetailAttemptLimit - 1, by stored attempt count + 1; declared after its waits.
    private static readonly TimeSpan[] DetailRetries = [.. Enumerable.Range(1, DetailAttemptLimit - 1).Select(ToDetailRetryDelay)];

    // A catalog observation that changes a saved listing's fingerprint; read in UpsertRangeAsync's ON CONFLICT update.
    private const string ListingChanged = "(saved.url<>excluded.url"
        + " OR excluded.source_modified_at>COALESCE(saved.source_modified_at,'-infinity')"
        + " OR (excluded.native_fields IS NOT NULL AND saved.native_fields IS DISTINCT FROM excluded.native_fields))";

    // A catalog observation that puts a saved listing back to pending: a changed one, or a gone one past its wait.
    private const string ListingWakes = "(" + ListingChanged
        + " OR (saved.detail_state='gone' AND saved.next_detail_at<=excluded.next_detail_at))";

    // A listing is left to the run that reserved it while its pipeline is active, or a worker still reads the listing.
    private const string IsReserved = """
        EXISTS (SELECT 1 FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id
            WHERE r.id=d.reserved_run_id AND r.status IN ('queued','running','paused') AND (p.status='active' OR EXISTS (
                SELECT 1 FROM scfd.work_item w WHERE w.run_id=r.id AND w.state='running' AND w.lease_until>@now
                  AND w.payload->>'discoveryId'=d.id::text)))
        """;

    /// <summary>Returns the wait after a discovery's <paramref name="attempt"/>th failed detail fetch.</summary>
    internal static TimeSpan ToDetailRetryDelay(int attempt)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1);
        var wait = FirstDetailRetry;
        for (int doubled = 1; doubled < attempt && wait < MaxDetailRetry; doubled++)
            wait *= 2;

        return wait < MaxDetailRetry ? wait : MaxDetailRetry;
    }

    // Seeds a Post Preview Capture run's catalog pages; restart clears the pipeline's cursor first.
    internal static async Task SeedCatalogAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        FrozenRun frozen,
        Guid run,
        string step,
        string entry,
        bool restart,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction, """
            DELETE FROM scfd.catalog_pages
            WHERE pipeline_id=@pipeline AND (@restart OR entry_url<>@entry OR NOT EXISTS (
                SELECT 1 FROM scfd.catalog_pages WHERE pipeline_id=@pipeline AND entry_url=@entry AND completed_at IS NULL));
            """, ct, ("pipeline", frozen.Pipeline.Id), ("entry", entry), ("restart", restart));
        await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.catalog_pages(pipeline_id,target_key,target,entry_url,queued_at)
            SELECT @pipeline,@key,@entry,@entry,@now WHERE NOT EXISTS (
                SELECT 1 FROM scfd.catalog_pages WHERE pipeline_id=@pipeline AND completed_at IS NULL)
            ON CONFLICT DO NOTHING
            """, ct, ("pipeline", frozen.Pipeline.Id), ("key", ToAddressKey(entry)), ("entry", entry), ("now", now));

        var pages = new List<StepTarget>();
        await using (var command = connection.Command(transaction, """
            SELECT target,payload FROM scfd.catalog_pages WHERE pipeline_id=@pipeline AND completed_at IS NULL
            ORDER BY queued_at,target_key
            """, ("pipeline", frozen.Pipeline.Id)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
                pages.Add(new StepTarget
                {
                    StepKey = step, Target = reader.GetString(0),
                    Payload = reader.IsDBNull(1) ? null : StoreJson.Deserialize<JsonElement>(reader, 1, JsonSerializerOptions.Default),
                });
        }
        await RunPlanner.EnqueueRangeAsync(connection, transaction, frozen, run, pages, now, ct);
    }

    /// <summary>Stores the listings a catalog page names, before any row that names the pipeline.</summary>
    /// <remarks>Goes by their keys, so two pages that name the same listings never wait for each other.</remarks>
    internal static async Task<StoredListings> StoreListingsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        FrozenRun frozen,
        StepItem item,
        IReadOnlyList<StepTarget> next,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var ids = new List<Guid>();
        bool hasNew = false;
        // A statement writes a row once: a listing the page names again goes into the next statement, over the first.
        foreach (var listings in ToAdmittedTargets(frozen, next, StepRoleType.Detail).Select(target => (Target: target, Key: ToExternalKey(target)))
            .OrderBy(listing => listing.Key, StringComparer.Ordinal).GroupBy(listing => listing.Key).SelectMany(same => same.Index())
            .GroupBy(listing => listing.Index, listing => listing.Item))
            foreach (var (id, isNew) in await UpsertRangeAsync(connection, transaction, item, [.. listings], now, ct))
            {
                ids.Add(id);
                hasNew |= isNew;
            }

        return new(ids, hasNew);
    }

    /// <summary>Finishes a catalog page: its listings join the pipeline and its further pages are queued.</summary>
    /// <returns>Whether the run's page limit left a page out.</returns>
    internal static async Task<bool> CompleteCatalogAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        FrozenRun frozen,
        StepItem item,
        IReadOnlyList<StepTarget> next,
        StoredListings listings,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await CompletePageAsync(connection, transaction, item, now, ct);
        await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.discovery_scopes(pipeline_id,discovery_id,catalog_url,first_seen_at,last_seen_at,section_url)
            SELECT DISTINCT @pipeline,id,@catalog,@now,@now,@section FROM unnest(@listings) id
            ON CONFLICT(pipeline_id,discovery_id) DO UPDATE SET catalog_url=excluded.catalog_url,last_seen_at=excluded.last_seen_at,
                section_url=excluded.section_url
            """, ct, ("pipeline", item.PipelineId), ("listings", listings.Ids.ToArray()), ("catalog", item.Target), ("now", now),
            ("section", frozen.CatalogEntry));

        // A walk for new listings stops at a page that holds none, before it queues the next page.
        if (frozen.Stage?.WalkType == DiscoveryWalkType.New && !listings.HasNew)
            return false;

        bool isPageLimit = false;
        foreach (var target in ToAdmittedTargets(frozen, next, StepRoleType.Enumerate))
        {
            string address = ToAddress(target.Target);
            int added = await connection.ExecuteAsync(transaction, """
                INSERT INTO scfd.catalog_pages(pipeline_id,target_key,target,payload,entry_url,queued_at)
                VALUES(@pipeline,@key,@target,@payload::jsonb,@entry,@now) ON CONFLICT DO NOTHING
                """, ct, ("pipeline", item.PipelineId), ("key", ToAddressKey(address)), ("target", address),
                ("payload", StoredText.CleanJson(target.Payload)), ("entry", frozen.CatalogEntry), ("now", now));
            if (added > 0)
                isPageLimit |= await RunPlanner.EnqueueAsync(connection, transaction, frozen, item.RunId,
                    target with { Target = address }, now, ct) == RunPlanner.EnqueueResultType.PageLimit;
        }

        return isPageLimit;
    }

    /// <summary>Lists a page's targets of one role that a run could queue; any other would stay due for ever.</summary>
    private static IEnumerable<StepTarget> ToAdmittedTargets(
        FrozenRun frozen,
        IReadOnlyList<StepTarget> next,
        StepRoleType role)
    {
        return next.Where(
            target => frozen.Adapter.Steps.FirstOrDefault(step => step.Key == target.StepKey)?.RoleType == role
                && RunPlanner.IsInScope(target.Target, frozen.ContentSource, frozen.Pipeline.Scope, frozen.Adapter)
                && ToAddress(target.Target).Length <= RunPlanner.MaxAddressLength);
    }

    private static string ToExternalKey(StepTarget target)
    {
        return StoredText.Clean(target.Discovery?.ExternalKey) is { Length: > 0 and <= 500 } id ? id : "url:" + ToAddressKey(ToAddress(target.Target));
    }

    /// <summary>Marks a catalog page as read; the next run starts at the entry page when none is left.</summary>
    internal static Task<int> CompletePageAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        StepItem item,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            UPDATE scfd.catalog_pages SET completed_at=@now WHERE pipeline_id=@pipeline AND target_key=@key
            """, ct, ("pipeline", item.PipelineId), ("key", ToAddressKey(item.Target)), ("now", now));
    }

    /// <summary>Saves listings of different keys; tells each one's id and whether it is new or pending again.</summary>
    private static Task<List<(Guid Id, bool IsNew)>> UpsertRangeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        StepItem item,
        (StepTarget Target, string Key)[] listings,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ReadAllAsync(transaction, $$"""
            WITH pending AS (
                SELECT external_key FROM scfd.discoveries
                WHERE content_source_id=@source AND external_key=ANY(@externals) AND detail_state='pending'
            ), recorded AS (
                INSERT INTO scfd.discoveries AS saved
                    (id,content_source_id,external_key,url,title,published_at,source_modified_at,native_fields,
                     first_seen_at,last_seen_at,next_detail_at,detail_state,link_id)
                SELECT listed.id,@source,listed.external_key,listed.url,listed.title,listed.published_at,listed.source_modified_at,
                    listed.native_fields::jsonb,@now,@now,@now,CASE WHEN known.id IS NULL THEN 'pending' ELSE 'captured' END,known.id
                FROM unnest(@ids,@externals,@urls,@titles,@published,@modified,@natives) WITH ORDINALITY
                    AS listed(id,external_key,url,title,published_at,source_modified_at,native_fields,position)
                LEFT JOIN scfd.post_links known ON known.content_source_id=@source AND known.external_key=listed.external_key
                    AND known.retired_at IS NULL AND known.latest_capture_id IS NOT NULL
                ORDER BY listed.position
                ON CONFLICT (content_source_id,external_key) DO UPDATE
                    SET url=excluded.url,
                        title=COALESCE(excluded.title,saved.title),
                        published_at=COALESCE(excluded.published_at,saved.published_at),
                        source_modified_at=GREATEST(excluded.source_modified_at,saved.source_modified_at),
                        native_fields=COALESCE(excluded.native_fields,saved.native_fields),
                        last_seen_at=excluded.last_seen_at,
                        revision=saved.revision+CASE WHEN {{ListingChanged}} THEN 1 ELSE 0 END,
                        detail_state=CASE WHEN {{ListingWakes}} THEN 'pending' ELSE saved.detail_state END,
                        next_detail_at=CASE WHEN {{ListingWakes}} AND (saved.detail_state IN ('captured','gone') OR saved.next_detail_at='infinity')
                            THEN excluded.next_detail_at ELSE saved.next_detail_at END
                RETURNING id,external_key,detail_state
            )
            SELECT id,detail_state='pending' AND external_key NOT IN (SELECT external_key FROM pending) FROM recorded
            """, reader => (reader.GetGuid(0), reader.GetBoolean(1)), ct, ("source", item.ContentSourceId), ("now", now),
            ("ids", listings.Select(_ => Guid.CreateVersion7(now)).ToArray()), ("externals", listings.Select(listing => listing.Key).ToArray()),
            ("urls", listings.Select(listing => ToAddress(listing.Target.Target)).ToArray()),
            ("titles", listings.Select(listing => StoredText.Clean(listing.Target.Discovery?.Title)).ToArray()),
            ("published", listings.Select(listing => listing.Target.Discovery?.PublishedAtUtc?.ToUniversalTime()).ToArray()),
            ("modified", listings.Select(listing => listing.Target.Discovery?.LastModifiedUtc?.ToUniversalTime()).ToArray()),
            ("natives", listings.Select(listing => StoredText.CleanJson(listing.Target.Discovery?.NativeFields)).ToArray()));
    }

    // Queues a Post FollowUp Capture run's details: the pending and failed discoveries whose next detail time has come.
    internal static async Task SeedDetailsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        FrozenRun frozen,
        Guid run,
        string step,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var candidates = new List<(Guid Id, string Url, string ExternalKey, long Revision)>();
        await using (var command = connection.Command(transaction, $"""
            SELECT d.id,d.url,d.external_key,d.revision FROM scfd.discoveries d
            JOIN scfd.discovery_scopes s ON s.discovery_id=d.id AND s.pipeline_id=@pipeline
            WHERE d.content_source_id=@source AND d.detail_state IN ('pending','failed')
              AND d.next_detail_at<=@now AND NOT {IsReserved}
            ORDER BY d.next_detail_at,d.id LIMIT @batch FOR NO KEY UPDATE OF d SKIP LOCKED
            """, ("pipeline", frozen.Pipeline.Id), ("source", frozen.ContentSource.Id),
            ("now", now), ("batch", frozen.Stage!.BatchSize)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
                candidates.Add((reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3)));
        }
        bool[] queued = await RunPlanner.EnqueueRangeAsync(connection, transaction, frozen, run, [.. candidates.Select(candidate => new StepTarget
        {
            StepKey = step, Target = candidate.Url,
            Payload = JsonSerializer.SerializeToElement(new { discoveryId = candidate.Id, candidate.Revision, externalKey = candidate.ExternalKey },
                WoD.Sdk.Beta.Be.Foundation.Serialization.JsonOptionsConstants.Default),
        })], now, ct);
        await connection.ExecuteAsync(transaction, "UPDATE scfd.discoveries SET reserved_run_id=@run WHERE id=ANY(@ids)", ct,
            ("run", run), ("ids", candidates.Where((_, index) => queued[index]).Select(candidate => candidate.Id).ToArray()));
        // The listing that last showed an ad, which may not be the one the pipeline reads now.
        await connection.ExecuteAsync(transaction, """
            UPDATE scfd.work_item w SET section_url=s.section_url FROM scfd.discovery_scopes s
            WHERE w.run_id=@run AND s.pipeline_id=@pipeline AND s.discovery_id=(w.payload->>'discoveryId')::uuid
            """, ct, ("run", run), ("pipeline", frozen.Pipeline.Id));
    }

    /// <summary>Reads whether <see cref="SeedDetailsAsync"/> would queue at least one detail now.</summary>
    internal static async Task<bool> HasAnyDueAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PipelineModel pipeline,
        ContentSourceModel source,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, $"""
            SELECT EXISTS (
                SELECT 1 FROM scfd.discoveries d
                JOIN scfd.discovery_scopes s ON s.discovery_id=d.id AND s.pipeline_id=@pipeline
                WHERE d.content_source_id=@source AND d.detail_state IN ('pending','failed')
                  AND d.next_detail_at<=@now AND NOT {IsReserved})
            """, ("pipeline", pipeline.Id), ("source", source.Id), ("now", now));

        return await command.ExecuteScalarAsync(ct) is true;
    }

    /// <summary>Records a detail fetch: a failure counts an attempt, a capture or a gone finding resets.</summary>
    /// <remarks>Of a host's refusals only the listing's own count, so a refusing host parks nothing.</remarks>
    internal static async Task CompleteDetailAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        StepItem item,
        FetchOutcomeType outcome,
        Guid? link,
        DateTimeOffset now,
        DateTimeOffset? retry,
        CancellationToken ct)
    {
        if (ReadPayloadId(item, "discoveryId") is not { } id)
            return;

        long revision = item.Payload!.Value.GetProperty("revision").GetInt64();
        bool refused = WorkCompletion.IsHostRefusal(outcome);
        string? state = outcome switch
        {
            FetchOutcomeType.Ok => "captured",
            FetchOutcomeType.Gone => "gone",
            _ when refused && !await IsOwnRefusalAsync(connection, transaction, item, id, ct) => null,
            _ => "failed",
        };
        // A listing whose refusal does not count is due again behind every other one that is due now.
        DateTimeOffset next = outcome == FetchOutcomeType.Gone ? now + GoneDetailRetry : retry ?? now;
        await connection.ExecuteAsync(transaction, """
            UPDATE scfd.discoveries
            SET detail_state=CASE WHEN revision=@revision THEN COALESCE(@state::text,detail_state) ELSE 'pending' END,
                link_id=COALESCE(@link,link_id),
                detail_attempts=CASE WHEN revision<>@revision OR @state::text IS NULL THEN detail_attempts
                    WHEN @state='failed' THEN detail_attempts+1 ELSE 0 END,
                refused_at=CASE WHEN @refused THEN @now WHEN @state='failed' THEN refused_at END,
                next_detail_at=CASE WHEN revision<>@revision THEN @now
                    WHEN @state IS DISTINCT FROM 'failed' THEN @next
                    WHEN detail_attempts+1>=@limit THEN 'infinity'::timestamptz
                    ELSE GREATEST(@retry::timestamptz,@now+(@retries::interval[])[detail_attempts+1]) END,
                reserved_run_id=NULL
            WHERE id=@id AND content_source_id=@source AND reserved_run_id=@run
            """, ct, ("state", state), ("refused", refused), ("link", link), ("next", next), ("retry", retry), ("now", now),
            ("limit", DetailAttemptLimit), ("retries", DetailRetries), ("revision", revision),
            ("id", id), ("source", item.ContentSourceId), ("run", item.RunId));
    }

    /// <summary>Tells whether the lane read another listing's own page since it last refused this one.</summary>
    private static async Task<bool> IsOwnRefusalAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        StepItem item,
        Guid id,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction, """
            SELECT 1 FROM scfd.discoveries d JOIN scfd.host_lane l ON l.recovered_at>d.refused_at
            WHERE d.id=@id AND l.host_key=@host AND l.lane=@lane
            """, ct, ("id", id), ("host", item.HostKey), ("lane", item.Lane)) is not null;
    }

    /// <summary>Reads an identifier the planner put into an item's payload, or null when it holds none.</summary>
    internal static Guid? ReadPayloadId(StepItem item, string name)
    {
        return item.Payload is { ValueKind: JsonValueKind.Object } payload && payload.TryGetProperty(name, out var value) && value.TryGetGuid(out var id)
            ? id : null;
    }

    /// <summary>Returns the SQL counting a section's items waiting for a details capture: pending and failed.</summary>
    /// <param name="pipeline">The SQL expression naming the section's pipeline.</param>
    internal static string BuildPostFollowUpCaptureBacklogSql(string pipeline)
    {
        return
            $"""
            (SELECT count(*) FILTER (WHERE d.detail_state='pending') AS pending,
                    count(*) FILTER (WHERE d.detail_state='failed') AS failed
             FROM scfd.discovery_scopes s JOIN scfd.discoveries d ON d.id=s.discovery_id
             WHERE s.pipeline_id={pipeline} AND d.detail_state IN ('pending','failed'))
            """;
    }

    /// <summary>Counts a section's unread catalog pages and its items pending and failed for a details capture.</summary>
    internal static async Task<(long CatalogPages, long Pending, long Failed)> ReadStageBacklogAsync(
        NpgsqlConnection connection,
        Guid pipelineId,
        CancellationToken ct)
    {
        await using var command = connection.Command(null, $"""
            SELECT (SELECT count(*) FROM scfd.catalog_pages WHERE pipeline_id=@pipeline AND completed_at IS NULL),
                   backlog.pending,backlog.failed
            FROM {BuildPostFollowUpCaptureBacklogSql("@pipeline")} backlog
            """, ("pipeline", pipelineId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2));
    }

    /// <summary>Reads one keyset page of a section's discoveries, the newest found first.</summary>
    /// <returns>The rows, when the last of them was first seen in the section, and whether another page waits.</returns>
    internal static async Task<(
        List<PipelineDiscoveryModel> Rows,
        DateTimeOffset? LastFirstSeenAt,
        bool HasMore
    )> ReadPageAsync(
        NpgsqlConnection connection,
        Guid pipelineId,
        string? state,
        DateTimeOffset? seenBefore,
        Guid? afterId,
        int limit,
        CancellationToken ct)
    {
        await using var command = connection.Command(null, """
            SELECT d.id,d.external_key,d.url,d.title,d.published_at,s.last_seen_at,s.catalog_url,d.detail_state,
                d.next_detail_at,l.post_id,d.native_fields,s.first_seen_at
            FROM scfd.discovery_scopes s JOIN scfd.discoveries d ON d.id=s.discovery_id
            LEFT JOIN scfd.post_links l ON l.id=d.link_id
            WHERE s.pipeline_id=@pipeline AND (@state::text IS NULL OR d.detail_state=@state)
                AND (@seen::timestamptz IS NULL OR (s.first_seen_at,s.discovery_id)<(@seen::timestamptz,@after::uuid))
            ORDER BY s.first_seen_at DESC,s.discovery_id DESC LIMIT @limit
            """, ("pipeline", pipelineId), ("state", state), ("seen", seenBefore), ("after", afterId), ("limit", limit + 1));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<PipelineDiscoveryModel>();
        DateTimeOffset? lastFirstSeenAt = null;
        bool hasMore = false;
        while (await reader.ReadAsync(ct))
        {
            // One row past the page only tells that another page waits.
            if (rows.Count == limit)
            {
                hasMore = true;
                break;
            }

            rows.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetFieldValue<DateTimeOffset>(4),
                reader.GetFieldValue<DateTimeOffset>(5), reader.GetString(6),
                SnakeCaseEnum<DiscoveryStatus>.Parse(reader.GetString(7)), reader.GetFieldValue<DateTimeOffset>(8),
                reader.IsDBNull(9) ? null : reader.GetGuid(9),
                reader.IsDBNull(10) ? null : StoreJson.Deserialize<JsonElement>(reader, 10, JsonSerializerOptions.Default)));
            lastFirstSeenAt = reader.GetFieldValue<DateTimeOffset>(11);
        }

        return (rows, lastFirstSeenAt, hasMore);
    }

    /// <summary>Reads whether the listing is no longer reserved by the run: released, or another run's.</summary>
    internal static async Task<bool> HasLostReservationAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid id,
        Guid runId,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction,
            "SELECT 1 FROM scfd.discoveries WHERE id=@listing AND reserved_run_id IS DISTINCT FROM @run",
            ct, ("listing", id), ("run", runId)) is not null;
    }

    /// <summary>Represents the listings a catalog page stored.</summary>
    /// <param name="Ids">The id of each listing, one per target.</param>
    /// <param name="HasNew">Whether one of them is new or went back to pending.</param>
    internal readonly record struct StoredListings(IReadOnlyList<Guid> Ids, bool HasNew);

    internal static string ToAddress(string url)
    {
        return new Uri(url).GetComponents(UriComponents.AbsoluteUri & ~UriComponents.Fragment, UriFormat.UriEscaped);
    }

    internal static string ToAddressKey(string value)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }
}
