using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using System.Net;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using static Scfd.Tests.Integration.Engine.EngineHost;

namespace Scfd.Tests.Integration.Engine;

public sealed class ContentSourceAddressRoutingTests
{
    [Fact]
    public async Task Provider_request_uses_its_frozen_step_floor_without_an_operator_override()
    {
        await using var fixture = await Fixture.StartAsync();
        fixture.Adapter.MinimumDelay = TimeSpan.FromSeconds(5);
        var pipeline = await fixture.RegisterAsync("teplofest");
        Data(await fixture.Runs.StartAsync(pipeline.Id));
        fixture.Adapter.MinimumDelay = TimeSpan.FromSeconds(1);

        (await fixture.ProcessAsync()).Should().BeTrue();

        (await fixture.ScalarAsync<DateTimeOffset>("SELECT next_allowed_at FROM scfd.host_state WHERE host_key='www.instagram.com'"))
            .Should().Be(fixture.Clock.GetUtcNow().AddSeconds(5));
    }

    [Fact]
    public async Task Publisher_sources_keep_their_identity_but_share_the_host_pace_and_health()
    {
        await using var fixture = await Fixture.StartAsync();
        var festival = await fixture.RegisterAsync("teplofest");
        var store = await fixture.RegisterAsync("teplostore_2022");

        Data(await fixture.Runs.SetReadingPaceAsync(festival.ContentSourceId, 5000)).HostKey.Should().Be("www.instagram.com");

        var first = Data(await fixture.Runs.StartAsync(festival.Id));
        var second = Data(await fixture.Runs.StartAsync(store.Id));

        (await fixture.ProcessAsync()).Should().BeTrue();
        var following = fixture.ProcessAsync();
        for (int tick = 0; tick < 100 && !following.IsCompleted; tick++)
        {
            await Task.Delay(5);
            fixture.Clock.Advance(TimeSpan.FromMilliseconds(100));
        }
        (await following.WaitAsync(TimeSpan.FromSeconds(5))).Should().BeTrue();
        (fixture.Adapter.RequestTimes[1] - fixture.Adapter.RequestTimes[0]).Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(5),
            "the provider requests must share the same persisted host delay");

        Data(await fixture.Runs.GetAsync(first.Id)).Status.Should().Be(RunStatus.Completed);
        Data(await fixture.Runs.GetAsync(second.Id)).Status.Should().Be(RunStatus.Completed);
        fixture.Adapter.Calls.Should().BeEquivalentTo(new[]
        {
            ("teplofest", "https://www.instagram.com/teplofest/", "www.instagram.com"),
            ("teplostore_2022", "https://www.instagram.com/teplostore_2022/", "www.instagram.com"),
        });
        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.host_state")).Should().Be(1);

        var overview = Data(await fixture.Overview.ListOverviewAsync());

