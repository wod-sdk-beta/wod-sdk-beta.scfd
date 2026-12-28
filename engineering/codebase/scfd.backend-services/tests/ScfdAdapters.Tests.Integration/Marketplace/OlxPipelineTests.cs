using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using Npgsql;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace ScfdAdapters.Tests.Integration.Marketplace;

/// <summary>Exercises filtered pagination, durable listing delivery and availability policy over PostgreSQL.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class OlxPipelineTests
{
    [Fact]
    public async Task Olx_ShouldTraverseFilteredPages_ArchiveListings_AndKeepUnknownChecksInconclusive()
    {
        await using var connectionString = await ContentSourcePostgres.NewDatabaseAsync();
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 27, 9, 0, 0, TimeSpan.Zero));
        var fetcher = new FixtureFetcher(clock);
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        services.AddScfd().Configure(options => options.ConnectionString = connectionString);
        services.AddFakeFiles();
        services.AddScfdFetching();
        services.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
        services.AddScfdEngine();
        services.AddScfdListingContentSources();
        services.AddSingleton<IPageFetcher>(fetcher);
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("olx-fixture");
        await using var scope = provider.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        Guid tenant = Value(await registry.RegisterTenantAsync(new TenantRegistration { Slug = "olx-test", Name = "OLX test" })).Id;
        Guid source = Value(await registry.Declarer(provider).DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("www.olx.uz", ContentSourceReadMethod.Sitemap) with { Key = new(OlxConstants.SourceKey), ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("www.olx.uz") },
            // OLX's robots.txt disallows the filter this test follows across pages.
            ModelProcessingModeType = ModelProcessingModeType.Off, RobotsPolicyType = RobotsPolicyType.Ignore,
        })).Id;
        Guid pipeline = Value(await registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source, Name = "OLX fixture",
            Scope = new() { Url = "https://www.olx.uz/oz/elektronika/?q=desk&search%5Bfilter_float_price%3Ato%5D=10000000" },
            Limits = new() { MaxPages = 10, MaxItems = 10, MaxRequests = 20 },
            Schedules = [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Manual }],
        })).Id;
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        Guid subscription = Value(await delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = tenant, PipelineId = pipeline,
        })).Id;
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        Guid firstRun = Value(await runs.StartAsync(pipeline)).Id;
        await Drain(engine, clock);

        Value(await runs.GetAsync(firstRun)).Status.Should().Be(RunStatus.Completed);
        fetcher.Calls.Where(uri => !uri.AbsolutePath.Contains("/d/", StringComparison.Ordinal)).Should().HaveCount(2);
        Uri.UnescapeDataString(fetcher.Calls.Single(uri => uri.Query.Contains("page=2", StringComparison.Ordinal)).Query)
            .Should().Contain("q=desk").And.Contain("search[filter_float_price:to]=10000000");

        IReadOnlyList<PostModel> captured = Value(await posts.ListPostsAsync());

        captured.Should().HaveCount(2);
        captured.Should().OnlyContain(post => post.Base.Type == PostType.Listing);
        captured.SelectMany(post => post.Links).Select(link => link.ExternalKey).Should().BeEquivalentTo("Ab12", "Cd34");

        var delivered = Value(await delivery.PullAsync(subscription));

        delivered.Data.Should().HaveCount(2);
        delivered.Data.Should().OnlyContain(item => item.Type == DeliveryEventType.PostNew);

        clock.Advance(TimeSpan.FromHours(7));
        fetcher.State = "unknown";
        Guid unknown = Value(await runs.StartAsync(pipeline, WorkType.Check)).Id;
        await Drain(engine, clock);

        Value(await runs.GetAsync(unknown)).Failed.Should().Be(2);
        Value(await posts.ListPostsAsync()).Should().OnlyContain(post => post.Status == PostStatus.Live && post.Links.Single().CheckCount == 1);

        clock.Advance(TimeSpan.FromHours(7));
        fetcher.State = "inactive";
        Guid firstMissing = Value(await runs.StartAsync(pipeline, WorkType.Check)).Id;
        await Drain(engine, clock);

        Value(await runs.GetAsync(firstMissing)).Status.Should().Be(RunStatus.Completed);
        Value(await posts.ListPostsAsync()).Should().OnlyContain(post => post.Status == PostStatus.Suspect);

        clock.Advance(TimeSpan.FromHours(7));
        Value(await runs.StartAsync(pipeline, WorkType.Check));
        await Drain(engine, clock);

        Value(await posts.ListPostsAsync()).Should().OnlyContain(post => post.Status == PostStatus.Gone);

        clock.Advance(TimeSpan.FromHours(7));
        fetcher.State = "active";
        Value(await runs.StartAsync(pipeline, WorkType.Check));
        await Drain(engine, clock);

        Value(await posts.ListPostsAsync()).Should().OnlyContain(post => post.Status == PostStatus.Live && post.Links.Single().Status == LinkStatus.Relisted);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Olx_ShouldFailAParseThatMissesImagesAndPrice_InACategoryThatAlwaysCarriesThem(bool complete)
    {
        await using var connectionString = await ContentSourcePostgres.NewDatabaseAsync();
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 27, 9, 0, 0, TimeSpan.Zero));
        var fetcher = new FixtureFetcher(clock)
        {
            Detail = "<div data-testid='offer_title'><h4>Flat</h4></div><div data-testid='ad_description'><div>Two rooms</div></div>"
                + "<nav data-testid='breadcrumbs'><a href='/nedvizhimost/kvartiry/arenda-dolgosrochnaya/'>Rent</a></nav>"
                + (complete ? "<img data-testid='swiper-image' src='https://frankfurt.apollo.olxcdn.com/v1/files/a/image'>"
                    + "<div data-testid='ad-price-container'><h3>700 USD</h3></div>" : ""),
        };
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        services.AddScfd().Configure(options => options.ConnectionString = connectionString);
        services.AddFakeFiles();
        services.AddScfdFetching();
        services.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
        services.AddScfdEngine();
        services.AddScfdListingContentSources();
        services.AddSingleton<IPageFetcher>(fetcher);
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("olx-fixture");
        await using var scope = provider.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        Value(await registry.RegisterTenantAsync(new TenantRegistration { Slug = "olx-test", Name = "OLX test" }));
        Guid source = Value(await registry.Declarer(provider).DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("www.olx.uz", ContentSourceReadMethod.Sitemap) with { Key = new(OlxConstants.SourceKey), ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("www.olx.uz") },
            ModelProcessingModeType = ModelProcessingModeType.Off,
        })).Id;
        Guid pipeline = Value(await registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source, Name = "OLX rent fixture",
            Scope = new() { Url = "https://www.olx.uz/oz/elektronika/?q=flat" },
            Limits = new() { MaxPages = 10, MaxItems = 10, MaxRequests = 20 },
        })).Id;
        Value(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline));

        await Drain(scope.ServiceProvider.GetRequiredService<ScfdEngine>(), clock);

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT concat_ws(' | ', (SELECT count(*) FROM scfd.captures), failed > 0, message) FROM scfd.runs
            """, connection);
        var outcome = (string)(await command.ExecuteScalarAsync())!;

        if (complete) outcome.Should().StartWith("2 | f");
        else outcome.Should().StartWith("0 | t").And.Contain("missed images and price, which this source always has");
    }

    private static async Task Drain(ScfdEngine engine, FakeTimeProvider clock)
    {
        for (int item = 0; item < 30; item++)
        {
            clock.Advance(TimeSpan.FromSeconds(3));

            if (!await engine.ProcessNextAsync()) break;
        }
    }

    private static T Value<T>(Result<T> result) where T : notnull
    {
        return result is Result<T>.Success success ? success.Value
            : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
    }

    private sealed class FixtureFetcher(FakeTimeProvider clock) : IPageFetcher
    {
        internal List<Uri> Calls { get; } = [];
        internal string State { get; set; } = "active";
        internal string? Detail { get; set; }
        public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
        {
            Calls.Add(request.Uri);
            string html;
            if (!request.Uri.AbsolutePath.Contains("/d/", StringComparison.Ordinal))
            {
                bool second = request.Uri.Query.Contains("page=2", StringComparison.Ordinal);
                string id = second ? "Cd34" : "Ab12";
                html = $"<div data-testid='listing-grid'><a href='/d/obyavlenie/desk-ID{id}.html'>Desk</a></div>"
                    + (second ? "" : "<a rel='next' href='?page=2'>Next</a>");
            }
            else if (State == "unknown") html = "<h1>Unrecognized source layout</h1>";
            else if (Detail is not null) html = Detail;
            else if (State == "inactive") html = "<div data-testid='ad-inactive'>Объявление неактивно</div>";
            else html = "<div data-testid='offer_title'><h4>Desk</h4></div><div data-testid='ad_description'><div>Oak desk</div></div><div data-testid='ad-price-container'><h3>700 USD</h3></div>";

            return Task.FromResult(new FetchResponse
            {
                OutcomeType = FetchOutcomeType.Ok, ResourceUsage = new() { Requests = 1, Bytes = Encoding.UTF8.GetByteCount(html) },
                Document = new() { RequestUrl = request.Uri, FinalUrl = request.Uri, StatusCode = 200, ContentType = "text/html", Body = Encoding.UTF8.GetBytes(html), FetchedAtUtc = clock.GetUtcNow() },
            });
        }
    }
}
