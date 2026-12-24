using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Reads;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Reads;

namespace Scfd.Tests.Conformance.Posts;

/// <summary>Runs read broker conformance over the PostgreSQL module.</summary>
public sealed class ModuleScfdReadConformanceTests(PostModuleFixture fixture)
    : ScfdReadBrokerConformance, IClassFixture<PostModuleFixture>, IDisposable
{
    private readonly IServiceScope scope = fixture.Services.CreateScope();

    protected override IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => ModuleSourceDeclarer.From(scope.ServiceProvider);
    protected override IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
    protected override IScfdReadBroker Broker => scope.ServiceProvider.GetRequiredService<IScfdReadBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);
    protected override Task TurnOffCatalogEntryAsync(ContentSourceModel source) => CatalogEntrySeedWriter.TurnOffAsync(fixture.ConnectionString, source.Id);

    public void Dispose() => scope.Dispose();
}

/// <summary>Runs the same conformance through the HTTP broker.</summary>
public sealed class ClientScfdReadConformanceTests(PostClientFixture fixture)
    : ScfdReadBrokerConformance, IClassFixture<PostClientFixture>
{
    protected override IRegistrationBroker Registry => fixture.Services.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => fixture.Declarer;
    protected override IPostBroker Posts => fixture.Services.GetRequiredService<IPostBroker>();
    protected override IScfdReadBroker Broker => fixture.Services.GetRequiredService<IScfdReadBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);
    protected override Task TurnOffCatalogEntryAsync(ContentSourceModel source) => CatalogEntrySeedWriter.TurnOffAsync(fixture.ConnectionString, source.Id);
}
