using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Testing.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Conformance.Subjects;

/// <summary>Runs the subject reads' rules over the PostgreSQL module.</summary>
public sealed class ModuleSubjectsConformanceTests : SubjectsBrokerConformance, IClassFixture<SubjectModuleFixture>, IDisposable
{
    private readonly SubjectModuleFixture _fixture;
    private readonly AsyncServiceScope _scope;

    public ModuleSubjectsConformanceTests(SubjectModuleFixture fixture)
    {
        _fixture = fixture;
        _scope = fixture.Services.CreateAsyncScope();
    }

    protected override IRegistrationBroker Registry => _scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => ModuleSourceDeclarer.From(_scope.ServiceProvider);
    protected override IPostBroker Posts => _scope.ServiceProvider.GetRequiredService<IPostBroker>();
    protected override ISubjectsBroker Subjects => _scope.ServiceProvider.GetRequiredService<ISubjectsBroker>();
    protected override IUtcClock Clock => new UtcClock(_fixture.Clock);

    protected override Task SeedAsync(SubjectSeed seed)
    {
        return SubjectSeedWriter.WriteAsync(_fixture.ConnectionString, seed);
    }

    public void Dispose()
    {
        _scope.Dispose();
    }
}

/// <summary>Runs the same rules through the HTTP client and the service's <c>api/subjects</c> routes.</summary>
public sealed class ClientSubjectsConformanceTests(SubjectClientFixture fixture) : SubjectsBrokerConformance, IClassFixture<SubjectClientFixture>
{
    protected override IRegistrationBroker Registry => fixture.Services.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => fixture.Declarer;
    protected override IPostBroker Posts => fixture.Services.GetRequiredService<IPostBroker>();
    protected override ISubjectsBroker Subjects => fixture.Services.GetRequiredService<ISubjectsBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);

    protected override Task SeedAsync(SubjectSeed seed)
    {
        return SubjectSeedWriter.WriteAsync(fixture.ConnectionString, seed);
    }
}

/// <summary>Runs the same rules over the test kit's in-memory fakes.</summary>
public sealed class FakeSubjectsConformanceTests : SubjectsBrokerConformance
{
    private readonly FakeRegistrationBroker _registry = new(SystemUtcClock.Instance);
    private readonly FakePostBroker _posts;
    private readonly FakeSubjectsBroker _subjects;

    public FakeSubjectsConformanceTests()
    {
        _posts = new FakePostBroker(_registry, SystemUtcClock.Instance);
        _subjects = new FakeSubjectsBroker(_registry, _posts);
    }

    protected override IRegistrationBroker Registry => _registry;
    protected override IContentSourceDeclarer Declarer => _registry;
    protected override IPostBroker Posts => _posts;
    protected override ISubjectsBroker Subjects => _subjects;
    protected override IUtcClock Clock => SystemUtcClock.Instance;

    protected override Task SeedAsync(SubjectSeed seed)
    {
        _subjects.Seed(seed);
        return Task.CompletedTask;
    }
}
