using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Rendering;

/// <summary>Passes a page read that is not a direct fetch, such as a render, through a fetch's host gate.</summary>
/// <remarks>The read gets no cookies, must stay on the requested host, and never solves a challenge.</remarks>
public interface IFetchHostGate
{
    /// <summary>Reads one page through the host's gate.</summary>
    /// <param name="request">The page and its policy; cookies, caching and prefix policy are ignored.</param>
    /// <param name="read">The read, called at most once, and only when the gate lets the page through.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The read's document or the outcome that stopped it, as a direct fetch reports it.</returns>
    Task<FetchResponse> ReadAsync(
        FetchRequest request,
        Func<Uri, CancellationToken, Task<FetchedDocument>> read,
        CancellationToken cancellationToken = default);
}
