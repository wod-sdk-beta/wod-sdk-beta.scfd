using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Scfd.Api;
using WoD.Sdk.Beta.Be.Testing;

namespace Scfd.Tests.E2E;

public sealed class ServiceAccessTests
{
    private const string Issuer = "https://identity.example.test/";
    private const string Audience = "https://harvest.example.test/";

    [Fact]
    public async Task SharedApi_ShouldServeOnlyTheGrantedTenantAndScope_WhenCalledWithAServiceToken()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("service_access");
        (string Tenant, string Subscription) haven;
        (string Tenant, string Subscription) events;
        await using (var seed = ScfdApiFixture.CreateHost(database))
        {
            using var client = seed.CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
            haven = await SubscriptionAsync(client, seed.Services, "haven");
            events = await SubscriptionAsync(client, seed.Services, "events");
        }

        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "test-signing-key" };
        var grants = new Dictionary<string, object>
        {
            ["operator"] = new { isOperator = true, scopes = new[] { "tenants:manage" } },
            ["haven"] = new { tenantId = haven.Tenant, scopes = new[] { "events:read" } },
            ["events"] = new { tenantId = events.Tenant, scopes = new[] { "events:read" } },
        };
        await using var api = new WebApiTestHost<Program>
        {
            ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseSettings:ConnectionString"] = database,
                ["Scfd:Worker:Enabled"] = "false",
                ["Scfd:Operator:ApiKey"] = ScfdApiFixture.OperatorKey,
                ["Scfd:ServiceAccess:Enabled"] = "true",
                ["Scfd:ServiceAccess:Authority"] = Issuer,
                ["Scfd:ServiceAccess:Audience"] = Audience,
                ["Scfd:ServiceAccess:ClientGrantsJson"] = JsonSerializer.Serialize(grants),
            }),
            ConfigureServicesHook = services =>
            {
                services.AddFakeFiles();
                services.PostConfigure<JwtBearerOptions>("HarvestService", options =>
                {
                    var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                    configuration.SigningKeys.Add(key);
                    options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
                });
            },
        };

        using var apiClient = api.CreateClient();
        string havenFeed = $"/api/subscriptions/{haven.Subscription}/events";
        string eventsFeed = $"/api/subscriptions/{events.Subscription}/events";
        await ExpectAsync(apiClient, "/", HttpStatusCode.NotFound);
        await ExpectAsync(apiClient, "/api/identity/session", HttpStatusCode.NotFound);
        apiClient.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        await ExpectAsync(apiClient, "/api/tenants", HttpStatusCode.Unauthorized);
        apiClient.DefaultRequestHeaders.Remove("X-Api-Key");

        SetToken("haven", "harvest.events-read harvest.tenants-manage");
        await ExpectAsync(apiClient, havenFeed, HttpStatusCode.OK);
        await ExpectAsync(apiClient, eventsFeed, HttpStatusCode.NotFound);
        await ExpectAsync(apiClient, "/api/tenants", HttpStatusCode.Forbidden);
        using (var listed = JsonDocument.Parse(await apiClient.GetStringAsync("/api/subscriptions")))
            listed.RootElement.GetProperty("data").EnumerateArray().Select(row => row.GetProperty("id").GetString()).Should().Equal(haven.Subscription);
        SetToken("events", "harvest.events-read");
        await ExpectAsync(apiClient, eventsFeed, HttpStatusCode.OK);
        await ExpectAsync(apiClient, havenFeed, HttpStatusCode.NotFound);
        SetToken("events", "events.read");
        await ExpectAsync(apiClient, eventsFeed, HttpStatusCode.Forbidden);
        SetToken("operator", "harvest.tenants-manage");
        await ExpectAsync(apiClient, "/api/tenants", HttpStatusCode.OK);
        SetToken("operator", "harvest.events-read");
        await ExpectAsync(apiClient, "/api/tenants", HttpStatusCode.Forbidden);

        SetToken("haven", "harvest.events-read", audience: Audience.TrimEnd('/'));
        await ExpectAsync(apiClient, havenFeed, HttpStatusCode.Unauthorized);
        SetToken("haven", "harvest.events-read", issuer: "https://other.example.test/");
        await ExpectAsync(apiClient, havenFeed, HttpStatusCode.Unauthorized);
        SetToken("haven", "harvest.events-read", expired: true);
        await ExpectAsync(apiClient, havenFeed, HttpStatusCode.Unauthorized);
        SetToken("haven", "harvest.events-read", browserSession: true);
        await ExpectAsync(apiClient, havenFeed, HttpStatusCode.Forbidden);

        void SetToken(
            string clientId,
            string scope,
            string audience = Audience,
            string issuer = Issuer,
            bool expired = false,
            bool browserSession = false)
        {
            var now = DateTime.UtcNow;
            var claims = new Dictionary<string, object> { ["sub"] = clientId, ["client_id"] = clientId, ["scope"] = scope };
            if (browserSession)
                claims.Add("sid", "a-user-session");
            var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = issuer,
                Audience = audience,
                TokenType = "at+jwt",
                Claims = claims,
                NotBefore = now.AddMinutes(-5),
                Expires = expired ? now.AddMinutes(-2) : now.AddMinutes(5),
                SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256),
            });
            apiClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }

    private static async Task<(string Tenant, string Subscription)> SubscriptionAsync(
        HttpClient client,
        IServiceProvider services,
        string slug)
    {
        string tenantId = await RegisterAsync("/api/tenants", new { slug, name = slug });
        string contentSourceId = (await new HostSourceDeclarer(services).DeclareSiteAsync(slug + ".example.test")).Id.ToString();
        string pipelineId = await RegisterAsync("/api/pipelines", new { contentSourceId });

        return (tenantId, await RegisterAsync("/api/subscriptions", new { tenantId, pipelineId, backfill = "none" }));

        async Task<string> RegisterAsync(string path, object payload)
        {
            using var response = await client.PostAsJsonAsync(path, payload);

            response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());

            var json = await response.Content.ReadFromJsonAsync<JsonElement>();

            return json.GetProperty("data").GetProperty("id").GetString()!;
        }
    }

    private static async Task ExpectAsync(
        HttpClient client,
        string path,
        HttpStatusCode status)
    {
        using var response = await client.GetAsync(path);

        response.StatusCode.Should().Be(status, await response.Content.ReadAsStringAsync());
    }
}
