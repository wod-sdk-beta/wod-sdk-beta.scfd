using System.Text;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Testing;

/// <summary>Answers fetches from registered pages in memory; an unknown URL is a <c>404</c>.</summary>
/// <remarks>It honours the request's destination policy and records every request; it applies no robots and no pace.</remarks>
/// <param name="clock">The clock documents are stamped with; the system clock by default.</param>
public sealed class FakePageFetcher(TimeProvider? clock = null) : IPageFetcher
{
    private readonly TimeProvider clock = clock ?? TimeProvider.System;
    private readonly Lock gate = new();
    private readonly Dictionary<string, (int Status, string Body, string ContentType)> pages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (FetchOutcomeType Outcome, TimeSpan? RetryAfter)> refusals = new(StringComparer.Ordinal);
    private readonly List<FetchRequest> requests = [];
    private (FetchOutcomeType Outcome, TimeSpan? RetryAfter)? everyRead;

    /// <summary>Gets the requests fetched so far, in order.</summary>
    public IReadOnlyList<FetchRequest> Requests
    {
        get
        {
            lock (gate)
                return [.. requests];
        }
    }

    /// <summary>Registers a page; it replaces the URL's earlier page or refusal.</summary>
    /// <param name="url">The page's URL.</param>
    /// <param name="body">The page's body, sent as UTF-8.</param>
    /// <param name="contentType">The page's media type.</param>
    /// <param name="statusCode">The page's HTTP status; <c>404</c> and <c>410</c> answer <see cref="FetchOutcomeType.Gone"/>, another
    /// non-success status <see cref="FetchOutcomeType.HttpError"/>.</param>
    /// <returns>The same fake.</returns>
    public FakePageFetcher Page(Uri url, string body, string contentType = "text/html", int statusCode = 200)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(body);
        lock (gate)
        {
            pages[url.AbsoluteUri] = (statusCode, body, contentType);
            refusals.Remove(url.AbsoluteUri);
        }

        return this;
    }

    /// <summary>Makes one URL answer a refusal or failure outcome.</summary>
    /// <param name="url">The page's URL.</param>
    /// <param name="outcome">The outcome the page answers.</param>
    /// <param name="retryAfter">The host's wait.</param>
    /// <returns>The same fake.</returns>
    public FakePageFetcher Refuse(Uri url, FetchOutcomeType outcome, TimeSpan? retryAfter = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        lock (gate)
            refusals[url.AbsoluteUri] = (outcome, retryAfter);

        return this;
    }

    /// <summary>Makes every later fetch answer one outcome, whatever its URL.</summary>
    /// <param name="outcome">The outcome every fetch answers.</param>
    /// <param name="retryAfter">The host's wait.</param>
    /// <returns>The same fake.</returns>
    public FakePageFetcher AnswerEveryRead(FetchOutcomeType outcome, TimeSpan? retryAfter = null)
    {
        lock (gate)
            everyRead = (outcome, retryAfter);

        return this;
    }

    /// <inheritdoc />
    public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        lock (gate)
        {
            requests.Add(request);
            if (request.DestinationPolicy is { } policy && !policy.IsAllowed(request.Uri))
                return Task.FromResult(Refusal(request.Uri, FetchOutcomeType.NotApproved, null));
            if (everyRead is { } every)
                return Task.FromResult(Refusal(request.Uri, every.Outcome, every.RetryAfter));
            if (refusals.TryGetValue(request.Uri.AbsoluteUri, out var refusal))
                return Task.FromResult(Refusal(request.Uri, refusal.Outcome, refusal.RetryAfter));

            var page = pages.TryGetValue(request.Uri.AbsoluteUri, out var found) ? found : (Status: 404, Body: string.Empty, ContentType: "text/html");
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

    private FetchResponse Refusal(Uri url, FetchOutcomeType outcome, TimeSpan? retryAfter) => new()
    {
        OutcomeType = outcome, RetryAfter = retryAfter, Message = $"The fake answered {outcome}.",
        Document = outcome == FetchOutcomeType.Gone ? Document(url, 404, string.Empty, "text/html") : null,
        ResourceUsage = new FetchResourceUsage { Requests = 1 },
    };

    private FetchedDocument Document(Uri url, int status, string body, string contentType) => new()
    {
        RequestUrl = url, FinalUrl = url, StatusCode = status, ContentType = contentType, Charset = "utf-8",
        Body = Encoding.UTF8.GetBytes(body), FetchedAtUtc = clock.GetUtcNow(),
    };
}
