using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Testing;
using RealEstateProgram = Scfd.RealEstate.Api.Program;

namespace Scfd.Tests.E2E;

/// <summary>The hosts refuse a combined or numeric non-<c>[Flags]</c> enum value, in a body or query: 400.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class StrictEnumInputEndpointTests(ScfdApiFixture fixture)
{
    [Theory]
    [InlineData("\"off,gaps\"")]
    [InlineData("\"gaps,full\"")]
    [InlineData("1")]
    public async Task DeclarePipeline_ShouldAnswerBadRequestAndStoreNothing_WhenTheAiSwitchHoldsNoSingleName(string ai)
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var contentSourceId = await DeclareContentSourceAsync();

        await ExpectAsync(PostRawAsync(client, "/api/pipelines", Pipeline(contentSourceId, ai)), HttpStatusCode.BadRequest);

        var response = await PostRawAsync(client, "/api/pipelines", Pipeline(contentSourceId, "\"gaps\""));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var declared = await DataAsync(response);
        declared.GetProperty("aiModeType").GetString().Should().Be("gaps");
    }

    [Theory]
    [InlineData("envelope.type", "\"event,listing\"")]
    [InlineData("envelope.type", "1")]
    [InlineData("capture.roleType", "\"primary,alternate\"")]
    [InlineData("capture.roleType", "1")]
    [InlineData("envelope.extraction.tiersRun", "[\"deterministic,rules\"]")]
    [InlineData("envelope.extraction.tiersRun", "[1]")]
    public async Task Capture_ShouldAnswerBadRequestAndStoreNothing_WhenACoreReadEnumFieldHoldsNoSingleName(string path, string refused)
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var contentSourceId = await DeclareContentSourceAsync();
        var url = $"https://{contentSourceId}.example/post";

        await ExpectAsync(PostRawAsync(client, "/api/posts/captures", Capture(contentSourceId, url, path, refused)), HttpStatusCode.BadRequest);

        await using var connection = new NpgsqlConnection(Database());
        await connection.OpenAsync();
        await using var count = new NpgsqlCommand("SELECT count(*) FROM scfd.captures WHERE request_url=@url", connection);
        count.Parameters.AddWithValue("url", url);
        (await count.ExecuteScalarAsync()).Should().Be(0L);

        // The same capture with one name is stored, so the refusal above was the combined or numeric value.
        var single = path switch
        {
            "envelope.type" => "\"event\"",
            "capture.roleType" => "\"primary\"",
            _ => "[\"deterministic\"]",
        };
        await ExpectAsync(PostRawAsync(client, "/api/posts/captures", Capture(contentSourceId, url, path, single)), HttpStatusCode.OK);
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
            ConfigureServicesHook = fakeFiles => fakeFiles.AddFakeFiles(),
        };
        using var reader = realEstate.CreateClient();
        reader.DefaultRequestHeaders.Add("X-Api-Key", key.GetProperty("secret").GetString());

        await ExpectAsync(reader.GetAsync($"/api/apartments/search?transactionType={Uri.EscapeDataString(transaction)}"), HttpStatusCode.BadRequest);

        // One name still filters, so the refusal above was the combined or numeric value.
        await ExpectAsync(reader.GetAsync("/api/apartments/search?transactionType=sale"), HttpStatusCode.OK);
    }

    private static string Pipeline(string contentSourceId, string ai) => $$"""{"contentSourceId":"{{contentSourceId}}","aiModeType":{{ai}}}""";

    private static string Capture(string contentSourceId, string url, string path, string value)
    {
        var request = JsonNode.Parse($$"""
            {
              "contentSourceId": "{{contentSourceId}}",
              "capture": {
                "externalKey": "{{url}}", "url": "{{url}}", "requestUrl": "{{url}}", "finalUrl": "{{url}}", "httpStatus": 200,
                "capturedAtUtc": "{{ScfdApiFixture.StartsAt:O}}", "body": "{{Convert.ToBase64String("Flat"u8)}}",
                "contentProjection": "Flat", "contentType": "text/plain"
              },
              "envelope": {
                "schema": "wod.post.v1", "type": "event", "title": "Flat", "text": "Flat",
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

    private async Task<string> DeclareContentSourceAsync()
    {
        using var scope = fixture.Host.Services.CreateScope();
        var declarer = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().Declarer();
        var host = "strict-" + Unique() + ".example";
        var source = (await declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await declarer.PublisherKeyAsync(host) },
        })).ValueOrThrow();

        return source.Id.ToString();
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
