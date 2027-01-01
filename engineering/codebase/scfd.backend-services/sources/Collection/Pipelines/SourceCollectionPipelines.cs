using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Walks a pipeline's catalog pages through its broker and hands each unseen ad to its handler.</summary>
internal sealed class SourceCollectionPipelines(
    IServiceScopeFactory scopes,
    IOptionsMonitor<SourceCollectionPipelineOptions> options,
    ISourceCollectionCheckpointRepository checkpoints,
    IEnumerable<SourceCollectionPipelineRegistration> registrations,
    TimeProvider clock) : ISourceCollectionPipelines
{
    private readonly Dictionary<string, SourceCollectionPipelineRegistration> _pipelines =
        registrations.ToDictionary(registration => registration.Name, StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _running = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public IReadOnlyCollection<string> Names => _pipelines.Keys;

    /// <inheritdoc />
    public async Task<Result<SourceCollectionPipelineRun>> RunAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!_pipelines.TryGetValue(name, out var registration))
            return Result<SourceCollectionPipelineRun>.Fail(AppErrorFactory.NotFound($"No source collection pipeline is named {name}."));

        SourceCollectionPipelineOptions settings;

        try
        {
            settings = options.Get(name);
        }
        catch (OptionsValidationException error)
        {
            return Result<SourceCollectionPipelineRun>.Fail(AppErrorFactory.Validation(error.Message));
        }

        var gate = _running.GetOrAdd(name, _ => new SemaphoreSlim(1, 1));
        if (!await gate.WaitAsync(0, cancellationToken))
            return Result<SourceCollectionPipelineRun>.Fail(AppErrorFactory.Conflict($"The pipeline {name} is already running."));

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var broker = scope.ServiceProvider.GetKeyedService<ISourceCollectionBroker>(settings.Source);
            if (broker is null)
                return Result<SourceCollectionPipelineRun>.Fail(AppErrorFactory.NotFound($"No source collection broker is registered under {settings.Source}."));

            var handler = (ISourceCollectionHandler)scope.ServiceProvider.GetRequiredService(registration.Handler);
            return await WalkAsync(name, settings, broker, handler, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<Result<SourceCollectionPipelineRun>> WalkAsync(
        string name,
        SourceCollectionPipelineOptions settings,
        ISourceCollectionBroker broker,
        ISourceCollectionHandler handler,
        CancellationToken cancellationToken)
    {
        var request = settings.Request! with { Cursor = null };
        int pages = 0, items = 0, handled = 0, skipped = 0, failed = 0;
        bool isComplete = false;
        var resourceUsage = new FetchResourceUsage();

        while (pages < settings.MaxPages)
        {
            var read = await ReadAsync(() => broker.GetAllAsync(request, cancellationToken), cancellationToken);
            if (read is Result<SourceCollectionPage>.Failure failure)
                return Result<SourceCollectionPipelineRun>.Fail(failure.Error);

            var page = ((Result<SourceCollectionPage>.Success)read).Value;
            pages++;
            resourceUsage = Add(resourceUsage, page.ResourceUsage);
            foreach (var summary in page.Items)
            {
                items++;
                var checkpoint = new SourceCollectionCheckpoint(name, summary.ExternalKey ?? summary.Url, SummaryHash(summary));
                if (await checkpoints.HasAsync(checkpoint, cancellationToken))
                {
                    skipped++;
                    continue;
                }

                SourceCollectionItem? detail = null;
                if (settings.Details)
                {
                    if (!Uri.TryCreate(summary.Url, UriKind.Absolute, out var url) || await ReadAsync(() => broker.GetByIdAsync(
                            new SourceGetByIdRequest { Url = url }, cancellationToken), cancellationToken) is not Result<SourceCollectionItem>.Success found)
                    {
                        failed++;
                        continue;
                    }

                    detail = found.Value;
                    resourceUsage = Add(resourceUsage, detail.ResourceUsage);
                }

                await handler.HandleAsync(new SourceCollectionPipelineItem(name, broker.SourceKey, summary, detail), cancellationToken);
                await checkpoints.SaveAsync(checkpoint, cancellationToken);
                handled++;
            }

            if (page.Next is null)
            {
                isComplete = true;
                break;
            }
            request = request with { Cursor = page.Next };
        }

        return Result<SourceCollectionPipelineRun>.Ok(new SourceCollectionPipelineRun(name, pages, items, handled, skipped, failed, isComplete, resourceUsage));
    }

    /// <summary>Reads a page, asking again after each wait the fetch names for a page it did not ask for.</summary>
    private async Task<Result<T>> ReadAsync<T>(Func<Task<Result<T>>> read, CancellationToken cancellationToken) where T : notnull
    {
        while (true)
        {
            var result = await read();

            if (result is not Result<T>.Failure failure
                || SourceCollectionErrors.Failure(failure.Error) is not { IsDeferred: true, RetryAfter: { } wait })
                return result;

            await Task.Delay(wait, clock, cancellationToken);
        }
    }

    /// <summary>Hashes what the catalog shows of an ad, so a changed price or title reads the ad again.</summary>
    internal static string SummaryHash(DiscoveredUrl summary)
    {
        var text = string.Join('\n', summary.Url, summary.Title ?? string.Empty,
            summary.PublishedAtUtc?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty,
            summary.LastModifiedUtc?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty,
            summary.NativeFields?.GetRawText() ?? string.Empty);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    private static FetchResourceUsage Add(FetchResourceUsage left, FetchResourceUsage right)
    {
        return new()
        {
            Requests = left.Requests + right.Requests, Bytes = left.Bytes + right.Bytes, EstimatedUsd = left.EstimatedUsd + right.EstimatedUsd,
        };
    }
}
