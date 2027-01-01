using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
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
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Integrates immutable captures and resolved posts over the module's keyed PostgreSQL store.</summary>
internal sealed partial class ModulePostBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IUtcClock clock,
    IEnumerable<IDeliveryPostFilter> filters,
    PostTagsGate tagging,
    PostExtractionGate extraction,
    ImpliedTagResolver implied,
    ListingFieldMaps listingMaps,
    ScfdDbContext db,
    SourceReaders readers,
    IEnumerable<SignedMediaHosts> signedMediaHosts,
    IValidator<SaveCaptureRequest> captureValidator,
    IValidator<LinkObservation> observationValidator,
    IValidator<MergePostsRequest> mergeValidator,
    IValidator<PostListPage> listValidator,
    ILogger<ModulePostBroker> logger) : IPostBroker
{
    private readonly DeliveryPostFilters _postFilters = new(filters, logger, clock);

    /// <inheritdoc />
    public async Task<Result<CaptureSaveResult>> SaveCaptureAsync(
        Guid contentSourceId,
        Guid? runId,
        Capture capture,
        PostEnvelope envelope,
        CancellationToken cancellationToken = default)
    {
        // Refused before the posts lock is waited for.
        if (CaptureProblem(contentSourceId, runId, ref capture, ref envelope) is { } problem)
            return Result<CaptureSaveResult>.Fail(problem);

        // Read before this save holds a connection: under the posts lock it must never wait for a second one.
        var source = await ReadSettingsAsync(contentSourceId, cancellationToken);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.LockPostsAsync(transaction, cancellationToken);

        try
        {
            var saved = await SaveCaptureAsync(connection, transaction, source, contentSourceId, runId, capture, envelope, cancellationToken);

            if (saved is Result<CaptureSaveResult>.Success)
                await transaction.CommitAsync(cancellationToken);

            return saved;
        }
        catch (PostgresException error) when (KeyProblem(error, capture) is not null)
        {
            return Result<CaptureSaveResult>.Fail(KeyProblem(error, capture)!);
        }
    }

    /// <summary>Returns the error of the key its index refused; none when the store failed for another reason.</summary>
    /// <remarks>An index row past a whole page comes without the index's name, so the longer key is named.</remarks>
    internal static AppError? KeyProblem(PostgresException error, Capture capture)
    {
        if (error.SqlState != PostgresErrorCodes.ProgramLimitExceeded)
            return null;

        string? key = error.ConstraintName switch
        {
            "ix_post_links_origin_key" => nameof(Capture.OriginKey),
            "ux_post_links_identity" => nameof(Capture.ExternalKey),
            _ when Bytes(capture.OriginKey) > Math.Max(Bytes(capture.ExternalKey), PostCaptureConstants.IndexedBytes) => nameof(Capture.OriginKey),
            _ when Bytes(capture.ExternalKey) > PostCaptureConstants.IndexedBytes => nameof(Capture.ExternalKey),
            _ => null,
        };

        return key is null ? null : PostErrorTexts.KeyTooLong.ToFieldError($"{nameof(SaveCaptureRequest.Capture)}.{key}", ("MaxBytes", PostCaptureConstants.IndexedBytes));
    }

    private static int Bytes(string? key)
    {
        return Encoding.UTF8.GetByteCount(key ?? string.Empty);
    }

    /// <summary>Reads the settings a capture's save needs, on a connection of its own.</summary>
    internal Task<ContentSourceSettingsEntity?> ReadSettingsAsync(Guid contentSourceId, CancellationToken ct)
    {
        return db.ContentSourceSettings.AsNoTracking()
            .SingleOrDefaultAsync(row => row.ContentSourceId == contentSourceId, ct);
    }

    /// <summary>Saves a capture on a transaction that holds the posts lock; the caller commits it.</summary>
    /// <remarks>A failure wrote nothing. The source's settings are read before, by <see cref="ReadSettingsAsync"/>.</remarks>
    internal async Task<Result<CaptureSaveResult>> SaveCaptureAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        ContentSourceSettingsEntity? source,
        Guid contentSourceId,
        Guid? runId,
        Capture capture,
        PostEnvelope envelope,
        CancellationToken cancellationToken)
    {
        if (CaptureProblem(contentSourceId, runId, ref capture, ref envelope) is { } problem)
            return Result<CaptureSaveResult>.Fail(problem);

        var available = await PostgresPostRepository.ReadSourceAvailabilityAsync(connection, transaction, contentSourceId, cancellationToken);

        if (source is null || available is null)
            return Result<CaptureSaveResult>.Fail(PostErrors.SourceNotFound());
        if (available is false)
            return Result<CaptureSaveResult>.Fail(ContentSourceCatalogConstants.TurnedOff());
        if (runId is { } run && !await PostgresRunRepository.IsRunOfContentSourceAsync(connection, transaction, run, contentSourceId, cancellationToken))
            return Result<CaptureSaveResult>.Fail(PostErrors.CaptureRunForeign());

        var now = clock.UtcNow;
        capture = capture with { CapturedAtUtc = capture.CapturedAtUtc.ToMicroseconds() };
        var contentHash = SHA256.HashData(Encoding.UTF8.GetBytes(capture.ContentProjection));
        var link = await PostgresLinkRepository.ReadByExternalKeyAsync(connection, transaction, contentSourceId, capture.ExternalKey, cancellationToken);
        var isNewPost = false;
        var newLink = link is null;
        if (link is null)
        {
            var postId = await FindDuplicateAsync(connection, transaction, capture, envelope, contentHash, cancellationToken);
            if (postId is null)
            {
                postId = Guid.CreateVersion7(now);
                isNewPost = true;
                await PostgresPostRepository.InsertAsync(connection, transaction, postId.Value, Kind(envelope), now, capture.PublishedAtUtc, cancellationToken);
            }
            var linkId = Guid.CreateVersion7(now);
            await PostgresLinkRepository.InsertAsync(connection, transaction, linkId, contentSourceId, postId.Value, capture, UrlKey(capture),
                StoredLinkChecks.CanCheck(readers, source.ToModel()), now, cancellationToken);
            await PostgresLinkRepository.InsertScheduleAsync(connection, transaction, linkId, capture.CapturedAtUtc, cancellationToken);
            link = new CapturedLinkModel { Id = linkId, PostId = postId.Value, Status = LinkStatus.Live };
        }
        var foundBy = await PostgresLinkPipelineRepository.AddCaptureAsync(connection, transaction, link.Id, newLink, contentSourceId, runId, now, cancellationToken);

        var isMissing = link.Status is LinkStatus.Suspect or LinkStatus.Gone;
        // The page was found missing after this read: its text can still be the newest one, its sighting is not.
        var isOutdated = isMissing && capture.CapturedAtUtc <= link.EvidenceAtUtc;

        if (capture.CapturedAtUtc < link.ReadAtUtc || (isOutdated && capture.CapturedAtUtc == link.ReadAtUtc))
        {
            var newer = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await DeliveryEventWriter.AppendFoundAsync(connection, transaction, newer, foundBy, runId, link.Id, now, _postFilters, cancellationToken);

            return Result<CaptureSaveResult>.Ok(new CaptureSaveResult { Post = newer, LinkId = link.Id, CaptureId = null, IsUpdated = false });
        }

        var changed = link.Hash is null || !link.Hash.AsSpan().SequenceEqual(contentHash);
        var restored = isMissing && !isOutdated;
        Guid? captureId = null;
        if (changed)
        {
            captureId = Guid.CreateVersion7(now);
            await PostgresLinkRepository.InsertCaptureAsync(connection, transaction, captureId.Value, contentSourceId, link.Id, runId, capture, contentHash, cancellationToken);
            await PostgresLinkRepository.WriteReadingAsync(connection, transaction, link.Id, captureId.Value, capture, UrlKey(capture), contentHash, envelope, now, cancellationToken);
        }
        if (!changed)
            await PostgresLinkRepository.RefreshEvidenceAsync(connection, transaction, link.PostId, link.Id, envelope, now, cancellationToken);

        // A new link's schedule started with this reading.
        if (isOutdated)
            await PostgresLinkRepository.RecordReadingAsync(connection, transaction, link.Id, capture.CapturedAtUtc, cancellationToken);
        else if (!newLink)
            await PostgresLinkRepository.TouchScheduleAsync(connection, transaction, link.Id, capture.CapturedAtUtc, cancellationToken);
        if (restored)
            await PostgresLinkRepository.SetStateAsync(connection, transaction, link.Id, link.Status,
                link.Status == LinkStatus.Gone ? LinkStatus.Relisted : LinkStatus.Live, "seen_again", runId, now, cancellationToken);

        if (changed || restored || newLink)
        {
            if (capture.PublishedAtUtc is { } published)
                await PostgresPostRepository.SetPublishedAtAsync(connection, transaction, link.PostId, published, cancellationToken);
            var before = await ResolveAsync(connection, transaction, link.PostId, now, !isNewPost, cancellationToken);
            if (changed)
                await RefreshDuplicatesAsync(connection, transaction, link.Id, now, cancellationToken);

            var post = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await DeliveryEventWriter.AppendAsync(connection, transaction, post, before, isNewPost ? DeliveryEventType.PostNew : DeliveryEventType.PostChanged, runId, link.Id, now, _postFilters, foundBy, cancellationToken);

            return Result<CaptureSaveResult>.Ok(new CaptureSaveResult { Post = post, LinkId = link.Id, CaptureId = captureId, IsUpdated = changed, IsPostCreated = isNewPost });
        }

        var unchanged = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
        await DeliveryEventWriter.AppendFoundAsync(connection, transaction, unchanged, foundBy, runId, link.Id, now, _postFilters, cancellationToken);

        return Result<CaptureSaveResult>.Ok(new CaptureSaveResult { Post = unchanged, LinkId = link.Id, CaptureId = null, IsUpdated = false });
    }

    /// <summary>Cleans a capture and its envelope, then checks them; returns why they are refused, or null.</summary>
    private ValidationError? CaptureProblem(
        Guid contentSourceId,
        Guid? runId,
        ref Capture capture,
        ref PostEnvelope envelope)
    {
        // The rules judge what the store would keep; a missing part is left for them to name.
        if (capture is not null && envelope?.Extraction is not null)
            (capture, envelope) = (capture.WithoutNul(), envelope.WithoutNul());

        return captureValidator.Check(new SaveCaptureRequest { ContentSourceId = contentSourceId, RunId = runId, Capture = capture!, Envelope = envelope! });
    }

    private static string NormalizeUrl(string value)
    {
        return new UriBuilder(value) { Fragment = string.Empty }.Uri.AbsoluteUri;
    }

    private static byte[] UrlKey(Capture capture)
    {
        return UrlKey(capture.Url);
    }

    /// <summary>Returns the hash a link stores of its address: normalized, without its fragment.</summary>
    internal static byte[] UrlKey(string url)
    {
        return MD5.HashData(Encoding.UTF8.GetBytes(NormalizeUrl(url)));
    }

    private static string Kind(PostEnvelope value)
    {
        return value.Type?.ToString().ToLowerInvariant() ?? "unknown";
    }
}
