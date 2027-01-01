using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Conformance.Posts;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Conformance.Delivery;

/// <summary>Runs the shared verdict rules over the PostgreSQL module.</summary>
public sealed class ModuleDeliveryVerdictConformanceTests(PostModuleFixture fixture) : DeliveryVerdictConformance, IClassFixture<PostModuleFixture>, IDisposable
{
    private readonly AsyncServiceScope _scope = fixture.Services.CreateAsyncScope();
    protected override IRegistrationBroker Registry => _scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => ModuleSourceDeclarer.From(_scope.ServiceProvider);
    protected override IPostBroker Posts => _scope.ServiceProvider.GetRequiredService<IPostBroker>();
    protected override IDeliveryBroker Delivery => _scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);

    protected override Task<Guid> AddRunAsync(
        Guid contentSourceId,
        Guid pipelineId,
        WorkType type)
    {
        return PostStoreSteps.AddRunAsync(fixture.ConnectionString, pipelineId, type, Clock);
    }

    public void Dispose()
    {
        _scope.Dispose();
    }
}

/// <summary>Runs the same rules through the HTTP client and operator-authorized service routes.</summary>
public sealed class ClientDeliveryVerdictConformanceTests(PostClientFixture fixture) : DeliveryVerdictConformance, IClassFixture<PostClientFixture>, IDisposable
{
    private ServiceProvider? _subscriber;
    protected override IRegistrationBroker Registry => fixture.Services.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => fixture.Declarer;
    protected override IPostBroker Posts => fixture.Services.GetRequiredService<IPostBroker>();
    protected override IDeliveryBroker Delivery => fixture.Services.GetRequiredService<IDeliveryBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);

    protected override Task<Guid> AddRunAsync(
        Guid contentSourceId,
        Guid pipelineId,
        WorkType type)
    {
        return PostStoreSteps.AddRunAsync(fixture.ConnectionString, pipelineId, type, Clock);
    }

    protected override async Task<IDeliveryBroker> SubscriberAsync(Guid tenantId)
    {
        var issued = await Registry.IssueApiKeyAsync(tenantId, new ApiKeyIssue { Name = "reader", Scopes = [ScfdScopeConstants.EventsRead] });
        _subscriber = fixture.BuildClient(issued.Should().BeOfType<Result<IssuedApiKeyModel>.Success>().Subject.Value.Secret);

        return _subscriber.GetRequiredService<IDeliveryBroker>();
    }

    public void Dispose()
    {
        _subscriber?.Dispose();
    }
}

/// <summary>Runs the same rules over the test kit's in-memory consumer fakes.</summary>
public sealed class FakeDeliveryVerdictConformanceTests : DeliveryVerdictConformance
{
    private static readonly FakeRegistrationBroker Registration = new(SystemUtcClock.Instance);
    private static readonly FakePostBroker PostStore = new(Registration, SystemUtcClock.Instance);
    private static readonly FakeDeliveryBroker DeliveryStore = new(PostStore, Registration, SystemUtcClock.Instance, [PostDeliveryBrokerConformance.TagQuietFilter]);
    protected override IRegistrationBroker Registry => Registration;
    protected override IContentSourceDeclarer Declarer => Registration;
    protected override IPostBroker Posts => PostStore;
    protected override IDeliveryBroker Delivery => DeliveryStore;
    protected override IUtcClock Clock => SystemUtcClock.Instance;
    protected override Task<Guid> AddRunAsync(
        Guid contentSourceId,
        Guid pipelineId,
        WorkType type)
    {
        var run = Guid.CreateVersion7();
        PostStore.RegisterRun(run, contentSourceId, pipelineId, type);

        return Task.FromResult(run);
    }
}
