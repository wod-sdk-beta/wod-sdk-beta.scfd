using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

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
    public async Task<Result<CaptureSaveResult>> SaveCaptureAsync(Guid contentSourceId, Guid? runId, Capture capture, PostEnvelope envelope, CancellationToken cancellationToken = default)
    {
        if (capture is null || envelope?.Extraction is null || capture.ContentProjection is null)
            return Invalid<CaptureSaveResult>("A capture and an envelope with its extraction stamp are required.");

        (capture, envelope) = (StoredText.Clean(capture), StoredText.Clean(envelope));

        if (string.IsNullOrWhiteSpace(capture.ExternalKey) || !IsWebUrl(capture.Url) || !IsWebUrl(capture.RequestUrl) || !IsWebUrl(capture.FinalUrl) || !Enum.IsDefined(capture.RoleType))
            return Invalid<CaptureSaveResult>("A capture requires a source-local key and absolute HTTP(S) URLs.");
        if (capture.CapturedAtUtc.Offset != TimeSpan.Zero)
            return Invalid<CaptureSaveResult>("CapturedAtUtc must use UTC.");
        if (envelope.Extras?.TryGetValue("listing", out var listing) == true && ListingProjection.HasCombinedOrNumericEnumValue(listing))
            return Invalid<CaptureSaveResult>("A listing field with a fixed set of values takes one name, not a number or a comma-separated list.");

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.LockPostsAsync(transaction, cancellationToken);
        var available = await PostgresPostRepository.ReadSourceAvailabilityAsync(connection, transaction, contentSourceId, cancellationToken);

        if (available is null)
            return Missing<CaptureSaveResult>("Source not found in the container.");
        if (available is false)
            return Result<CaptureSaveResult>.Fail(ContentSourceCatalogConstants.TurnedOff());
        if (runId is { } run && !await PostgresRunRepository.IsRunOfContentSourceAsync(connection, transaction, run, contentSourceId, cancellationToken))
            return Invalid<CaptureSaveResult>("The capture's run must belong to its source and container.");

        var now = Now();
        var contentHash = SHA256.HashData(Encoding.UTF8.GetBytes(capture.ContentProjection));
        var link = await PostgresLinkRepository.FindByExternalKeyAsync(connection, transaction, contentSourceId, capture.ExternalKey, cancellationToken);
        var isNewPost = false;
        var newLink = link is null;
        if (link is null)
        {
            var postId = await FindDuplicateAsync(connection, transaction, capture, envelope, contentHash, cancellationToken);
            if (postId is null)
            {
                postId = Guid.CreateVersion7(now);
                isNewPost = true;
                await PostgresPostRepository.InsertAsync(connection, transaction, postId.Value, Kind(envelope), now, envelope, capture.PublishedAtUtc, cancellationToken);
            }
            var linkId = Guid.CreateVersion7(now);
            await PostgresLinkRepository.InsertAsync(connection, transaction, linkId, contentSourceId, postId.Value, capture, UrlKey(capture), now, cancellationToken);
            await PostgresLinkRepository.InsertScheduleAsync(connection, transaction, linkId, capture.CapturedAtUtc, cancellationToken);
            link = new CapturedLinkModel { Id = linkId, PostId = postId.Value, Status = LinkStatus.Live, StateSinceUtc = now };
        }
        var foundBy = await PostgresLinkPipelineRepository.AddCaptureAsync(connection, transaction, link.Id, contentSourceId, runId, now, cancellationToken);

        if ((link.CapturedAtUtc is { } latest && capture.CapturedAtUtc < latest)
            || (link.Status is LinkStatus.Suspect or LinkStatus.Gone && capture.CapturedAtUtc <= link.StateSinceUtc))
        {
            var newer = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await DeliveryEventWriter.AppendFoundAsync(connection, transaction, newer, foundBy, runId, link.Id, now, postFilters, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<CaptureSaveResult>.Ok(new CaptureSaveResult { Post = newer, LinkId = link.Id, CaptureId = null, IsUpdated = false });
        }

        var changed = link.Hash is null || !link.Hash.AsSpan().SequenceEqual(contentHash);
        var restored = link.Status is not LinkStatus.Live and not LinkStatus.Relisted && capture.CapturedAtUtc > link.StateSinceUtc;
        Guid? captureId = null;
        if (changed)
        {
            captureId = Guid.CreateVersion7(now);
            await PostgresLinkRepository.InsertCaptureAsync(connection, transaction, captureId.Value, contentSourceId, link.Id, runId, capture, contentHash, cancellationToken);
            await PostgresLinkRepository.WriteReadingAsync(connection, transaction, link.Id, captureId.Value, capture, UrlKey(capture), contentHash, envelope, now, cancellationToken);
        }
        if (!changed)
            await PostgresLinkRepository.RefreshEvidenceAsync(connection, transaction, link.PostId, link.Id, envelope,
                capture.CapturedAtUtc, now, cancellationToken);

        await PostgresLinkRepository.TouchScheduleAsync(connection, transaction, link.Id, capture.CapturedAtUtc, cancellationToken);
        if (restored)
            await PostgresLinkRepository.SetStateAsync(connection, transaction, link.Id, link.Status, LinkStatus.Relisted, "seen_again", runId, now, cancellationToken);

        if (changed || restored || newLink)
        {
            if (capture.PublishedAtUtc is { } published)
                await PostgresPostRepository.SetPublishedAtAsync(connection, transaction, link.PostId, published, cancellationToken);
            await ResolveAsync(connection, transaction, link.PostId, now, !isNewPost, cancellationToken);
            if (changed)
                await RefreshDuplicatesAsync(connection, transaction, link.Id, now, cancellationToken);

            var post = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await DeliveryEventWriter.AppendAsync(connection, transaction, post, isNewPost ? DeliveryEventType.PostNew : DeliveryEventType.PostChanged, runId, link.Id, now, postFilters, cancellationToken, foundBy);
            await transaction.CommitAsync(cancellationToken);

            return Result<CaptureSaveResult>.Ok(new CaptureSaveResult { Post = post, LinkId = link.Id, CaptureId = captureId, IsUpdated = changed, IsPostCreated = isNewPost });
        }

        var unchanged = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
        await DeliveryEventWriter.AppendFoundAsync(connection, transaction, unchanged, foundBy, runId, link.Id, now, postFilters, cancellationToken);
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
    private static byte[] UrlKey(Capture capture) => UrlKey(capture.Url);

    /// <summary>Returns the hash a link stores of its address: normalized, without its fragment.</summary>
    internal static byte[] UrlKey(string url) => MD5.HashData(Encoding.UTF8.GetBytes(NormalizeUrl(url)));

    private static string Kind(PostEnvelope value) => value.Type?.ToString().ToLowerInvariant() ?? "unknown";
    private static Result<T> Invalid<T>(string message) where T : notnull => Result<T>.Fail(AppErrorFactory.Validation(message));
    private static Result<T> Missing<T>(string message) where T : notnull => Result<T>.Fail(AppErrorFactory.NotFound(message));
    private static Result<T> Conflict<T>(string message) where T : notnull => Result<T>.Fail(AppErrorFactory.Conflict(message));
}
