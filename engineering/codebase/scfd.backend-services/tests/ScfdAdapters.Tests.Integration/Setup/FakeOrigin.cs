using System.Text;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace ScfdAdapters.Tests.Integration.Setup;

/// <summary>Serves a source's pages from memory, stamped by the test clock, and records every request.</summary>
/// <param name="clock">The clock each response is stamped with.</param>
internal sealed class FakeOrigin(FakeTimeProvider clock) : IPageFetcher
{
    private readonly Dictionary<string, (FetchOutcomeType Outcome, int Status, string Html)> _pages = new(StringComparer.Ordinal);

    /// <summary>Gets the requested URLs, in order.</summary>
    internal List<string> Requests { get; } = [];

    /// <summary>Serves a page under its absolute URL, in place of what that URL served before.</summary>
    /// <param name="url">The page's absolute URL.</param>
    /// <param name="html">The page.</param>
    internal void Serve(string url, string html)
    {
        _pages[url] = (FetchOutcomeType.Ok, 200, html);
    }

    /// <summary>Answers a URL with a 500 until a page is served under it again.</summary>
    /// <param name="url">The page's absolute URL.</param>
    internal void Fail(string url)
    {
        _pages[url] = (FetchOutcomeType.HttpError, 500, "<h1>Internal server error</h1>");
    }

    /// <summary>Answers a URL as a host that refuses it, or a rule that forbids it, does.</summary>
    /// <param name="url">The page's absolute URL.</param>
    /// <param name="outcome">The refusal.</param>
    internal void Refuse(string url, FetchOutcomeType outcome)
    {
        _pages[url] = (outcome, 403, "<h1>Access denied</h1>");
    }

    /// <inheritdoc />
    public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request.Uri.AbsoluteUri);
        if (!_pages.TryGetValue(request.Uri.AbsoluteUri, out var page))
            throw new InvalidOperationException("Unexpected fixture fetch: " + request.Uri.AbsoluteUri);

        var body = Encoding.UTF8.GetBytes(page.Html);

        return Task.FromResult(new FetchResponse
        {
            OutcomeType = page.Outcome,
            ResourceUsage = new() { Requests = 1, Bytes = body.Length },
            Document = new()
            {
                RequestUrl = request.Uri, FinalUrl = request.Uri, StatusCode = page.Status, ContentType = "text/html", Body = body,
                FetchedAtUtc = clock.GetUtcNow(),
            },
        });
    }
}
