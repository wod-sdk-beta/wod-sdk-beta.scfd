using System.Net;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Creates isolated direct clients over core's guarded, proxy-free transport.</summary>
internal sealed class SourceFetchClientFactory(
    IFetchTransportFactory transports,
    IFetchHostRepository hosts,
    IOptions<SourceFetchOptions> options,
    IChallengeDetector challenges,
    IUtcClock clock,
    TimeProvider timeProvider,
    RouteRobotsCache robotsByRoute) : IFetchClientFactory
{
    /// <inheritdoc />
    public HttpClient CreateClient(CookieContainer? cookies = null)
    {
        return new(
            new SourceFetchHandler(transports, hosts, options.Value, challenges, clock, timeProvider, cookies, robotsByRoute), disposeHandler: true)
        {
            // The handler applies the deadline.
            Timeout = System.Threading.Timeout.InfiniteTimeSpan
        };
    }
}
