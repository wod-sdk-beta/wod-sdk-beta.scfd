using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Console;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Realtime;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using Scfd.Tests.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Protocols;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Identity.Bff;
using static Scfd.Tests.Shared.ApiResponses;

namespace Scfd.Tests.E2E;

/// <summary>Exercises real BFF cookies, PostgreSQL sessions, CSRF and organization-scoped SCFD access.</summary>
public sealed class IdentityConsoleTests : IAsyncLifetime
{
    private readonly Guid _organization = Guid.NewGuid();
    private readonly string _keys = Path.Combine(Path.GetTempPath(), "harvest-identity-" + Guid.NewGuid().ToString("N"));
    private readonly string _operator = Guid.NewGuid().ToString("D");
    private WebApplication _host = null!;
    private TestDatabase _database = null!;
    private Guid _tenant;
    private Guid _foreignTenant;

    public async Task InitializeAsync()
    {
        _database = await ScfdTestDatabase.CreateMigratedAsync("identity_console");
        var organizationKey = _organization.ToString("D");
        var configuredTenant = Guid.NewGuid();
        var settings = new Dictionary<string, string?>
        {
            ["DatabaseSettings:ConnectionString"] = _database,
            [HostConfiguration.OperatorApiKeySetting] = ScfdApiFixture.OperatorKey,
            ["Scfd:Console:IsIdentityEnabled"] = "true",
            ["Scfd:Console:OperatorSubjectIds:0"] = _operator,
            [$"Scfd:Console:OrganizationTenants:{organizationKey.ToUpperInvariant()}"] = configuredTenant.ToString("D"),
            ["Identity:Client:Authority"] = "https://identity.example.test/",
            ["Identity:Client:ClientId"] = "harvest-tests",
            ["Identity:Client:ClientSecret"] = "test-only-client-secret",
            ["Identity:Client:CookieName"] = "__Host-harvest-tests",
            ["DataProtection:KeysPath"] = _keys,
            ["Scfd:Worker:Enabled"] = "false",
            ["Logging:LogLevel:Default"] = "Warning",
        };
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.WebHost.UseTestServer();
        builder.Configure();
        builder.Services.AddFakeFiles();
        builder.Services.PostConfigure<OpenIdConnectOptions>(BffAuthenticationSchemeConstants.OpenIdConnect, options =>
        {
            options.Configuration = new OpenIdConnectConfiguration
            {
                Issuer = "https://identity.example.test/",
                AuthorizationEndpoint = "https://identity.example.test/connect/authorize",
                TokenEndpoint = "https://identity.example.test/connect/token",
                EndSessionEndpoint = "https://identity.example.test/connect/endsession",
            };
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(options.Configuration);
        });
        _host = builder.Build();
        await _host.ConfigureAsync();
        await _host.StartAsync();
        using var scope = _host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        _tenant = (await registry.RegisterTenantAsync(new() { Slug = "own", Name = "Own" })).ValueOrThrow().Id;
        _foreignTenant = (await registry.RegisterTenantAsync(new() { Slug = "other", Name = "Other" })).ValueOrThrow().Id;
        var bindings = _host.Services.GetRequiredService<IOptions<ScfdConsoleOptions>>().Value.OrganizationTenants;
        bindings.Should().Contain(organizationKey, configuredTenant);
        bindings[organizationKey] = _tenant;
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
        await _database.DisposeAsync();
    }

