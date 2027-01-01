using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Scfd.Api.Configurations;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Testing;
using static Scfd.Tests.Shared.ApiResponses;

namespace ScfdSources.Tests.E2E;

public sealed class ContentSourceHostTests
{
    [Fact]
    public async Task PublicCatalog_ShouldUseGenericReadersAndReserveSourceChangesForOperators()
    {
        const string operatorKey = "hv_PublicCatalogTestOperator0000000";
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        var builder = PublicHost(database, operatorKey);
        var sitemap = ContentSourceSpecs.Web("catalog.example.test", ContentSourceReadMethod.Sitemap);
        var youtube = ContentSourceSpecs.Platform(PlatformInstanceType.YouTube, "wowtwo");
        var page = ContentSourceSpecs.Web("page.example.test", ContentSourceReadMethod.Page);
        builder.Services.BindEveryGenericReader().AddSourcePackages([sitemap, youtube, page]);
        await using var host = builder.Build();
        await host.ConfigureAsync();
        await host.StartAsync();
        using HttpClient client = host.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", operatorKey);
        (await client.GetAsync("/api/ocharo/content-sources/presets")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // No reader of a named source runs here, so no package of one (OLX, Afisha) loads either.
        var sources = await SourceIdsAsync(client);
        sources.Keys.Should().BeEquivalentTo(new[] { page.Key.Value, sitemap.Key.Value, youtube.Key.Value });
        var paced = sources[page.Key.Value];
        foreach (var (id, adapter) in new[]
        {
            (paced, "generic-page"),
            (sources[sitemap.Key.Value], "generic-site"),
        })
        {
            var capabilities = await DataAsync(await client.GetAsync($"/api/content-sources/{id}/capabilities"));
            capabilities.GetProperty("adapterKey").GetString().Should().Be(adapter);
            capabilities.GetProperty("configuration").GetProperty("scopeSchema").TryGetProperty("sections", out _)
                .Should().BeFalse();
        }

        var unsupported = await DataAsync(await client.GetAsync($"/api/content-sources/{sources[youtube.Key.Value]}/capabilities"));
        unsupported.GetProperty("configuration").GetProperty("readinessType").GetString().Should().Be("unavailable");

        string tenant = (await DataAsync(await client.PostAsJsonAsync("/api/tenants", new { name = "Catalog reader", slug = "catalog-reader" })))
            .GetProperty("id").GetString()!;
        JsonElement issued = await DataAsync(await client.PostAsJsonAsync($"/api/tenants/{tenant}/api-keys",
            new { name = "Reader", scopes = new[] { "subscriptions:manage", "events:read" } }));
        using HttpClient reader = host.GetTestClient();
        reader.DefaultRequestHeaders.Add("X-Api-Key", issued.GetProperty("secret").GetString());
        (await reader.GetAsync("/api/content-sources")).StatusCode.Should().Be(HttpStatusCode.OK);
        var pace = await ReadingPaceAsync(client, paced);
        var path = $"/api/content-sources/{paced}/reading";
        var denied = await reader.PutAsJsonAsync(path, new { minDelayMs = pace == 5000 ? 6000 : 5000 });
        denied.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReadingPaceAsync(client, paced)).Should().Be(pace);
        var updated = await client.PutAsJsonAsync(path, new { minDelayMs = 5000 });
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        (await DataAsync(updated)).GetProperty("minDelayMs").GetInt32().Should().Be(5000);
    }

