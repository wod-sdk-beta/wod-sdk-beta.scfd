using System.Text;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

/// <summary>Answers fetches from registered pages in memory; an unknown URL is a <c>404</c>.</summary>
/// <remarks>It honours the destination policy and records every request; it applies no robots and no pace.</remarks>
/// <param name="clock">The clock documents are stamped with.</param>
public sealed class FakePageFetcher(IUtcClock clock) : IPageFetcher
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, (int Status, string Body, string ContentType)> _pages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (FetchOutcomeType Outcome, TimeSpan? RetryAfter)> _refusals = new(StringComparer.Ordinal);
    private readonly List<FetchRequest> _requests = [];
    private (FetchOutcomeType Outcome, TimeSpan? RetryAfter)? _everyRead;

    /// <summary>Gets the requests fetched so far, in order.</summary>
    public IReadOnlyList<FetchRequest> Requests
    {
        get
        {
            lock (_gate)
                return [.. _requests];
        }
    }

    /// <summary>Registers a page; it replaces the URL's earlier page or refusal.</summary>
    /// <param name="url">The page's URL.</param>
    /// <param name="body">The page's body, sent as UTF-8.</param>
    /// <param name="contentType">The page's media type.</param>
    /// <param name="statusCode">The HTTP status; 404 and 410 answer <see cref="FetchOutcomeType.Gone"/>.</param>
    /// <returns>The same fake.</returns>
    public FakePageFetcher Page(
        Uri url,
        string body,
        string contentType = "text/html",
        int statusCode = 200)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(body);
        lock (_gate)
        {
            _pages[url.AbsoluteUri] = (statusCode, body, contentType);
            _refusals.Remove(url.AbsoluteUri);
        }

        return this;
    }

    /// <summary>Makes one URL answer a refusal or failure outcome.</summary>
    /// <param name="url">The page's URL.</param>
    /// <param name="outcome">The outcome the page answers.</param>
    /// <param name="retryAfter">The host's wait.</param>
    /// <returns>The same fake.</returns>
    public FakePageFetcher Refuse(
        Uri url,
        FetchOutcomeType outcome,
        TimeSpan? retryAfter = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        lock (_gate)
            _refusals[url.AbsoluteUri] = (outcome, retryAfter);

        return this;
    }

    /// <summary>Makes every later fetch answer one outcome, whatever its URL.</summary>
    /// <param name="outcome">The outcome every fetch answers.</param>
    /// <param name="retryAfter">The host's wait.</param>
    /// <returns>The same fake.</returns>
    public FakePageFetcher AnswerEveryRead(FetchOutcomeType outcome, TimeSpan? retryAfter = null)
    {
        lock (_gate)
            _everyRead = (outcome, retryAfter);

        return this;
    }

    /// <inheritdoc />
    public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            _requests.Add(request);
            if (request.DestinationPolicy is { } policy && !policy.IsAllowed(request.Uri))
                return Task.FromResult(Refusal(request.Uri, FetchOutcomeType.NotApproved, null));
            if (_everyRead is { } every)
                return Task.FromResult(Refusal(request.Uri, every.Outcome, every.RetryAfter));
            if (_refusals.TryGetValue(request.Uri.AbsoluteUri, out var refusal))
                return Task.FromResult(Refusal(request.Uri, refusal.Outcome, refusal.RetryAfter));

            var page = _pages.TryGetValue(request.Uri.AbsoluteUri, out var found) ? found : (Status: 404, Body: string.Empty, ContentType: "text/html");
            var outcome = page.Status is 404 or 410 ? FetchOutcomeType.Gone
                : page.Status is >= 200 and < 300 or 304 ? FetchOutcomeType.Ok : FetchOutcomeType.HttpError;
            var document = Document(request.Uri, page.Status, page.Body, page.ContentType);
            return Task.FromResult(new FetchResponse
            {
                OutcomeType = outcome, Document = document, IsNotModified = page.Status == 304,
                ResourceUsage = new FetchResourceUsage { Requests = 1, Bytes = document.Body.Length },
            });
        }
    }

    private FetchResponse Refusal(
        Uri url,
        FetchOutcomeType outcome,
        TimeSpan? retryAfter)
    {
        return new()
        {
            OutcomeType = outcome, RetryAfter = retryAfter, Message = $"The fake answered {outcome}.",
            Document = outcome == FetchOutcomeType.Gone ? Document(url, 404, string.Empty, "text/html") : null,
            ResourceUsage = new FetchResourceUsage { Requests = 1 },
        };
    }

    private FetchedDocument Document(
        Uri url,
        int status,
        string body,
        string contentType)
    {
        return new()
        {
            RequestUrl = url, FinalUrl = url, StatusCode = status, ContentType = contentType, Charset = "utf-8",
            Body = Encoding.UTF8.GetBytes(body), FetchedAtUtc = clock.UtcNow,
        };
    }
}
