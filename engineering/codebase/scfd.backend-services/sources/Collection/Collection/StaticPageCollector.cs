using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection;

/// <summary>Reads one page with a direct, paced fetch: route check, fetch, availability evidence, the reader, the shell check.</summary>
/// <remarks>It never runs a script and takes no browser; a page that is only a JavaScript shell ends as
/// <see cref="FetchOutcome.RenderRequired"/>.</remarks>
/// <param name="fetcher">The robots-aware, paced fetcher.</param>
public sealed class StaticPageCollector(IPageFetcher fetcher)
{
    private readonly IPageFetcher fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));

    /// <summary>Reads one page.</summary>
    /// <remarks>
    /// - Supply an absolute HTTP or HTTPS page URL without user credentials.
    /// - The first compatible reader parses the response. The URL supplies the default external key.
    /// - Omit the destination policy to use the first registered reader that provides one.
    /// </remarks>
    /// <param name="request">The page and the readers that may parse it.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The reader's result, or the outcome that stopped the read.</returns>
    public async Task<CollectedPage> CollectAsync(PageCollectionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (PageReading.Refuse(request, out var destinations) is { } refused)
            return refused;

        var response = await fetcher.FetchAsync(new FetchRequest
        {
            Uri = request.Url, RobotsPolicy = request.RobotsPolicy, MinDelay = request.MinDelay, Pace = request.Pace,
            DestinationPolicy = destinations,
            HtmlPrefixPolicy = request.IsListing ? request.Readers.OfType<IFetchHtmlPrefixPolicy>().FirstOrDefault() : null,
        }, cancellationToken);

        return await PageReading.ReadAsync(response, request, rendered: false, cancellationToken);
    }
}
