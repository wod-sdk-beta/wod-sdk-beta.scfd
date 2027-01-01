using System.Net;
using System.Text;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace Scfd.Collection.Tests.Unit.Fetching;

/// <summary>Runs real policy handlers over scripted responses and an in-memory durable-store substitute.</summary>
internal sealed class FetchTestHost
{
    internal readonly TestClock Clock = new();
    internal readonly MemoryHosts Hosts = new();
    internal readonly ScriptedTransport Transport = new();
    internal readonly RouteRobotsCache RouteRobots = new();
    internal IFetchTransportFactory? TransportFactory { get; set; }
    internal bool CanStopBodyEarly { get; set; }
    internal IChallengeDetector? Challenges { get; set; }
    internal SourceFetchOptions Options { get; } = new() { MinimumDelay = TimeSpan.Zero };
    internal IPageFetcher Fetcher => new PageFetcher(new SourceFetchClientFactory(
        TransportFactory ?? new TestTransportFactory(Transport, CanStopBodyEarly), Hosts, Microsoft.Extensions.Options.Options.Create(Options),
        Challenges ?? new GenericChallengeDetector(new UtcClock(Clock)), new UtcClock(Clock), Clock, RouteRobots), new UtcClock(Clock));

    internal static HttpResponseMessage Response(
        HttpStatusCode status = HttpStatusCode.OK,
        string body = "content",
        string type = "text/html")
    {
        return new(status) { Content = new StringContent(body, Encoding.UTF8, type) };
    }

    /// <summary>Builds a reply whose wire body is encoded, with its <c>Content-Encoding</c> header.</summary>
    internal static HttpResponseMessage Encoded(byte[] wire, params string[] encodings)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(wire) };
        response.Content.Headers.ContentType = new("text/html") { CharSet = "utf-8" };
        foreach (string encoding in encodings)
            response.Content.Headers.ContentEncoding.Add(encoding);

        return response;
    }

    private sealed class TestTransportFactory(HttpMessageHandler handler, bool canStopBodyEarly) : IFetchTransportFactory
    {
        public ValueTask<IFetchTransportLease> AcquireAsync(
            Uri destination,
            CookieContainer? runCookies = null,
            CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult<IFetchTransportLease>(new Lease(new HttpClient(handler, disposeHandler: false), destination, runCookies, canStopBodyEarly));
        }

        private sealed class Lease(
            HttpClient client,
            Uri origin,
            CookieContainer? cookies,
            bool canStopBodyEarly) : IFetchTransportLease
        {
            public HttpClient Client => client;
            public CookieContainer? Cookies => cookies;
            public bool IsPrivate => Cookies is not null;
            public string RouteKey => "test";
            public bool CanStopBodyEarly => canStopBodyEarly;

            public bool IsAllowed(Uri destination)
            {
                return destination.IdnHost == origin.IdnHost;
            }

            public ValueTask DisposeAsync()
            {
                Client.Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    internal sealed class TestClock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = new(2026, 10, 27, 10, 0, 0, TimeSpan.Zero);

        /// <summary>Gets or sets whether a wait ends at once with the clock moved on by it.</summary>
        internal bool IsSkippingWaits { get; set; }

        /// <summary>Gets or sets what happens during a skipped wait, before the waiting caller goes on.</summary>
        internal Action? OnWait { get; set; }

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }

        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period)
        {
            // Task.Delay hands its own task as the state; a deadline's timer is no wait and keeps real time.
            if (!IsSkippingWaits || dueTime <= TimeSpan.Zero || state is not Task)
                return base.CreateTimer(callback, state, dueTime, period);

            Now += dueTime;
            OnWait?.Invoke();

            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }

    internal sealed class ScriptedTransport : HttpMessageHandler
    {
        internal Queue<HttpResponseMessage> Responses { get; } = [];
        internal List<(Uri Uri, Dictionary<string, string> Headers)> Requests { get; } = [];
        internal Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? SendOverride { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!, request.Headers.ToDictionary(header => header.Key, header => string.Join(", ", header.Value), StringComparer.OrdinalIgnoreCase)));
            return SendOverride?.Invoke(request, cancellationToken) ?? Task.FromResult(Responses.Dequeue());
        }
    }

    /// <summary>Keeps one host as the store does: a lease reads a copy, and only a save changes what is kept.</summary>
    internal sealed class MemoryHosts : IFetchHostRepository
    {
        internal FetchHostState State { get; } = new() { AdaptiveDelayMilliseconds = 0, MinimumDelayMilliseconds = 0 };
        internal int Acquisitions { get; private set; }
        internal int Disposals { get; private set; }

        /// <summary>Gets or sets what happens once the host's lock is taken.</summary>
        internal Action? OnAcquired { get; set; }

        /// <summary>Gets or sets what a save does before it keeps the state; it may throw.</summary>
        internal Action? OnSaving { get; set; }

        private readonly Dictionary<string, ResponseValidators> _validators = [];
        private readonly SemaphoreSlim _gate = new(1, 1);

        public async Task<IFetchHostLease> AcquireAsync(string host, CancellationToken cancellationToken)
        {
            await _gate.WaitAsync(cancellationToken);
            Acquisitions++;
            OnAcquired?.Invoke();

            return new Lease(this);
        }

        private sealed class Lease(MemoryHosts host) : IFetchHostLease
        {
            public FetchHostState State { get; } = host.State.CopyTo(new());
            public Task SaveAsync(CancellationToken cancellationToken)
            {
                host.OnSaving?.Invoke();
                State.CopyTo(host.State);
                return Task.CompletedTask;
            }

            public Task<ResponseValidators?> GetValidatorsAsync(string url, CancellationToken cancellationToken)
            {
                return Task.FromResult(host._validators.GetValueOrDefault(url));
            }

            public Task SaveValidatorsAsync(
                string url,
                ResponseValidators validators,
                CancellationToken cancellationToken)
            {
                host._validators[url] = validators;
                return Task.CompletedTask;
            }
            public ValueTask DisposeAsync()
            {
                host.Disposals++;
                host._gate.Release();
                return ValueTask.CompletedTask;
            }
        }
    }
}
