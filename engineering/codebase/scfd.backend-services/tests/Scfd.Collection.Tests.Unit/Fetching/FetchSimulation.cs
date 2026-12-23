using System.Net;
using System.Text;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Collection.Tests.Unit.Fetching;

/// <summary>Runs real fetches over a virtual clock that moves only while every actor waits.</summary>
internal sealed class FetchSimulation
{
    private int actors;
    private int parked;

    internal FetchSimulation()
    {
        Clock = new SimClock(this);
        Hosts = new SimHosts(this);
        Transport = new SimTransport(this);
    }

    internal SimClock Clock { get; }
    internal SimHosts Hosts { get; }
    internal SimTransport Transport { get; }
    internal SourceFetchOptions Options { get; } = new();

    internal IPageFetcher Fetcher => new PageFetcher(new SourceFetchClientFactory(Transport, Hosts,
        Microsoft.Extensions.Options.Options.Create(Options), new GenericChallengeDetector(Clock), Clock, new RouteRobotsCache()), Clock);

    /// <summary>Starts an actor; the clock waits for it whenever it runs.</summary>
    internal Task Start(Func<Task> actor)
    {
        Interlocked.Increment(ref actors);

        return Task.Run(async () =>
        {
            try { await actor(); }
            finally { Interlocked.Decrement(ref actors); }
        });
    }

    /// <summary>Moves the clock from wait to wait until every actor ended; fails when they wait on nothing.</summary>
    internal void Run()
    {
        while (true)
        {
            if (!SpinWait.SpinUntil(() => Volatile.Read(ref parked) >= Volatile.Read(ref actors), TimeSpan.FromSeconds(20)))
                throw new TimeoutException("An actor neither ended nor waited on the simulation.");
            if (Volatile.Read(ref actors) == 0)
                return;
            if (!Clock.FireNext())
                throw new InvalidOperationException("Every actor waits and no timer is due: the simulation is stuck.");
        }
    }

    internal void Park() => Interlocked.Increment(ref parked);

    internal void Unpark() => Interlocked.Decrement(ref parked);

    /// <summary>Keeps virtual time; a delay parks its actor, a deadline's timer only fires.</summary>
    internal sealed class SimClock(FetchSimulation simulation) : TimeProvider
    {
        private readonly FetchSimulation simulation = simulation;
        private readonly Lock gate = new();
        private readonly List<Timer> timers = [];
        private DateTimeOffset now = new(2026, 10, 27, 10, 0, 0, TimeSpan.Zero);

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override DateTimeOffset GetUtcNow()
        {
            lock (gate)
                return now;
        }

        public override long GetTimestamp() => GetUtcNow().UtcTicks;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            // Task.Delay hands its own task as the state; a cancellation source hands itself.
            var timer = new Timer(this, callback, state, isWait: state is Task);
            timer.Change(dueTime, period);

            return timer;
        }

        /// <summary>Moves to the earliest due timer and fires it; false when none is set.</summary>
        internal bool FireNext()
        {
            Timer? next;

            lock (gate)
            {
                next = timers.MinBy(timer => timer.Due);
                if (next is null)
                    return false;

                timers.Remove(next);
                if (next.Due > now)
                    now = next.Due;
            }

            next.Fire();

            return true;
        }

        private sealed class Timer(SimClock clock, TimerCallback callback, object? state, bool isWait) : ITimer
        {
            private bool isSet;

            internal DateTimeOffset Due { get; private set; }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                lock (clock.gate)
                {
                    Clear();
                    if (dueTime == Timeout.InfiniteTimeSpan)
                        return true;

                    Due = clock.now + dueTime;
                    isSet = true;
                    clock.timers.Add(this);
                    if (isWait)
                        clock.simulation.Park();
                }

                return true;
            }

            internal void Fire()
            {
                lock (clock.gate)
                {
                    if (!isSet)
                        return;

                    isSet = false;
                    if (isWait)
                        clock.simulation.Unpark();
                }

                callback(state);
            }

            public void Dispose()
            {
                lock (clock.gate)
                    Clear();
            }

            public ValueTask DisposeAsync()
            {
                Dispose();

                return ValueTask.CompletedTask;
            }

