using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace ScfdAdapters.Tests.Integration.Ocharo;

[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class OcharoPipelineTests
{
    [Fact]
    public async Task InstagramPipeline_ShouldDeliverForReviewWithoutUsingPostTimeAsEventTime_WhenRunThroughTheEngine()
    {
        await using var connectionString = await ContentSourcePostgres.NewDatabaseAsync();
        var services = new ServiceCollection().AddLogging();
        services.AddScfd().Configure(options => options.ConnectionString = connectionString);
        services.AddFakeFiles();
        services.AddScfdFetching();
        services.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
        services.AddScfdEngine();
        services.AddOcharoEventContentSources().UseEveryOcharoSource();
        services.AddScfdInstagram();
        services.AddSingleton<IInstagramMediaBroker, InstagramFixtureClient>();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateAndSyncAsync("instagram-fixture");
        await using var scope = provider.CreateAsyncScope();
        var provisioner = scope.ServiceProvider.GetRequiredService<OcharoContentSourceProvisioner>();
        OcharoSetup setup = (await provisioner.EnsureAsync(includeInstagram: true)).ValueOrThrow();

        (await provisioner.EnsureAsync(includeInstagram: true)).ValueOrThrow().Should().BeEquivalentTo(setup);
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var fest = setup.ContentSources.Single(item => item.ChannelId == "fest");
        var store = setup.ContentSources.Single(item => item.ChannelId == "store-pop-ups-and-reposts");
        fest.ContentSourceId.Should().NotBe(store.ContentSourceId);

        var festContentSource = (await registry.GetContentSourceAsync(fest.ContentSourceId)).ValueOrThrow();
        var storeContentSource = (await registry.GetContentSourceAsync(store.ContentSourceId)).ValueOrThrow();

        (festContentSource.Url.AbsolutePath.Trim('/'), festContentSource.Name).Should().Be(("teplofest", "Teplo Fest"));
        (storeContentSource.Url.AbsolutePath.Trim('/'), storeContentSource.Name).Should().Be(("teplostore_2022", "Teplo Store"));
        storeContentSource.ContentPublisherId.Should().Be(festContentSource.ContentPublisherId);
        (await registry.GetAllContentPublishersAsync()).ValueOrThrow().Single(publisher => publisher.Id == festContentSource.ContentPublisherId)
            .Name.Should().Be("Teplo Store");

        var festPipeline = (await registry.GetPipelineAsync(fest.PipelineId)).ValueOrThrow();
        var storePipeline = (await registry.GetPipelineAsync(store.PipelineId)).ValueOrThrow();

        festPipeline.Schedules.Concat(storePipeline.Schedules).Should().OnlyContain(schedule => !schedule.IsEnabled);
        festPipeline.Schedules.Should().ContainSingle().Which.Should().Match<ScheduleModel>(schedule => schedule.Type == WorkType.Capture
            && schedule.ModeType == ScheduleModeType.Cron && schedule.Cron == "0 1,7,13,19 * * *" && schedule.TimeZone == "Asia/Tashkent");
        (await registry.UpdatePipelineAsync(fest.PipelineId, new()
        {
            Scope = storePipeline.Scope, Schedules = [],
        })).IsSuccess.Should().BeFalse();
        (await registry.GetPipelineAsync(fest.PipelineId)).ValueOrThrow().Should().BeEquivalentTo(festPipeline);
        (await registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = store.ContentSourceId, Scope = festPipeline.Scope,
        })).IsSuccess.Should().BeFalse();
        (await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().GetSubscriptionAsync(store.SubscriptionId)).ValueOrThrow()
            .Context.Should().NotContainKey("eventFamily");
        var route = setup.ContentSources.First(item => item.Seed == "https://www.instagram.com/fwtashkent/");
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = (await runs.StartAsync(route.PipelineId)).ValueOrThrow();

        (await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ProcessNextAsync()).Should().BeTrue();
        (await runs.GetAsync(run.Id)).ValueOrThrow().Status.Should().Be(RunStatus.Completed);

        var page = (await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().PullAsync(route.SubscriptionId)).ValueOrThrow();

        page.Data.Should().ContainSingle();
        JsonElement data = page.Data[0].Data!.Value;
        data.GetProperty("title").GetString().Should().Contain("Fashion Week");
        (data.TryGetProperty("starts", out var starts) && starts.ValueKind != JsonValueKind.Null).Should().BeFalse();
        data.GetProperty("links").EnumerateArray().Should().Contain(link => link.GetProperty("url").GetString() == "https://www.instagram.com/p/Fixture123/");
        data.GetProperty("schemaOrg").GetProperty("instagram").GetProperty("isReviewRequired").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task AfishaPipeline_ShouldDeliverTheFilteredEventDurably_WhenRunThroughThePublicEngine()
    {
        var fetcher = new FixtureFetcher();
        await using var connectionString = await ContentSourcePostgres.NewDatabaseAsync();
        var services = new ServiceCollection().AddLogging();
        services.AddScfd().Configure(options => options.ConnectionString = connectionString);
        services.AddFakeFiles();
        services.AddScfdFetching();
        services.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
        services.AddScfdEngine();
        services.AddOcharoEventContentSources();
        services.AddSingleton<IPageFetcher>(fetcher);
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateAndSyncAsync("ocharo-fixture");
        await using var scope = provider.CreateAsyncScope();
        OcharoSetup setup = (await scope.ServiceProvider.GetRequiredService<OcharoContentSourceProvisioner>().EnsureAsync()).ValueOrThrow();
        OcharoContentSourceRegistration route = setup.ContentSources.First(item => item.ContentSourceKey == "afisha-uz");
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var sections = (await registry.GetAllPipelinesAsync()).ValueOrThrow().Where(row => row.ContentSourceId == route.ContentSourceId);

        sections.Select(row => row.TargetKey).Should().BeEquivalentTo("fashion", "exhibitions");
        sections.Should().OnlyContain(row => row.Scope.Url != null
            && row.Scope.Url.StartsWith("https://www.afisha.uz/ru/", StringComparison.Ordinal)
            && row.Schedules.All(schedule => !schedule.IsEnabled));
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        RunModel run = (await runs.StartAsync(route.PipelineId)).ValueOrThrow();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        int iterations = 0;
        while (await engine.ProcessNextAsync())
            if (++iterations > 12) throw new InvalidOperationException("Fixture frontier did not drain.");
        (await runs.GetAsync(run.Id)).ValueOrThrow().Status.Should().Be(RunStatus.Completed);

        var rawPosts = (await posts.GetAllPostsAsync()).ValueOrThrow();

        rawPosts.Should().HaveCount(2);
        rawPosts.Select(post => post.Base.Title).Should().Contain("Evening concert");

        CursorPage<DeliveryEvent> page = (await delivery.PullAsync(route.SubscriptionId)).ValueOrThrow();

        page.Data.Should().ContainSingle();
        page.Data[0].Context["catalog"].Should().Be("ocharo-fashion");
        JsonElement data = page.Data[0].Data!.Value;
        data.GetProperty("schema").GetString().Should().Be("wod.event.v1");
        data.GetProperty("title").GetString().Should().Be("Fashline fashion show");
        data.GetProperty("starts").GetProperty("value").GetString().Should().StartWith("2026-11-21");
        data.GetProperty("contentLinks").EnumerateArray().Should().Contain(link =>
            link.GetProperty("url").GetString() == "https://registration.example.test/apply?edition=2026");

        var replay = (await delivery.PullAsync(route.SubscriptionId)).ValueOrThrow();

        replay.Data[0].EventId.Should().Be(page.Data[0].EventId);
        (await delivery.PullAsync(route.SubscriptionId, page.Next)).ValueOrThrow().Data.Should().BeEmpty();
        fetcher.Calls.Should().HaveCount(3);
        fetcher.Calls.Should().NotContain(url => url.Contains("/api/"));
    }

    private sealed class InstagramFixtureClient : IInstagramMediaBroker
    {
        public Task<InstagramMediaPage> ReadAsync(
            string username,
            int pageSize = 25,
            string? after = null,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new InstagramMediaPage
            {
                OutcomeType = FetchOutcomeType.Ok, ResourceUsage = new() { Requests = 1, Bytes = 200 },
                Media = [JsonSerializer.SerializeToElement(new
                {
                    id = "17890000000000001", caption = "Open call for designers: Fashion Week Tashkent. Applications open.",
                    timestamp = "2026-10-27T10:00:00+0000", permalink = "https://www.instagram.com/p/Fixture123/", media_type = "IMAGE",
                })],
            });
        }
    }

    private sealed class FixtureFetcher : IPageFetcher
    {
        internal List<string> Calls { get; } = [];
        public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
        {
            Calls.Add(request.Uri.AbsoluteUri);
            string body = request.Uri.AbsolutePath switch
            {
                "/ru/fashion" => "<a href='/ru/fashion/2026/10/14/fashline'>Fashion</a><a href='/ru/concerts/2026/10/14/concert'>Concert</a>",
                "/ru/fashion/2026/10/14/fashline" => Event("Fashline fashion show", "A fashion runway event for designers."),
                "/ru/concerts/2026/10/14/concert" => Event("Evening concert", "A live music concert."),
                _ => throw new InvalidOperationException("Unexpected fixture URL: " + request.Uri.AbsoluteUri),
            };
            return Task.FromResult(new FetchResponse
            {
                OutcomeType = FetchOutcomeType.Ok, ResourceUsage = new() { Requests = 1, Bytes = Encoding.UTF8.GetByteCount(body) },
                Document = new FetchedDocument
                {
                    RequestUrl = request.Uri, FinalUrl = request.Uri, ContentType = "text/html", StatusCode = 200,
                    Body = Encoding.UTF8.GetBytes(body), FetchedAtUtc = DateTimeOffset.UtcNow,
                },
            });
        }

        private static string Event(string name, string description)
        {
            return "<html lang='ru'><article><h1>" + name
                + "</h1><p>" + description + "</p><a href='https://registration.example.test/apply?edition=2026'>Apply</a></article><script type='application/ld+json'>"
                + JsonSerializer.Serialize(new Dictionary<string, object>
                {
                    ["@type"] = "Event", ["name"] = name, ["description"] = description,
                    ["startDate"] = "2026-11-21T17:00:00+05:00",
                }) + "</script></html>";
        }
    }
}