    [Fact]
    public async Task PublicCatalog_ShouldAnswerEveryListEmpty_WhenNoSourceIsStored()
    {
        const string operatorKey = "hv_PublicCatalogTestOperator0000000";
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        await using var host = PublicHost(database, operatorKey).Build();
        await host.ConfigureAsync();
        await host.StartAsync();
        using HttpClient client = host.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", operatorKey);
        string tenant = (await DataAsync(await client.PostAsJsonAsync("/api/tenants", new { name = "Catalog reader", slug = "catalog-reader" })))
            .GetProperty("id").GetString()!;
        JsonElement issued = await DataAsync(await client.PostAsJsonAsync($"/api/tenants/{tenant}/api-keys",
            new { name = "Reader", scopes = new[] { "posts:read", "pipelines:read", "subscriptions:manage", "events:read" } }));
        using HttpClient reader = host.GetTestClient();
        reader.DefaultRequestHeaders.Add("X-Api-Key", issued.GetProperty("secret").GetString());

        string[] lists =
        [
            "/api/content-publishers", "/api/content-sources", "/api/content-sources/overview", "/api/content-sources/available",
            "/api/pipelines", "/api/runs", "/api/hosts", "/api/posts", "/api/subscriptions", "/api/subjects", "/api/subjects?q=fair",
            "/api/subjects/calendar?from=2026-01-01&to=2026-12-31", "/api/subjects/events",
        ];
        foreach (HttpClient caller in new[] { client, reader })
            foreach (string path in lists)
                Items(await DataAsync(await caller.GetAsync(path))).Should().Be(0, path);
        Items(await DataAsync(await client.GetAsync("/api/content-sources/catalog"))).Should().Be(0);

        var subscription = await DataAsync(await reader.PostAsJsonAsync("/api/subscriptions", new { tenantId = tenant, name = "everything", selector = new { } }));
        string events = $"/api/subscriptions/{subscription.GetProperty("id").GetString()}/events";
        JsonElement page = await DataAsync(await reader.GetAsync(events));
        Items(page).Should().Be(0);
        string cursor = page.GetProperty("next").GetString()!;
        (await DataAsync(await reader.GetAsync($"{events}?cursor={Uri.EscapeDataString(cursor)}"))).GetProperty("next").GetString()
            .Should().Be(cursor, "an empty poll keeps its place");

        // Counts the items of a list, or of every list an object holds; an answer without one fails.
        static int Items(JsonElement data)
        {
            if (data.ValueKind == JsonValueKind.Array)
                return data.GetArrayLength();

            int[] held = [.. data.EnumerateObject().Where(member => member.Value.ValueKind == JsonValueKind.Array).Select(member => member.Value.GetArrayLength())];
            held.Should().NotBeEmpty(data.GetRawText());

            return held.Sum();
        }
    }

