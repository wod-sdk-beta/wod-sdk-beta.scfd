using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Scfd.Tests.Integration.ContentPackages;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using ClaimPoolType = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.ClaimPoolType;
using WorkClaim = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.WorkClaim;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Holds three hosts of one database that collect two scripted sites, and makes random writes over them.</summary>
internal sealed class EngineWorld : IAsyncDisposable
{
    private const string North = "north";
    private const string South = "south";
    private const int Ads = 9;
    private const string Done = "done";
    private const string Thrown = "a write threw: ";

    private static readonly FetchOutcomeType[] Failures =
        [.. Enum.GetValues<FetchOutcomeType>().Where(type => type is not (FetchOutcomeType.Ok or FetchOutcomeType.Gone))];

    /// <summary>Holds the sites each host loads; the second host resumes a capture its site rate limited.</summary>
    private static readonly string[][] SitesOfHosts = [[North, South], [North], [South]];

    private readonly TestDatabase _database;
    private readonly NpgsqlDataSource _rows;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 2, 6, 0, 0, TimeSpan.Zero));
    private readonly EngineHost.FixtureFetcher _fetcher;
    private readonly InMemoryFiles _files;
    private readonly Random _random;
    private readonly int _failureRate;
    private readonly Lock _gate = new();
    private readonly SyncHost[] _hosts = new SyncHost[SitesOfHosts.Length];
    private readonly List<(WorkClaim Claim, SyncHost Host)> _held = [];
    private readonly HashSet<string> _stopped = [];
    private readonly List<string> _log = [];
    private readonly ConcurrentDictionary<string, int> _versions = new();
    private int[] _live = [0, 1, 2];
    private int _failures;
    private int _lateResults;
    private long _sent;
    private bool _isAlone;

    private EngineWorld(int seed, TestDatabase database)
    {
        _database = database;
        _rows = NpgsqlDataSource.Create(database.ConnectionString);
        _random = new Random(seed);
        _failureRate = (seed % 3) switch { 0 => 10, 1 => 20, _ => 35 };
        _failures = seed * 5;
        _fetcher = new EngineHost.FixtureFetcher(_clock);
        _files = new InMemoryFiles(new FakeFilesOptions(), _clock);
    }

    /// <summary>Gets the last writes, the newest last.</summary>
    internal string LastWrites => string.Join("\n    ", _log.TakeLast(12));

    private (int Weight, Func<Task<string>> Make)[] EngineWrites =>
        [(20, TickAsync), (40, ClaimAsync), (50, FinishAsync), (8, StartRunAsync), (2, async () => await TurnOnAsync(Pick(await PlannedAsync()))), (2, CancelAsync)];

    private (int Weight, Func<Task<string>> Make)[] OperatorWrites =>
        [(3, PausePipelineAsync), (2, SwitchSourceAsync), (4, SwitchScheduleAsync), (3, SaveStageAsync), (2, SetLimitsAsync), (3, () => UnpauseHostAsync(Pick([North, South]) + ".example"))];

    /// <summary>Creates the database, starts the hosts and turns the collection of both sites on.</summary>
    /// <param name="seed">The seed of every choice the world makes.</param>
    internal static async Task<EngineWorld> StartAsync(int seed)
    {
        var world = new EngineWorld(seed, await SyncHost.CreateDatabaseAsync());
        foreach (string site in new[] { North, South })
            world.Publish($"https://{site}.example/");
        for (int host = 0; host < SitesOfHosts.Length; host++)
            await world.BootAsync(host, release: 1);
        await world.DeclareSouthAsync();
        foreach (var pipeline in await world.PlannedAsync())
            await world.TurnOnAsync(pipeline);
        await ContentStoreProbe.ExecuteAsync(world._database, EngineRules.CreateMemory);

        return world;
    }

    /// <summary>Makes one random write while nothing else writes; returns the rules it broke.</summary>
    internal async Task<IReadOnlyList<string>> WriteAloneAsync()
    {
        _isAlone = true;
        _clock.Advance(TimeSpan.FromSeconds(1));
        await MakeAsync(Pick([.. EngineWrites, .. OperatorWrites, (16, WaitAsync), (3, () => RestartAsync(Next(_hosts.Length))), (6, ChangePageAsync)]));

        return await BrokenAsync();
    }

    /// <summary>Makes a round of random writes at once, hosts that restart included; returns the rules they broke.</summary>
    internal async Task<IReadOnlyList<string>> WriteTogetherAsync()
    {
        await MakeAsync(WaitAsync);
        await MakeAsync(ChangePageAsync);
        var writes = Enumerable.Range(0, 3 + Next(9)).Select(_ => Pick([.. EngineWrites, (30, WorkAsync)])).ToList();
        if (Next(3) > 0)
            writes.Add(Pick(OperatorWrites));
        if (Next(4) == 0)
            writes.Add(JumpAsync);
        // A host that restarts leaves the round before it starts, so no other write runs on a stopped host.
        _live = [.. Enumerable.Range(0, _hosts.Length).OrderBy(_ => Next(100)).Skip(Next(10) switch { < 6 => 0, < 9 => 1, _ => 2 })];
        writes.AddRange(Enumerable.Range(0, _hosts.Length).Except(_live).Select<int, Func<Task<string>>>(host => () => RestartAsync(host)));
        await Task.WhenAll(writes.Select(write => Task.Run(() => MakeAsync(write))));

        return await BrokenAsync();
    }

    /// <summary>Reads what the play reached: runs by kind and status, attempts by outcome and results that came late.</summary>
    internal async Task<string[]> ReachedAsync()
    {
        return [.. await ReadAsync<string[]>(EngineRules.Reached), _lateResults > 0 ? "a late result" : "no late result"];
    }

    /// <summary>Runs one write and keeps what it did, or what it threw, in the log.</summary>
    private async Task MakeAsync(Func<Task<string>> write)
    {
        string line;

        try
        {
            line = await write();
        }
        catch (Exception error)
        {
            var frames = error.ToString().Split('\n').Where(frame => frame.Contains("at WoD.Sdk", StringComparison.Ordinal)).Take(4).Select(frame => frame.Trim().Split('(')[0]);
            line = $"{Thrown}{error.GetBaseException().Message} {string.Join(" < ", frames)}";
        }
        lock (_gate)
            _log.Add($"{_clock.GetUtcNow():dd HH:mm:ss} {line}");
    }

    private async Task<IReadOnlyList<string>> BrokenAsync()
    {
        var broken = new List<string>(_log.Where(line => line.Contains(Thrown, StringComparison.Ordinal)));
        // A tick keeps a schedule that threw to itself: it only logs the slot it lost.
        broken.AddRange(_hosts.SelectMany(host => host.Parts.Events.Events).Where(entry => entry.Id == 1011).Select(entry => "a tick lost a slot: " + entry.Message));
        if (await ReadAsync<long>("SELECT COALESCE(sum(requests),0)::bigint FROM scfd.runs") is var counted && counted != _sent)
            broken.Add($"the hosts sent {_sent} requests and their runs count {counted}");
        broken.AddRange(await ReadAsync<string[]>(EngineRules.Broken(_isAlone), ("now", _clock.GetUtcNow()), ("stopped", _stopped.ToArray())));

        return broken;
    }

    private async Task<string> TickAsync()
    {
        return $"a tick queues {await Live().RunAsync<ScfdEngine, int>(engine => engine.QueueDueAsync())}";
    }

    private async Task<string> ClaimAsync()
    {
        var host = Live();
        if (await host.RunAsync<ScfdEngine, WorkClaim?>(async engine => await engine.ClaimAsync(ClaimPoolType.Shared, CancellationToken.None)
                ?? await engine.ClaimAsync(ClaimPoolType.Parallel, CancellationToken.None)) is not { } claim)
            return "a claim finds nothing";

        lock (_gate)
            _held.Add((claim, host));

        return $"a claim takes {Name(claim)}";
    }

    /// <summary>Runs a claim taken before, which may have lost its lease or run; a late one only counts its cost.</summary>
    private async Task<string> FinishAsync()
    {
        (WorkClaim Claim, SyncHost Host) entry;
        lock (_gate)
        {
            var ready = _held.Where(one => _live.Any(host => _hosts[host] == one.Host)).ToList();
            entry = ready.Count == 0 ? default : ready[_random.Next(ready.Count)];
            _held.Remove(entry);
        }
        if (entry == default)
            return await ClaimAsync();

        bool isLate = _isAlone && await ReadAsync<bool>("""
            SELECT NOT EXISTS(SELECT 1 FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id WHERE w.id=@id AND w.state='running'
              AND w.lease_owner=@owner AND w.lease_until>@now AND r.status IN ('queued','running'))
            """, ("id", entry.Claim.Item.WorkItemId), ("owner", entry.Claim.Owner), ("now", _clock.GetUtcNow()));
        string before = isLate ? await ReadAsync<string>(EngineRules.Digest) : string.Empty;
        await using (var scope = entry.Host.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ExecuteAsync(entry.Claim, CancellationToken.None);
        if (!isLate)
            return $"a result of {Name(entry.Claim)}";
        if (await ReadAsync<string>(EngineRules.Digest) != before)
            throw new InvalidOperationException($"the late result of {Name(entry.Claim)} changed a row");

        _lateResults++;

        return $"a late result of {Name(entry.Claim)}";
    }

    private async Task<string> WorkAsync()
    {
        var host = Live();
        int read = 0;
        for (int count = 1 + Next(5); count > 0 && await host.RunAsync<ScfdEngine, bool>(engine => engine.ProcessNextAsync()); count--)
            read++;

        return $"a worker reads {read} items";
    }

    private async Task<string> StartRunAsync()
    {
        var pipeline = Pick(await PipelinesAsync());
        var type = Pick([WorkType.Capture, WorkType.Capture, WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture, WorkType.Check, WorkType.Refresh]);
        var started = await Live().RunAsync<IRunBroker, Result<RunModel>>(runs => runs.StartAsync(pipeline, type));

        return $"a start of {type} on {pipeline}: {Answer(started)}";
    }

    private async Task<string> CancelAsync()
    {
        if (await ReadAsync<Guid[]>("SELECT ARRAY(SELECT id FROM scfd.runs ORDER BY status IN ('queued','running','paused') DESC,id DESC LIMIT 4)") is not { Length: > 0 } runs)
            return "no run to cancel";
        var run = Pick(runs);

        return $"a cancel of run {run}: {Answer(await Live().RunAsync<IRunBroker, Result<RunModel>>(broker => broker.CancelAsync(run)))}";
    }

    private async Task<string> TurnOnAsync(Guid pipeline)
    {
        return $"a setup of {pipeline}: {Answer(await Live().RunAsync<IPipelineScheduleService, Result>(schedules =>
        schedules.TurnOnAsync(pipeline, [Every(WorkType.Capture, 60), Every(WorkType.Check, 360)])))}";
    }

    private async Task<string> PausePipelineAsync()
    {
        var pipeline = Pick(await PipelinesAsync());
        bool isPaused = Next(5) < 2;
        var set = await Live().RunAsync<IRunBroker, Result<PipelineModel>>(runs => runs.SetPausedAsync(pipeline, isPaused));

        return Stop($"pipeline {pipeline}", isPaused, Answer(set));
    }

    private async Task<string> SwitchSourceAsync()
    {
        var source = Pick(await ReadAsync<Guid[]>("SELECT ARRAY(SELECT content_source_id FROM scfd.content_source_settings ORDER BY 1)"));
        bool isDown = Next(4) == 0;

        return Stop($"source {source}", isDown, Answer(await ContentSourceRunControls.SetAsync(Live().Services, source,
            isDown ? ContentSourceStatus.Unavailable : ContentSourceStatus.Active)));
    }

    private async Task<string> SwitchScheduleAsync()
    {
        var pipeline = Pick(await PipelinesAsync());
        bool isOff = Next(5) < 2;
        var row = Every(Pick([WorkType.Capture, WorkType.Check, WorkType.Refresh]), Pick([15, 30, 60, 120])) with { IsEnabled = !isOff };
        var changed = await Live().RunAsync<IPipelineScheduleService, Result>(schedules => schedules.ChangeAsync(pipeline, row.Type, _ => row));

        return Stop($"schedule {pipeline} {SnakeCaseEnum<WorkType>.ToText(row.Type)}", isOff, Answer(changed));
    }

    private async Task<string> SaveStageAsync()
    {
        var host = Live();
        var type = Pick([WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture]);
        var pipeline = await PipelineAsync(host, Pick(await PipelinesAsync()));
        var source = EngineHost.Data(await host.RunAsync<IRegistrationBroker, Result<ContentSourceModel>>(registry => registry.GetContentSourceAsync(pipeline.ContentSourceId)));
        bool isOff = Next(4) == 0;
        bool isPreview = type == WorkType.PostPreviewCapture;
        var stage = new PipelineStageOptions
        {
            BatchSize = 1 + Next(6), Parallel = isPreview ? null : Pick<int?>([null, 1, 2, 3]), IsDisabled = Pick<bool?>([null, null, true, false]),
            WalkType = isPreview ? Pick<DiscoveryWalkType?>([null, DiscoveryWalkType.Resume, DiscoveryWalkType.Full, DiscoveryWalkType.New]) : null,
        };
        var row = Every(type, Pick([10, 30, 60])) with { IsEnabled = !isOff, Stage = stage };

        return Stop($"schedule {pipeline.Id} {SnakeCaseEnum<WorkType>.ToText(type)}", isOff,
            Answer(await host.RunAsync<PipelineStages, Result<bool>>(stages => stages.SaveAsync(pipeline, source, row, seedOnly: false, CancellationToken.None))));
    }

    private async Task<string> SetLimitsAsync()
    {
        var host = Live();
        var pipeline = await PipelineAsync(host, Pick(await PipelinesAsync()));
        var limits = new PipelineLimits { MaxItems = Pick([3, 8, 20]), MaxPages = Pick([4, 9, 20]), MaxRequests = Pick([5, 20, 60]) };
        var update = new PipelineUpdate { Scope = pipeline.Scope, Schedules = [.. pipeline.Schedules.Select(row => row.ToDeclaration())], Limits = limits };

        return $"new limits of {pipeline.Id}: {Answer(await host.RunAsync<IRegistrationBroker, Result<PipelineModel>>(registry => registry.UpdatePipelineAsync(pipeline.Id, update)))}";
    }

    private async Task<string> UnpauseHostAsync(string site)
    {
        return $"an unpause of {site}: {Answer(await Live().RunAsync<ScfdEngine, Result<HostUnpause>>(engine => engine.UnpauseHostAsync(site)))}";
    }

    private Task<string> WaitAsync()
    {
        var by = Next(10) switch { < 5 => TimeSpan.FromSeconds(Next(25)), < 9 => TimeSpan.FromMinutes(Next(40)), _ => TimeSpan.FromHours(1 + Next(5)) };
        _clock.Advance(by);

        return Task.FromResult($"{by} pass");
    }

    private async Task<string> JumpAsync()
    {
        await Task.Delay(Next(25));
        _clock.Advance(TimeSpan.FromSeconds(31 + Next(40)));

        return "every lease runs out";
    }

    private Task<string> ChangePageAsync()
    {
        string page = $"https://{Pick([North, South])}.example/item/{1 + Next(Ads)}";
        // Every fourth version of an advertisement is its page gone.
        int version = _versions.AddOrUpdate(page, 1, (_, known) => known + 1);

        return Task.FromResult($"{page} is at version {version}");
    }

    /// <summary>Stops a host, whose claims are lost with it, and boots it with another release of the plan.</summary>
    private async Task<string> RestartAsync(int host)
    {
        var stopping = _hosts[host];
        lock (_gate)
            _held.RemoveAll(entry => entry.Host == stopping);
        await stopping.DisposeAsync();
        int release = 1 + Next(3);
        await BootAsync(host, release);

        return $"host {host} restarts with release {release}";
    }

    private async Task BootAsync(int host, int release)
    {
        var booted = await SyncHost.StartAsync(_database, olx: false, afisha: false, _clock, _files, services =>
        {
            services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
            foreach (string site in SitesOfHosts[host])
                services.AddSingleton(PackageSamples.Package([PackageSamples.Publisher(site, site)],
                    [PackageSamples.Source(site, site) with { ReadMethod = ContentSourceReadMethod.Sitemap }]));
            if (SitesOfHosts[host].Contains(North))
                services.AddSingleton(NorthPlan(release));
            EngineHost.AddOfflineEngine(services, _fetcher);
            services.Configure<ScfdEngineOptions>(options => options.AutoOffAfter = 2);
            if (host == 1)
                services.ReplaceStepBrokers([.. new[] { "enumerate", "detail" }.Select(step => (Func<IServiceProvider, IStepBroker>)(provider =>
                    new ResumingBroker(new GenericStepBroker("generic-site", step,
                        provider.GetRequiredService<IPageFetcher>(), provider.GetServices<ICaptureReader>()))))]);
        });
        await booted.SyncedAsync();
        _hosts[host] = booted;
    }

    /// <summary>Builds a release of the plan: the second has other limits, the third another cadence and URL.</summary>
    private static PipelinePlanDeclaration NorthPlan(int release)
    {
        PipelineTargetSpec Target(
            string key,
            string path,
            int items)
        {
            return new()
            {
                Key = key, Name = $"{key} {release}", Url = "https://north.example/" + path, Selection = new() { Section = key },
                Limits = new() { MaxPages = 12, MaxItems = items, MaxRequests = 40, MaxDuration = TimeSpan.FromMinutes(20) },
                Operations = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(release == 3 ? 3 : 2) }],
            };
        }

        return new()
        {
            ContentSourceKey = new ContentSourceKey(North),
            Targets = [Target("main", "sitemap.xml", release == 2 ? 6 : 40), Target("side", release == 3 ? "side2.xml" : "side.xml", 20)],
        };
    }

    /// <summary>Declares the southern site's pipelines: two that walk its catalog in their own lanes, and a capture.</summary>
    private async Task DeclareSouthAsync()
    {
        var host = _hosts[0];
        var source = await ReadAsync<Guid>("SELECT id FROM scfd.content_sources WHERE key=@key", ("key", South));
        ScheduleDeclaration[] stages =
            [Every(WorkType.PostPreviewCapture, 30) with { Stage = new() }, Every(WorkType.PostFollowUpCapture, 10) with { Stage = new() { BatchSize = 4, Parallel = 3 } }];
        var all = new PipelineDeclaration { ContentSourceId = source, Name = "all", Schedules = [.. stages, Every(WorkType.Check, 360)] };
        var beside = all with { Name = "beside", Scope = new() { Url = "https://south.example/sitemap.xml" }, Schedules = stages };
        var side = all with { Name = "side", Scope = new() { Url = "https://south.example/side.xml" }, Schedules = [Every(WorkType.Capture, 60)] };
        foreach (var declaration in new[]
        {
            all, beside with { Steps = new Dictionary<string, StepOverride> { ["enumerate"] = new() { Lane = "beside" } } },
            side with { Limits = new() { MaxPages = 6, MaxItems = 5, MaxRequests = 12 } },
        })
            EngineHost.Data(await host.RunAsync<IRegistrationBroker, Result<PipelineModel>>(registry => registry.DeclarePipelineAsync(declaration)));
    }

    /// <summary>Publishes a site: its catalog, two lists that name some ads in another order, and the ads.</summary>
    private void Publish(string root)
    {
        void Set(
            string path,
            string contentType,
            Func<string?> body)
        {
            _fetcher.Set(root + path, (_, _) => Task.FromResult(Answer(root + path, contentType, body())));
        }

        string List(params int[] ads)
        {
            return "<urlset>" + string.Concat(ads.Select(ad =>
                $"<url><loc>{root}item/{ad}</loc><lastmod>{new DateTime(2026, 11, 1).AddMinutes(Version(ad)):yyyy-MM-ddTHH:mm:ssZ}</lastmod></url>")) + "</urlset>";
        }

        int Version(int ad)
        {
            return _versions.GetValueOrDefault($"{root}item/{ad}");
        }

        int[] pages = [1, 4, 7];
        Set("sitemap.xml", "application/xml", () =>
            "<sitemapindex>" + string.Concat(pages.Select(first => $"<sitemap><loc>{root}pages/{first}.xml</loc></sitemap>")) + "</sitemapindex>");
        foreach (int first in pages)
            Set($"pages/{first}.xml", "application/xml", () => List(first, first + 1, first + 2));
        Set("side.xml", "application/xml", () => List(8, 5, 2));
        Set("side2.xml", "application/xml", () => List(9, 5, 1));
        foreach (int ad in Enumerable.Range(1, Ads))
            Set($"item/{ad}", "text/html", () => Version(ad) % 4 == 3 ? null : $$"""
                <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event","name":"Event {{ad}} of {{root}}",
                "description":"Version {{Version(ad)}} of event {{ad}}.","startDate":"2027-01-1{{ad}}T19:00:00+05:00"}</script></html>
                """);
    }

    /// <summary>Answers a page, or fails with the next kind of failure as often as the seed says.</summary>
    private FetchResponse Answer(
        string url,
        string contentType,
        string? body)
    {
        var response = Script(url, contentType, body);
        Interlocked.Add(ref _sent, response.ResourceUsage.Requests);

        return response;
    }

    private FetchResponse Script(
        string url,
        string contentType,
        string? body)
    {
        if (Next(100) >= _failureRate)
            return _fetcher.Response(url, body ?? string.Empty, contentType, body is null ? 404 : 200);

        var type = Failures[(uint)Interlocked.Increment(ref _failures) % Failures.Length];
        bool isDeferred = type == FetchOutcomeType.FetchTimeout && Next(2) == 0;

        return new()
        {
            OutcomeType = type, IsDeferred = isDeferred, Message = "Scripted " + type, ResourceUsage = new() { Requests = isDeferred ? 0 : 1 },
            RetryAfter = isDeferred ? TimeSpan.FromSeconds(5 + Next(85)) : Next(3) == 0 ? TimeSpan.FromMinutes(1 + Next(40)) : null,
        };
    }

    /// <summary>Keeps what an operator stopped, once the store took it; it must stay stopped.</summary>
    private string Stop(
        string name,
        bool isStopped,
        string answer)
    {
        lock (_gate)
            if (answer == Done && isStopped)
                _stopped.Add(name);
            else if (answer == Done)
                _stopped.Remove(name);

        return $"an operator turns {name} {(isStopped ? "off" : "on")}: {answer}";
    }

    private static string Answer(Result result)
    {
        return result is Result.Failure { Error: var error } ? "refused, " + error.Message : Done;
    }

    private static string Answer<T>(Result<T> result) where T : notnull
    {
        return result is Result<T>.Failure { Error: var error } ? "refused, " + error.Message : Done;
    }

    private static ScheduleDeclaration Every(WorkType type, int minutes)
    {
        return new() { Type = type, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(minutes) };
    }

    private static string Name(WorkClaim claim)
    {
        return $"{claim.Item.StepKey} {claim.Item.Target} of run {claim.Item.RunId}";
    }

    private Task<Guid[]> PipelinesAsync()
    {
        return ReadAsync<Guid[]>("SELECT ARRAY(SELECT id FROM scfd.pipelines ORDER BY created_at,name)");
    }

    private Task<Guid[]> PlannedAsync()
    {
        return ReadAsync<Guid[]>("SELECT ARRAY(SELECT id FROM scfd.pipelines WHERE target_key IS NOT NULL ORDER BY target_key)");
    }

    private static async Task<PipelineModel> PipelineAsync(SyncHost host, Guid id)
    {
        return EngineHost.Data(await host.RunAsync<IRegistrationBroker, Result<PipelineModel>>(registry => registry.GetPipelineAsync(id)));
    }

    private SyncHost Live()
    {
        return _hosts[Pick(_live)];
    }

    private int Next(int limit)
    {
        lock (_gate)
            return _random.Next(limit);
    }

    private T Pick<T>(IReadOnlyList<T> items)
    {
        return items[Next(items.Count)];
    }

    private Func<Task<string>> Pick(IReadOnlyList<(int Weight, Func<Task<string>> Make)> writes)
    {
        int roll = Next(writes.Sum(write => write.Weight));

        return writes.First(write => (roll -= write.Weight) < 0).Make;
    }

    private async Task<T> ReadAsync<T>(string sql, params (string Name, object? Value)[] values)
    {
        await using var connection = await _rows.OpenConnectionAsync();

        return (T)(await connection.ScalarAsync(null, sql, CancellationToken.None, values))!;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var host in _hosts)
            await host.DisposeAsync();
        await _rows.DisposeAsync();
        await _database.DisposeAsync();
    }

    /// <summary>Plays a generic step as one that resumes after a rate limit.</summary>
    private sealed class ResumingBroker(GenericStepBroker inner) : IStepBroker
    {
        public string AdapterKey => inner.AdapterKey;
        public string StepKey => inner.StepKey;
        public bool ShouldResumeAfterRateLimit => true;

        public Task<StepResult> ExecuteAsync(
            StepItem item,
            IStepContext context,
            CancellationToken cancellationToken = default)
        {
            return inner.ExecuteAsync(item, context, cancellationToken);
        }
    }
}
