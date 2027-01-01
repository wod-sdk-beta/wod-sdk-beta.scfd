using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Rendering;

/// <summary>Runs a read through the fetch handler, so the fetch's own politeness policy applies.</summary>
/// <remarks>Nothing in the policy is evaluated twice or copied; <c>robots.txt</c> goes to the real route.</remarks>
internal sealed class FetchHostGate(
    IFetchTransportFactory transports,
    IFetchHostRepository hosts,
    IOptions<SourceFetchOptions> options,
    IChallengeDetector challenges,
    IUtcClock clock,
    TimeProvider timeProvider,
    RouteRobotsCache robotsByRoute) : IFetchHostGate
{
    /// <inheritdoc />
    public async Task<FetchResponse> ReadAsync(
        FetchRequest request,
        Func<Uri, CancellationToken, Task<FetchedDocument>> read,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(read);

        FetchedDocument? answered = null;
        var routes = new ReadRoutes(transports, request.Uri, async (uri, token) => answered = await read(uri, token));
        var fetcher = new PageFetcher(new SourceFetchClientFactory(routes, hosts, options, challenges, clock, timeProvider, robotsByRoute), clock);
        var response = await fetcher.FetchAsync(request with { Cookies = null, ShouldCacheResponse = false, HtmlPrefixPolicy = null }, cancellationToken);

        if (answered is null || response.Document is not { } document)
            return response;
        if (!answered.FinalUrl.IsAbsoluteUri || !string.Equals(answered.FinalUrl.IdnHost.TrimEnd('.'), request.Uri.IdnHost.TrimEnd('.'), StringComparison.OrdinalIgnoreCase))
            return new FetchResponse { OutcomeType = FetchOutcomeType.InvalidRedirect, Message = FetchTexts.LeftHost.ToText(), ResourceUsage = response.ResourceUsage };

        return response with { Document = document with { FinalUrl = answered.FinalUrl } };
    }

    private sealed class ReadRoutes(
        IFetchTransportFactory transports,
        Uri target,
        Func<Uri, CancellationToken, Task<FetchedDocument>> read)
        : IFetchTransportFactory
    {
        /// <inheritdoc />
        public async ValueTask<IFetchTransportLease> AcquireAsync(
            Uri destination,
            CookieContainer? runCookies = null,
            CancellationToken cancellationToken = default)
        {
            var route = await transports.AcquireAsync(destination, null, cancellationToken);
            return new ReadLease(route, new HttpClient(new ReadHandler(route.Client, target, read), disposeHandler: true));
        }
    }

    private sealed class ReadLease(IFetchTransportLease route, HttpClient client) : IFetchTransportLease
    {
        /// <inheritdoc />
        public HttpClient Client { get; } = client;

        /// <inheritdoc />
        public CookieContainer? Cookies => null;

        /// <inheritdoc />
        public bool IsPrivate => route.IsPrivate;

        /// <inheritdoc />
        public string RouteKey => route.RouteKey;

        /// <inheritdoc />
        public bool IsRobotsCachedByRoute => route.IsRobotsCachedByRoute;

        /// <inheritdoc />
        public bool IsAllowed(Uri destination)
        {
            return route.IsAllowed(destination);
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await route.DisposeAsync();
        }
    }

    /// <summary>Answers the gated page with the caller's read; sends a robots request over the real route.</summary>
    private sealed class ReadHandler(
        HttpClient route,
        Uri target,
        Func<Uri, CancellationToken, Task<FetchedDocument>> read) : HttpMessageHandler
    {
        private static readonly HashSet<string> Dropped = new(StringComparer.OrdinalIgnoreCase)
        {
            "Content-Encoding", "Content-Length", "Content-Type", "Transfer-Encoding", "Set-Cookie",
        };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri? uri = request.RequestUri;
            if (request.Options.TryGetValue(SourceFetchMetadata.RobotsKey, out bool isRobots) && isRobots)
            {
                // The outer client marked the handler's message as sent; the real route gets a copy.
                var robots = new HttpRequestMessage(request.Method, uri) { Version = request.Version, VersionPolicy = request.VersionPolicy };
                foreach (var header in request.Headers)
                    robots.Headers.TryAddWithoutValidation(header.Key, header.Value);
                var answer = await route.SendAsync(robots, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                answer.RequestMessage = request;
                return answer;
            }
            if (uri is null || !string.Equals(uri.AbsoluteUri, target.AbsoluteUri, StringComparison.Ordinal))
                throw new FetchTransportUnavailableException("The host gate reads only the page it was given.");

            var document = await read(target, cancellationToken);
            request.Options.Set(SourceFetchMetadata.LandedKey, document.FinalUrl);
            var response = new HttpResponseMessage((HttpStatusCode)document.StatusCode)
            {
                RequestMessage = request, Content = new ByteArrayContent(document.Body.ToArray()),
            };
            if (document.ContentType is { } type && MediaTypeHeaderValue.TryParse(type, out var contentType))
            {
                contentType.CharSet = document.Charset ?? contentType.CharSet;
                response.Content.Headers.ContentType = contentType;
            }
            foreach (var (name, value) in document.Headers.Where(header => !Dropped.Contains(header.Key)))
                if (!response.Headers.TryAddWithoutValidation(name, value))
                    response.Content.Headers.TryAddWithoutValidation(name, value);

            return response;
        }
    }
}
