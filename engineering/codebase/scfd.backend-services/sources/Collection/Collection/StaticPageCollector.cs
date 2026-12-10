namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Reads one page with a direct, paced fetch, then the reader and the shell check.</summary>
/// <remarks>Never runs a script; a JavaScript-only shell ends as <c>RenderRequired</c>.</remarks>
/// <param name="fetcher">The robots-aware, paced fetcher.</param>
public sealed class StaticPageCollector(IPageFetcher fetcher)
{
    private readonly IPageFetcher fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));

    /// <summary>Reads one page.</summary>
    /// <remarks>Supply an absolute HTTP or HTTPS page URL without user credentials.</remarks>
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
            Uri = request.Url, RobotsPolicyType = request.RobotsPolicyType, MinDelay = request.MinDelay, Pace = request.Pace,
            DestinationPolicy = destinations,
            HtmlPrefixPolicy = request.IsListing ? request.Readers.OfType<IFetchHtmlPrefixPolicy>().FirstOrDefault() : null,
        }, cancellationToken);

        return await PageReading.ReadAsync(response, request, rendered: false, cancellationToken);
    }
}
