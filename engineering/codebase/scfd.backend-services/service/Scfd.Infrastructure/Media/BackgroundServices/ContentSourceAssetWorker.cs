using Scfd.Infrastructure.Media.Services;
using Scfd.Domain.Media.Models;
using Scfd.Application.Media.Repositories;
using Scfd.Infrastructure.Media.Policies;
using Scfd.Infrastructure.Media.Settings;
using AngleSharp.Html.Parser;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Infrastructure.Media.BackgroundServices;

/// <summary>Copies eligible source images through the guarded fetcher to Files while the host's worker is on.</summary>
internal sealed class ContentSourceAssetWorker(
    IContentSourceAssetRepository repository,
    IContentSourceImagePolicyRepository imagePolicy,
    ContentSourceMediaRules mediaRules,
    IPageFetcher fetcher,
    IFileUploadsBroker uploads,
    TimeProvider clock,
    ContentSourceAssetWorkerOptions options,
    ILogger<ContentSourceAssetWorker> logger,
    IOptions<ScfdEngineOptions>? engine = null) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // The host composes the worker; null (a test that drives one copy) keeps it on.
        if (engine is { Value.Enabled: false })
        {
            logger.LogInformation("The source media worker is off: Scfd:Worker:Enabled is false on this host");
            return;
        }

        DateTimeOffset scanAt = DateTimeOffset.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (clock.GetUtcNow() >= scanAt)
                {
                    await repository.QueueMissingAsync(await mediaRules.ListAsync(stoppingToken), stoppingToken);
                    scanAt = clock.GetUtcNow() + options.ScanInterval;
                }
                if (await repository.ClaimAsync(await mediaRules.ListAsync(stoppingToken), stoppingToken) is { } asset)
                    await CopyAsync(asset, stoppingToken);
                else
                    await Task.Delay(options.IdleDelay, clock, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                logger.LogWarning(error, "The source media worker will retry");
                await Task.Delay(options.FailureDelay, clock, stoppingToken);
            }
        }
    }

    internal async Task CopyAsync(ContentSourceAsset asset, CancellationToken ct)
    {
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
            ? await FaviconAsync(origin, policy, deadline.Token)
            : await ReadAsync(origin, policy, deadline.Token, asset.IsInstagram ? RobotsPolicyType.Ignore : RobotsPolicyType.Obey, imageDelay);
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
            logger.LogWarning("Files declined source asset {AssetId}: {Reason}", asset.Id, failure.Error.Message);
            // The claim already set this delay; finishing records why the copy is waiting.
            await repository.FinishAsync(asset.Id, null, options.FilesDeclinedWait, ContentSourceAssetOutcomes.FilesDeclined, null, ct);
        }
    }

    private async Task<FetchResponse> FaviconAsync(Uri home, ContentSourceAssetDestination policy, CancellationToken ct)
    {
        var page = await ReadAsync(home, policy, ct);

        if (page.OutcomeType is not (FetchOutcomeType.Ok or FetchOutcomeType.Gone))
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
        foreach (Uri candidate in candidates.Distinct().Take(3))
        {
            var result = await ReadAsync(candidate, policy, ct);

            if ((result.OutcomeType == FetchOutcomeType.Ok && ContentSourceImageFormat.From(result.Document?.ContentType) is not null)
                || result.OutcomeType is not (FetchOutcomeType.Ok or FetchOutcomeType.Gone))
                return result;
        }

        return new FetchResponse { OutcomeType = FetchOutcomeType.Gone };
    }

    /// <summary>Reads a URL through the guarded fetcher under <paramref name="robotsPolicy"/>.</summary>
    private Task<FetchResponse> ReadAsync(Uri url, ContentSourceAssetDestination policy, CancellationToken ct,
        RobotsPolicyType robotsPolicy = RobotsPolicyType.Obey, TimeSpan? minDelay = null) =>
        fetcher.FetchAsync(new FetchRequest
        {
            Uri = url, DestinationPolicy = policy, ShouldCacheResponse = false, RobotsPolicyType = robotsPolicy, MinDelay = minDelay,
        }, ct);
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
