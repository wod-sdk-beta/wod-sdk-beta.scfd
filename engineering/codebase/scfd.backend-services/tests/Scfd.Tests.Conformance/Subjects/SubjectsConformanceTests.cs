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
    private readonly SubjectModuleFixture fixture;
    private readonly AsyncServiceScope scope;

    public ModuleSubjectsConformanceTests(SubjectModuleFixture fixture)
    {
        this.fixture = fixture;
        scope = fixture.Services.CreateAsyncScope();
    }

    protected override IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => ModuleSourceDeclarer.From(scope.ServiceProvider);
    protected override IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
    protected override ISubjectsBroker Subjects => scope.ServiceProvider.GetRequiredService<ISubjectsBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);
    protected override Task SeedAsync(SubjectSeed seed) => SubjectSeedWriter.WriteAsync(fixture.ConnectionString, seed);
    public void Dispose() => scope.Dispose();
}

/// <summary>Runs the same rules through the HTTP client and the service's <c>api/subjects</c> routes.</summary>
public sealed class ClientSubjectsConformanceTests(SubjectClientFixture fixture) : SubjectsBrokerConformance, IClassFixture<SubjectClientFixture>
{
    protected override IRegistrationBroker Registry => fixture.Services.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => fixture.Declarer;
    protected override IPostBroker Posts => fixture.Services.GetRequiredService<IPostBroker>();
    protected override ISubjectsBroker Subjects => fixture.Services.GetRequiredService<ISubjectsBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);
    protected override Task SeedAsync(SubjectSeed seed) => SubjectSeedWriter.WriteAsync(fixture.ConnectionString, seed);
}

/// <summary>Runs the same rules over the test kit's in-memory fakes.</summary>
public sealed class FakeSubjectsConformanceTests : SubjectsBrokerConformance
{
    private readonly FakeRegistrationBroker registry = new(SystemUtcClock.Instance);
    private readonly FakePostBroker posts;
    private readonly FakeSubjectsBroker subjects;

    public FakeSubjectsConformanceTests()
    {
        posts = new FakePostBroker(registry, SystemUtcClock.Instance);
        subjects = new FakeSubjectsBroker(registry, posts);
    }

    protected override IRegistrationBroker Registry => registry;
    protected override IContentSourceDeclarer Declarer => registry;
    protected override IPostBroker Posts => posts;
    protected override ISubjectsBroker Subjects => subjects;
    protected override IUtcClock Clock => SystemUtcClock.Instance;

    protected override Task SeedAsync(SubjectSeed seed)
    {
        subjects.Seed(seed);
        return Task.CompletedTask;
    }
}
