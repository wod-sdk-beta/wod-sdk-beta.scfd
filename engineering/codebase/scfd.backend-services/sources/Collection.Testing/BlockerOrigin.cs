using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

/// <summary>Answers a fetch in process as the sites under test do, any sample blocker included.</summary>
/// <remarks>It opens no connection; an unknown URL, <c>robots.txt</c> included, is a <c>404</c>.</remarks>
public sealed class BlockerOrigin : HttpMessageHandler, IFetchTransportFactory
{
    private readonly ConcurrentDictionary<string, Func<HttpResponseMessage>> _answers = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _unroutable = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<Uri> _requests = new();

    /// <summary>Gets the URLs requested so far, in order.</summary>
    public IReadOnlyList<Uri> Requests => [.. _requests];

    /// <summary>Answers a URL with a page; it replaces the URL's earlier page or blocker.</summary>
    /// <param name="url">The page's URL.</param>
    /// <param name="body">The page's body, sent as UTF-8.</param>
    /// <param name="contentType">The page's media type.</param>
    /// <returns>The same origin.</returns>
    public BlockerOrigin Page(
        Uri url,
        string body,
        string contentType)
    {
        ArgumentNullException.ThrowIfNull(url);
        _unroutable.TryRemove(url.AbsoluteUri, out _);
        _answers[url.AbsoluteUri] = () => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, contentType) };

        return this;
    }

    /// <summary>Raises a sample blocker on a page; a redirect's target gives the next sample answer.</summary>
    /// <param name="url">The page's URL.</param>
    /// <param name="blocker">The sample case.</param>
    /// <returns>The same origin.</returns>
    public BlockerOrigin Raise(Uri url, BlockerCase blocker)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(blocker);

        if (blocker.IsRouteUnavailable)
            _unroutable[url.AbsoluteUri] = true;
        Uri? asked = blocker.Path is null ? url : new Uri(url, blocker.Path);
        if (blocker.NetworkError is { } failure)
            _answers[asked.AbsoluteUri] = () => throw new HttpRequestException(failure);

        foreach (string answer in blocker.Answers)
        {
            if (asked is null)
                throw new ArgumentException("Only a redirect is followed by another answer.", nameof(blocker));

            _answers[asked.AbsoluteUri] = () => Parse(answer);
            using var parsed = Parse(answer);
            asked = parsed.Headers.Location is { } next ? new Uri(asked, next) : null;
        }

        return this;
    }

    /// <inheritdoc />
    public ValueTask<IFetchTransportLease> AcquireAsync(
        Uri destination,
        CookieContainer? runCookies = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);

        return _unroutable.ContainsKey(destination.AbsoluteUri)
            ? throw new FetchTransportUnavailableException("The configured route is down.")
            : ValueTask.FromResult<IFetchTransportLease>(new Lease(new HttpClient(this, disposeHandler: false), destination, runCookies));
    }

    /// <inheritdoc />
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        _requests.Enqueue(request.RequestUri!);

        return Task.FromResult(_answers.TryGetValue(request.RequestUri!.AbsoluteUri, out var answer)
            ? answer() : new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new ByteArrayContent([]) });
    }

    /// <summary>Reads a raw HTTP answer: the status line, the headers, an empty line and the body.</summary>
    private static HttpResponseMessage Parse(string answer)
    {
        int end = answer.IndexOf("\n\n", StringComparison.Ordinal);
        string[] head = (end < 0 ? answer : answer[..end]).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var response = new HttpResponseMessage((HttpStatusCode)int.Parse(head[0].Split(' ')[1], CultureInfo.InvariantCulture))
        {
            Content = new ByteArrayContent(end < 0 ? [] : Encoding.UTF8.GetBytes(answer[(end + 2)..])),
        };
        foreach (string[] header in head.Skip(1).Select(line => line.Split(": ", 2)))
            if (!response.Headers.TryAddWithoutValidation(header[0], header[1]))
                response.Content.Headers.TryAddWithoutValidation(header[0], header[1]);

        return response;
    }

    private sealed class Lease(
        HttpClient client,
        Uri origin,
        CookieContainer? cookies) : IFetchTransportLease
    {
        /// <inheritdoc />
        public HttpClient Client => client;

        /// <inheritdoc />
        public CookieContainer? Cookies => cookies;

        /// <inheritdoc />
        public bool IsPrivate => cookies is not null;

        /// <inheritdoc />
        public string RouteKey => "blocker-origin";

        /// <inheritdoc />
        public bool IsAllowed(Uri destination)
        {
            return destination.IdnHost == origin.IdnHost;
        }

        /// <inheritdoc />
        public ValueTask DisposeAsync()
        {
            client.Dispose();

            return ValueTask.CompletedTask;
        }
    }
}
