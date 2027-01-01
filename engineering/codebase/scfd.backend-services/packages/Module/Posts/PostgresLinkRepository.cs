using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts.Models;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Accesses post links: their observations, evidence, captures and capture partitions.</summary>
internal static class PostgresLinkRepository
{
    /// <summary>Holds the wait before a link is checked again, and the first wait after a failed check.</summary>
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);

    /// <summary>Holds the longest wait after failed checks in a row.</summary>
    private static readonly TimeSpan MaxFailedCheckWait = TimeSpan.FromHours(48);

    /// <summary>Holds the reason a capture scrubbed for its age records.</summary>
    private const string ExpiredScrubReason = "expired";

    // Skips a row another host holds; the two IS tests are the predicate of ix_captures_body_expiry.
    private const string ScrubExpiredSql = """
        WITH due AS (
            SELECT captured_at, id FROM scfd.captures
            WHERE expires_at <= @now AND scrubbed_at IS NULL AND body_inline IS NOT NULL
            ORDER BY expires_at
            LIMIT @batch
            FOR UPDATE SKIP LOCKED
        )
        UPDATE scfd.captures capture
        SET body_inline = NULL, scrubbed_at = @now, scrub_reason = @reason
        FROM due
        WHERE capture.captured_at = due.captured_at AND capture.id = due.id
        """;

    /// <summary>Logs a direct-fetch check of the link once per run; returns the rows written, 0 on a replay.</summary>
    internal static Task<int> LogCheckAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        DateTimeOffset now,
        LinkObservation observation,
        Guid? runId,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.link_check_log(id,link_id,checked_at,method,outcome,http_status,run_id,evidence)
            VALUES(@id,@link,@now,'direct_fetch',@outcome,@status,@run,jsonb_build_object('reason',CAST(@reason AS text)))
            ON CONFLICT(link_id,run_id) WHERE run_id IS NOT NULL DO NOTHING
            """, ct, ("id", Guid.CreateVersion7(now)), ("link", linkId),
            ("now", now), ("outcome", observation.SignalType.ToString()), ("status", observation.HttpStatus is { } status ? (short)status : null),
            ("run", runId), ("reason", observation.Reason));
    }

    /// <summary>Records a check on the link's schedule and returns its consecutive missing count.</summary>
    internal static async Task<int> RecordCheckAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        DateTimeOffset now,
        LinkSignalType signal,
        CancellationToken ct)
    {
        return Convert.ToInt32(await connection.ScalarAsync(transaction, """
            UPDATE scfd.link_schedule SET last_checked_at=@now,check_count=check_count+1,
                consecutive_missing=CASE WHEN @present THEN 0 ELSE consecutive_missing+1 END,last_outcome=@outcome,
                last_seen_at=CASE WHEN @present THEN @now ELSE last_seen_at END,fail_count=0,next_check_at=@next,is_due=true
            WHERE link_id=@link RETURNING consecutive_missing
            """, ct, ("now", now), ("present", signal == LinkSignalType.Present),
            ("outcome", signal.ToString()), ("next", now + CheckInterval), ("link", linkId)));
    }

    /// <summary>Moves the next check of a link that could not be read on, longer for each failure in a row.</summary>
    internal static Task<int> RecordFailedCheckAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            UPDATE scfd.link_schedule SET fail_count=fail_count+1,
                next_check_at=@now+LEAST(@most,@first*power(2::double precision,LEAST(fail_count,10))) WHERE link_id=@link
            """, ct, ("now", now), ("first", CheckInterval), ("most", MaxFailedCheckWait), ("link", linkId));
    }

    /// <summary>Moves the link to a state and writes the state event.</summary>
    internal static Task<int> SetStateAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        LinkStatus from,
        LinkStatus next,
        string reason,
        Guid? runId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            UPDATE scfd.post_links SET status=@state,state_since=@now,last_updated_at=@now,
                gone_at=CASE WHEN @state='gone' THEN @now ELSE NULL END,
                relist_count=relist_count+CASE WHEN @state='relisted' THEN 1 ELSE 0 END WHERE id=@link;
            INSERT INTO scfd.link_events(id,link_id,at,from_state,to_state,reason,run_id)
            VALUES(@id,@link,@now,@from,@state,@reason,@run)
            """, ct, ("state", next.ToString().ToLowerInvariant()), ("now", now), ("link", linkId),
            ("id", Guid.CreateVersion7(now)), ("from", from.ToString().ToLowerInvariant()),
            ("reason", reason), ("run", runId));
    }

    /// <summary>Refreshes source warnings and expiring media references within the current content revision.</summary>
    internal static Task<int> RefreshEvidenceAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        Guid linkId,
        PostEnvelope envelope,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
                WITH fresh_warnings AS (
                    SELECT r.link_id,
                        CAST(@warnings AS jsonb) || (
                            SELECT COALESCE(jsonb_agg(f.flag ORDER BY f.position), '[]'::jsonb)
                            FROM jsonb_array_elements_text(CASE WHEN jsonb_typeof(r.fields->'flags')='array'
                                THEN r.fields->'flags' ELSE '[]'::jsonb END) WITH ORDINALITY f(flag,position)
                            WHERE f.flag NOT LIKE 'source_warning:%') AS flags
                    FROM scfd.link_readings r WHERE r.link_id=@link
                )
                UPDATE scfd.link_readings r
                SET fields=jsonb_set(r.fields,'{flags}',fresh.flags),updated_at=@now
                FROM fresh_warnings fresh
                WHERE r.link_id=fresh.link_id AND COALESCE(r.fields->'flags','[]'::jsonb) IS DISTINCT FROM fresh.flags;

                WITH refreshed AS (
                    UPDATE scfd.link_readings r
                    SET fields=jsonb_set(r.fields,'{media}',CAST(@media AS jsonb)),updated_at=@now
                    WHERE @has_media AND r.link_id=@link
                        AND r.fields->'media' IS DISTINCT FROM CAST(@media AS jsonb)
                    RETURNING r.link_id
                )
                UPDATE scfd.posts p SET base=jsonb_set(p.base,'{media}',CAST(@media AS jsonb))
                FROM refreshed r WHERE p.id=@post
                    AND p.field_prov->>'media'=r.link_id::text;

                WITH candidate AS (
                    SELECT l.id,r.fields->'media' AS media
                    FROM scfd.post_links l JOIN scfd.content_source_settings s ON s.content_source_id=l.content_source_id
                    JOIN scfd.link_readings r ON r.link_id=l.id
                    WHERE @has_media AND l.post_id=@post AND l.retired_at IS NULL
                        AND jsonb_typeof(r.fields->'media')='array' AND r.fields->'media'<>'[]'::jsonb
                    ORDER BY CASE WHEN l.status IN ('live','relisted') THEN 0 ELSE 1 END,
                        r.captured_at DESC,l.id
                    LIMIT 1
                )
                UPDATE scfd.posts p
                SET base=jsonb_set(p.base,'{media}',c.media),
                    field_prov=jsonb_set(p.field_prov,'{media}',to_jsonb(c.id::text))
                FROM candidate c WHERE p.id=@post
                    AND NOT (p.field_prov ? 'media')
                    AND (p.base->'media' IS NULL OR p.base->'media'='[]'::jsonb)
                """, ct, ("post", postId), ("link", linkId),
                ("warnings", StoreJson.Write(envelope.Flags.Where(flag => flag.StartsWith("source_warning:", StringComparison.Ordinal)).ToArray())),
                ("has_media", envelope.Media.Count > 0), ("media", StoreJson.Write(envelope.Media)), ("now", now));
    }

    /// <summary>Reads the link of a source by its source-local key, or null when the source has not seen it.</summary>
    internal static async Task<CapturedLinkModel?> ReadByExternalKeyAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid contentSourceId,
        string externalKey,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction,
            """
            SELECT l.id,l.post_id,l.latest_content_hash,l.status,GREATEST(s.last_read_at,l.latest_captured_at),GREATEST(s.last_seen_at,s.last_checked_at),
                (l.check_capability<>'none' AND l.retired_at IS NULL AND source.status='active') IS TRUE
            FROM scfd.post_links l LEFT JOIN scfd.link_schedule s ON s.link_id=l.id
            LEFT JOIN scfd.content_source_settings source ON source.content_source_id=l.content_source_id
            WHERE l.content_source_id=@source AND l.external_key=@key
            """, ("source", contentSourceId), ("key", externalKey));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct)
            ? new CapturedLinkModel
            {
                Id = reader.GetGuid(0), PostId = reader.GetGuid(1), Hash = reader.IsDBNull(2) ? null : reader.GetFieldValue<byte[]>(2),
                Status = Enum.Parse<LinkStatus>(reader.GetString(3), true), ReadAtUtc = reader.IsDBNull(4) ? null : reader.GetFieldValue<DateTimeOffset>(4),
                EvidenceAtUtc = reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5), IsCheckable = reader.GetBoolean(6),
            }
            : null;
    }

    /// <summary>Inserts a link of a post for a capture, with a check capability of full or none.</summary>
    /// <remarks>Pass <c>StoredLinkChecks.CanCheck</c> of the source as <paramref name="canCheck"/>.</remarks>
    internal static Task<int> InsertAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        Guid contentSourceId,
        Guid postId,
        Capture capture,
        byte[] urlKey,
        bool canCheck,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,origin_key,role_type,locale,state_since,first_seen_at,last_updated_at,check_capability)
            SELECT @id,@source,@post,@external,@url,@key,@origin,@role,@locale,@now,@now,@now,
                CASE WHEN @can_check AND EXISTS (SELECT 1 FROM scfd.pipelines p JOIN scfd.schedules sc ON sc.pipeline_id=p.id
                                  WHERE p.content_source_id=s.content_source_id AND sc.type='check') THEN 'full' ELSE 'none' END
            FROM scfd.content_source_settings s WHERE s.content_source_id=@source
            """, ct, ("id", linkId), ("source", contentSourceId),
            ("post", postId), ("external", capture.ExternalKey), ("url", capture.Url),
            ("key", urlKey), ("can_check", canCheck),
            ("origin", capture.OriginKey), ("role", capture.RoleType.ToString().ToLowerInvariant()), ("locale", capture.Locale), ("now", now));
    }

    /// <summary>Starts the link's schedule at its first capture: read and seen then, first check six hours on.</summary>
    internal static Task<int> InsertScheduleAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        DateTimeOffset capturedAtUtc,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction,
            "INSERT INTO scfd.link_schedule(link_id,next_check_at,last_seen_at,last_read_at) VALUES(@id,@next,@now,@now)", ct,
            ("id", linkId), ("next", capturedAtUtc.AddHours(6)), ("now", capturedAtUtc));
    }

    /// <summary>Inserts an immutable capture of the link, with the retention its source's class gives.</summary>
    internal static Task<int> InsertCaptureAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid captureId,
        Guid contentSourceId,
        Guid linkId,
        Guid? runId,
        Capture capture,
        byte[] contentHash,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.captures(id,content_source_id,link_id,run_id,captured_at,request_url,final_url,http_status,route,
                raw_hash,content_hash,body_inline,body_bytes,content_type,retention_class,expires_at,warnings)
            SELECT @id,@source,@link,@run,@at,@request,@final,@status,'static',
                @raw,@hash,CASE WHEN r.raw_ttl=interval '0' THEN NULL ELSE @body END,@bytes,@type,s.retention_class,
                CASE WHEN r.raw_ttl IS NULL THEN NULL ELSE @at+r.raw_ttl END,CAST(@warnings AS jsonb)
            FROM scfd.content_source_settings s JOIN scfd.retention_policies r ON r.key=s.retention_class WHERE s.content_source_id=@source
            """, ct, ("id", captureId), ("source", contentSourceId), ("link", linkId),
            ("run", runId), ("at", capture.CapturedAtUtc), ("request", capture.RequestUrl), ("final", capture.FinalUrl),
            ("status", capture.HttpStatus is { } status ? (short)status : null), ("raw", SHA256.HashData(capture.Body.Span)),
            ("hash", contentHash), ("body", capture.Body.ToArray()), ("bytes", capture.Body.Length), ("type", capture.ContentType),
            ("warnings", StoreJson.Write(capture.Warnings)));
    }

    /// <summary>Points the link at its newest capture and writes the reading the capture's envelope gives.</summary>
    internal static Task<int> WriteReadingAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        Guid captureId,
        Capture capture,
        byte[] urlKey,
        byte[] contentHash,
        PostEnvelope envelope,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            UPDATE scfd.post_links SET latest_capture_id=@capture,latest_captured_at=@at,latest_content_hash=@hash,url=@url,url_key=@urlKey,
                origin_key=@origin,locale=@locale,last_updated_at=@now WHERE id=@link;
            INSERT INTO scfd.link_readings(link_id,capture_id,captured_at,extractor_version,locale,title,body,fields,tier_map,contacts,updated_at)
            VALUES(@link,@capture,@at,@version,@locale,@title,@text,CAST(@fields AS jsonb),CAST(@tiers AS jsonb),CAST(@contacts AS jsonb),@now)
            ON CONFLICT(link_id) DO UPDATE SET capture_id=EXCLUDED.capture_id,captured_at=EXCLUDED.captured_at,
                extractor_version=EXCLUDED.extractor_version,locale=EXCLUDED.locale,title=EXCLUDED.title,body=EXCLUDED.body,
                fields=EXCLUDED.fields,tier_map=EXCLUDED.tier_map,contacts=EXCLUDED.contacts,updated_at=EXCLUDED.updated_at
            """, ct, ("capture", captureId), ("at", capture.CapturedAtUtc), ("hash", contentHash),
            ("url", capture.Url), ("urlKey", urlKey), ("origin", capture.OriginKey), ("locale", capture.Locale), ("now", now), ("link", linkId),
            ("version", envelope.Extraction!.RulesVersion), ("title", envelope.Title), ("text", envelope.Text),
            ("fields", StoreJson.Write(envelope)), ("tiers", StoreJson.Write(envelope.FieldSources)), ("contacts", StoreJson.Write(envelope.Contacts)));
    }

    /// <summary>Records when the link's newest saved text was read, whether it had changed or not.</summary>
    internal static Task<int> RecordReadingAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        DateTimeOffset readAtUtc,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction,
            "UPDATE scfd.link_schedule SET last_read_at=@at,last_seen_at=GREATEST(last_seen_at,@at) WHERE link_id=@id", ct,
            ("at", readAtUtc), ("id", linkId));
    }

    /// <summary>Records a reading that also sighted the link: counters reset, next check six hours on.</summary>
    internal static Task<int> TouchScheduleAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        DateTimeOffset capturedAtUtc,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            UPDATE scfd.link_schedule SET last_read_at=@at,last_seen_at=GREATEST(last_seen_at,@at),
                consecutive_missing=0,fail_count=0,next_check_at=GREATEST(next_check_at,@next),is_due=true WHERE link_id=@id
            """, ct, ("at", capturedAtUtc), ("next", capturedAtUtc.AddHours(6)), ("id", linkId));
    }

    /// <summary>Reads one page of a source's links a check or refresh run may take, the longest due first.</summary>
    /// <remarks>A refresh takes links whatever their next check, a check only those due now.</remarks>
    internal static async Task<List<(Guid Id, string Url, string ExternalKey)>> ReadDuePageAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid contentSourceId,
        bool isRefresh,
        DateTimeOffset now,
        int take,
        int skip,
        CancellationToken ct)
    {
        var links = new List<(Guid Id, string Url, string ExternalKey)>();
        // The source's pipelines share its links: one that another active one's run holds, or a worker reads, is left to it.
        await using NpgsqlCommand known = connection.Command(transaction,
            """
            SELECT l.id,l.url,l.external_key FROM scfd.post_links l LEFT JOIN scfd.link_schedule s ON s.link_id=l.id
            WHERE l.content_source_id=@source AND l.retired_at IS NULL
              AND (@refresh OR s.next_check_at IS NULL OR s.next_check_at<=@now)
              AND l.check_capability <> 'none'
              AND NOT EXISTS (
                SELECT 1 FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id JOIN scfd.pipelines p ON p.id=w.pipeline_id
                WHERE w.state IN ('queued','running') AND r.type IN ('check','refresh')
                  AND (p.status='active' OR w.state='running' AND w.lease_until>@now)
                  AND p.content_source_id=@source AND w.payload->>'linkId'=l.id::text)
            ORDER BY s.next_check_at NULLS FIRST,l.id LIMIT @page OFFSET @skip
            """, ("source", contentSourceId), ("refresh", isRefresh),
            ("now", now), ("page", take), ("skip", skip));
        await using NpgsqlDataReader reader = await known.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            links.Add((reader.GetGuid(0), reader.GetString(1), reader.GetString(2)));

        return links;
    }

    /// <summary>Maps each address the source holds a link for to when that link was last seen alive.</summary>
    /// <remarks>A suspect or gone link maps to null, as one never seen.</remarks>
    internal static async Task<Dictionary<string, DateTimeOffset?>> ReadLastSeenByAddressAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid contentSourceId,
        string[] addresses,
        CancellationToken ct)
    {
        // The hash is of the normalized address, so any form of it matches.
        var byKey = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string address in addresses)
            byKey.TryAdd(Convert.ToHexString(ModulePostBroker.UrlKey(address)), address);
        var wanted = addresses.ToHashSet(StringComparer.Ordinal);
        var known = new Dictionary<string, DateTimeOffset?>(StringComparer.Ordinal);
        await using NpgsqlCommand command = connection.Command(transaction,
            """
            SELECT l.external_key,l.url,l.url_key,l.status,s.last_seen_at
            FROM scfd.post_links l LEFT JOIN scfd.link_schedule s ON s.link_id=l.id
            WHERE l.content_source_id=@source
              AND (l.external_key=ANY(@addresses) OR l.url_key=ANY(@keys))
            """, ("source", contentSourceId), ("addresses", addresses),
            ("keys", byKey.Keys.Select(Convert.FromHexString).ToArray()));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            DateTimeOffset? seen = reader.GetString(3) is "suspect" or "gone" || reader.IsDBNull(4)
                ? null : reader.GetFieldValue<DateTimeOffset>(4);
            var matched = new HashSet<string>(StringComparer.Ordinal);
            if (wanted.Contains(reader.GetString(0)))
                matched.Add(reader.GetString(0));
            if (wanted.Contains(reader.GetString(1)))
                matched.Add(reader.GetString(1));
            if (byKey.TryGetValue(Convert.ToHexString(reader.GetFieldValue<byte[]>(2)), out string? viaKey))
                matched.Add(viaKey);
            foreach (string address in matched)
                known[address] = known.TryGetValue(address, out DateTimeOffset? earlier) && (seen is null || earlier > seen)
                    ? earlier : seen;
        }

        return known;
    }

    /// <summary>Reads the external key of the source's link for a key or a listing, or null when it holds none.</summary>
    /// <remarks>A catalog may name an item by another key than its page does; the listing then knows its link.</remarks>
    internal static async Task<string?> ReadStoredKeyAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid contentSourceId,
        string key,
        Guid? discoveryId,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction, """
            SELECT external_key FROM scfd.post_links
            WHERE content_source_id=@source
              AND (external_key=@key OR id=(SELECT link_id FROM scfd.discoveries WHERE id=@discovery::uuid))
            ORDER BY external_key=@key LIMIT 1
            """, ct, ("source", contentSourceId), ("key", StoredText.Clean(key)),
            ("discovery", discoveryId)) as string;
    }

    /// <summary>Reads whether the link was checked after the work item was created.</summary>
    internal static async Task<bool> IsCheckedSinceQueuedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        Guid workItemId,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction, """
            SELECT 1 FROM scfd.link_schedule s JOIN scfd.work_item w ON w.id=@item
            WHERE s.link_id=@link AND s.last_checked_at>w.created_at
            """, ct, ("item", workItemId), ("link", linkId)) is not null;
    }

    /// <summary>Gives the source's unchecked links the full capability, in the context's transaction.</summary>
    internal static Task<int> EnableChecksRangeAsync(
        ScfdDbContext db,
        Guid contentSourceId,
        CancellationToken ct)
    {
        return db.Database.ExecuteSqlAsync(
            $"UPDATE scfd.post_links SET check_capability='full' WHERE content_source_id={contentSourceId} AND check_capability='none'",
            ct);
    }

    /// <summary>Reads the source and section address of the pipeline that made each link's newest capture.</summary>
    internal static async Task<List<(Guid ContentSourceId, string? Address)>> ReadCaptureSectionsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        IReadOnlyList<Guid> linkIds,
        CancellationToken ct)
    {
        var addresses = new List<(Guid ContentSourceId, string? Address)>();
        await using var command = connection.Command(transaction, """
            SELECT l.content_source_id,pl.scope->>'url'
            FROM scfd.post_links l
            JOIN scfd.captures c ON c.id=l.latest_capture_id AND c.captured_at=l.latest_captured_at
            JOIN scfd.runs r ON r.id=c.run_id
            JOIN scfd.pipelines pl ON pl.id=r.pipeline_id
            WHERE l.id=ANY(@links)
            """, ("links", linkIds.ToArray()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            addresses.Add((reader.GetGuid(0), reader.IsDBNull(1) ? null : reader.GetString(1)));

        return addresses;
    }

    /// <summary>Clears the bodies of one batch of expired captures, the longest expired first.</summary>
    /// <remarks>The row, its hashes and its size stay.</remarks>
    /// <param name="dataSource">The module's store.</param>
    /// <param name="now">The time an expiry is compared with, and the scrub time recorded.</param>
    /// <param name="batch">The most captures to scrub.</param>
    /// <param name="cancellationToken">Cancels the statement.</param>
    /// <returns>The number of captures scrubbed.</returns>
    internal static async Task<int> ScrubExpiredCaptureRangeAsync(
        NpgsqlDataSource dataSource,
        DateTimeOffset now,
        int batch,
        CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(ScrubExpiredSql);
        command.Parameters.AddWithValue("now", now.ToUniversalTime());
        command.Parameters.AddWithValue("batch", batch);
        command.Parameters.AddWithValue("reason", ExpiredScrubReason);

        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Creates the missing monthly partitions of <c>scfd.captures</c>, up to that many months ahead.</summary>
    internal static async Task EnsureCapturePartitionsAsync(
        NpgsqlConnection connection,
        int monthsAhead,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT scfd.ensure_capture_partitions(@months,@now)", connection);
        command.Parameters.AddWithValue("months", monthsAhead);
        command.Parameters.AddWithValue("now", now);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Tells whether the month of <paramref name="now"/> has no partition and no capture in the default one.</summary>
    internal static async Task<bool> IsCapturePartitionMissingAsync(
        NpgsqlDataSource dataSource,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var month = dataSource.CreateCommand("""
            SELECT to_regclass('scfd.captures_y' || to_char(@now AT TIME ZONE 'UTC', 'YYYY"m"MM')) IS NULL
                AND NOT EXISTS (SELECT 1 FROM scfd.captures_default
                    WHERE captured_at >= date_trunc('month', @now AT TIME ZONE 'UTC') AT TIME ZONE 'UTC'
                        AND captured_at < (date_trunc('month', @now AT TIME ZONE 'UTC') + interval '1 month') AT TIME ZONE 'UTC')
            """);
        month.Parameters.AddWithValue("now", now);

        return await month.ExecuteScalarAsync(ct) is true;
    }
}
