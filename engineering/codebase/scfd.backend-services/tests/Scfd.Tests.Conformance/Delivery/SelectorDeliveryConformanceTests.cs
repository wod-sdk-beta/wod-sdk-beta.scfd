using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using Scfd.Tests.Conformance.Posts;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Conformance.Delivery;

/// <summary>Hosts the module with posts, delivery and the selector preview over a fresh PostgreSQL database.</summary>
public sealed class SelectorModuleFixture : IAsyncLifetime
{
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 10, 27, 9, 0, 0, TimeSpan.Zero));
    public ServiceProvider Services { get; private set; } = null!;
    public string ConnectionString => database;
    private TestDatabase database = null!;

    async Task IAsyncLifetime.InitializeAsync()
    {
        database = (await PostgresServer.SharedAsync()).NewDatabase("selector_conformance");
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(Clock);
        services.AddScfd().Configure(options => options.ConnectionString = database);
        services.AddFakeFiles();
        services.AddScfdPosts().AddScfdDelivery().AddScfdSubscriptionPreview();
        Services = services.BuildServiceProvider(validateScopes: true);
        await Services.MigrateScfdOnStartupAsync("test");
    }
    async Task IAsyncLifetime.DisposeAsync()
    {
        await Services.DisposeAsync();
        await database.DisposeAsync();
    }
}

/// <summary>Runs the shared selector rules over the PostgreSQL module.</summary>
public sealed class ModuleSelectorDeliveryConformanceTests : SelectorDeliveryConformance, IClassFixture<SelectorModuleFixture>, IDisposable
{
    private readonly SelectorModuleFixture fixture;
    private readonly AsyncServiceScope scope;
    public ModuleSelectorDeliveryConformanceTests(SelectorModuleFixture fixture)
    {
        this.fixture = fixture; scope = fixture.Services.CreateAsyncScope();
    }
    protected override IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => ModuleSourceDeclarer.From(scope.ServiceProvider);
    protected override IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
    protected override IDeliveryBroker Delivery => scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);
    public void Dispose() => scope.Dispose();
}

/// <summary>Runs the same rules through the HTTP client and operator-authorized service routes.</summary>
public sealed class ClientSelectorDeliveryConformanceTests(PostClientFixture fixture) : SelectorDeliveryConformance, IClassFixture<PostClientFixture>
{
    protected override IRegistrationBroker Registry => fixture.Services.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => fixture.Declarer;
    protected override IPostBroker Posts => fixture.Services.GetRequiredService<IPostBroker>();
    protected override IDeliveryBroker Delivery => fixture.Services.GetRequiredService<IDeliveryBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);
    // The route stamps UpdatedBy with the calling key ("operator" or "tenant:{id}"), so a caller's name never arrives.
    protected override bool IsKeepingTheGivenUpdatedBy => false;
}

/// <summary>Runs the same rules over the test kit's in-memory consumer fakes.</summary>
public sealed class FakeSelectorDeliveryConformanceTests : SelectorDeliveryConformance
{
    private static readonly FakeRegistrationBroker Registration = new(SystemUtcClock.Instance);
    private static readonly FakePostBroker PostStore = new(Registration, SystemUtcClock.Instance);
    private static readonly FakeDeliveryBroker DeliveryStore = new(PostStore, Registration, SystemUtcClock.Instance);
    protected override IRegistrationBroker Registry => Registration;
    protected override IContentSourceDeclarer Declarer => Registration;
    protected override IPostBroker Posts => PostStore;
    protected override IDeliveryBroker Delivery => DeliveryStore;
    protected override IUtcClock Clock => SystemUtcClock.Instance;
}
