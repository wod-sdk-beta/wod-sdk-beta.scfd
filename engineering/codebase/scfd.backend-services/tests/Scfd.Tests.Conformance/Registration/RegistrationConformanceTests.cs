using AwesomeAssertions;
using Scfd.Tests.Conformance.Sources;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Conformance.Registration;

/// <summary>Form 1: the contract's suite against the in-process module.</summary>
public sealed class ModuleRegistrationConformanceTests : RegistrationBrokerConformance, IClassFixture<ModuleFixture>, IDisposable
{
    private readonly ModuleFixture _fixture;
    private readonly AsyncServiceScope _scope;

    public ModuleRegistrationConformanceTests(ModuleFixture fixture)
    {
        _fixture = fixture;
        _scope = fixture.Services.CreateAsyncScope();
    }

    protected override IRegistrationBroker Broker => _scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => ModuleSourceDeclarer.From(_scope.ServiceProvider);

    protected override IUtcClock Clock => new UtcClock(_fixture.Clock);

    public void Dispose()
    {
        _scope.Dispose();
    }

    protected override async Task SetNextDueAsync(
        Guid pipelineId,
        WorkType kind,
        DateTimeOffset due)
    {
        (await ScheduleDue.WriteAsync(_fixture.ConnectionString, pipelineId, kind, due)).Should().BeTrue();
    }
}

/// <summary>Forms 2 and 3: the contract's suite through the HTTP client against the service host.</summary>
public sealed class ClientRegistrationConformanceTests(ServiceFixture fixture)
    : RegistrationBrokerConformance, IClassFixture<ServiceFixture>
{
    protected override IRegistrationBroker Broker => fixture.Services.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => fixture.Declarer;

    protected override IUtcClock Clock => new UtcClock(fixture.Clock);

    protected override async Task SetNextDueAsync(
        Guid pipelineId,
        WorkType kind,
        DateTimeOffset due)
    {
        (await ScheduleDue.WriteAsync(fixture.ConnectionString, pipelineId, kind, due)).Should().BeTrue();
    }
}

/// <summary>The test kit's fake keeps the contract too, so a consumer's tests can rely on it.</summary>
public sealed class FakeRegistrationConformanceTests : RegistrationBrokerConformance
{
    private static readonly FakeRegistrationBroker Shared = new(SystemUtcClock.Instance)
    {
        SectionCatalog = new GenericSourceAdapter(ContentSourceReadMethod.Sitemap),
    };

    protected override IRegistrationBroker Broker => Shared;
    protected override IContentSourceDeclarer Declarer => Shared;

    protected override IUtcClock Clock => SystemUtcClock.Instance;

    protected override Task SetNextDueAsync(
        Guid pipelineId,
        WorkType kind,
        DateTimeOffset due)
    {
        Shared.SetNextDue(pipelineId, kind, due).Should().BeOfType<Result<PipelineModel>.Success>();
        return Task.CompletedTask;
    }
}
