using System.Net;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.Integrations;
using WoD.Sdk.Beta.Be.Integrations.Instagram;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace ScfdAdapters.Tests.Unit.Instagram;

public sealed class InstagramRegistrationTests
{
    [Fact]
    public async Task ReadAsync_ShouldSendNothingAndReportNotReady_WhenCredentialsAreMissing()
    {
        var handler = new RecordingHandler();
        var services = Services(handler, options => options.AccessToken = "");
        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        await using AsyncServiceScope scope = provider.CreateAsyncScope();

        IStepBroker step = Assert.Single(scope.ServiceProvider.GetServices<IStepBroker>());
        var result = await scope.ServiceProvider.GetRequiredService<IInstagramMediaBroker>().ReadAsync("approved");

        Assert.IsType<InstagramStepBroker>(step);
        Assert.Equal(FetchOutcomeType.CapabilityUnavailable, result.OutcomeType);
        Assert.Equal(ContentSourceReadinessType.ConfigurationRequired,
            ((IContentSourceConfigurationProvider)Assert.Single(provider.GetServices<ISourceAdapter>())).DescribeConfiguration(ContentSource()).ReadinessType);
        Assert.Equal(TimeSpan.FromSeconds(30), provider.GetRequiredService<InstagramIntegrationOptions>().Timeout);
        Assert.Equal(2_000_000, provider.GetRequiredService<InstagramIntegrationOptions>().MaximumResponseBytes);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task ReadAsync_ShouldNotReachTheTransport_WhenOriginIsInvalid()
    {
        var handler = new RecordingHandler();
        var services = Services(handler, options => options.BaseAddress = "https://other.example/");
        await using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Equal(ContentSourceReadinessType.ConfigurationRequired,
            ((IContentSourceConfigurationProvider)Assert.Single(provider.GetServices<ISourceAdapter>())).DescribeConfiguration(ContentSource()).ReadinessType);
        Assert.Equal(new Uri("https://graph.facebook.com/"), provider.GetRequiredService<InstagramIntegrationOptions>().BaseAddress);
        Assert.Equal(FetchOutcomeType.CapabilityUnavailable,
            (await provider.GetRequiredService<IInstagramMediaBroker>().ReadAsync("approved")).OutcomeType);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task ReadAsync_ShouldSendNothingAndReportNotReady_WhenAccountIsMissing()
    {
        var handler = new RecordingHandler();
        var services = Services(handler, options => options.ProfessionalAccountId = "");
        await using ServiceProvider provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<IInstagramMediaBroker>().ReadAsync("approved");

        Assert.Equal(FetchOutcomeType.CapabilityUnavailable, result.OutcomeType);
        Assert.Equal(ContentSourceReadinessType.ConfigurationRequired,
            ((IContentSourceConfigurationProvider)Assert.Single(provider.GetServices<ISourceAdapter>())).DescribeConfiguration(ContentSource()).ReadinessType);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task ReadAsync_ShouldUseOnlyTheInstagramCredential_WhenWorkerScopesGetDistinctBrokers()
    {
        var handler = new RecordingHandler();
        var unrelated = new UnrelatedTokenSource();
        var services = Services(handler);
        services.AddSingleton<IAccessTokenService>(unrelated);
        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        await using AsyncServiceScope first = provider.CreateAsyncScope();
        await using AsyncServiceScope second = provider.CreateAsyncScope();

        Assert.NotSame(Assert.Single(first.ServiceProvider.GetServices<IStepBroker>()),
            Assert.Single(second.ServiceProvider.GetServices<IStepBroker>()));

        var result = await first.ServiceProvider.GetRequiredService<IInstagramMediaBroker>().ReadAsync("approved");

        Assert.Equal(FetchOutcomeType.Ok, result.OutcomeType);
        Assert.Equal("Bearer synthetic-instagram-token", handler.Authorization);
        Assert.Equal(1, handler.Calls);
        Assert.Equal(0, unrelated.Calls);
    }

    private static ServiceCollection Services(RecordingHandler handler, Action<InstagramOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddScfdInstagram().Configure(options =>
        {
            options.AccessToken = "synthetic-instagram-token";
            options.ProfessionalAccountId = "123456789";
            options.ApiVersion = "v1.0";
            configure?.Invoke(options);
        });
        services.AddHttpClient("WoD.Integrations.Instagram").ConfigurePrimaryHttpMessageHandler(() => handler);
        return services;
    }

    private static ContentSourceModel ContentSource()
    {
        return new()
        {
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", PlatformInstanceType = PlatformInstanceType.Instagram, Url = new Uri("https://www.instagram.com/"), ReadMethod = ContentSourceReadMethod.Api,
            RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = "standard", CapabilityPolicy = new(),
            Status = ContentSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
    }

    private sealed class UnrelatedTokenSource : IAccessTokenService
    {
        public int Calls { get; private set; }
        public Task<string?> GetAccessTokenAsync(CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult<string?>("unrelated-provider-token");
        }
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public string? Authorization { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Authorization = request.Headers.Authorization?.ToString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"business_discovery":{"username":"approved","media":{"data":[]}}}"""),
            });
        }
    }
}
