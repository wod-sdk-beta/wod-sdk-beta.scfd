using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Stores catalog checkpoints and listing identities beyond the lifetime of a run.</summary>
internal static class DiscoveryStore
{
    /// <summary>The failed detail fetches in a row after which a discovery is parked: it keeps the state <c>failed</c>, its
    /// next detail time becomes <c>infinity</c>, so no seed selects it, until a catalog shows its listing changed.</summary>
    internal const int DetailAttemptLimit = 8;

    /// <summary>The wait after a discovery's first failed detail fetch; each further failure doubles it.</summary>
    internal static readonly TimeSpan FirstDetailRetry = TimeSpan.FromMinutes(5);

    /// <summary>The longest wait between two detail fetches of a failing discovery.</summary>
    internal static readonly TimeSpan MaxDetailRetry = TimeSpan.FromHours(24);

    // The waits after failures 1 to DetailAttemptLimit - 1, indexed by the stored attempt count + 1 in CompleteDetailAsync;
    // the failure after them parks the discovery. Declared after the two waits it reads, which initialize first.
    private static readonly TimeSpan[] DetailRetries = [.. Enumerable.Range(1, DetailAttemptLimit - 1).Select(DetailRetryAfter)];

    // A catalog observation that changes a saved listing's fingerprint: a new URL, a later source modification time, or
    // other native fields. Read inside StoreListingAsync's ON CONFLICT update, where saved is the stored row.
    private const string ListingChanged = "(saved.url<>excluded.url"
        + " OR excluded.source_modified_at>COALESCE(saved.source_modified_at,'-infinity')"
        + " OR (excluded.native_fields IS NOT NULL AND saved.native_fields IS DISTINCT FROM excluded.native_fields))";

