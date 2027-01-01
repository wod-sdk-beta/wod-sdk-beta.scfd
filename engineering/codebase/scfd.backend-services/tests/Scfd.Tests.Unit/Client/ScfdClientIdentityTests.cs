using System.Buffers.Text;
using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Scfd.Client;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Client.Runs;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Http.Auth.OAuth2;
using WoD.Sdk.Beta.Be.Identity.Testing;

namespace Scfd.Tests.Unit.Client;

/// <summary>The client's credential: an Identity client-credentials token, or the API key, on every broker.</summary>
public sealed class ScfdClientIdentityTests : IDisposable
{
    private const string ClientId = "events";
    private const string Resource = "https://scfd.test/";
    private static readonly Uri Root = new("https://scfd.test");

    private readonly FakeTokenIssuer _issuer = new();
    private readonly ScfdHandler _service = new();

    [Fact]
    public async Task Pull_ShouldSendAClientCredentialsToken_ForTheServiceRoot()
    {
        await using var provider = Provider(options => options.Identity = Identity());

        await provider.GetRequiredService<IDeliveryBroker>().PullAsync(Guid.NewGuid());

        var call = _service.Calls.Single();
        call.ApiKey.Should().BeNull();
        var claims = Claims(call.Bearer);
        claims.GetProperty("sub").GetString().Should().Be(ClientId);
        claims.GetProperty("aud").GetString().Should().Be(Resource, "the resource defaults to the service root with its slash");
        claims.GetProperty("scope").GetString().Should().Be("harvest.events-read");
    }

    [Fact]
    public async Task EveryBroker_ShouldTakeTheSameToken_WhenAddScfdClientNamesIdentity()
    {
        await using var provider = Provider(options => options.Identity = Identity());

        await provider.GetRequiredService<IRegistrationBroker>().GetAllTenantsAsync();
        await provider.GetRequiredService<IRunBroker>().GetAsync(Guid.NewGuid());
        await provider.GetRequiredService<IDeliveryBroker>().PullAsync(Guid.NewGuid());

        _service.Calls.Should().HaveCount(3).And.OnlyContain(call => call.Bearer != null && call.ApiKey == null);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EveryBroker_ShouldSendAToken_WhicheverRegistrationRunsFirst(bool isClientFirst)
    {
        var services = new ServiceCollection().AddLogging();

        void AddClient()
        {
            services
                .AddScfdClient(options =>
                {
                    options.BaseAddress = Root;
                    options.Identity = Identity();
                })
                .ConfigurePrimaryHttpMessageHandler(() => _service);
        }

        if (isClientFirst)
            AddClient();
        services.AddScfdDataClient();
        services.AddScfdRunClient();
        if (!isClientFirst)
            AddClient();
        await using var provider = WithFakes(services);

        await provider.GetRequiredService<IRegistrationBroker>().GetAllTenantsAsync();
        await provider.GetRequiredService<IRunBroker>().GetAsync(Guid.NewGuid());
        await provider.GetRequiredService<IDeliveryBroker>().PullAsync(Guid.NewGuid());

        _service.Calls.Should().HaveCount(3).And.OnlyContain(call => call.Bearer != null && call.ApiKey == null);
    }

    [Fact]
    public async Task Pull_ShouldSendTheApiKey_WhenTheClientHasOne()
    {
        await using var provider = Provider(options => options.ApiKey = "hv_UnitTestKey000000000000000000000");

        await provider.GetRequiredService<IDeliveryBroker>().PullAsync(Guid.NewGuid());

        _service.Calls.Single().Should().Be(new ScfdCall(null, "hv_UnitTestKey000000000000000000000"));
    }

    [Fact]
    public void Options_ShouldFailValidation_WhenBothApiKeyAndIdentityAreSet()
    {
        using var provider = Provider(options =>
        {
            options.ApiKey = "hv_UnitTestKey000000000000000000000";
            options.Identity = Identity();
        });

        FluentActions.Invoking(() => provider.GetRequiredService<IOptions<ScfdClientOptions>>().Value)
            .Should().Throw<OptionsValidationException>()
            .WithMessage("*set ApiKey or Identity, not both*");
    }

    [Fact]
    public void ToIdentityScope_ShouldNameEveryScopeUnderTheHarvestResource()
    {
        ScfdScopeConstants.All.Select(ScfdScopeConstants.ToIdentityScope).Should().Equal(
            "harvest.tenants-manage", "harvest.sources-manage", "harvest.pipelines-read",
            "harvest.pipelines-run", "harvest.pipelines-manage", "harvest.subscriptions-manage", "harvest.events-read",
            "harvest.links-submit", "harvest.entries-write", "harvest.posts-read");
    }

    public void Dispose()
    {
        _issuer.Dispose();
    }

    private ServiceProvider Provider(Action<ScfdClientOptions> configure)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddScfdClient(options =>
            {
                options.BaseAddress = Root;
                configure(options);
            })
            .ConfigurePrimaryHttpMessageHandler(() => _service);
        services.AddScfdDataClient();
        services.AddScfdRunClient();
        return WithFakes(services);
    }

    private ServiceProvider WithFakes(IServiceCollection services)
    {
        services.AddHttpClient<IDeliveryBroker, ApiDeliveryBroker>().ConfigurePrimaryHttpMessageHandler(() => _service);
        services.AddHttpClient<IRunBroker, ApiRunBroker>().ConfigurePrimaryHttpMessageHandler(() => _service);
        services.AddHttpClient(OAuth2HttpClientNames.TokenEndpoint).ConfigurePrimaryHttpMessageHandler(_issuer.CreateTokenEndpointHandler);
        return services.BuildServiceProvider(validateScopes: true);
    }

    private static ScfdClientIdentityOptions Identity()
    {
        return new()
        {
            TokenEndpoint = new Uri("https://identity.test/connect/token"),
            ClientId = ClientId,
            ClientSecret = "test-secret",
            Scope = "harvest.events-read",
        };
    }

    private static JsonElement Claims(string? bearer)
    {
        bearer.Should().NotBeNullOrEmpty();
        return JsonDocument.Parse(Base64Url.DecodeFromChars(bearer!.Split('.')[1])).RootElement;
    }

    /// <summary>Represents what one call brought to SCFD.</summary>
    private sealed record ScfdCall(string? Bearer, string? ApiKey);

    /// <summary>Stands in for SCFD: records each call's credentials and answers with an empty page.</summary>
    private sealed class ScfdHandler : HttpMessageHandler
    {
        public List<ScfdCall> Calls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var bearer = request.Headers.Authorization is { Scheme: "Bearer" } header ? header.Parameter : null;
            var apiKey = request.Headers.TryGetValues("X-Api-Key", out var keys) ? keys.Single() : null;
            Calls.Add(new ScfdCall(bearer, apiKey));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"data":[],"next":"","hasMore":false}""", Encoding.UTF8, "application/json"),
            });
        }
    }
}
