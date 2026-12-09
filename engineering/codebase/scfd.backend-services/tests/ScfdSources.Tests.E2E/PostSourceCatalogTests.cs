using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Scfd.Api.Configurations;
using Scfd.Api.Sources;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;

namespace ScfdSources.Tests.E2E;

/// <summary>The instance's source catalog on the source host: <c>GET api/post-sources/catalog</c> for the operator, <c>PUT
/// api/post-sources/catalog/{key}</c> for <c>ManagePostSources</c>, what the Sources page then lists, and the <c>sources catalog</c> verb.</summary>
public sealed class PostSourceCatalogTests
{
    private const string OperatorKey = "hv_SourceCatalogOperator00000000000";

    [Fact]
    public async Task Catalog_read_serves_the_operator_only()
    {
        await using var host = await StartAsync();
        using var client = Client(host, OperatorKey);
        using var tenant = Client(host, await TenantKeyAsync(client));
        using var anonymous = host.GetTestClient();

        var response = await client.GetAsync("/api/post-sources/catalog");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var entries = (await DataAsync(response)).EnumerateArray().ToArray();

        entries.Select(entry => entry.GetProperty("key").GetString()).Should().Equal(["ocharo.afisha", "marketplace.olx_uz"], "the host registers Afisha's and OLX's websites only");
        entries.Should().OnlyContain(entry => entry.GetProperty("status").GetString() == "new", "a fresh instance starts with every entry new");
        var afisha = entries.Single(entry => entry.GetProperty("key").GetString() == "ocharo.afisha");
        afisha.GetProperty("catalog").GetString().Should().Be("ocharo");
        afisha.GetProperty("name").GetString().Should().Be("Afisha Uzbekistan");
        afisha.GetProperty("type").GetString().Should().Be("events");
        afisha.GetProperty("channels").GetInt32().Should().Be(2);
        afisha.GetProperty("hosts").EnumerateArray().Select(host => host.GetProperty("url").GetString())
            .Should().Contain(url => url!.Contains("www.afisha.uz")).And.NotContain(url => url!.Contains("instagram"));
        afisha.GetProperty("postSources").GetArrayLength().Should().Be(0);
        (await tenant.GetAsync("/api/post-sources/catalog")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await anonymous.GetAsync("/api/post-sources/catalog")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Catalog_switch_serves_the_operator_answers_not_found_and_drives_the_sources_page()
    {
        await using var host = await StartAsync();
        using var client = Client(host, OperatorKey);
        using var tenant = Client(host, await TenantKeyAsync(client));

        (await tenant.PutAsJsonAsync("/api/post-sources/catalog/ocharo.afisha", new { isTurnedOn = true })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PutAsJsonAsync("/api/post-sources/catalog/ocharo.nothing", new { isTurnedOn = true })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetAsync("/api/post-sources/catalog")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await client.PutAsJsonAsync("/api/post-sources/catalog/ocharo.anons", new { isTurnedOn = false })).StatusCode.Should().Be(HttpStatusCode.NotFound,
            "Anons is not registered, so no catalog offers its entry");

        var off = await client.PutAsJsonAsync("/api/post-sources/catalog/marketplace.olx_uz", new { isTurnedOn = false });

        off.StatusCode.Should().Be(HttpStatusCode.OK);

        var olx = await DataAsync(off);

        (olx.GetProperty("status").GetString(), olx.GetProperty("updatedBy").GetString()).Should().Be(("off", "operator-key"));
        olx.GetProperty("postSources").GetArrayLength().Should().Be(0, "a new entry turned off is not set up");

        var on = await client.PutAsJsonAsync("/api/post-sources/catalog/ocharo.afisha", new { isTurnedOn = true });

        on.StatusCode.Should().Be(HttpStatusCode.OK);

        var afisha = await DataAsync(on);

        afisha.GetProperty("status").GetString().Should().Be("on");
        var sources = afisha.GetProperty("postSources").EnumerateArray().ToArray();
        sources.Should().HaveCount(1, "Afisha's website is its one registered source; its Instagram source is not registered");
        var overview = await DataAsync(await client.GetAsync($"/api/post-sources/overview"));

        overview.EnumerateArray().Where(item => item.GetProperty("catalogKey").GetString() == "ocharo.afisha")
            .Select(item => item.GetProperty("postSourceId").GetString())
            .Should().BeEquivalentTo(sources.Select(source => source.GetProperty("postSourceId").GetString()));

        var disable = await client.PutAsJsonAsync("/api/post-sources/catalog/ocharo.afisha", new { isTurnedOn = false });

        (await DataAsync(disable)).GetProperty("status").GetString().Should().Be("off");

        (await DataAsync(await client.GetAsync($"/api/post-sources/overview"))).GetArrayLength().Should().Be(0, "the Sources page lists turned-on sources only");
        foreach (var source in sources)
        {
            string postSourceId = source.GetProperty("postSourceId").GetString()!;
            var byId = await DataAsync(await client.GetAsync($"/api/post-sources/{postSourceId}"));

            (byId.GetProperty("isTurnedOn").GetBoolean(), byId.GetProperty("catalogKey").GetString()).Should().Be((false, "ocharo.afisha"));
        }
        (await DataAsync(await client.PostAsJsonAsync("/api/ocharo/post-sources/setup", new { }))).GetProperty("skipped").EnumerateArray()
            .Select(item => item.GetString()).Should().Equal("ocharo.afisha");

        var listed = (await DataAsync(await client.GetAsync("/api/post-sources/catalog"))).EnumerateArray()
            .Single(entry => entry.GetProperty("key").GetString() == "ocharo.afisha");

        listed.GetProperty("status").GetString().Should().Be("off");
        listed.GetProperty("postSources").GetArrayLength().Should().Be(1, "the entry still names its source");
        (await DataAsync(await client.PutAsJsonAsync("/api/post-sources/catalog/ocharo.afisha", new { isTurnedOn = true }))).GetProperty("status").GetString().Should().Be("on");
    }

    [Fact]
    public async Task Catalog_verb_lists_filters_and_switches_one_json_line_each()
    {
        await using var host = await StartAsync();

        var list = await VerbAsync(host.Services, "catalog");
        var off = await VerbAsync(host.Services, "catalog", "off", "marketplace.olx_uz");
        var offOnly = await VerbAsync(host.Services, "catalog", "--state", "off");
        var on = await VerbAsync(host.Services, "catalog", "on", "ocharo.afisha");
        var onOnly = await VerbAsync(host.Services, "catalog", "--state", "on");
        var unknown = await VerbAsync(host.Services, "catalog", "on", "ocharo.nothing");
        var usage = await VerbAsync(host.Services, "catalog", "--state", "sometimes");

        list.Exit.Should().Be(0, list.Error);
        Lines(list.Output).Should().ContainSingle();
        Parse(list.Output).GetProperty("entries").GetArrayLength().Should().Be(2);
        off.Exit.Should().Be(0, off.Error);
        var olx = Parse(off.Output).GetProperty("entry");
        (olx.GetProperty("key").GetString(), olx.GetProperty("status").GetString(), olx.GetProperty("updatedBy").GetString()).Should().Be(("marketplace.olx_uz", "off", "operator-key"));
        Parse(offOnly.Output).GetProperty("entries").EnumerateArray().Select(entry => entry.GetProperty("key").GetString()).Should().Equal("marketplace.olx_uz");
        on.Exit.Should().Be(0, on.Error);
        var afisha = Parse(on.Output).GetProperty("entry");
        afisha.GetProperty("status").GetString().Should().Be("on");
        afisha.GetProperty("postSources").GetArrayLength().Should().Be(1, "turning on a new entry sets up its registered source");
        Parse(onOnly.Output).GetProperty("entries").EnumerateArray().Select(entry => entry.GetProperty("key").GetString()).Should().Equal("ocharo.afisha");
        unknown.Exit.Should().Be(1);
        unknown.Error.Should().Contain("No catalog entry has the key 'ocharo.nothing'");
        unknown.Output.Should().BeEmpty();
        usage.Exit.Should().Be(2);
        usage.Error.Should().Contain("Usage: sources processing").And.Contain("sources catalog");
    }

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static JsonElement Parse(string line)
    {
        using var document = JsonDocument.Parse(Lines(line).Last());
        return document.RootElement.Clone();
    }

    private static async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            EnvironmentName = "Development",
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DB_CONNECTION"] = await PostSourcePostgres.NewDatabaseAsync(),
            ["Scfd:Operator:ApiKey"] = OperatorKey,
            ["Scfd:Worker:Enabled"] = "false",
            ["AllowedHosts"] = "localhost",
            ["Logging:LogLevel:Default"] = "Warning",
        });
        builder.WebHost.UseTestServer();
        builder.Configure();
        var host = builder.Build();
        await host.ConfigureAsync();
        await host.StartAsync();

        return host;
    }

    private static HttpClient Client(WebApplication host, string key)
    {
        var client = host.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", key);
        return client;
    }

    private static async Task<string> TenantKeyAsync(HttpClient client)
    {
        string tenant = (await DataAsync(await client.PostAsJsonAsync("/api/tenants", new { name = "Reader", slug = "reader" })))
            .GetProperty("id").GetString()!;

        return (await DataAsync(await client.PostAsJsonAsync($"/api/tenants/{tenant}/api-keys",
            new { name = "Reader", scopes = new[] { "posts:read", "pipelines:run" } }))).GetProperty("secret").GetString()!;
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        string body = await response.Content.ReadAsStringAsync();

        response.IsSuccessStatusCode.Should().BeTrue(body);
        using var document = JsonDocument.Parse(body);
        return document.RootElement.GetProperty("data").Clone();
    }

    private static async Task<(int Exit, string Output, string Error)> VerbAsync(IServiceProvider services, params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await PostSourcesVerb.RunAsync(services, args, output, error, CancellationToken.None);

        return (exit, output.ToString(), error.ToString());
    }
}
