using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Sources;
using Scfd.Tests.Conformance.Posts;

namespace Scfd.Tests.Conformance.Sources;

/// <summary>Runs source directory conformance over the PostgreSQL module.</summary>
public sealed class ModuleContentSourceDirectoryConformanceTests(PostModuleFixture fixture)
    : ContentSourceDirectoryBrokerConformance, IClassFixture<PostModuleFixture>, IDisposable
{
    private readonly IServiceScope _scope = fixture.Services.CreateScope();

    protected override IRegistrationBroker Registry => _scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => ModuleSourceDeclarer.From(_scope.ServiceProvider);
    protected override IPostBroker Posts => _scope.ServiceProvider.GetRequiredService<IPostBroker>();
    protected override IContentSourceDirectoryBroker Broker => _scope.ServiceProvider.GetRequiredService<IContentSourceDirectoryBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);

    protected override Task TurnOffCatalogEntryAsync(ContentSourceModel source)
    {
        return CatalogEntrySeedWriter.TurnOffAsync(fixture.ConnectionString, source.Id);
    }

    public void Dispose()
    {
        _scope.Dispose();
    }
}

/// <summary>Runs the same conformance through the HTTP broker.</summary>
public sealed class ClientContentSourceDirectoryConformanceTests(PostClientFixture fixture)
    : ContentSourceDirectoryBrokerConformance, IClassFixture<PostClientFixture>
{
    protected override IRegistrationBroker Registry => fixture.Services.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => fixture.Declarer;
    protected override IPostBroker Posts => fixture.Services.GetRequiredService<IPostBroker>();
    protected override IContentSourceDirectoryBroker Broker => fixture.Services.GetRequiredService<IContentSourceDirectoryBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);

    protected override Task TurnOffCatalogEntryAsync(ContentSourceModel source)
    {
        return CatalogEntrySeedWriter.TurnOffAsync(fixture.ConnectionString, source.Id);
    }
}
