using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Turns guarded HTTP responses into the engine's fetch outcomes.</summary>
internal sealed class PageFetcher(IFetchClientFactory factory, IUtcClock clock) : IPageFetcher
{
    /// <inheritdoc />
    public async Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Uri);

        using var client = factory.CreateClient(request.Cookies);
        using var message = new HttpRequestMessage(HttpMethod.Get, request.Uri);
        message.Options.Set(SourceFetchMetadata.RequestKey, request);

        try
        {
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            message.Options.TryGetValue(SourceFetchMetadata.ResponseKey, out var metadata);
            byte[] body = await response.Content.ReadAsByteArrayAsync(cancellationToken);

            return new FetchResponse
            {
                OutcomeType = metadata?.OutcomeType ?? (response.IsSuccessStatusCode ? FetchOutcomeType.Ok : FetchOutcomeType.HttpError),
                ChallengeType = metadata?.ChallengeType,
                RetryAfter = metadata?.RetryAfter,
                IsDeferred = metadata?.IsDeferred == true,
                Message = metadata?.Message,
                IsNotModified = response.StatusCode == System.Net.HttpStatusCode.NotModified,
                ResourceUsage = FetchResourceUsageCounters.Read(message),
                Document = new FetchedDocument
                {
                    RequestUrl = request.Uri,
                    FinalUrl = response.RequestMessage?.RequestUri ?? request.Uri,
                    StatusCode = (int)response.StatusCode,
                    ContentType = response.Content.Headers.ContentType?.MediaType,
                    Charset = response.Content.Headers.ContentType?.CharSet,
                    Headers = response.Headers.Concat(response.Content.Headers)
                        .SelectMany(header => header.Value.Select(value => new KeyValuePair<string, string>(header.Key, value))).ToArray(),
                    Body = body,
                    IsBodyPrefix = SourceFetchMetadata.IsBodyPrefix(response),
                    FetchedAtUtc = clock.UtcNow
                }
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new FetchResponse { OutcomeType = FetchOutcomeType.FetchTimeout, Message = FetchTexts.DeadlineExpired.ToText(), ResourceUsage = FetchResourceUsageCounters.Read(message) };
        }
        catch (HttpRequestException)
        {
            return new FetchResponse { OutcomeType = FetchOutcomeType.NetworkError, Message = FetchTexts.ConnectionFailed.ToText(), ResourceUsage = FetchResourceUsageCounters.Read(message) };
        }
    }
}
