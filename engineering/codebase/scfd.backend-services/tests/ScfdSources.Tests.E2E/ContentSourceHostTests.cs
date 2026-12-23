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
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Testing;

namespace ScfdSources.Tests.E2E;

public sealed class ContentSourceHostTests
{
    [Fact]
    public async Task Public_catalog_uses_generic_site_support_for_declared_sources_and_reserves_source_changes_for_operators()
    {
        const string operatorKey = "hv_PublicCatalogTestOperator0000000";
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            EnvironmentName = "Development",
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DatabaseSettings:ConnectionString"] = database,
            ["Scfd:Operator:ApiKey"] = operatorKey,
            ["Scfd:Worker:Enabled"] = "false",
            ["Scfd:Sources:Audience"] = "public",
            ["AllowedHosts"] = "localhost",
            ["Logging:LogLevel:Default"] = "Warning",
        });
        builder.WebHost.UseTestServer();
        builder.Configure();
        builder.Services.AddFakeFiles();
        var sitemap = ContentSourceSpecs.Web("catalog.example.test", ContentSourceReadMethod.Sitemap);
        var youtube = ContentSourceSpecs.Platform(PlatformInstanceType.YouTube, "wowtwo");
        var page = ContentSourceSpecs.Web("page.example.test", ContentSourceReadMethod.Page);
        builder.Services.AddSourcePackages([sitemap, youtube, page]);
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
            var capabilities = await Data(await client.GetAsync($"/api/content-sources/{id}/capabilities"));
            capabilities.GetProperty("adapterKey").GetString().Should().Be(adapter);
            capabilities.GetProperty("configuration").GetProperty("scopeSchema").TryGetProperty("sections", out _)
                .Should().BeFalse();
        }

        var unsupported = await Data(await client.GetAsync($"/api/content-sources/{sources[youtube.Key.Value]}/capabilities"));
        unsupported.GetProperty("configuration").GetProperty("readinessType").GetString().Should().Be("unavailable");

        string tenant = (await Data(await client.PostAsJsonAsync("/api/tenants", new { name = "Catalog reader", slug = "catalog-reader" })))
            .GetProperty("id").GetString()!;
        JsonElement issued = await Data(await client.PostAsJsonAsync($"/api/tenants/{tenant}/api-keys",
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
        (await Data(updated)).GetProperty("minDelayMs").GetInt32().Should().Be(5000);
    }

    [Fact]
    public async Task Private_host_reuses_public_api_and_requires_operator_for_source_setup()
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
        JsonElement presets = await Data(await client.GetAsync("/api/ocharo/content-sources/presets"));

        presets.GetArrayLength().Should().Be(7);

        var startup = await SourceIdsAsync(client);
        var defaultKeys = EverySource.OcharoDefaultSpecs.Select(spec => spec.Key.Value)
            .Append(AfishaContentPackage.SourceKey).ToArray();
        startup.Keys.Should().BeEquivalentTo(defaultKeys.Concat(instagramSpecs.Select(spec => spec.Key.Value))
            .Append(OlxConstants.SourceKey));

        JsonElement setup = await Data(await client.PostAsJsonAsync("/api/ocharo/content-sources/setup", new { shouldEnableSchedules = false }));

        var routes = setup.GetProperty("contentSources").EnumerateArray().ToArray();
        routes.Should().HaveCount(61);
        routes.Select(item => item.GetProperty("contentSourceId").GetGuid()).Distinct().Should()
            .HaveCount(60).And.BeEquivalentTo(defaultKeys.Select(key => startup[key]));
        string tenant = setup.GetProperty("tenantId").GetString()!;
        JsonElement repeated = await Data(await client.PostAsJsonAsync("/api/ocharo/content-sources/setup", new { shouldEnableSchedules = false }));

        var firstSubscriptions = routes.Select(item => item.GetProperty("subscriptionId").GetGuid()).ToArray();
        firstSubscriptions.Should().NotContain(Guid.Empty).And.OnlyHaveUniqueItems();
        repeated.GetProperty("contentSources").EnumerateArray().Select(item => item.GetProperty("subscriptionId").GetGuid())
            .Should().Equal(firstSubscriptions);
        (await SourceIdsAsync(client)).Should().BeEquivalentTo(startup);
        var afisha = startup[AfishaContentPackage.SourceKey];
        JsonElement capabilities = await Data(await client.GetAsync($"/api/content-sources/{afisha}/capabilities"));

        capabilities.GetProperty("adapterKey").GetString().Should().Be("afisha-uz");
        capabilities.GetProperty("configuration").GetProperty("displayName").GetString().Should().Be("Afisha Uzbekistan");
        capabilities.GetProperty("workTypes").EnumerateArray().Select(item => item.GetString()).Should().NotContain("metrics");

        JsonElement withInstagram = await Data(await client.PostAsJsonAsync("/api/ocharo/content-sources/setup", new { shouldEnableSchedules = true, shouldIncludeInstagram = true }));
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
        JsonElement pipelines = await Data(await client.GetAsync("/api/pipelines"));
        var instagram = pipelines.EnumerateArray().Where(item => instagramPipelineIds.Contains(item.GetProperty("id").GetString())).ToArray();
        instagram.Should().NotBeEmpty().And.HaveCount(expectedInstagram.Length);
        string instagramContentSource = instagram[0].GetProperty("contentSourceId").GetString()!;
        JsonElement disabled = await Data(await client.GetAsync($"/api/content-sources/{instagramContentSource}/capabilities"));

        disabled.GetProperty("configuration").GetProperty("readinessType").GetString().Should().Be("configurationRequired");
        disabled.GetRawText().Should().NotContain("synthetic-provider-token-must-stay-private");
        foreach (var pipeline in instagram)
            pipeline.GetProperty("schedules").EnumerateArray().Should().NotBeEmpty()
                .And.OnlyContain(schedule => !schedule.GetProperty("isEnabled").GetBoolean());

        JsonElement issued = await Data(await client.PostAsJsonAsync("/api/tenants/" + tenant + "/api-keys",
            new { name = "Ocharo reader", scopes = new[] { "events:read", "pipelines:read", "posts:read" } }));
        using HttpClient reader = host.CreateClient();
        reader.DefaultRequestHeaders.Add("X-Api-Key", issued.GetProperty("secret").GetString());
        (await reader.PostAsJsonAsync("/api/ocharo/content-sources/setup", new { shouldEnableSchedules = true })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await reader.GetAsync("/api/content-sources")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await reader.GetAsync($"/api/content-sources/{afisha}/capabilities")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Private_host_exposes_the_api_without_serving_a_console()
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

    private static async Task<Dictionary<string, Guid>> SourceIdsAsync(HttpClient client) =>
        (await Data(await client.GetAsync("/api/content-sources"))).EnumerateArray()
            .ToDictionary(source => source.GetProperty("key").GetString()!, source => source.GetProperty("id").GetGuid());

    private static async Task<int> ReadingPaceAsync(HttpClient client, Guid id) =>
        (await Data(await client.GetAsync("/api/content-sources/overview"))).EnumerateArray()
            .Single(source => source.GetProperty("contentSourceId").GetGuid() == id)
            .GetProperty("health").GetProperty("minDelayMs").GetInt32();

    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        using (response)
        {
            string body = await response.Content.ReadAsStringAsync();

            response.IsSuccessStatusCode.Should().BeTrue(body);
            using JsonDocument json = JsonDocument.Parse(body);
            return json.RootElement.GetProperty("data").Clone();
        }
    }
}
