using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace ScfdAdapters.Tests.Integration.Comparison;

/// <summary>Runs a collection broker's page and ad reads as the engine's enumerate and detail steps.</summary>
/// <remarks>It passes on what the broker returns and makes nothing up, so what a step lacks the broker lacks.</remarks>
/// <param name="adapterKey">The key of the adapter whose steps the broker takes over.</param>
/// <param name="stepKey">The step, <c>enumerate</c> or <c>detail</c>.</param>
/// <param name="broker">The collection broker.</param>
internal sealed class CollectionStepBroker(
    string adapterKey,
    string stepKey,
    ISourceCollectionBroker broker) : IStepBroker
{
    /// <inheritdoc />
    public string AdapterKey => adapterKey;

    /// <inheritdoc />
    public string StepKey => stepKey;

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(
        StepItem item,
        IStepContext context,
        CancellationToken cancellationToken = default)
    {
        var url = new Uri(item.Target);

        return stepKey == "enumerate"
            ? Read(await broker.GetAllAsync(new SourceGetAllRequest { Url = url }, cancellationToken), context, Page)
            : Read(await broker.GetByIdAsync(new SourceGetByIdRequest { Url = url }, cancellationToken), context, Item);
    }

    /// <summary>Takes the page's address out of a cursor, since the engine queues addresses only.</summary>
    /// <param name="cursor">The cursor, a route's number and an address.</param>
    internal static string AddressIn(string cursor)
    {
        return cursor[(cursor.IndexOf('|', StringComparison.Ordinal) + 1)..];
    }

    private static StepResult Read<T>(
        Result<T> read,
        IStepContext context,
        Func<T, IStepContext, StepResult> describe) where T : notnull
    {
        if (read is Result<T>.Success { Value: var value })
            return describe(value, context);

        var error = ((Result<T>.Failure)read).Error;
        var failure = SourceCollectionErrors.Failure(error)
            ?? throw new InvalidOperationException("The broker refused the request: " + error.Message);
        context.Observe(new StepSignal
        {
            OutcomeType = failure.OutcomeType, HttpStatus = failure.Evidence.HttpStatus, ChallengeType = failure.ChallengeType, RetryAfter = failure.RetryAfter,
        });

        return new()
        {
            OutcomeType = failure.OutcomeType, ChallengeType = failure.ChallengeType, RetryAfter = failure.RetryAfter,
            IsDeferred = failure.IsDeferred, Message = failure.Evidence.Message,
        };
    }

    private static StepResult Page(SourceCollectionPage page, IStepContext context)
    {
        context.Observe(new StepSignal { OutcomeType = FetchOutcomeType.Ok, Requests = page.ResourceUsage.Requests, Bytes = page.ResourceUsage.Bytes });

        return new()
        {
            OutcomeType = FetchOutcomeType.Ok, ResourceUsage = page.ResourceUsage,
            Next =
            [
                .. page.Items.Select(ad => new StepTarget
                {
                    StepKey = "detail", Target = ad.Url, Discovery = ad,
                    Payload = ad.ExternalKey is { } key ? JsonSerializer.SerializeToElement(new { externalKey = key }) : null,
                }),
                .. page.Next is { } next ? new[] { new StepTarget { StepKey = "enumerate", Target = AddressIn(next) } } : [],
            ],
        };
    }

    private static StepResult Item(SourceCollectionItem item, IStepContext context)
    {
        var capture = item.Capture;
        context.Observe(new StepSignal
        {
            OutcomeType = FetchOutcomeType.Ok, HttpStatus = capture.HttpStatus, Requests = item.ResourceUsage.Requests, Bytes = item.ResourceUsage.Bytes,
        });

        return new()
        {
            OutcomeType = FetchOutcomeType.Ok, ResourceUsage = item.ResourceUsage, Captures = [capture],
            // The evidence that an ad is there is its capture, as the engine's own broker has it.
            Links =
            [
                new LinkObservation
                {
                    ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.Present, Reason = "seen_again",
                    HttpStatus = capture.HttpStatus, ObservedAtUtc = capture.CapturedAtUtc,
                },
            ],
        };
    }
}