        overview.Should().HaveCount(2).And.OnlyContain(row => row.Health.HostKey == "www.instagram.com" && row.Health.MinDelayMs == 5000);
        overview.Select(row => row.Url.AbsolutePath.Trim('/')).Should().BeEquivalentTo(new[] { "teplofest", "teplostore_2022" });
    }

    [Fact]
    public async Task Frozen_origin_routes_continuations_and_rejects_other_hosts_after_adapter_changes()
    {
        await using var fixture = await Fixture.StartAsync();
        fixture.Adapter.CanContinue = true;
        var pipeline = await fixture.RegisterAsync("teplofest", restrict: true);
        var queued = Data(await fixture.Runs.StartAsync(pipeline.Id));
        fixture.Adapter.Host = "changed.example.test";

        (await fixture.ProcessAsync()).Should().BeTrue();
        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item")).Should().Be(2,
            "only the original target and same-origin continuation are admitted");
        fixture.Clock.Advance(TimeSpan.FromSeconds(5));
        (await fixture.ProcessAsync()).Should().BeTrue();
        (await fixture.ProcessAsync()).Should().BeFalse();

        Data(await fixture.Runs.GetAsync(queued.Id)).Status.Should().Be(RunStatus.Completed);
        fixture.Adapter.Calls.Select(call => call.Target).Should().Equal(
            "https://www.instagram.com/teplofest/", "https://www.instagram.com/teplofest/page2");
        fixture.Adapter.AllowedDestinations.Should().OnlyContain(allowed => allowed);
    }

    [Theory]
    [InlineData("https://evil.example/teplofest/")]
    [InlineData("http://www.instagram.com/teplofest/")]
    [InlineData("https://www.instagram.com:8443/teplofest/")]
    public async Task Admission_rejects_an_untrusted_origin_even_if_the_pipeline_names_it(string target)
    {
        await using var fixture = await Fixture.StartAsync();
        var pipeline = await fixture.RegisterAsync("teplofest", url: target);

        (await fixture.Runs.StartAsync(pipeline.Id)).IsSuccess.Should().BeFalse();

        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item")).Should().Be(0);
        fixture.Adapter.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Passive_sections_use_the_declared_profile_origin_without_starting_work()
    {
        await using var fixture = await Fixture.StartAsync(isPassive: true);
        var festival = await fixture.RegisterAsync("teplofest");
        var store = await fixture.RegisterAsync("teplostore_2022");

        var pipelines = Data(await fixture.Registry.ListPipelinesAsync());

        pipelines.Should().HaveCount(2);
        pipelines.Select(row => row.Scope.Url).Should().BeEquivalentTo(new[]
            { "https://www.instagram.com/teplofest/", "https://www.instagram.com/teplostore_2022/" });
        pipelines.Should().OnlyContain(row => row.Schedules.Count == 0);
        festival.ContentSourceId.Should().NotBe(store.ContentSourceId);
        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item")).Should().Be(0);
    }

    private sealed class Fixture(ServiceProvider provider, AsyncServiceScope scope, TestDatabase database, FakeTimeProvider clock,
        PublisherAdapter adapter) : IAsyncDisposable
    {
        internal PublisherAdapter Adapter { get; } = adapter;
        internal FakeTimeProvider Clock { get; } = clock;
        internal IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        internal IRunBroker Runs => scope.ServiceProvider.GetRequiredService<IRunBroker>();
        internal IContentSourceOverviewBroker Overview => scope.ServiceProvider.GetRequiredService<IContentSourceOverviewBroker>();

        internal static async Task<Fixture> StartAsync(bool isPassive = false)
        {
            var database = await ScfdTestDatabase.CreateMigratedAsync("source-address");
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 17, 0, 0, 0, TimeSpan.Zero));
            var adapter = new PublisherAdapter { IsPassive = isPassive };
            var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock)
                .AddSingleton<IPageFetcher>(new FixtureFetcher(clock))
                .AddSingleton<IFetchClientFactory, NoNetworkClients>().AddSingleton<IChallengeDetector, NoChallenges>();
            services.AddScfd().Configure(options => options.ConnectionString = database);
            services.AddFakeFiles();
            services.AddScfdFetching();
            services.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery().AddScfdContentSources();
            services.AddScfdEngine();
            services.AddSingleton<ISourceAdapter>(adapter).AddSingleton<IStepBroker>(adapter);
            var provider = services.BuildServiceProvider(validateScopes: true);
            await provider.MigrateScfdOnStartupAsync("source-address-fixture");
            var scope = provider.CreateAsyncScope();

            return new(provider, scope, database, clock, adapter);
        }

        internal async Task<PipelineModel> RegisterAsync(string handle, bool restrict = false, string? url = null)
        {
            var source = Data(await Registry.Declarer(provider).DeclareContentSourceAsync(new()
            {
                Spec = ContentSourceSpecs.Instagram(handle) with { ContentPublisherKey = await Registry.Declarer().PublisherKeyAsync(handle) },
            }));

            if (Adapter.IsPassive)
                return Data(await Registry.ListPipelinesAsync()).Single(row => row.ContentSourceId == source.Id);

            return Data(await Registry.DeclarePipelineAsync(new()
            {
                ContentSourceId = source.Id, Name = handle,
                Scope = new() { Url = url ?? $"https://www.instagram.com/{handle}/", IsRestrictedToPath = restrict },
                Limits = new() { MaxPages = 4 },
            }));
        }

        internal Task<bool> ProcessAsync() => scope.ServiceProvider.GetRequiredService<ScfdEngine>().ProcessNextAsync();

        internal async Task<T> ScalarAsync<T>(string sql)
        {
            await using var connection = new NpgsqlConnection(database);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            await using var reader = await command.ExecuteReaderAsync();

            (await reader.ReadAsync()).Should().BeTrue();

            return reader.GetFieldValue<T>(0);
        }

        public async ValueTask DisposeAsync()
        {
            await scope.DisposeAsync();
            await provider.DisposeAsync();
            await database.DisposeAsync();
        }
    }

    private sealed class PublisherAdapter : ISourceAdapter, IStepBroker, IContentSourceSectionCatalog
    {
        internal string Host { get; set; } = "www.instagram.com";
        internal bool IsPassive { get; init; }
        internal bool CanContinue { get; set; }
        internal TimeSpan? MinimumDelay { get; set; }
        internal List<(string Handle, string Target, string HostKey)> Calls { get; } = [];
        internal List<bool> AllowedDestinations { get; } = [];
        internal List<DateTimeOffset> RequestTimes { get; } = [];
        public string Key => "publisher-fixture";
        public string AdapterKey => Key;
        public string StepKey => "profile";
        public bool CanServe(ContentSourceModel source) => source.PlatformInstanceType == PlatformInstanceType.Instagram;
        public AdapterDescriptor Describe(ContentSourceModel source) => new()
        {
            SourceUrl = $"https://{Host}/{source.Url.AbsolutePath.Trim('/')}/", HostKey = Host,
            Steps = [new() { Key = StepKey, RoleType = StepRoleType.Enumerate, Requires = new() { MinDelay = MinimumDelay } }],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>> { [WorkType.Capture] = [StepKey] },
        };
        public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source) => IsPassive
            ? [new("Profile", Describe(source).SourceUrl!, "en") { IsRestrictedToPath = false }] : [];
        public async Task<StepResult> ExecuteAsync(StepItem item, IStepContext context, CancellationToken cancellationToken = default)
        {
            await using var lease = await context.AcquireRequestAsync(cancellationToken);

            if (lease.OutcomeType != FetchOutcomeType.Ok)
                return new() { OutcomeType = lease.OutcomeType, RetryAfter = lease.RetryAfter };

            Calls.Add((context.ContentSource.Url.AbsolutePath.Trim('/'), item.Target, context.Plan.HostKey));
            RequestTimes.Add(context.Clock.GetUtcNow());
            AllowedDestinations.Add(context.IsDestinationAllowed(new Uri(item.Target)));
            await lease.CompleteAsync(FetchOutcomeType.Ok, cancellationToken);

            return new StepResult
            {
                OutcomeType = FetchOutcomeType.Ok, ResourceUsage = new() { Requests = 1 },
                Next = CanContinue && item.Target.EndsWith('/')
                    ? [new() { StepKey = StepKey, Target = item.Target + "page2" },
                       new() { StepKey = StepKey, Target = "https://evil.example/teplofest/page2" },
                       new() { StepKey = StepKey, Target = "http://www.instagram.com/teplofest/page2" }]
                    : [],
            };
        }
    }

    private sealed class NoNetworkClients : IFetchClientFactory
    {
        public HttpClient CreateClient(CookieContainer? cookies = null) => new(new NoNetworkHandler());
    }
    private sealed class NoNetworkHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The source-address fixture must not send network requests.");
    }
    private sealed class NoChallenges : IChallengeDetector
    {
        public string Key => "fixture";
        public ChallengeVerdict? Detect(ChallengeProbe probe) => null;
    }
}