    /// <summary>Returns the wait after a discovery's <paramref name="attempt"/>th failed detail fetch in a row:
    /// <see cref="FirstDetailRetry"/> × 2^(attempt − 1), capped at <see cref="MaxDetailRetry"/>.</summary>
    internal static TimeSpan DetailRetryAfter(int attempt)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1);
        var wait = FirstDetailRetry;
        for (int doubled = 1; doubled < attempt && wait < MaxDetailRetry; doubled++)
            wait *= 2;

        return wait < MaxDetailRetry ? wait : MaxDetailRetry;
    }

    // Seeds a Post Preview Capture run's catalog pages: the cursor's unfinished pages, or the entry page when none is left. With restart, the
    // run clears every cursor row of the pipeline first and starts at the entry page, as a full or new walk does on every run.
    internal static async Task SeedCatalogAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        FrozenRun frozen, Guid run, string step, string entry, bool restart, DateTimeOffset now, CancellationToken ct)
    {
        await EngineSql.ExecuteAsync(connection, transaction, """
            DELETE FROM scfd.catalog_pages
            WHERE pipeline_id=@pipeline AND (@restart OR entry_url<>@entry OR NOT EXISTS (
                SELECT 1 FROM scfd.catalog_pages WHERE pipeline_id=@pipeline AND entry_url=@entry AND completed_at IS NULL));
            """, ct, ("pipeline", frozen.Pipeline.Id), ("entry", entry), ("restart", restart));
        await EngineSql.ExecuteAsync(connection, transaction, """
            INSERT INTO scfd.catalog_pages(pipeline_id,target_key,target,entry_url,queued_at)
            SELECT @pipeline,@key,@entry,@entry,@now WHERE NOT EXISTS (
                SELECT 1 FROM scfd.catalog_pages WHERE pipeline_id=@pipeline AND completed_at IS NULL)
            ON CONFLICT DO NOTHING
            """, ct, ("pipeline", frozen.Pipeline.Id), ("key", Key(entry)), ("entry", entry), ("now", now));

        var pages = new List<StepTarget>();
        await using (var command = EngineSql.Command(connection, transaction, """
            SELECT target,payload FROM scfd.catalog_pages WHERE pipeline_id=@pipeline AND completed_at IS NULL
            ORDER BY queued_at,target_key
            """, ("pipeline", frozen.Pipeline.Id)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
                pages.Add(new StepTarget
                {
                    StepKey = step, Target = reader.GetString(0),
                    Payload = reader.IsDBNull(1) ? null : JsonSerializer.Deserialize<JsonElement>(reader.GetString(1)),
                });
        }
        foreach (var page in pages)
            await RunPlanner.EnqueueAsync(connection, transaction, frozen, run, page, now, ct);
    }

    internal static async Task<(int Found, bool PageLimit)> CompleteCatalogAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, FrozenRun frozen, StepItem item, IReadOnlyList<StepTarget> next,
        DateTimeOffset now, CancellationToken ct)
    {
        await EngineSql.ExecuteAsync(connection, transaction, """
            UPDATE scfd.catalog_pages SET completed_at=@now WHERE pipeline_id=@pipeline AND target_key=@key
            """, ct, ("pipeline", item.PipelineId), ("key", Key(item.Target)), ("now", now));
        int found = 0;
        bool pageLimit = false;
        bool anyNew = false;
        // Listings go first, so a walk that stops at a page with nothing new knows it before it queues the next page.
        foreach (var target in next)
        {
            if (!RunPlanner.InScope(target.Target, frozen.Source, frozen.Pipeline.Scope, frozen.Adapter))
                continue;

            var role = frozen.Adapter.Steps.FirstOrDefault(step => step.Key == target.StepKey)?.Role;

            if (role != StepRole.Detail)
                continue;

            anyNew |= await StoreListingAsync(connection, transaction, item, target, Address(target.Target), now, ct);
            found++;
        }

        if (frozen.Stage?.Walk == DiscoveryWalk.New && !anyNew)
            return (found, pageLimit);

        foreach (var target in next)
        {
            if (!RunPlanner.InScope(target.Target, frozen.Source, frozen.Pipeline.Scope, frozen.Adapter))
                continue;

            string address = Address(target.Target);
            var role = frozen.Adapter.Steps.FirstOrDefault(step => step.Key == target.StepKey)?.Role;

            if (role != StepRole.Enumerate)
                continue;

            int added = await EngineSql.ExecuteAsync(connection, transaction, """
                INSERT INTO scfd.catalog_pages(pipeline_id,target_key,target,payload,entry_url,queued_at)
                VALUES(@pipeline,@key,@target,@payload::jsonb,@entry,@now) ON CONFLICT DO NOTHING
                """, ct, ("pipeline", item.PipelineId), ("key", Key(address)), ("target", address),
                ("payload", target.Payload?.GetRawText()), ("entry", frozen.CatalogEntry), ("now", now));
            if (added > 0)
                pageLimit |= await RunPlanner.EnqueueAsync(connection, transaction, frozen, item.RunId,
                    target with { Target = address }, now, ct) == RunPlanner.EnqueueResult.PageLimit;
        }

        return (found, pageLimit);
    }

    /// <summary>Saves one listing and reports whether it is new: saved <c>pending</c> for the first time, or put back to
    /// <c>pending</c> by a changed fingerprint. A listing already pending, captured, failed or gone and unchanged is not.
    /// A parked discovery (<see cref="DetailAttemptLimit"/>) is due again only when its fingerprint changes; it keeps its
    /// attempt count, so one more failed fetch parks it again.</summary>
    private static async Task<bool> StoreListingAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, StepItem item,
        StepTarget target, string address, DateTimeOffset now, CancellationToken ct)
    {
        var observation = target.Discovery;
        string externalKey = observation?.ExternalKey is { Length: > 0 and <= 500 } id ? id : "url:" + Key(address);
        await using var command = EngineSql.Command(connection, transaction, $$"""
            WITH known AS (
                SELECT id FROM scfd.post_links
                WHERE container_id=@container AND source_id=@source AND external_key=@external
                  AND retired_at IS NULL AND latest_capture_id IS NOT NULL
            ), prior AS (
                SELECT detail_state FROM scfd.discoveries
                WHERE container_id=@container AND source_id=@source AND external_key=@external
            ), recorded AS (
                INSERT INTO scfd.discoveries AS saved
                    (id,container_id,source_id,external_key,url,title,published_at,source_modified_at,native_fields,
                     first_seen_at,last_seen_at,next_detail_at,detail_state,link_id)
                VALUES (@id,@container,@source,@external,@url,@title,@published,@modified,@native::jsonb,
                    @now,@now,@now,CASE WHEN EXISTS(SELECT 1 FROM known) THEN 'captured' ELSE 'pending' END,
                    (SELECT id FROM known))
                ON CONFLICT (container_id,source_id,external_key) DO UPDATE
                    SET url=excluded.url,
                        title=COALESCE(excluded.title,saved.title),
                        published_at=COALESCE(excluded.published_at,saved.published_at),
                        source_modified_at=GREATEST(excluded.source_modified_at,saved.source_modified_at),
                        native_fields=COALESCE(excluded.native_fields,saved.native_fields),
                        last_seen_at=excluded.last_seen_at,
                        revision=saved.revision+CASE WHEN {{ListingChanged}} THEN 1 ELSE 0 END,
                        detail_state=CASE WHEN {{ListingChanged}} THEN 'pending' ELSE saved.detail_state END,
                        next_detail_at=CASE WHEN saved.detail_state IN ('captured','gone')
                            OR (saved.next_detail_at='infinity' AND {{ListingChanged}})
                            THEN excluded.next_detail_at ELSE saved.next_detail_at END
                RETURNING id,detail_state
            ), scoped AS (
                INSERT INTO scfd.discovery_scopes(container_id,pipeline_id,discovery_id,catalog_url,last_seen_at)
                SELECT @container,@pipeline,id,@catalog,@now FROM recorded
                ON CONFLICT(pipeline_id,discovery_id) DO UPDATE SET catalog_url=excluded.catalog_url,last_seen_at=excluded.last_seen_at
            )
            SELECT EXISTS(SELECT 1 FROM recorded WHERE detail_state='pending')
               AND NOT EXISTS(SELECT 1 FROM prior WHERE detail_state='pending')
            """, ("id", Guid.CreateVersion7(now)), ("container", item.ContainerId), ("source", item.SourceId),
            ("pipeline", item.PipelineId), ("external", externalKey), ("url", address), ("catalog", item.Target), ("now", now),
            ("title", observation?.Title), ("published", observation?.PublishedAtUtc?.ToUniversalTime()),
            ("modified", observation?.LastModifiedUtc?.ToUniversalTime()), ("native", observation?.NativeFields?.GetRawText()));

        return await command.ExecuteScalarAsync(ct) is true;
    }

    // Queues a Post FollowUp Capture run's details: the pending and failed discoveries whose next detail time has come, the
    // earliest first. A parked discovery's time is infinity, so it never comes; a failing one's moves out by its backoff.
    internal static async Task SeedDetailsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, FrozenRun frozen,
        Guid run, string step, DateTimeOffset now, CancellationToken ct)
    {
        var candidates = new List<(Guid Id, string Url, string ExternalKey, long Revision)>();
        await using (var command = EngineSql.Command(connection, transaction, """
            SELECT d.id,d.url,d.external_key,d.revision FROM scfd.discoveries d
            JOIN scfd.discovery_scopes s ON s.discovery_id=d.id AND s.pipeline_id=@pipeline
            WHERE d.container_id=@container AND d.source_id=@source AND d.detail_state IN ('pending','failed')
              AND d.next_detail_at<=@now AND NOT EXISTS (
                SELECT 1 FROM scfd.runs r WHERE r.id=d.reserved_run_id AND r.status IN ('queued','running','paused'))
            ORDER BY d.next_detail_at,d.id LIMIT @batch FOR UPDATE OF d SKIP LOCKED
            """, ("pipeline", frozen.Pipeline.Id), ("container", frozen.Pipeline.ContainerId), ("source", frozen.Source.Id),
            ("now", now), ("batch", frozen.Stage!.BatchSize)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
                candidates.Add((reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3)));
        }
        foreach (var candidate in candidates)
        {
            var target = new StepTarget
            {
                StepKey = step, Target = candidate.Url,
                Payload = JsonSerializer.SerializeToElement(new { discoveryId = candidate.Id, candidate.Revision, externalKey = candidate.ExternalKey },
                    WoW.Two.Sdk.Beta.Be.Foundation.Serialization.JsonOptionsConstants.Default),
            };
            if (await RunPlanner.EnqueueAsync(connection, transaction, frozen, run, target, now, ct) == RunPlanner.EnqueueResult.Enqueued)
                await EngineSql.ExecuteAsync(connection, transaction,
                    "UPDATE scfd.discoveries SET reserved_run_id=@run WHERE id=@id", ct, ("run", run), ("id", candidate.Id));
        }
    }

    /// <summary>Reads whether <see cref="SeedDetailsAsync"/> would queue at least one detail now: a pending or failed discovery of
    /// the pipeline whose next detail time has come and that no queued, running or paused run holds. A parked one's never comes.</summary>
    internal static async Task<bool> AnyDueAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PipelineModel pipeline,
        SourceModel source, DateTimeOffset now, CancellationToken ct)
    {
        await using var command = EngineSql.Command(connection, transaction, """
            SELECT EXISTS (
                SELECT 1 FROM scfd.discoveries d
                JOIN scfd.discovery_scopes s ON s.discovery_id=d.id AND s.pipeline_id=@pipeline
                WHERE d.container_id=@container AND d.source_id=@source AND d.detail_state IN ('pending','failed')
                  AND d.next_detail_at<=@now AND NOT EXISTS (
                    SELECT 1 FROM scfd.runs r WHERE r.id=d.reserved_run_id AND r.status IN ('queued','running','paused')))
            """, ("pipeline", pipeline.Id), ("container", pipeline.ContainerId), ("source", source.Id), ("now", now));

        return await command.ExecuteScalarAsync(ct) is true;
    }

    /// <summary>Records a detail fetch on its discovery. A failure counts one attempt and waits <see cref="DetailRetryAfter"/>, or
    /// longer when the host asked for <paramref name="retry"/>; the <see cref="DetailAttemptLimit"/>th failure in a row parks the
    /// discovery. A capture or a gone finding resets the count. A listing that changed meanwhile goes back to pending, due now,
    /// and keeps its count, since the fetch read an older revision.</summary>
    internal static Task<int> CompleteDetailAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, StepItem item,
        FetchOutcome outcome, Guid? link, DateTimeOffset now, DateTimeOffset? retry, CancellationToken ct)
    {
        if (item.Payload is not { } payload
            || !payload.TryGetProperty("discoveryId", out var discovered) || !discovered.TryGetGuid(out var id))
            return Task.FromResult(0);

        long revision = payload.GetProperty("revision").GetInt64();
        string state = outcome switch
        {
            FetchOutcome.Ok => "captured",
            FetchOutcome.Gone => "gone",
            _ => "failed",
        };
        return EngineSql.ExecuteAsync(connection, transaction, """
            UPDATE scfd.discoveries
            SET detail_state=CASE WHEN revision=@revision THEN @state ELSE 'pending' END,
                link_id=COALESCE(@link,link_id),
                detail_attempts=CASE WHEN revision<>@revision THEN detail_attempts
                    WHEN @state='failed' THEN detail_attempts+1 ELSE 0 END,
                next_detail_at=CASE WHEN revision<>@revision THEN @now
                    WHEN @state<>'failed' THEN @next
                    WHEN detail_attempts+1>=@limit THEN 'infinity'::timestamptz
                    ELSE GREATEST(@retry::timestamptz,@now+(@retries::interval[])[detail_attempts+1]) END,
                reserved_run_id=NULL
            WHERE id=@id AND container_id=@container AND source_id=@source AND reserved_run_id=@run
            """, ct, ("state", state), ("link", link), ("next", retry ?? now.AddMinutes(5)), ("retry", retry), ("now", now),
            ("limit", DetailAttemptLimit), ("retries", DetailRetries), ("revision", revision),
            ("id", id), ("container", item.ContainerId), ("source", item.SourceId), ("run", item.RunId));
    }

    internal static string Address(string url) =>
        new Uri(url).GetComponents(UriComponents.AbsoluteUri & ~UriComponents.Fragment, UriFormat.UriEscaped);

    internal static string Key(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