            private void Clear()
            {
                if (!isSet)
                    return;

                isSet = false;
                clock.timers.Remove(this);
                if (isWait)
                    clock.simulation.Unpark();
            }
        }
    }

    /// <summary>Keeps one lock and one state per host; a wait for the lock parks its actor.</summary>
    internal sealed class SimHosts(FetchSimulation simulation) : IFetchHostRepository
    {
        private readonly Lock gate = new();
        private readonly Dictionary<string, Host> hosts = [];

        internal FetchHostState State(string host)
        {
            lock (gate)
                return Entry(host).State;
        }

        public Task<IFetchHostLease> AcquireAsync(string host, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Host entry;
            var waiter = new TaskCompletionSource<IFetchHostLease>(TaskCreationOptions.RunContinuationsAsynchronously);

            lock (gate)
            {
                entry = Entry(host);
                if (!entry.IsHeld)
                {
                    entry.IsHeld = true;

                    return Task.FromResult<IFetchHostLease>(new Lease(this, entry));
                }

                entry.Waiters.Add(waiter);
                simulation.Park();
            }

            var registration = cancellationToken.Register(() =>
            {
                lock (gate)
                {
                    if (!entry.Waiters.Remove(waiter))
                        return;

                    simulation.Unpark();
                }

                waiter.TrySetCanceled(cancellationToken);
            });
            waiter.Task.ContinueWith(_ => registration.Dispose(), TaskScheduler.Default);

            return waiter.Task;
        }

        private Host Entry(string host)
        {
            if (!hosts.TryGetValue(host, out var entry))
                hosts[host] = entry = new Host();

            return entry;
        }

        private void Release(Host entry)
        {
            TaskCompletionSource<IFetchHostLease>? next = null;

            lock (gate)
            {
                if (entry.Waiters.Count == 0)
                    entry.IsHeld = false;
                else
                {
                    next = entry.Waiters[0];
                    entry.Waiters.RemoveAt(0);
                    simulation.Unpark();
                }
            }

            next?.SetResult(new Lease(this, entry));
        }

        private sealed class Host
        {
            internal FetchHostState State { get; } = new();
            internal bool IsHeld { get; set; }
            internal List<TaskCompletionSource<IFetchHostLease>> Waiters { get; } = [];
        }

        private sealed class Lease(SimHosts hosts, Host host) : IFetchHostLease
        {
            private int disposed;

            public FetchHostState State => host.State;
            public Task SaveAsync(CancellationToken cancellationToken) => Task.CompletedTask;
            public Task<ResponseValidators?> GetValidatorsAsync(string url, CancellationToken cancellationToken) => Task.FromResult<ResponseValidators?>(null);
            public Task SaveValidatorsAsync(string url, ResponseValidators validators, CancellationToken cancellationToken) => Task.CompletedTask;

            public ValueTask DisposeAsync()
            {
                if (Interlocked.Exchange(ref disposed, 1) == 0)
                    hosts.Release(host);

                return ValueTask.CompletedTask;
            }
        }
    }

    /// <summary>Records each request's start in virtual time and answers by its script.</summary>
    internal sealed class SimTransport(FetchSimulation simulation) : HttpMessageHandler, IFetchTransportFactory
    {
        private readonly Lock gate = new();
        private readonly List<(Uri Uri, DateTimeOffset At)> starts = [];

        /// <summary>Gets or sets what a URL answers: its body, how long the reply takes and where it redirects.</summary>
        internal Func<Uri, (string Body, TimeSpan Latency, string? Location)> Reply { get; set; } = _ => ("content", TimeSpan.Zero, null);

        internal IReadOnlyList<(Uri Uri, DateTimeOffset At)> Starts
        {
            get
            {
                lock (gate)
                    return [.. starts];
            }
        }

        public ValueTask<IFetchTransportLease> AcquireAsync(Uri destination, CookieContainer? runCookies = null, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<IFetchTransportLease>(new Route(new HttpClient(this, disposeHandler: false), destination));

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (gate)
                starts.Add((request.RequestUri!, simulation.Clock.GetUtcNow()));

            var (body, latency, location) = Reply(request.RequestUri!);
            if (latency > TimeSpan.Zero)
                await Task.Delay(latency, simulation.Clock, cancellationToken);

            var response = new HttpResponseMessage(location is null ? HttpStatusCode.OK : HttpStatusCode.MovedPermanently)
            {
                Content = new StringContent(body, Encoding.UTF8, request.RequestUri!.AbsolutePath == "/robots.txt" ? "text/plain" : "text/html"),
            };
            if (location is not null)
                response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);

            return response;
        }

        private sealed class Route(HttpClient client, Uri origin) : IFetchTransportLease
        {
            public HttpClient Client => client;
            public CookieContainer? Cookies => null;
            public bool IsPrivate => false;
            public string RouteKey => "simulation";
            public bool IsAllowed(Uri destination) => destination.IdnHost == origin.IdnHost;

            public ValueTask DisposeAsync()
            {
                client.Dispose();

                return ValueTask.CompletedTask;
            }
        }
    }
}
