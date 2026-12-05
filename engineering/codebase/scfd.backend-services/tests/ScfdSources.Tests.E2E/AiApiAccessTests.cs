using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using AwesomeAssertions;
using ScfdAdapters.Tests.Shared;
using Scfd.Api.Configurations;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using WoW.Two.Sdk.Beta.Be.Ai.Providers;
using WoW.Two.Sdk.Beta.Be.Ai.Testing.Providers;

namespace ScfdSources.Tests.E2E;

/// <summary>The AI module's API under <c>api/ai</c> serves SCFD operators only: a tenant's service token is refused even
/// when it lists an <c>ai.*</c> scope, because the group's operator policy and each route's scope must both pass.</summary>
public sealed class AiApiAccessTests
{
    private const string OperatorKey = "hv_AiApiAccessOperator0000000000000";
    private const string Issuer = "https://identity.example.test/";
    private const string Audience = "https://scfd.example.test/";

    [Fact]
    public async Task Ai_api_refuses_a_tenant_token_with_ai_scopes_and_serves_the_operator()
    {
        string database = await PostSourcePostgres.NewDatabaseAsync();
        string tenantId;
        await using (var seed = await StartAsync(database, new Dictionary<string, string?>()))
        {
            using var client = seed.GetTestClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", OperatorKey);
            using var created = await client.PostAsJsonAsync("/api/tenants", new { name = "Haven", slug = "haven" });

            created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
            tenantId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("id").GetString()!;
        }

        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "ai-api-access" };
        var grants = new Dictionary<string, object>
        {
            ["operator"] = new { isOperator = true, scopes = new[] { "tenants:manage" } },
            ["haven"] = new { tenantId, scopes = new[] { "posts:read" } },
        };
        await using var host = await StartAsync(database, new Dictionary<string, string?>
        {
            ["Scfd:ServiceAccess:Enabled"] = "true",
            ["Scfd:ServiceAccess:Authority"] = Issuer,
            ["Scfd:ServiceAccess:Audience"] = Audience,
            ["Scfd:ServiceAccess:ClientGrantsJson"] = JsonSerializer.Serialize(grants),
        }, services => services.PostConfigure<JwtBearerOptions>("HarvestService", options =>
        {
            var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
            configuration.SigningKeys.Add(key);
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
        }));
        using var api = host.GetTestClient();

        Authorize(api, key, "haven", "harvest.posts-read ai.read ai.run ai.prompts-manage ai.evals-manage");
        await ExpectAsync(api, "/api/post-sources", HttpStatusCode.OK, "the tenant token is a live SCFD caller");
        await ExpectAsync(api, "/api/ai/usecases", HttpStatusCode.Forbidden, "a tenant never reaches the AI API, whatever ai.* scope it lists");
        await ExpectAsync(api, "/api/ai/inferences", HttpStatusCode.Forbidden, "the inference log holds every tenant's post text");

        Authorize(api, key, "operator", "harvest.tenants-manage");
        await ExpectAsync(api, "/api/ai/usecases", HttpStatusCode.OK, "an operator holds every ai.* scope");

        Authorize(api, key, "operator", "harvest.posts-read ai.read");
        await ExpectAsync(api, "/api/ai/usecases", HttpStatusCode.Forbidden, "an operator token without its granted scope is no live caller");

        api.DefaultRequestHeaders.Authorization = null;
        await ExpectAsync(api, "/api/ai/usecases", HttpStatusCode.Unauthorized, "no token");
    }

    private static async Task<WebApplication> StartAsync(string database, Dictionary<string, string?> settings,
        Action<IServiceCollection>? services = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            EnvironmentName = "Development",
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DB_CONNECTION"] = database,
            ["Scfd:Operator:ApiKey"] = OperatorKey,
            ["Scfd:Worker:Enabled"] = "false",
            ["AllowedHosts"] = "localhost",
            ["Logging:LogLevel:Default"] = "Warning",
            ["Scfd:Processing:Ai:Enabled"] = "true",
        });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.WebHost.UseTestServer();
        builder.Configure();
        builder.Services.AddSingleton<IAiModelCaller>(new ScriptedAiModelCaller());
        services?.Invoke(builder.Services);
        var host = builder.Build();
        await host.ConfigureAsync();
        await host.StartAsync();

        return host;
    }

    private static void Authorize(HttpClient client, SecurityKey key, string clientId, string scope)
    {
        var now = DateTime.UtcNow;
        string token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            TokenType = "at+jwt",
            Claims = new Dictionary<string, object> { ["sub"] = clientId, ["client_id"] = clientId, ["scope"] = scope },
            NotBefore = now.AddMinutes(-5),
            Expires = now.AddMinutes(5),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256),
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    private static async Task ExpectAsync(HttpClient client, string path, HttpStatusCode status, string because)
    {
        using var response = await client.GetAsync(path);

        response.StatusCode.Should().Be(status, $"{because}: {await response.Content.ReadAsStringAsync()}");
    }
}
