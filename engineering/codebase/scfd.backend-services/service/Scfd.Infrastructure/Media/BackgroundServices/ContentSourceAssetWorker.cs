using Scfd.Infrastructure.Media.Services;
using Scfd.Domain.Media.Models;
using Scfd.Application.Media.Repositories;
using Scfd.Infrastructure.Media.Policies;
using Scfd.Infrastructure.Media.Settings;
using AngleSharp.Html.Parser;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Infrastructure.Media.BackgroundServices;

/// <summary>Copies eligible source images through the guarded fetcher to Files while the host's worker is on.</summary>
internal sealed partial class ContentSourceAssetWorker(
    IContentSourceAssetRepository repository,
    IContentSourceImagePolicyRepository imagePolicy,
    ContentSourceMediaRules mediaRules,
    EligibleContentSources eligible,
    IPageFetcher fetcher,
    IFileUploadsBroker uploads,
    IUtcClock clock,
    TimeProvider timeProvider,
    ContentSourceAssetWorkerOptions options,
    ILogger<ContentSourceAssetWorker> logger,
    IOptions<ScfdEngineOptions>? engine = null) : BackgroundService
{
    // The icons still to ask for of a favicon whose host named a wait, by asset: its next claim goes on from them.
    private readonly Dictionary<Guid, Uri[]> iconsLeft = [];
    private readonly FailureStreak _passFailures = new(clock);
    private DateTimeOffset scanAt = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // The host composes the worker; null (a test that drives one copy) keeps it on.
        if (engine is { Value.Enabled: false })
        {
            logger.WorkerSwitchedOff(nameof(ContentSourceAssetWorker), WorkerLogExtensions.EngineSettingKey);
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                bool isCopied = await RunPassAsync(stoppingToken);
                if (_passFailures.End() is { } recovery)
                    LogPassRecovered(recovery.FailureCount, recovery.SuppressedCount, (long)recovery.Elapsed.TotalMilliseconds);
                if (!isCopied)
                    await Task.Delay(options.IdleDelay, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                string exceptionType = ExceptionNames.NameOf(error);
                if (_passFailures.ShouldWrite(exceptionType))
                {
                    long delayMs = (long)options.FailureDelay.TotalMilliseconds;
                    LogPassFailed(exceptionType, _passFailures.FailureCount, delayMs);
                }

                await Task.Delay(options.FailureDelay, timeProvider, stoppingToken);
            }
        }
    }

    /// <summary>Queues the missing jobs when a scan is due, then copies one; false when none was claimed.</summary>
    internal async Task<bool> RunPassAsync(CancellationToken ct)
    {
        // One read, so the scan and the claim see one set. An empty set leaves the scan due.
        IReadOnlySet<Guid> loaded = eligible.Ids;
        if (loaded.Count == 0)
            return false;

        if (clock.UtcNow >= scanAt)
        {
            await repository.QueueMissingAsync(await mediaRules.ListAsync(ct), loaded, ct);
            scanAt = clock.UtcNow + options.ScanInterval;
        }
        if (await repository.ClaimAsync(await mediaRules.ListAsync(ct), loaded, ct) is not { } asset)
            return false;

        await CopyAsync(asset, ct);
        return true;
    }

    internal async Task CopyAsync(ContentSourceAsset asset, CancellationToken ct)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["AssetId"] = asset.Id,
            ["ContentSourceId"] = asset.ContentSourceId,
        });
        var rule = asset.IsFavicon || asset.IsInstagram ? null : await mediaRules.FindAsync(asset.ContentSourceId, ct);
        var policy = new ContentSourceAssetDestination(asset.Host, asset.IsInstagram, rule?.Domains);

        if (!Uri.TryCreate(asset.Url, UriKind.Absolute, out Uri? origin) || !policy.IsAllowed(origin))
        {
            await repository.FinishAsync(asset.Id, null, options.RejectedWait, ContentSourceAssetOutcomes.Rejected, null, ct);
            return;
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(options.CopyDeadline);
        // An image served from a declared domain paces that host by the adapter's gap; the source's own host keeps its pacing.
        TimeSpan? imageDelay = rule is not null && !string.Equals(origin.IdnHost, asset.Host, StringComparison.OrdinalIgnoreCase) ? rule.MinDelay : null;
        var result = asset.IsFavicon
            ? await FaviconAsync(asset, origin, policy, deadline.Token)
            : await ReadAsync(asset.ContentSourceId, origin, policy, deadline.Token,
                asset.IsInstagram ? RobotsPolicyType.Ignore : RobotsPolicyType.Obey, imageDelay);
        // The source left the eligible set: nothing is recorded, and the claim's lease makes the job due again.
        if (result is null)
            return;

        var document = result.Document;
        var format = ContentSourceImageFormat.From(document?.ContentType);
        // The first check that fails names the attempt's outcome, in the order the checks run.
        string? refusal = result.OutcomeType != FetchOutcomeType.Ok ? ContentSourceAssetOutcomes.Fetch(result.OutcomeType)
            : document is null ? ContentSourceAssetOutcomes.Empty
            : !policy.IsAllowed(document.FinalUrl) ? ContentSourceAssetOutcomes.RedirectedOffPolicy
            : format is null ? ContentSourceAssetOutcomes.UnsupportedType
            : document.Body.IsEmpty ? ContentSourceAssetOutcomes.Empty
            : document.Body.Length > (asset.IsFavicon ? 512 * 1024 : 5 * 1024 * 1024) ? ContentSourceAssetOutcomes.TooLarge
            : null;

        if (refusal is not null || document is null || format is null)
        {
            var wait = result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Gone or FetchOutcomeType.RobotsDisallowed
                ? options.RefusedWait : result.RetryAfter ?? options.FetchRetryWait;
            await repository.FinishAsync(asset.Id, null, wait, refusal ?? ContentSourceAssetOutcomes.Empty, null, ct);
            return;
        }

        using var bytes = new MemoryStream(document.Body.ToArray(), writable: false);
        var saved = await uploads.UploadAsync(bytes, new UploadSpec
        {
            Name = (asset.IsFavicon ? "favicon" : "post-image") + format.Extension,
            ContentType = format.ContentType,
            Visibility = FileVisibility.Private,
            IdempotencyKey = asset.Id.ToString("D"),
            VariantPresets = asset.IsFavicon ? [] : await imagePolicy.ReadAsync(deadline.Token),
        }, deadline.Token);
        if (saved is Result<FileModel>.Success success)
            await repository.FinishAsync(asset.Id, success.Value.Id.Value, TimeSpan.Zero, ContentSourceAssetOutcomes.Copied, document.Body.Length, ct);
        else if (saved is Result<FileModel>.Failure failure)
        {
            LogAssetDeclined(asset.Id, failure.Error.Type);
            // The claim already set this delay; finishing records why the copy is waiting.
            await repository.FinishAsync(asset.Id, null, options.FilesDeclinedWait, ContentSourceAssetOutcomes.FilesDeclined, null, ct);
        }
    }

    private async Task<FetchResponse?> FaviconAsync(ContentSourceAsset asset, Uri home, ContentSourceAssetDestination policy, CancellationToken ct)
    {
        if (!iconsLeft.Remove(asset.Id, out Uri[]? icons))
        {
            var page = await ReadAsync(asset.ContentSourceId, home, policy, ct);

            if (page?.OutcomeType is not (FetchOutcomeType.Ok or FetchOutcomeType.Gone))
                return page;

            var candidates = new List<Uri>();
            if (page.Document is { } document && document.ContentType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true)
            {
                using var bytes = new MemoryStream(document.Body.ToArray(), writable: false);
                var html = await new HtmlParser().ParseDocumentAsync(bytes, ct);
                foreach (var link in html.QuerySelectorAll("link[rel~='icon'],link[rel='apple-touch-icon']"))
                {
                    if (string.IsNullOrWhiteSpace(link.GetAttribute("href")) || link.GetAttribute("type") == "image/svg+xml"
                        || !Uri.TryCreate(document.FinalUrl, link.GetAttribute("href"), out Uri? icon) || !policy.IsAllowed(icon)
                        || icon.AbsolutePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
                        continue;

                    candidates.Add(icon);
                }
            }
            candidates.Insert(Math.Min(2, candidates.Count), new Uri(home, "/favicon.ico"));
            icons = [.. candidates.Distinct().Take(3)];
        }

        for (int index = 0; index < icons.Length; index++)
        {
            var result = await ReadAsync(asset.ContentSourceId, icons[index], policy, ct);

            // An icon its host was not asked for yet is asked first by the next claim, which then leaves the home page alone:
            // starting over there would take the host's turn again, and on a slow host no icon would ever be reached.
            if (result is { IsDeferred: true })
                iconsLeft[asset.Id] = icons[index..];
            if ((result?.OutcomeType == FetchOutcomeType.Ok && ContentSourceImageFormat.From(result.Document?.ContentType) is not null)
                || result?.OutcomeType is not (FetchOutcomeType.Ok or FetchOutcomeType.Gone))
                return result;
        }

        return new FetchResponse { OutcomeType = FetchOutcomeType.Gone };
    }

    /// <summary>Reads a URL through the guarded fetcher; sends nothing and returns null for an ineligible source.</summary>
    private async Task<FetchResponse?> ReadAsync(Guid contentSourceId, Uri url, ContentSourceAssetDestination policy, CancellationToken ct,
        RobotsPolicyType robotsPolicy = RobotsPolicyType.Obey, TimeSpan? minDelay = null)
    {
        // Asked before every request: the set can be replaced after the claim.
        if (!eligible.Contains(contentSourceId))
            return null;

        return await fetcher.FetchAsync(new FetchRequest
        {
            Uri = url, DestinationPolicy = policy, ShouldCacheResponse = false, RobotsPolicyType = robotsPolicy, MinDelay = minDelay,
        }, ct);
    }

    [LoggerMessage(EventId = 4001, Level = LogLevel.Warning,
        Message = "The source media worker failed a pass ({ExceptionType}), {FailureCount} so far; retrying in {DelayMs}ms")]
    private partial void LogPassFailed(string exceptionType, int failureCount, long delayMs);

    [LoggerMessage(EventId = 4002, Level = LogLevel.Information,
        Message = "The source media worker recovered after {FailureCount} failures, {SuppressedCount} not logged, in {ElapsedMs}ms")]
    private partial void LogPassRecovered(int failureCount, int suppressedCount, long elapsedMs);

    [LoggerMessage(EventId = 4003, Level = LogLevel.Warning, Message = "Files declined source asset {AssetId} ({ErrorType})")]
    private partial void LogAssetDeclined(Guid assetId, AppErrorType errorType);
}

internal sealed record ContentSourceImageFormat(string ContentType, string Extension)
{
    public static ContentSourceImageFormat? From(string? mime) => mime?.ToLowerInvariant() switch
    {
        "image/png" => new("image/png", ".png"),
        "image/jpeg" => new("image/jpeg", ".jpg"),
        "image/webp" => new("image/webp", ".webp"),
        "image/gif" => new("image/gif", ".gif"),
        "image/avif" => new("image/avif", ".avif"),
        "image/x-icon" or "image/vnd.microsoft.icon" => new("image/vnd.microsoft.icon", ".ico"),
        _ => null,
    };
}
