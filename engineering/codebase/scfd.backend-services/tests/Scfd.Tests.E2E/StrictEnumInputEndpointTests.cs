using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Testing;
using RealEstateProgram = Scfd.RealEstate.Api.Program;

namespace Scfd.Tests.E2E;

/// <summary>The hosts refuse a comma-combined or numeric value for an enum without <c>[Flags]</c>, in a body and in a query,
/// with a 400 and nothing stored; a single name still binds.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class StrictEnumInputEndpointTests(ScfdApiFixture fixture)
{
    [Theory]
    [InlineData("\"site,page\"")]
    [InlineData("\"page,structured\"")]
    [InlineData("1")]
    public async Task RegisterPostSource_ShouldAnswerBadRequestAndStoreNothing_WhenTheFamilyHoldsNoSingleName(string family)
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var host = "family-" + Unique() + ".example";

        await ExpectAsync(PostRawAsync(client, "/api/post-sources", PostSource(family, host)), HttpStatusCode.BadRequest);

        // The same source with one name is stored, so it was the family the refusal above named and nothing was stored.
        await ExpectAsync(PostRawAsync(client, "/api/post-sources", PostSource("\"site\"", host)), HttpStatusCode.Created);
    }

    [Theory]
    [InlineData("\"off,gaps\"")]
    [InlineData("\"gaps,full\"")]
    [InlineData("1")]
    public async Task DeclarePipeline_ShouldAnswerBadRequestAndStoreNothing_WhenTheAiSwitchHoldsNoSingleName(string ai)
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var postSourceId = await RegisterPostSourceAsync(client);

        await ExpectAsync(PostRawAsync(client, "/api/pipelines", Pipeline(postSourceId, ai)), HttpStatusCode.BadRequest);

        var response = await PostRawAsync(client, "/api/pipelines", Pipeline(postSourceId, "\"gaps\""));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var declared = await DataAsync(response);
        declared.GetProperty("ai").GetString().Should().Be("gaps");
    }

    [Theory]
    [InlineData("envelope.kind", "\"event,listing\"")]
    [InlineData("envelope.kind", "1")]
    [InlineData("capture.role", "\"primary,alternate\"")]
    [InlineData("capture.role", "1")]
    [InlineData("envelope.extraction.tiersRun", "[\"deterministic,rules\"]")]
    [InlineData("envelope.extraction.tiersRun", "[1]")]
    public async Task Capture_ShouldAnswerBadRequestAndStoreNothing_WhenACoreReadEnumFieldHoldsNoSingleName(string path, string refused)
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var postSourceId = await RegisterPostSourceAsync(client);
        var url = $"https://{postSourceId}.example/post";

        await ExpectAsync(PostRawAsync(client, "/api/posts/captures", Capture(postSourceId, url, path, refused)), HttpStatusCode.BadRequest);

        await using var connection = new NpgsqlConnection(Database());
        await connection.OpenAsync();
        await using var count = new NpgsqlCommand("SELECT count(*) FROM scfd.captures WHERE request_url=@url", connection);
        count.Parameters.AddWithValue("url", url);
        (await count.ExecuteScalarAsync()).Should().Be(0L);

        // The same capture with one name is stored, so the refusal above was the combined or numeric value.
        var single = path switch
        {
            "envelope.kind" => "\"event\"",
            "capture.role" => "\"primary\"",
            _ => "[\"deterministic\"]",
        };
        await ExpectAsync(PostRawAsync(client, "/api/posts/captures", Capture(postSourceId, url, path, single)), HttpStatusCode.OK);
        (await count.ExecuteScalarAsync()).Should().Be(1L);
    }

    [Theory]
    [InlineData("sale,exchange")]
    [InlineData("rent,sale")]
    [InlineData("1")]
    public async Task ApartmentSearch_ShouldAnswerBadRequest_WhenTheTransactionQueryHoldsNoSingleName(string transaction)
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var tenant = await DataAsync(await PostRawAsync(operatorClient, "/api/tenants",
            JsonSerializer.Serialize(new { slug = "strict-" + Unique(), name = "Strict enum reader" })));
        var key = await DataAsync(await PostRawAsync(operatorClient, $"/api/tenants/{tenant.GetProperty("id").GetString()}/api-keys",
            JsonSerializer.Serialize(new { name = "strict-reader", scopes = new[] { "posts:read" } })));
        await using var realEstate = new WebApiTestHost<RealEstateProgram>
        {
            ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseSettings:ConnectionString"] = Database(),
                ["Scfd:Operator:ApiKey"] = ScfdApiFixture.OperatorKey,
                ["AllowedHosts"] = "localhost",
                ["Logging:LogLevel:Default"] = "Warning",
            }),
        };
        using var reader = realEstate.CreateClient();
        reader.DefaultRequestHeaders.Add("X-Api-Key", key.GetProperty("secret").GetString());

        await ExpectAsync(reader.GetAsync($"/api/apartments/search?transaction={Uri.EscapeDataString(transaction)}"), HttpStatusCode.BadRequest);

        // One name still filters, so the refusal above was the combined or numeric value.
        await ExpectAsync(reader.GetAsync("/api/apartments/search?transaction=sale"), HttpStatusCode.OK);
    }

    private static string PostSource(string family, string host) =>
        $$"""{"family":{{family}},"handle":"{{host}}","posture":"ownFetch"}""";

    private static string Pipeline(string postSourceId, string ai) => $$"""{"postSourceId":"{{postSourceId}}","ai":{{ai}}}""";

    private static string Capture(string postSourceId, string url, string path, string value)
    {
        var request = JsonNode.Parse($$"""
            {
              "postSourceId": "{{postSourceId}}",
              "capture": {
                "externalKey": "{{url}}", "url": "{{url}}", "requestUrl": "{{url}}", "finalUrl": "{{url}}", "httpStatus": 200,
                "capturedAtUtc": "{{DateTimeOffset.UtcNow:O}}", "body": "{{Convert.ToBase64String("Flat"u8)}}",
                "contentProjection": "Flat", "contentType": "text/plain"
              },
              "envelope": {
                "schema": "wow2.post.v1", "kind": "event", "title": "Flat", "text": "Flat",
                "extraction": { "normVersion": "norm@1", "rulesVersion": "rules@1", "tiersRun": ["deterministic", "rules"] }
              }
            }
            """)!;
        var steps = path.Split('.');
        var parent = request;
        foreach (var step in steps[..^1])
            parent = parent[step]!;
        parent[steps[^1]] = JsonNode.Parse(value);

        return request.ToJsonString();
    }

    private string Database() => fixture.Host.Services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"]!;

    private static async Task<string> RegisterPostSourceAsync(HttpClient client)
    {
        var source = await DataAsync(await PostRawAsync(client, "/api/post-sources", PostSource("\"site\"", "strict-" + Unique() + ".example")));

        return source.GetProperty("id").GetString()!;
    }

    private static Task<HttpResponseMessage> PostRawAsync(HttpClient client, string path, string json) =>
        client.PostAsync(path, new StringContent(json, Encoding.UTF8, "application/json"));

    private static async Task ExpectAsync(Task<HttpResponseMessage> request, HttpStatusCode status)
    {
        using var response = await request;

        response.StatusCode.Should().Be(status, await response.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using (response)
        {
            var content = await response.Content.ReadAsStringAsync();

            response.IsSuccessStatusCode.Should().BeTrue(content);

            return JsonDocument.Parse(content).RootElement.GetProperty("data").Clone();
        }
    }

    private static string Unique() => Guid.NewGuid().ToString("N")[..12];
}
