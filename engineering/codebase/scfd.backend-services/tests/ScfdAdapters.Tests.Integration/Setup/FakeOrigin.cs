using System.Text;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace ScfdAdapters.Tests.Integration.Setup;

/// <summary>Serves a source's pages from memory, stamped by the test clock, and records every request.</summary>
/// <param name="clock">The clock each response is stamped with.</param>
internal sealed class FakeOrigin(FakeTimeProvider clock) : IPageFetcher
{
    private readonly Dictionary<string, string> pages = new(StringComparer.Ordinal);

    /// <summary>Gets the requested URLs, in order.</summary>
    internal List<string> Requests { get; } = [];

    /// <summary>Serves a page under its absolute URL, in place of what that URL served before.</summary>
    /// <param name="url">The page's absolute URL.</param>
    /// <param name="html">The page.</param>
    internal void Serve(string url, string html) => pages[url] = html;

    /// <inheritdoc />
    public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request.Uri.AbsoluteUri);
        if (!pages.TryGetValue(request.Uri.AbsoluteUri, out var html))
            throw new InvalidOperationException("Unexpected fixture fetch: " + request.Uri.AbsoluteUri);

        var body = Encoding.UTF8.GetBytes(html);

        return Task.FromResult(new FetchResponse
        {
            OutcomeType = FetchOutcomeType.Ok,
            ResourceUsage = new() { Requests = 1, Bytes = body.Length },
            Document = new()
            {
                RequestUrl = request.Uri, FinalUrl = request.Uri, StatusCode = 200, ContentType = "text/html", Body = body,
                FetchedAtUtc = clock.GetUtcNow(),
            },
        });
    }
}