    [Fact]
    public async Task AnonymousConsole_ShouldExposeSignIn_WithoutGrantingRegistryAccess()
    {
        using var client = Client();
        var access = await DataAsync(await client.GetAsync("/api/console/access"));

        access.GetProperty("isIdentityEnabled").GetBoolean().Should().BeTrue();
        access.GetProperty("hasAccess").GetBoolean().Should().BeFalse();
        (await DataAsync(await client.GetAsync("/api/identity/session"))).GetProperty("isAuthenticated").GetBoolean().Should().BeFalse();
        (await client.GetAsync("/api/tenants")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var signIn = await client.GetAsync("/api/identity/sign-in?returnUrl=%2F");

        signIn.StatusCode.Should().Be(HttpStatusCode.Redirect, await signIn.Content.ReadAsStringAsync());
        signIn.Headers.Location!.AbsoluteUri.Should().StartWith("https://identity.example.test/connect/authorize?")
            .And.Contain("code_challenge=").And.Contain("code_challenge_method=S256");
    }

    [Fact]
    public async Task BoundSession_ShouldReadOnlyItsOwnTenant()
    {
        using var client = await SessionAsync(_organization, "pipelines:read", "posts:read", "events:read");
        var tenants = await DataAsync(await client.GetAsync("/api/tenants"));

        tenants.EnumerateArray().Select(row => row.GetProperty("id").GetGuid()).Should().Equal(_tenant);

        (await client.GetAsync($"/api/tenants/{_foreignTenant}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetAsync($"/api/pipelines")).StatusCode.Should().Be(HttpStatusCode.OK, "pipelines belong to the one shared pool");
        (await client.GetAsync("/api/subscriptions")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/subscriptions?tenantId={_foreignTenant}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SessionWrites_ShouldRequireCsrf()
    {
        using var client = await SessionAsync(Guid.NewGuid(), [], _operator);
        using var withoutCsrf = await PostAsync(client, "/api/tenants", """{"slug":"csrf-refused","name":"Csrf refused"}""");

        withoutCsrf.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        client.DefaultRequestHeaders.Add("X-Csrf-Token", await CsrfAsync(client));

        (await PostAsync(client, "/api/tenants", """{"slug":"csrf-accepted","name":"Csrf accepted"}""")).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task ReadOnlySession_ShouldBeForbiddenWrites_EvenWithValidCsrf()
    {
        using var client = await SessionAsync(_organization, "pipelines:read", "posts:read");
        client.DefaultRequestHeaders.Add("X-Csrf-Token", await CsrfAsync(client));

        (await PostAsync(client, "/api/subscriptions", "{}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task OrganizationOwner_ShouldNeverBecomeARegistryOperator()
    {
        using var client = await SessionAsync(_organization, [.. ScfdScopeConstants.All]);
        client.DefaultRequestHeaders.Add("X-Csrf-Token", await CsrfAsync(client));

        (await PostAsync(client, "/api/tenants", """{"slug":"unauthorized","name":"Unauthorized"}""")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetAsync($"/api/tenants/{_tenant}/api-keys")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await PostAsync(client, "/api/posts/captures", "{}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await PostAsync(client, "/api/post-merges", "{}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UnboundOrganization_ShouldHaveNoScfdAccess()
    {
        using var client = await SessionAsync(Guid.NewGuid(), "pipelines:read", "sources:manage");

        (await client.GetAsync("/api/pipelines")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var access = await DataAsync(await client.GetAsync("/api/console/access"));

        access.GetProperty("hasAccess").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task InvalidServiceKey_ShouldNotFallBackToAnAuthenticatedCookie()
    {
        using var client = await SessionAsync(_organization, "pipelines:read");
        client.DefaultRequestHeaders.Add("X-Api-Key", "hv_invalid");
        (await client.GetAsync("/api/pipelines")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ServiceOperator_ShouldStillWorkWithoutABrowserCookieOrCsrf()
    {
        using var client = Client();
        client.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        (await PostAsync(client, "/api/tenants", """{"slug":"service-created","name":"Service"}""")).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task ExplicitPlatformOperator_ShouldManageTenants()
    {
        using var client = await SessionAsync(Guid.NewGuid(), [], _operator);
        var access = await DataAsync(await client.GetAsync("/api/console/access"));

        access.GetProperty("isOperator").GetBoolean().Should().BeTrue();


        client.DefaultRequestHeaders.Add("X-Csrf-Token", await CsrfAsync(client));

        (await PostAsync(client, "/api/tenants", """{"slug":"console-created","name":"Console"}""")).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Hub_ShouldPushRunChanged_OverAWebSocket_ToASessionThatMayReadRuns()
    {
        using var admin = await SessionAsync(Guid.NewGuid(), [], _operator);
        admin.DefaultRequestHeaders.Add("X-Csrf-Token", await CsrfAsync(admin));
        using var reader = await SessionAsync(_organization, "pipelines:read");
        using var postsOnly = await SessionAsync(_organization, "posts:read");
        using var anonymous = Client();
        var source = await new HostSourceDeclarer(_host.Services).DeclareSiteAsync("feed.example");
        var pipeline = await DataAsync(await PostAsync(admin, "/api/pipelines", $$"""{"contentSourceId":"{{source.Id}}"}"""));
        var pipelineId = pipeline.GetProperty("id").GetString()!;
        // A run queued before the listener holds its LISTEN would announce nothing.
        await _host.Services.GetRequiredService<PostgresRunChangeFeed>().Listening.WaitAsync(TimeSpan.FromSeconds(10));
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var connection = BrowserHub(reader);
        connection.On<JsonElement>("RunChanged", message => received.TrySetResult(message.Clone()));
        await connection.StartAsync();

        var run = await DataAsync(await PostAsync(admin, "/api/runs", $$"""{"pipelineId":"{{pipelineId}}"}"""));
        var message = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));

        message.GetProperty("runId").GetGuid().Should().Be(run.GetProperty("id").GetGuid());
        message.GetProperty("pipelineId").GetString().Should().Be(pipelineId);
        await using var forbidden = BrowserHub(postsOnly);
        await using var signedOut = BrowserHub(anonymous);
        await forbidden.Invoking(hub => hub.StartAsync()).Should().ThrowAsync<Exception>().WithMessage("*403*");
        await signedOut.Invoking(hub => hub.StartAsync()).Should().ThrowAsync<Exception>().WithMessage("*401*");
    }

    /// <summary>A browser adds a same-site cookie to no socket another site opens; without it the hub refuses.</summary>
    [Fact]
    public async Task SessionCookie_ShouldBeSameSite_SoAnotherSitesPageOpensNoHubSocketWithIt()
    {
        var attributes = (await SetCookieAsync(_organization, ["pipelines:read"], _operator)).Split("; ").Skip(1);

        attributes.Should().Contain(["samesite=lax", "secure", "httponly"]);
    }

    /// <summary>Connects as the console's page does: one WebSocket with no negotiate, the session's cookie on it.</summary>
    /// <param name="session">The client whose cookie the socket carries, if it holds one.</param>
    private HubConnection BrowserHub(HttpClient session)
    {
        var server = _host.GetTestServer();
        var cookie = session.DefaultRequestHeaders.TryGetValues("Cookie", out var values) ? values.Single() : null;

        return new HubConnectionBuilder().WithUrl(new Uri(session.BaseAddress!, ScfdHubServiceExtensions.HubPath), options =>
        {
            options.Transports = HttpTransportType.WebSockets;
            options.SkipNegotiation = true;
            options.WebSocketFactory = async (context, cancellationToken) =>
            {
                var socket = server.CreateWebSocketClient();
                socket.ConfigureRequest = request =>
                {
                    if (cookie is not null)
                        request.Headers.Cookie = cookie;
                };
                return await socket.ConnectAsync(context.Uri, cancellationToken);
            };
        }).Build();
    }

    private HttpClient Client()
    {
        var client = _host.GetTestClient();
        client.BaseAddress = new Uri("https://localhost");
        return client;
    }

    // The test starts at the validated-principal boundary through the real BFF cookies, session store and CSRF.
    private Task<HttpClient> SessionAsync(Guid organization, params string[] scopes)
    {
        return SessionAsync(organization, scopes, Guid.NewGuid().ToString("D"));
    }

    private async Task<HttpClient> SessionAsync(
        Guid organization,
        string[] scopes,
        string subject)
    {
        var client = Client();
        client.DefaultRequestHeaders.Add("Cookie", (await SetCookieAsync(organization, scopes, subject)).Split(';')[0]);
        return client;
    }

    /// <summary>Signs a session in and returns the cookie as the host sets it, attributes included.</summary>
    private async Task<string> SetCookieAsync(
        Guid organization,
        string[] scopes,
        string subject)
    {
        using var services = _host.Services.CreateScope();
        var context = new DefaultHttpContext { RequestServices = services.ServiceProvider };
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("localhost");
        var claims = new List<Claim>
        {
            new("sub", subject), new("sid", Guid.NewGuid().ToString()), new("name", "Reviewer"),
            new("org_id", organization.ToString("D")), new("org_role", organization.ToString("D") + ":owner"),
        };
        claims.AddRange(scopes.Select(scope => new Claim("org_permission", organization.ToString("D") + ":harvest:" + scope)));
        await context.SignInAsync(BffAuthenticationSchemeConstants.Cookie,
            new ClaimsPrincipal(new ClaimsIdentity(claims, BffAuthenticationSchemeConstants.Cookie)), new AuthenticationProperties());
        return context.Response.Headers.SetCookie.Single()!;
    }

    private static async Task<string> CsrfAsync(HttpClient client)
    {
        return (await DataAsync(await client.GetAsync("/api/identity/session"))).GetProperty("csrfToken").GetString()!;
    }

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string path,
        string body)
    {
        return client.PostAsync(path, new StringContent(body, Encoding.UTF8, "application/json"));
    }
}
