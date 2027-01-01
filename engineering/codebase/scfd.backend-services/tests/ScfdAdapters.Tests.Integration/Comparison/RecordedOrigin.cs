using System.Net;
using System.Net.Http.Headers;
using System.Text;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace ScfdAdapters.Tests.Integration.Comparison;

/// <summary>Answers the real fetch in process with recorded pages, redirects and errors, and lists every request.</summary>
/// <remarks>It opens no connection; a request for a URL it holds no answer for throws.</remarks>
internal sealed class RecordedOrigin : HttpMessageHandler, IFetchTransportFactory
{
    private readonly Dictionary<string, Func<HttpResponseMessage>> _answers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TaskCompletionSource> _held = new(StringComparer.Ordinal);

    /// <summary>Gets the requested URLs, robots and redirect hops included, in order.</summary>
    internal List<string> Requests { get; } = [];

    /// <summary>Reads a recorded page and fills in what its braces name.</summary>
    /// <param name="name">The file of <c>Comparison/Pages</c>, without its extension.</param>
    /// <param name="values">The names in braces, each with its text.</param>
    internal static string Recorded(string name, params (string Name, string Text)[] values)
    {
        return values.Aggregate(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Comparison", "Pages", name + ".html")),
            (page, value) => page.Replace("{" + value.Name + "}", value.Text, StringComparison.Ordinal));
    }

    /// <summary>Serves a page under its absolute URL, in place of what that URL answered before.</summary>
    internal RecordedOrigin Page(string url, string body)
    {
        return Answer(url, HttpStatusCode.OK, body, _ => { });
    }

    /// <summary>Sends a URL on to another one.</summary>
    internal RecordedOrigin Redirect(string url, string location)
    {
        return Answer(url, HttpStatusCode.MovedPermanently, "", response => response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute));
    }

    /// <summary>Answers a URL with an error status.</summary>
    /// <param name="url">The page's absolute URL.</param>
    /// <param name="status">The status.</param>
    /// <param name="retryAfter">The wait the answer names, or null for none.</param>
    internal RecordedOrigin Fail(
        string url,
        HttpStatusCode status,
        TimeSpan? retryAfter)
    {
        return Answer(url, status, "<h1>" + (int)status + "</h1>", response => response.Headers.RetryAfter = retryAfter is { } wait ? new(wait) : null);
    }

    /// <summary>Leaves the next requests of a URL without an answer until their caller gives up.</summary>
    /// <returns>A task that ends when the first such request arrives.</returns>
    internal Task Hold(string url)
    {
        _held[url] = new(TaskCreationOptions.RunContinuationsAsynchronously);

        return _held[url].Task;
    }

    /// <summary>Answers a held URL again.</summary>
    internal void Release(string url)
    {
        _held.Remove(url);
    }

    /// <inheritdoc />
    public ValueTask<IFetchTransportLease> AcquireAsync(
        Uri destination,
        CookieContainer? runCookies = null,
        CancellationToken cancellationToken = default)
    {
        return ValueTask.FromResult<IFetchTransportLease>(new Lease(new HttpClient(this, disposeHandler: false), destination.IdnHost));
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string url = request.RequestUri!.AbsoluteUri;
        Requests.Add(url);
        if (_held.TryGetValue(url, out var arrived))
        {
            arrived.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        var response = _answers.TryGetValue(url, out var answer) ? answer() : throw new InvalidOperationException("Unexpected request: " + url);
        response.RequestMessage = request;

        return response;
    }

    private RecordedOrigin Answer(
        string url,
        HttpStatusCode status,
        string body,
        Action<HttpResponseMessage> describe)
    {
        _answers[url] = () =>
        {
            var response = new HttpResponseMessage(status) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes(body)) };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue(url.EndsWith(".txt", StringComparison.Ordinal) ? "text/plain" : "text/html", "utf-8");
            describe(response);

            return response;
        };

        return this;
    }

    private sealed class Lease(HttpClient client, string host) : IFetchTransportLease
    {
        /// <inheritdoc />
        public HttpClient Client => client;

        /// <inheritdoc />
        public CookieContainer? Cookies => null;

        /// <inheritdoc />
        public bool IsPrivate => false;

        /// <inheritdoc />
        public string RouteKey => "recorded-origin";

        /// <inheritdoc />
        public bool IsAllowed(Uri destination)
        {
            return destination.IdnHost == host;
        }

        /// <inheritdoc />
        public ValueTask DisposeAsync()
        {
            client.Dispose();

            return ValueTask.CompletedTask;
        }
    }
}
