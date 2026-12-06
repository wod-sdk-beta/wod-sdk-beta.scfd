using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Integrates immutable captures and resolved posts over the module's keyed PostgreSQL store.</summary>
internal sealed partial class ModulePostBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    TimeProvider time,
    IEnumerable<IDeliveryPostFilter> filters,
    PostTagsGate tagging,
    PostExtractionGate extraction,
    ImpliedTagResolver implied,
    ListingFieldMaps listingMaps,
    ILogger<ModulePostBroker> logger) : IPostBroker
{
    private readonly DeliveryPostFilters postFilters = new(filters, logger, time);

    /// <inheritdoc />
    public async Task<Result<CaptureSaveResult>> SaveCaptureAsync(Guid postSourceId, Guid? runId, Capture capture, PostEnvelope envelope, CancellationToken cancellationToken = default)
    {
        if (capture is null || envelope?.Extraction is null || capture.ContentProjection is null)
            return Invalid<CaptureSaveResult>("A capture and an envelope with its extraction stamp are required.");
        if (string.IsNullOrWhiteSpace(capture.ExternalKey) || !IsWebUrl(capture.Url) || !IsWebUrl(capture.RequestUrl) || !IsWebUrl(capture.FinalUrl) || !Enum.IsDefined(capture.Role))
            return Invalid<CaptureSaveResult>("A capture requires a source-local key and absolute HTTP(S) URLs.");
        if (capture.CapturedAtUtc.Offset != TimeSpan.Zero)
            return Invalid<CaptureSaveResult>("CapturedAtUtc must use UTC.");
        if (envelope.Extras?.TryGetValue("listing", out var listing) == true && ListingProjection.HasCombinedOrNumericEnumValue(listing))
            return Invalid<CaptureSaveResult>("A listing field with a fixed set of values takes one name, not a number or a comma-separated list.");

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await PostSql.LockAsync(connection, transaction, cancellationToken);
        var available = await PostSql.ScalarAsync(connection, transaction,
            $"SELECT NOT {CatalogGate.PostSourceOff} FROM scfd.post_sources s WHERE s.id=@source", cancellationToken,
            ("source", postSourceId));

        if (available is null)
            return Missing<CaptureSaveResult>("Source not found in the container.");
        if (available is false)
            return Result<CaptureSaveResult>.Fail(PostSourceCatalogConstants.TurnedOff());
        if (runId is not null && await PostSql.ScalarAsync(connection, transaction,
                "SELECT 1 FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id WHERE r.id=@run AND p.post_source_id=@source", cancellationToken,
                ("run", runId), ("source", postSourceId)) is null)
            return Invalid<CaptureSaveResult>("The capture's run must belong to its source and container.");

        var now = Now();
        var contentHash = SHA256.HashData(Encoding.UTF8.GetBytes(capture.ContentProjection));
        var link = await FindLinkAsync(connection, transaction, postSourceId, capture.ExternalKey, cancellationToken);
        var isNewPost = false;
        var newLink = link is null;
        if (link is null)
        {
            var postId = await FindDuplicateAsync(connection, transaction, capture, envelope, contentHash, cancellationToken);
            if (postId is null)
            {
                postId = Guid.CreateVersion7(now);
                isNewPost = true;
                await PostSql.ExecuteAsync(connection, transaction, """
                    INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,base,dedup_state,published_at)
                    VALUES(@id,@kind,@now,@now,@now,CAST(@base AS jsonb),'settled',@published)
                    """, cancellationToken, ("id", postId.Value), ("kind", Kind(envelope)), ("now", now), ("base", StoreJson.Write(envelope)),
                    ("published", capture.PublishedAtUtc?.ToUniversalTime()));
            }
            var linkId = Guid.CreateVersion7(now);
            await PostSql.ExecuteAsync(connection, transaction, """
                INSERT INTO scfd.post_links(id,post_source_id,post_id,external_key,url,url_key,origin_key,role,locale,state_since,first_seen_at,last_updated_at,check_capability)
                SELECT @id,@source,@post,@external,@url,@key,@origin,@role,@locale,@now,@now,@now,
                    CASE WHEN cp.key='none' THEN 'none' ELSE 'full' END
                FROM scfd.post_sources s LEFT JOIN scfd.check_policies cp ON cp.id=s.check_policy_id WHERE s.id=@source
                """, cancellationToken, ("id", linkId), ("source", postSourceId),
                ("post", postId.Value), ("external", capture.ExternalKey), ("url", capture.Url),
                ("key", MD5.HashData(Encoding.UTF8.GetBytes(NormalizeUrl(capture.Url)))),
                ("origin", capture.OriginKey), ("role", capture.Role.ToString().ToLowerInvariant()), ("locale", capture.Locale), ("now", now));
            await PostSql.ExecuteAsync(connection, transaction,
                "INSERT INTO scfd.link_schedule(link_id,next_check_at,last_seen_at) VALUES(@id,@next,@now)", cancellationToken,
                ("id", linkId), ("next", capture.CapturedAtUtc.AddHours(6)), ("now", capture.CapturedAtUtc));
            link = new LinkRow(linkId, postId.Value, null, LinkState.Live, null, now);
        }

        if ((link.CapturedAtUtc is { } latest && capture.CapturedAtUtc < latest)
            || (link.State is LinkState.Suspect or LinkState.Gone && capture.CapturedAtUtc <= link.StateSinceUtc))
        {
            var newer = (await ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await transaction.CommitAsync(cancellationToken);

            return Result<CaptureSaveResult>.Ok(new CaptureSaveResult { Post = newer, LinkId = link.Id, CaptureId = null, IsUpdated = false });
        }

        var changed = link.Hash is null || !link.Hash.AsSpan().SequenceEqual(contentHash);
        var restored = link.State is not LinkState.Live and not LinkState.Relisted && capture.CapturedAtUtc > link.StateSinceUtc;
        Guid? captureId = null;
        if (changed)
        {
            captureId = Guid.CreateVersion7(now);
            await PostSql.ExecuteAsync(connection, transaction, """
                INSERT INTO scfd.captures(id,post_source_id,link_id,run_id,captured_at,request_url,final_url,http_status,route,posture,
                    raw_hash,content_hash,body_inline,body_bytes,content_type,retention_class,expires_at,warnings)
                SELECT @id,@source,@link,@run,@at,@request,@final,@status,'static',s.posture::text,
                    @raw,@hash,CASE WHEN r.raw_ttl=interval '0' THEN NULL ELSE @body END,@bytes,@type,s.retention_class,
                    CASE WHEN r.raw_ttl IS NULL THEN NULL ELSE @at+r.raw_ttl END,CAST(@warnings AS jsonb)
                FROM scfd.post_sources s JOIN scfd.retention_policies r ON r.key=s.retention_class WHERE s.id=@source
                """, cancellationToken, ("id", captureId), ("source", postSourceId), ("link", link.Id),
                ("run", runId), ("at", capture.CapturedAtUtc), ("request", capture.RequestUrl), ("final", capture.FinalUrl),
                ("status", capture.HttpStatus is { } status ? (short)status : null), ("raw", SHA256.HashData(capture.Body.Span)),
                ("hash", contentHash), ("body", capture.Body.ToArray()), ("bytes", capture.Body.Length), ("type", capture.ContentType),
                ("warnings", StoreJson.Write(capture.Warnings)));
            await PostSql.ExecuteAsync(connection, transaction, """
                UPDATE scfd.post_links SET latest_capture_id=@capture,latest_captured_at=@at,latest_content_hash=@hash,url=@url,url_key=@urlKey,
                    origin_key=@origin,locale=@locale,last_updated_at=@now WHERE id=@link;
                INSERT INTO scfd.link_readings(link_id,capture_id,captured_at,extractor_version,locale,title,body,fields,tier_map,contacts,updated_at)
                VALUES(@link,@capture,@at,@version,@locale,@title,@text,CAST(@fields AS jsonb),CAST(@tiers AS jsonb),CAST(@contacts AS jsonb),@now)
                ON CONFLICT(link_id) DO UPDATE SET capture_id=EXCLUDED.capture_id,captured_at=EXCLUDED.captured_at,
                    extractor_version=EXCLUDED.extractor_version,locale=EXCLUDED.locale,title=EXCLUDED.title,body=EXCLUDED.body,
                    fields=EXCLUDED.fields,tier_map=EXCLUDED.tier_map,contacts=EXCLUDED.contacts,updated_at=EXCLUDED.updated_at
                """, cancellationToken, ("capture", captureId), ("at", capture.CapturedAtUtc), ("hash", contentHash),
                ("url", capture.Url), ("urlKey", MD5.HashData(Encoding.UTF8.GetBytes(NormalizeUrl(capture.Url)))), ("origin", capture.OriginKey), ("locale", capture.Locale), ("now", now), ("link", link.Id),
                ("version", envelope.Extraction.RulesVersion), ("title", envelope.Title), ("text", envelope.Text),
                ("fields", StoreJson.Write(envelope)), ("tiers", StoreJson.Write(envelope.FieldSources)), ("contacts", StoreJson.Write(envelope.Contacts)));
        }
        if (!changed)
            await RefreshCaptureEvidenceAsync(connection, transaction, link.PostId, link.Id, envelope,
                capture.CapturedAtUtc, now, cancellationToken);

        await PostSql.ExecuteAsync(connection, transaction, """
            UPDATE scfd.link_schedule SET last_seen_at=GREATEST(last_seen_at,@at),
                consecutive_missing=0,fail_count=0,next_check_at=GREATEST(next_check_at,@next),is_due=true WHERE link_id=@id
            """, cancellationToken, ("at", capture.CapturedAtUtc), ("next", capture.CapturedAtUtc.AddHours(6)), ("id", link.Id));
        if (restored)
            await SetLinkStateAsync(connection, transaction, link, LinkState.Relisted, "seen_again", runId, now, cancellationToken);

        if (changed || restored || newLink)
        {
            if (capture.PublishedAtUtc is { } published)
                await PostSql.ExecuteAsync(connection, transaction,
                    "UPDATE scfd.posts SET published_at=@published WHERE id=@id AND published_at IS NULL",
                    cancellationToken, ("published", published.ToUniversalTime()), ("id", link.PostId));
            await ResolveAsync(connection, transaction, link.PostId, now, !isNewPost, cancellationToken);
            if (changed)
                await RefreshDuplicatesAsync(connection, transaction, link.Id, now, cancellationToken);

            var post = (await ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await DeliveryEventWriter.AppendAsync(connection, transaction, post, isNewPost ? DeliveryEventType.PostNew : DeliveryEventType.PostChanged, runId, link.Id, now, postFilters, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<CaptureSaveResult>.Ok(new CaptureSaveResult { Post = post, LinkId = link.Id, CaptureId = captureId, IsUpdated = changed, IsPostCreated = isNewPost });
        }

        var unchanged = (await ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);

        return Result<CaptureSaveResult>.Ok(new CaptureSaveResult { Post = unchanged, LinkId = link.Id, CaptureId = null, IsUpdated = false });
    }

    private DateTimeOffset Now()
    {
        var now = time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % 10));
    }

    private static bool IsWebUrl(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && string.IsNullOrEmpty(uri.UserInfo);
    private static string NormalizeUrl(string value) => new UriBuilder(value) { Fragment = string.Empty }.Uri.AbsoluteUri;
    private static string Kind(PostEnvelope value) => value.Kind?.ToString().ToLowerInvariant() ?? "unknown";
    private static Result<T> Invalid<T>(string message) where T : notnull => Result<T>.Fail(AppErrorFactory.Validation(message));
    private static Result<T> Missing<T>(string message) where T : notnull => Result<T>.Fail(AppErrorFactory.NotFound(message));
    private static Result<T> Conflict<T>(string message) where T : notnull => Result<T>.Fail(AppErrorFactory.Conflict(message));

    private static async Task<LinkRow?> FindLinkAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postSourceId, string externalKey, CancellationToken ct)
    {
        await using var command = PostSql.Command(connection, transaction,
            "SELECT id,post_id,latest_content_hash,state,latest_captured_at,state_since FROM scfd.post_links WHERE post_source_id=@source AND external_key=@key",
            ("source", postSourceId), ("key", externalKey));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct)
            ? new LinkRow(reader.GetGuid(0), reader.GetGuid(1), reader.IsDBNull(2) ? null : reader.GetFieldValue<byte[]>(2), Enum.Parse<LinkState>(reader.GetString(3), true),
                reader.IsDBNull(4) ? null : reader.GetFieldValue<DateTimeOffset>(4), reader.GetFieldValue<DateTimeOffset>(5))
            : null;
    }

    private sealed record LinkRow(Guid Id, Guid PostId, byte[]? Hash, LinkState State, DateTimeOffset? CapturedAtUtc, DateTimeOffset StateSinceUtc);
}
