using System.Net;
using System.Text;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Collection.Tests.Unit.Fetching;

/// <summary>Runs real fetches over a virtual clock that moves only while every actor waits.</summary>
internal sealed class FetchSimulation
{
    private int _actors;
    private int _parked;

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
        Microsoft.Extensions.Options.Options.Create(Options), new GenericChallengeDetector(new UtcClock(Clock)), new UtcClock(Clock), Clock, new RouteRobotsCache()), new UtcClock(Clock));

    /// <summary>Starts an actor; the clock waits for it whenever it runs.</summary>
    internal Task Start(Func<Task> actor)
    {
        Interlocked.Increment(ref _actors);

        return Task.Run(async () =>
        {
            try { await actor(); }
            finally { Interlocked.Decrement(ref _actors); }
        });
    }

    /// <summary>Moves the clock from wait to wait until every actor ended; fails when they wait on nothing.</summary>
    internal void Run()
    {
        while (true)
        {
            if (!SpinWait.SpinUntil(() => Volatile.Read(ref _parked) >= Volatile.Read(ref _actors), TimeSpan.FromSeconds(20)))
                throw new TimeoutException("An actor neither ended nor waited on the simulation.");
            if (Volatile.Read(ref _actors) == 0)
                return;
            if (!Clock.FireNext())
                throw new InvalidOperationException("Every actor waits and no timer is due: the simulation is stuck.");
        }
    }

    /// <summary>Waits in virtual time, or until the token ends it.</summary>
    /// <remarks>A <c>Task.Delay</c> parks before it hears its token, so the clock could pass the deadline first.</remarks>
    private async Task WaitAsync(TimeSpan wait, CancellationToken cancellationToken)
    {
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int isEnded = 0;
        void End(Action end)
        {
            if (Interlocked.Exchange(ref isEnded, 1) != 0)
                return;

            Unpark();
            end();
        }

        await using var timer = Clock.CreateTimer(_ => End(ended.SetResult), null, wait, Timeout.InfiniteTimeSpan);
        await using var registration = cancellationToken.Register(() => End(() => ended.SetCanceled(cancellationToken)));
        Park();
        await ended.Task;
    }

    internal void Park()
    {
        Interlocked.Increment(ref _parked);
    }

    internal void Unpark()
    {
        Interlocked.Decrement(ref _parked);
    }

    /// <summary>Keeps virtual time; a delay parks its actor, a deadline's timer only fires.</summary>
    internal sealed class SimClock(FetchSimulation simulation) : TimeProvider
    {
        private readonly FetchSimulation _simulation = simulation;
        private readonly Lock _gate = new();
        private readonly List<Timer> _timers = [];
        private DateTimeOffset _now = new(2026, 10, 27, 10, 0, 0, TimeSpan.Zero);

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override DateTimeOffset GetUtcNow()
        {
            lock (_gate)
                return _now;
        }

        public override long GetTimestamp()
        {
            return GetUtcNow().UtcTicks;
        }

        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period)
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

            lock (_gate)
            {
                next = _timers.MinBy(timer => timer.Due);
                if (next is null)
                    return false;

                _timers.Remove(next);
                if (next.Due > _now)
                    _now = next.Due;
            }

            next.Fire();

            return true;
        }

        private sealed class Timer(
            SimClock clock,
            TimerCallback callback,
            object? state,
            bool isWait) : ITimer
        {
            private bool _isSet;

            internal DateTimeOffset Due { get; private set; }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                lock (clock._gate)
                {
                    Clear();
                    if (dueTime == Timeout.InfiniteTimeSpan)
                        return true;

                    Due = clock._now + dueTime;
                    _isSet = true;
                    clock._timers.Add(this);
                    if (isWait)
                        clock._simulation.Park();
                }

                return true;
            }

            internal void Fire()
            {
                lock (clock._gate)
                {
                    if (!_isSet)
                        return;

                    _isSet = false;
                    if (isWait)
                        clock._simulation.Unpark();
                }

                callback(state);
            }

            public void Dispose()
            {
                lock (clock._gate)
                    Clear();
            }

            public ValueTask DisposeAsync()
            {
                Dispose();

                return ValueTask.CompletedTask;
            }

            private void Clear()
            {
                if (!_isSet)
                    return;

                _isSet = false;
                clock._timers.Remove(this);
                if (isWait)
                    clock._simulation.Unpark();
            }
        }
    }

    /// <summary>Keeps one lock and one state per host as the store does; a wait for the lock parks its actor.</summary>
    /// <remarks>Only the caller's token ends a wait, however long; a lease reads a copy that only a save keeps.</remarks>
    internal sealed class SimHosts(FetchSimulation simulation) : IFetchHostRepository
    {
        private readonly Lock _gate = new();
        private readonly Dictionary<string, Host> _hosts = [];

        internal FetchHostState State(string host)
        {
            lock (_gate)
                return Entry(host).State;
        }

        /// <summary>Tells whether the host was paused before this moment; a pause saved just now may cross a send.</summary>
        internal bool WasPaused(string host)
        {
            var now = simulation.Clock.GetUtcNow();

            lock (_gate)
                return Entry(host) is { PausedSince: { } since } entry && since < now && now < entry.State.PausedUntil;
        }

        public Task<IFetchHostLease> AcquireAsync(string host, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Host entry;
            var waiter = new TaskCompletionSource<IFetchHostLease>(TaskCreationOptions.RunContinuationsAsynchronously);

            lock (_gate)
            {
                entry = Entry(host);
                if (!entry.IsHeld)
                {
                    entry.IsHeld = true;

                    return Task.FromResult<IFetchHostLease>(new Lease(this, entry));
                }

                entry.Waiters.Add(waiter);
            }

            var registration = cancellationToken.Register(() =>
            {
                lock (_gate)
                {
                    if (!entry.Waiters.Remove(waiter))
                        return;

                    simulation.Unpark();
                }

                waiter.TrySetCanceled(cancellationToken);
            });
            // Parked last: the clock moves on at once, and a deadline it passes must find the registration.
            simulation.Park();
            waiter.Task.ContinueWith(_ => registration.Dispose(), TaskScheduler.Default);

            return waiter.Task;
        }

        private Host Entry(string host)
        {
            if (!_hosts.TryGetValue(host, out var entry))
                _hosts[host] = entry = new Host();

            return entry;
        }

        private void Save(Host entry, FetchHostState state)
        {
            lock (_gate)
            {
                if (state.PausedUntil != entry.State.PausedUntil)
                    entry.PausedSince = simulation.Clock.GetUtcNow();
                state.CopyTo(entry.State);
            }
        }

        private void Release(Host entry)
        {
            TaskCompletionSource<IFetchHostLease>? next = null;

            lock (_gate)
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
            internal DateTimeOffset? PausedSince { get; set; }
            internal bool IsHeld { get; set; }
            internal List<TaskCompletionSource<IFetchHostLease>> Waiters { get; } = [];
        }

        private sealed class Lease(SimHosts hosts, Host host) : IFetchHostLease
        {
            private int _disposed;

            public FetchHostState State { get; } = host.State.CopyTo(new());

            public Task SaveAsync(CancellationToken cancellationToken)
            {
                hosts.Save(host, State);

                return Task.CompletedTask;
            }

            public Task<ResponseValidators?> GetValidatorsAsync(string url, CancellationToken cancellationToken)
            {
                return Task.FromResult<ResponseValidators?>(null);
            }

            public Task SaveValidatorsAsync(
                string url,
                ResponseValidators validators,
                CancellationToken cancellationToken)
            {
                return Task.CompletedTask;
            }

            public ValueTask DisposeAsync()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0)
                    hosts.Release(host);

                return ValueTask.CompletedTask;
            }
        }
    }

    /// <summary>Records each request's start in virtual time and answers by its script.</summary>
    internal sealed class SimTransport(FetchSimulation simulation) : HttpMessageHandler, IFetchTransportFactory
    {
        private readonly Lock _gate = new();
        private readonly List<(Uri Uri, DateTimeOffset At, bool WasPaused)> _starts = [];

        /// <summary>Gets or sets what a URL answers: its body, how long the reply takes and where it redirects.</summary>
        internal Func<Uri, (string Body, TimeSpan Latency, string? Location)> Reply { get; set; } = _ => ("content", TimeSpan.Zero, null);

        /// <summary>Gets or sets the error a URL's reply ends with once its latency passed; null for a reply.</summary>
        internal Func<Uri, Exception?>? Fault { get; set; }

        /// <summary>Gets or sets a URL's whole reply, for a status or a header; null keeps <see cref="Reply"/>.</summary>
        internal Func<Uri, HttpResponseMessage?>? Response { get; set; }

        internal IReadOnlyList<(Uri Uri, DateTimeOffset At, bool WasPaused)> Starts
        {
            get
            {
                lock (_gate)
                    return [.. _starts];
            }
        }

        public ValueTask<IFetchTransportLease> AcquireAsync(
            Uri destination,
            CookieContainer? runCookies = null,
            CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult<IFetchTransportLease>(new Route(new HttpClient(this, disposeHandler: false), destination));
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (_gate)
                _starts.Add((request.RequestUri!, simulation.Clock.GetUtcNow(), simulation.Hosts.WasPaused(request.RequestUri!.IdnHost)));

            var (body, latency, location) = Reply(request.RequestUri!);
            if (latency > TimeSpan.Zero)
                await simulation.WaitAsync(latency, cancellationToken);
            if (Fault?.Invoke(request.RequestUri!) is { } fault)
                throw fault;
            if (Response?.Invoke(request.RequestUri!) is { } reply)
                return reply;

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

            public bool IsAllowed(Uri destination)
            {
                return destination.IdnHost == origin.IdnHost;
            }

            public ValueTask DisposeAsync()
            {
                client.Dispose();

                return ValueTask.CompletedTask;
            }
        }
    }
}