    [Fact]
    public async Task PublicCatalog_ShouldKeepSourcesReadableAndRunNone_WhenAnInternalHostStoredThem()
    {
        const string operatorKey = "hv_PublicCatalogTestOperator0000000";
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        Dictionary<string, StoredHistory> stored = [];
        await using (var earlier = await SetupHost.StartAsync(database, []))
            foreach (string key in new[] { OlxConstants.SourceKey, AfishaContentPackage.SourceKey })
                stored[key] = await StoreHistoryAsync(earlier, key);
        await using var host = PublicHost(database, operatorKey).Build();
        var before = await StoreSnapshot.TakeAsync(host);

        await host.ConfigureAsync();
        await host.StartAsync();

        (await StoreSnapshot.TakeAsync(host)).ChangedSince(before).Should().BeEmpty("a source whose package is not loaded stays as stored");
        using HttpClient client = host.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", operatorKey);
        (await SourceIdsAsync(client)).Should().BeEquivalentTo(stored.ToDictionary(source => source.Key, source => source.Value.ContentSourceId));
        var overview = (await DataAsync(await client.GetAsync("/api/content-sources/overview"))).EnumerateArray().ToArray();
        overview.Should().HaveCount(2).And.OnlyContain(source => !source.GetProperty("isAvailable").GetBoolean());
        overview.SelectMany(source => source.GetProperty("sections").EnumerateArray()).Should().NotBeEmpty()
            .And.OnlyContain(section => !section.GetProperty("isCollecting").GetBoolean());
        foreach (var (key, source) in stored)
        {
            var posts = await DataAsync(await client.GetAsync($"/api/content-sources/{source.ContentSourceId}/posts"));
            posts.EnumerateArray().Should().ContainSingle().Which.GetRawText().Should().Contain(source.PostId.ToString());
            (await DataAsync(await client.GetAsync($"/api/posts/{source.PostId}"))).GetProperty("base").GetProperty("title").GetString().Should().Be(key);
            (await DataAsync(await client.GetAsync($"/api/posts/{source.PostId}/revisions"))).GetArrayLength().Should().Be(1);
            (await DataAsync(await client.GetAsync($"/api/content-sources/{source.ContentSourceId}/runs"))).GetProperty("items").EnumerateArray()
                .Select(run => run.GetProperty("id").GetGuid()).Should().Equal(source.RunId);
            using var refused = await client.PostAsJsonAsync("/api/runs", new { pipelineId = source.PipelineId, type = "capture" });
            refused.StatusCode.Should().Be(HttpStatusCode.Conflict, await refused.Content.ReadAsStringAsync());
        }

        await using var scope = host.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<RunScheduler>().QueueDueAsync()).Should().Be(0, "every schedule of both sources is on and due");
        (await StoreSnapshot.TakeAsync(host)).Rows("runs").Should().HaveCount(2);
    }

    [Fact]
    public async Task PrivateHost_ShouldReuseThePublicApiAndRequireTheOperatorForSourceSetup()
    {
        const string operatorKey = "hv_SourceHostTestOperator0000000000";
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        var instagramSpecs = OcharoContentSourceRegistry.Current.Routes(includeInstagram: true)
            .Where(route => route.Channel.AdapterKey == InstagramSourceAdapter.AdapterKey)
            .Select(route => OcharoContentSourceProvisioner.SpecOf(route)!).ToArray();
        await using var host = new WebApiTestHost<Program>
        {
            ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseSettings:ConnectionString"] = database,
                ["Scfd:Operator:ApiKey"] = operatorKey,
                ["Scfd:Worker:Enabled"] = "false",
                ["AllowedHosts"] = "localhost",
                ["Logging:LogLevel:Default"] = "Warning",
                ["Scfd:Instagram:AccessToken"] = "synthetic-provider-token-must-stay-private",
            }),
            ConfigureServicesHook = services =>
            {
                services.AddFakeFiles();
                services.AddEveryRegisteredSourceWithoutPackages()
                    .AddSourcePackages([.. EverySource.OcharoDefaultSpecs, .. instagramSpecs]);
            },
        };
        using HttpClient anonymous = host.CreateClient();
        (await anonymous.GetAsync("/api/system/status")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await anonymous.GetAsync("/api/ocharo/content-sources/presets")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", operatorKey);
        JsonElement presets = await DataAsync(await client.GetAsync("/api/ocharo/content-sources/presets"));

        presets.GetArrayLength().Should().Be(7);

        var startup = await SourceIdsAsync(client);
        var defaultKeys = EverySource.OcharoDefaultSpecs.Select(spec => spec.Key.Value)
            .Append(AfishaContentPackage.SourceKey).ToArray();
        startup.Keys.Should().BeEquivalentTo(defaultKeys.Concat(instagramSpecs.Select(spec => spec.Key.Value))
            .Append(OlxConstants.SourceKey));

        JsonElement setup = await DataAsync(await client.PostAsJsonAsync("/api/ocharo/content-sources/setup", new { shouldEnableSchedules = false }));

        var routes = setup.GetProperty("contentSources").EnumerateArray().ToArray();
        routes.Should().HaveCount(61);
        routes.Select(item => item.GetProperty("contentSourceId").GetGuid()).Distinct().Should()
            .HaveCount(60).And.BeEquivalentTo(defaultKeys.Select(key => startup[key]));
        string tenant = setup.GetProperty("tenantId").GetString()!;
        JsonElement repeated = await DataAsync(await client.PostAsJsonAsync("/api/ocharo/content-sources/setup", new { shouldEnableSchedules = false }));

        var firstSubscriptions = routes.Select(item => item.GetProperty("subscriptionId").GetGuid()).ToArray();
        firstSubscriptions.Should().NotContain(Guid.Empty).And.OnlyHaveUniqueItems();
        repeated.GetProperty("contentSources").EnumerateArray().Select(item => item.GetProperty("subscriptionId").GetGuid())
            .Should().Equal(firstSubscriptions);
        (await SourceIdsAsync(client)).Should().BeEquivalentTo(startup);
        var afisha = startup[AfishaContentPackage.SourceKey];
        JsonElement capabilities = await DataAsync(await client.GetAsync($"/api/content-sources/{afisha}/capabilities"));

        capabilities.GetProperty("adapterKey").GetString().Should().Be("afisha-uz");
        capabilities.GetProperty("configuration").GetProperty("displayName").GetString().Should().Be("Afisha Uzbekistan");
        capabilities.GetProperty("workTypes").EnumerateArray().Select(item => item.GetString()).Should().NotContain("metrics");

        JsonElement withInstagram = await DataAsync(await client.PostAsJsonAsync("/api/ocharo/content-sources/setup", new { shouldEnableSchedules = true, shouldIncludeInstagram = true }));
        var expectedInstagram = OcharoContentSourceRegistry.Current.ContentPublishers.SelectMany(publisher => publisher.Channels)
            .Where(channel => channel.AdapterKey == InstagramSourceAdapter.AdapterKey && channel.Setup == "default").ToArray();
        var instagramRoutes = withInstagram.GetProperty("contentSources").EnumerateArray()
            .Where(item => item.GetProperty("contentSourceKey").GetString() == InstagramSourceAdapter.AdapterKey).ToArray();
        withInstagram.GetProperty("contentSources").GetArrayLength().Should().Be(setup.GetProperty("contentSources").GetArrayLength() + expectedInstagram.Length);
        instagramRoutes.Select(item => item.GetProperty("seed").GetString()).Should()
            .BeEquivalentTo(expectedInstagram.Select(channel => channel.Seed ?? channel.Url));
        instagramRoutes.Select(item => item.GetProperty("contentSourceId").GetGuid()).Should()
            .BeEquivalentTo(instagramSpecs.Select(spec => startup[spec.Key.Value]));
        var instagramPipelineIds = instagramRoutes.Select(item => item.GetProperty("pipelineId").GetString()).ToHashSet();
        JsonElement pipelines = await DataAsync(await client.GetAsync("/api/pipelines"));
        var instagram = pipelines.EnumerateArray().Where(item => instagramPipelineIds.Contains(item.GetProperty("id").GetString())).ToArray();
        instagram.Should().NotBeEmpty().And.HaveCount(expectedInstagram.Length);
        string instagramContentSource = instagram[0].GetProperty("contentSourceId").GetString()!;
        JsonElement disabled = await DataAsync(await client.GetAsync($"/api/content-sources/{instagramContentSource}/capabilities"));

        disabled.GetProperty("configuration").GetProperty("readinessType").GetString().Should().Be("configurationRequired");
        disabled.GetRawText().Should().NotContain("synthetic-provider-token-must-stay-private");
        foreach (var pipeline in instagram)
            pipeline.GetProperty("schedules").EnumerateArray().Should().NotBeEmpty()
                .And.OnlyContain(schedule => !schedule.GetProperty("isEnabled").GetBoolean());

        JsonElement issued = await DataAsync(await client.PostAsJsonAsync("/api/tenants/" + tenant + "/api-keys",
            new { name = "Ocharo reader", scopes = new[] { "events:read", "pipelines:read", "posts:read" } }));
        using HttpClient reader = host.CreateClient();
        reader.DefaultRequestHeaders.Add("X-Api-Key", issued.GetProperty("secret").GetString());
        (await reader.PostAsJsonAsync("/api/ocharo/content-sources/setup", new { shouldEnableSchedules = true })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await reader.GetAsync("/api/content-sources")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await reader.GetAsync($"/api/content-sources/{afisha}/capabilities")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PrivateHost_ShouldExposeTheApiWithoutServingAConsole()
    {
        const string operatorKey = "hv_SourceConsoleOperator00000000000";
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        await using var host = new WebApiTestHost<Program>
        {
            ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseSettings:ConnectionString"] = database,
                ["Scfd:Operator:ApiKey"] = operatorKey,
                ["Scfd:Worker:Enabled"] = "false",
                ["AllowedHosts"] = "localhost",
                ["Logging:LogLevel:Default"] = "Warning",
            }),
            ConfigureServicesHook = fakeFiles => fakeFiles.AddFakeFiles(),
        };
        using HttpClient client = host.CreateClient();
        using HttpResponseMessage page = await client.GetAsync("/");

        page.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetAsync("/scfd-console.json")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetAsync("/api/pipelines")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        client.DefaultRequestHeaders.Add("X-Api-Key", operatorKey);
        (await client.GetAsync("/api/does-not-exist")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetAsync("/api/greetings")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetAsync("/api/system/status")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/health")).StatusCode.Should().Be(HttpStatusCode.OK);
        client.DefaultRequestHeaders.Host = "untrusted.example.test";
        (await client.GetAsync("/api/system/status")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>Configures a host of the public audience over a database.</summary>
    private static WebApplicationBuilder PublicHost(string database, string operatorKey)
    {
        var builder = TestHostBuilder.Compose(new()
        {
            ["DatabaseSettings:ConnectionString"] = database,
            ["Scfd:Operator:ApiKey"] = operatorKey,
            ["Scfd:Sources:Audience"] = "public",
        });

        return builder;
    }

    /// <summary>Stores what a source leaves behind: a finished run, its post, and schedules that are due.</summary>
    private static async Task<StoredHistory> StoreHistoryAsync(WebApplication host, string sourceKey)
    {
        var sourceId = await SyncGateHost.ScalarAsync<Guid>(host, "SELECT id FROM scfd.content_sources WHERE key=@key", ("key", sourceKey));
        var pipelineId = await SyncGateHost.ScalarAsync<Guid>(host,
            "SELECT id FROM scfd.pipelines WHERE content_source_id=@source ORDER BY id LIMIT 1", ("source", sourceId));
        var runId = await SyncGateHost.ScalarAsync<Guid>(host, """
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,started_at,finished_at,status,frozen)
            VALUES(gen_random_uuid(),@pipeline,'capture','manual',now(),now(),now(),now(),'completed','{}') RETURNING id
            """, ("pipeline", pipelineId));
        await SyncGateHost.ScalarAsync<long>(host, """
            WITH due AS (UPDATE scfd.schedules SET is_enabled=true,next_due_at=now()-interval '1 hour'
                WHERE pipeline_id IN (SELECT id FROM scfd.pipelines WHERE content_source_id=@source) RETURNING 1) SELECT count(*) FROM due
            """, ("source", sourceId));
        string url = $"https://history.example/{sourceKey}";
        await using var scope = host.Services.CreateAsyncScope();
        var saved = await scope.ServiceProvider.GetRequiredService<IPostBroker>().SaveCaptureAsync(sourceId, runId, new Capture
        {
            ExternalKey = "stored", Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = SetupHost.ClockOf(host).GetUtcNow(),
            Body = "text"u8.ToArray(), ContentProjection = sourceKey, HttpStatus = 200, ContentType = "text/html",
        }, new PostEnvelope { Title = sourceKey, Type = PostType.Event, Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" } });

        return new StoredHistory(sourceId, pipelineId, runId, saved.Should().BeOfType<Result<CaptureSaveResult>.Success>().Which.Value.Post.Id);
    }

    private sealed record StoredHistory(
        Guid ContentSourceId,
        Guid PipelineId,
        Guid RunId,
        Guid PostId);

    private static async Task<Dictionary<string, Guid>> SourceIdsAsync(HttpClient client)
    {
        return (await DataAsync(await client.GetAsync("/api/content-sources"))).EnumerateArray()
            .ToDictionary(source => source.GetProperty("key").GetString()!, source => source.GetProperty("id").GetGuid());
    }

    private static async Task<int> ReadingPaceAsync(HttpClient client, Guid id)
    {
        return (await DataAsync(await client.GetAsync("/api/content-sources/overview"))).EnumerateArray()
            .Single(source => source.GetProperty("contentSourceId").GetGuid() == id)
            .GetProperty("health").GetProperty("minDelayMs").GetInt32();
    }
}
