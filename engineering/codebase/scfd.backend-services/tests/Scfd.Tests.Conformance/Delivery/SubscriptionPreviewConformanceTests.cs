using Scfd.Tests.Shared;
using Scfd.Tests.Conformance.Posts;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Conformance.Delivery;

/// <summary>Runs the shared preview rules over the PostgreSQL module.</summary>
public sealed class ModuleSubscriptionPreviewConformanceTests : SubscriptionPreviewConformance, IClassFixture<SelectorModuleFixture>, IDisposable
{
    private readonly SelectorModuleFixture fixture;
    private readonly AsyncServiceScope scope;
    public ModuleSubscriptionPreviewConformanceTests(SelectorModuleFixture fixture)
    {
        this.fixture = fixture; scope = fixture.Services.CreateAsyncScope();
    }
    protected override IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => ModuleSourceDeclarer.From(scope.ServiceProvider);
    protected override IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
    protected override ISubscriptionPreviewBroker Preview => scope.ServiceProvider.GetRequiredService<ISubscriptionPreviewBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);
    protected override Task<Guid> AddRunAsync(
        Guid contentSourceId,
        Guid pipelineId,
        WorkType type) => PostStoreSteps.AddRunAsync(fixture.ConnectionString, pipelineId, type, Clock);
    public void Dispose() => scope.Dispose();
}

/// <summary>Runs the same rules through the HTTP client and operator-authorized service routes.</summary>
public sealed class ClientSubscriptionPreviewConformanceTests(PostClientFixture fixture) : SubscriptionPreviewConformance, IClassFixture<PostClientFixture>
{
    protected override IRegistrationBroker Registry => fixture.Services.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => fixture.Declarer;
    protected override IPostBroker Posts => fixture.Services.GetRequiredService<IPostBroker>();
    protected override ISubscriptionPreviewBroker Preview => fixture.Services.GetRequiredService<ISubscriptionPreviewBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);
    protected override Task<Guid> AddRunAsync(
        Guid contentSourceId,
        Guid pipelineId,
        WorkType type) => PostStoreSteps.AddRunAsync(fixture.ConnectionString, pipelineId, type, Clock);
}

/// <summary>Runs the same rules over the test kit's in-memory consumer fakes.</summary>
public sealed class FakeSubscriptionPreviewConformanceTests : SubscriptionPreviewConformance
{
    private static readonly FakeRegistrationBroker Registration = new(SystemUtcClock.Instance);
    private static readonly FakePostBroker PostStore = new(Registration, SystemUtcClock.Instance);
    private static readonly FakeSubscriptionPreviewBroker PreviewStore = new(PostStore, Registration, SystemUtcClock.Instance);
    protected override IRegistrationBroker Registry => Registration;
    protected override IContentSourceDeclarer Declarer => Registration;
    protected override IPostBroker Posts => PostStore;
    protected override ISubscriptionPreviewBroker Preview => PreviewStore;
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
