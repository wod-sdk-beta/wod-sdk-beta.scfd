using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Challenges;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Rendering;

/// <summary>Runs a read through the fetch handler itself, so robots, pacing, pauses, detection and backoff are the fetch's own.</summary>
/// <remarks>The gate hands the handler a route whose client answers the page with the caller's read and passes every
/// <c>robots.txt</c> request to the real route; nothing in the policy is evaluated twice or copied.</remarks>
internal sealed class FetchHostGate(
    IFetchTransportFactory transports,
    IFetchHostRepository hosts,
    IOptions<SourceFetchOptions> options,
    IChallengeDetector challenges,
    TimeProvider clock,
    RouteRobotsCache robotsByRoute) : IFetchHostGate
{
    /// <inheritdoc />
    public async Task<FetchResponse> ReadAsync(FetchRequest request, Func<Uri, CancellationToken, Task<FetchedDocument>> read,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(read);

        FetchedDocument? answered = null;
        var routes = new ReadRoutes(transports, request.Uri, async (uri, token) => answered = await read(uri, token));
        var fetcher = new PageFetcher(new SourceFetchClientFactory(routes, hosts, options, challenges, clock, robotsByRoute), clock);
        var response = await fetcher.FetchAsync(request with { Cookies = null, ShouldCacheResponse = false, HtmlPrefixPolicy = null }, cancellationToken);

        if (answered is null || response.Document is not { } document)
            return response;
        if (!answered.FinalUrl.IsAbsoluteUri || !string.Equals(answered.FinalUrl.IdnHost.TrimEnd('.'), request.Uri.IdnHost.TrimEnd('.'), StringComparison.OrdinalIgnoreCase))
            return new FetchResponse { OutcomeType = FetchOutcomeType.InvalidRedirect, Message = "The read left the source host.", ResourceUsage = response.ResourceUsage };

        return response with { Document = document with { FinalUrl = answered.FinalUrl } };
    }

    private sealed class ReadRoutes(IFetchTransportFactory transports, Uri target, Func<Uri, CancellationToken, Task<FetchedDocument>> read)
        : IFetchTransportFactory
    {
        /// <inheritdoc />
        public async ValueTask<IFetchTransportLease> AcquireAsync(Uri destination, CookieContainer? runCookies = null,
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
        public bool IsAllowed(Uri destination) => route.IsAllowed(destination);

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await route.DisposeAsync();
        }
    }

    /// <summary>Answers the gated page with the caller's read; sends <c>robots.txt</c> over the real route.</summary>
    private sealed class ReadHandler(HttpClient route, Uri target, Func<Uri, CancellationToken, Task<FetchedDocument>> read) : HttpMessageHandler
    {
        private static readonly HashSet<string> Dropped = new(StringComparer.OrdinalIgnoreCase)
        {
            "Content-Encoding", "Content-Length", "Content-Type", "Transfer-Encoding", "Set-Cookie",
        };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri? uri = request.RequestUri;
            if (uri is not null && uri.AbsolutePath == "/robots.txt" && target.AbsolutePath != "/robots.txt")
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
