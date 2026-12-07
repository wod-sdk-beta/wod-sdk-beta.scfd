using System.Text;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Rendering;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection;

/// <summary>Reads one page with a browser render behind the host gate: route check, gate, render, the reader.</summary>
/// <remarks>The render passes robots, the host's pace and pauses first and the refusal backoff after, as a fetch does; the
/// renderer gets no cookies, and a challenge in the rendered page is an outcome, never solved. A renderer failure is
/// <see cref="FetchOutcome.CapabilityUnavailable"/>.</remarks>
/// <param name="gate">The host gate a render passes like a fetch.</param>
/// <param name="renderer">The browser renderer.</param>
/// <param name="clock">The clock the rendered document is stamped with.</param>
public sealed class RenderedPageCollector(IFetchHostGate gate, IBrowserRenderer renderer, TimeProvider clock)
{
    private readonly IFetchHostGate gate = gate ?? throw new ArgumentNullException(nameof(gate));
    private readonly IBrowserRenderer renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
    private readonly TimeProvider clock = clock ?? throw new ArgumentNullException(nameof(clock));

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

        var response = await gate.ReadAsync(new FetchRequest
        {
            Uri = request.Url, RobotsPolicy = request.RobotsPolicy, MinDelay = request.MinDelay, Pace = request.Pace,
            DestinationPolicy = destinations,
        }, RenderAsync, cancellationToken);

        return await PageReading.ReadAsync(response, request, rendered: true, cancellationToken);
    }

    private async Task<FetchedDocument> RenderAsync(Uri url, CancellationToken cancellationToken)
    {
        var result = await renderer.RenderAsync(new RenderRequest { Url = url }, cancellationToken);
        if (result is not Result<RenderResult>.Success rendered)
            throw new FetchTransportUnavailableException(result is Result<RenderResult>.Failure failure
                ? $"The browser renderer failed: {failure.Error.Message}" : "The browser renderer failed.");

        return new FetchedDocument
        {
            RequestUrl = url, FinalUrl = rendered.Value.FinalUrl, StatusCode = rendered.Value.StatusCode,
            ContentType = "text/html", Charset = "utf-8", Body = Encoding.UTF8.GetBytes(rendered.Value.Html),
            FetchedAtUtc = clock.GetUtcNow(),
        };
    }
}
