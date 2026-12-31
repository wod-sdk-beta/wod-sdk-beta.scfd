using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

namespace ScfdAdapters.Tests.Integration.Instagram;

[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class InstagramRegistrationTests
{
    [Theory]
    [InlineData("instagram.com")]
    [InlineData("www.instagram.com")]
    public async Task DeclarePipeline_ShouldKeepExplicitProfilesAndLimits_WhenConnectionSettingsAreAbsent(string host)
    {
        var providerCalls = new NoCollectionBroker();
        var services = new ServiceCollection().AddLogging();
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        services.AddScfd().Configure(options => options.ConnectionString = database);
        services.AddFakeFiles();
        services.AddScfdInstagram();
        services.AddSingleton<IInstagramMediaBroker>(providerCalls);
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("instagram-registration-fixture");
        await using var scope = provider.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = "registry-consumer", Name = "Registry consumer" })).ValueOrThrow();
        var source = (await registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Instagram(host) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync(host) },
            ModelProcessingModeType = ModelProcessingModeType.Off,
        })).ValueOrThrow();

        (await registry.GetAllPipelinesAsync()).ValueOrThrow().Should().BeEmpty();

        var first = (await registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = source.Id, Name = "Saved publisher",
            Scope = new() { Url = $"https://{host}/custom_publisher/" },
            Limits = new() { PageSize = 5, MaxPages = 3 },
        })).ValueOrThrow();

        first.Status.Should().Be(PipelineStatus.Active);
        first.Scope.IsRestrictedToPath.Should().BeFalse();
        first.Schedules.Should().BeEmpty();
        first.AiModeType.Should().Be(AiModeType.Off);
        first.IsPinned.Should().BeFalse();

        (await registry.UpdatePipelineAsync(first.Id, new()
        {
            Name = "My saved publisher", Scope = first.Scope,
            Limits = new() { PageSize = 7, MaxPages = 2 },
            Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(12), IsEnabled = false }],
        })).ValueOrThrow();

        (await registry.GetAllPipelinesAsync()).ValueOrThrow().Should().ContainSingle();

        (await registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = source.Id,
            Scope = new() { Url = $"https://{host}/another.publisher/" },
            Limits = new() { PageSize = 11, MaxPages = 4 },
        })).ValueOrThrow();

        var saved = (await registry.GetPipelineAsync(first.Id)).ValueOrThrow();

        saved.Name.Should().Be("My saved publisher");
        saved.Scope.Url.Should().Be($"https://{host}/custom_publisher/");
        saved.Limits.PageSize.Should().Be(7);
        saved.Limits.MaxPages.Should().Be(2);
        saved.Schedules.Should().ContainSingle().Which.Every.Should().Be(TimeSpan.FromHours(12));
        saved.Schedules.Should().OnlyContain(schedule => !schedule.IsEnabled);
        (await registry.GetAllPipelinesAsync()).ValueOrThrow().Should().HaveCount(2);

        (await registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = source.Id,
            Scope = new() { Url = $"https://{host}/third.publisher/" }, Limits = new() { PageSize = 51 },
        })).IsSuccess.Should().BeFalse();
        (await registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = source.Id, Scope = new() { Url = $"https://{host}/p/Post123/" },
        })).IsSuccess.Should().BeFalse();
        (await registry.UpdatePipelineAsync(first.Id, new()
        {
            Scope = first.Scope, Schedules = [], Limits = new() { PageSize = 51 },
        })).IsSuccess.Should().BeFalse();
        (await registry.GetPipelineAsync(first.Id)).ValueOrThrow().Should().BeEquivalentTo(saved);
        (await registry.GetAllPipelinesAsync()).ValueOrThrow().Should().HaveCount(2);
        (await registry.GetAllTenantsAsync()).ValueOrThrow().Should().ContainSingle().Which.Id.Should().Be(tenant.Id);
        providerCalls.Calls.Should().Be(0);
    }

    private sealed class NoCollectionBroker : IInstagramMediaBroker
    {
        public int Calls { get; private set; }
        public Task<InstagramMediaPage> ReadAsync(
            string username,
            int pageSize = 25,
            string? after = null,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            throw new InvalidOperationException("Source registration must not call a provider.");
        }
    }
}
