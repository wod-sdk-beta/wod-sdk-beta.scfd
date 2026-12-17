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
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Testing;

namespace ScfdSources.Tests.E2E;

public sealed class ContentSourceHostTests
{
    [Fact]
    public async Task Public_catalog_uses_generic_site_support_for_declared_sources_and_reserves_source_changes_for_operators()
    {
        const string operatorKey = "hv_PublicCatalogTestOperator0000000";
        string database = await ContentSourcePostgres.NewDatabaseAsync();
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
        builder.Services.AddEveryRegisteredSource(builder.Configuration);
        await using var host = builder.Build();
        await host.ConfigureAsync();
        await host.StartAsync();
        using HttpClient client = host.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", operatorKey);
        (await client.GetAsync("/api/ocharo/content-sources/presets")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var declarer = new HostSourceDeclarer(host.Services);
        var registration = new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("www.afisha.uz", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await declarer.PublisherKeyAsync("afisha.uz") },
            RobotsPolicyType = RobotsPolicyType.Obey,
        };
        string afisha = (await declarer.DeclareContentSourceAsync(registration)).ValueOrThrow().Id.ToString();
        JsonElement capabilities = await Data(await client.GetAsync($"/api/content-sources/{afisha}/capabilities"));

        capabilities.GetProperty("adapterKey").GetString().Should().Be("generic-site");
        capabilities.GetProperty("configuration").GetProperty("scopeSchema").TryGetProperty("sections", out _)
            .Should().BeFalse();

        string listing = (await declarer.DeclareContentSourceAsync(
            registration with { Spec = (ContentSourceSpecs.Web("olx.uz") with { PlatformInstanceType = PlatformInstanceType.YouTube, Url = new Uri("https://www.youtube.com/@wowtwo"), ContentPublisherKey = registration.Spec.ContentPublisherKey }) })).ValueOrThrow().Id.ToString();

        (await Data(await client.GetAsync($"/api/content-sources/{listing}/capabilities"))).GetProperty("configuration")
            .GetProperty("readinessType").GetString().Should().Be("unavailable");

        string tenant = (await Data(await client.PostAsJsonAsync("/api/tenants", new { name = "Catalog reader", slug = "catalog-reader" })))
            .GetProperty("id").GetString()!;
        JsonElement issued = await Data(await client.PostAsJsonAsync($"/api/tenants/{tenant}/api-keys",
            new { name = "Reader", scopes = new[] { "subscriptions:manage", "events:read" } }));
        using HttpClient reader = host.GetTestClient();
        reader.DefaultRequestHeaders.Add("X-Api-Key", issued.GetProperty("secret").GetString());
        (await reader.GetAsync($"/api/content-sources")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await reader.PutAsJsonAsync($"/api/content-sources/{afisha}/reading", new { minDelayMs = 5000 })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PutAsJsonAsync($"/api/content-sources/{afisha}/reading", new { minDelayMs = 5000 })).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Private_host_reuses_public_api_and_requires_operator_for_source_setup()
    {
        const string operatorKey = "hv_SourceHostTestOperator0000000000";
        string database = await ContentSourcePostgres.NewDatabaseAsync();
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
                services.AddEveryRegisteredSourceWithoutPackages().AddSourcePackages(EverySource.OcharoDefaultSpecs);
            },
        };
        using HttpClient anonymous = host.CreateClient();
        (await anonymous.GetAsync("/api/system/status")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await anonymous.GetAsync("/api/ocharo/content-sources/presets")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", operatorKey);
        JsonElement presets = await Data(await client.GetAsync("/api/ocharo/content-sources/presets"));

        presets.GetArrayLength().Should().Be(7);

        JsonElement setup = await Data(await client.PostAsJsonAsync("/api/ocharo/content-sources/setup", new { shouldEnableSchedules = false }));

        setup.GetProperty("contentSources").GetArrayLength().Should().Be(61);
        string tenant = setup.GetProperty("tenantId").GetString()!;
        JsonElement repeated = await Data(await client.PostAsJsonAsync("/api/ocharo/content-sources/setup", new { shouldEnableSchedules = false }));

        var firstSubscriptions = setup.GetProperty("contentSources").EnumerateArray().Select(item => item.GetProperty("subscriptionId").GetString()).ToArray();
        repeated.GetProperty("contentSources").EnumerateArray().Select(item => item.GetProperty("subscriptionId").GetString()).Should().Equal(firstSubscriptions);

        JsonElement sources = await Data(await client.GetAsync("/api/content-sources"));

        sources.GetArrayLength().Should().Be(60);
        string afisha = sources.EnumerateArray().Single(item => item.GetProperty("url").GetString()!.Contains("afisha")).GetProperty("id").GetString()!;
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
        instagramRoutes.Select(item => item.GetProperty("contentSourceId").GetString()).Distinct().Should().HaveCount(expectedInstagram.Length);
        var instagramPipelineIds = instagramRoutes.Select(item => item.GetProperty("pipelineId").GetString()).ToHashSet();
        JsonElement pipelines = await Data(await client.GetAsync("/api/pipelines"));
        var instagram = pipelines.EnumerateArray().Where(item => instagramPipelineIds.Contains(item.GetProperty("id").GetString())).ToArray();
        instagram.Should().HaveCount(expectedInstagram.Length);
        string instagramContentSource = instagram[0].GetProperty("contentSourceId").GetString()!;
        JsonElement disabled = await Data(await client.GetAsync($"/api/content-sources/{instagramContentSource}/capabilities"));

        disabled.GetProperty("configuration").GetProperty("readinessType").GetString().Should().Be("configurationRequired");
        disabled.GetRawText().Should().NotContain("synthetic-provider-token-must-stay-private");
        instagram.Should().OnlyContain(item => item.GetProperty("schedules").EnumerateArray().All(schedule => !schedule.GetProperty("isEnabled").GetBoolean()));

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
        string database = await ContentSourcePostgres.NewDatabaseAsync();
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
