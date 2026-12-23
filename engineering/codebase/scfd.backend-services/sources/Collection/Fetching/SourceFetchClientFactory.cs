using System.Net;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Creates isolated direct clients over core's guarded, proxy-free transport.</summary>
internal sealed class SourceFetchClientFactory(
    IFetchTransportFactory transports,
    IFetchHostRepository hosts,
    IOptions<SourceFetchOptions> options,
    IChallengeDetector challenges,
    TimeProvider clock,
    RouteRobotsCache robotsByRoute) : IFetchClientFactory
{
    /// <inheritdoc />
    public HttpClient CreateClient(CookieContainer? cookies = null) => new(
        new SourceFetchHandler(transports, hosts, options.Value, challenges, clock, cookies, robotsByRoute), disposeHandler: true)
    {
        // The handler applies the deadline.
        Timeout = System.Threading.Timeout.InfiniteTimeSpan
    };
}
