using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Rendering;

/// <summary>Passes a page read that is not a direct fetch, such as a browser render, through the same host gate as a fetch.</summary>
/// <remarks>Before the read: operator permission, a running pause, <c>robots.txt</c>, the host's pace and its
/// <c>Crawl-delay</c>. After it: challenge detection, the size limit and the refusal backoff that pauses the host. The read
/// gets no cookies and must stay on the requested host; a challenge is an outcome, never solved.</remarks>
public interface IFetchHostGate
{
    /// <summary>Reads one page through the host's gate.</summary>
    /// <param name="request">The page and its politeness policy; its cookies, response cache and prefix policy are ignored.</param>
    /// <param name="read">The read itself, called at most once and only when the gate lets the page through; it throws
    /// <see cref="FetchTransportUnavailableException"/> when its capability is unavailable.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The read's document or the outcome that stopped it, as a direct fetch reports it.</returns>
    Task<FetchResponse> ReadAsync(FetchRequest request, Func<Uri, CancellationToken, Task<FetchedDocument>> read,
        CancellationToken cancellationToken = default);
}
