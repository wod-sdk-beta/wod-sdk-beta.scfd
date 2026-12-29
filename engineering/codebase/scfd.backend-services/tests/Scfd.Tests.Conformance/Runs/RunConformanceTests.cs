using Scfd.Tests.Conformance.Sources;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Testing.Runs;

namespace Scfd.Tests.Conformance.Runs;

public sealed class ModuleRunConformanceTests : RunBrokerConformance, IClassFixture<RunModuleFixture>, IDisposable
{
    private readonly RunModuleFixture fixture;
    private readonly AsyncServiceScope scope;

    public ModuleRunConformanceTests(RunModuleFixture fixture)
    {
        this.fixture = fixture;
        scope = fixture.Services.CreateAsyncScope();
    }

    protected override IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => ModuleSourceDeclarer.From(scope.ServiceProvider);
    protected override IRunBroker Runs => scope.ServiceProvider.GetRequiredService<IRunBroker>();
    protected override Task SeedRunsAsync(IReadOnlyList<RunModel> runs) => RunSeedWriter.WriteAsync(fixture.ConnectionString, runs);
    protected override Task SeedAttemptsAsync(Guid runId, IReadOnlyList<RunAttemptModel> attempts) =>
        RunSeedWriter.WriteAttemptsAsync(fixture.ConnectionString, runId, attempts);
    protected override void SetLoaded(Guid contentSourceId, bool isLoaded) => fixture.Services.SetContentSourceEligible(contentSourceId, isLoaded);
    protected override Task SeedHostPauseAsync(string hostKey, DateTimeOffset until) =>
        HostPause.WriteWholeHostAsync(fixture.ConnectionString, hostKey, until);
    public void Dispose() => scope.Dispose();
}

public sealed class ClientRunConformanceTests(RunClientFixture fixture) : RunBrokerConformance, IClassFixture<RunClientFixture>
{
    protected override bool IsMessageKeyKept => false;
    protected override IRegistrationBroker Registry => fixture.Services.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => fixture.Declarer;
    protected override IRunBroker Runs => fixture.Services.GetRequiredService<IRunBroker>();
    protected override Task SeedRunsAsync(IReadOnlyList<RunModel> runs) => RunSeedWriter.WriteAsync(fixture.ConnectionString, runs);
    protected override Task SeedAttemptsAsync(Guid runId, IReadOnlyList<RunAttemptModel> attempts) =>
        RunSeedWriter.WriteAttemptsAsync(fixture.ConnectionString, runId, attempts);
    protected override void SetLoaded(Guid contentSourceId, bool isLoaded) => fixture.HostServices.SetContentSourceEligible(contentSourceId, isLoaded);
    protected override Task SeedHostPauseAsync(string hostKey, DateTimeOffset until) =>
        HostPause.WriteWholeHostAsync(fixture.ConnectionString, hostKey, until);
}

public sealed class FakeRunConformanceTests : RunBrokerConformance
{
    private readonly FakeRegistrationBroker registry = new(SystemUtcClock.Instance);
    private FakeRunBroker? runs;
    protected override IRegistrationBroker Registry => registry;
    protected override IContentSourceDeclarer Declarer => registry;
    protected override IRunBroker Runs => runs ??= new FakeRunBroker(registry, SystemUtcClock.Instance);

    protected override Task SeedRunsAsync(IReadOnlyList<RunModel> runs)
    {
        ((FakeRunBroker)Runs).SeedRuns(runs);
        return Task.CompletedTask;
    }

    protected override Task SeedAttemptsAsync(Guid runId, IReadOnlyList<RunAttemptModel> attempts)
    {
        ((FakeRunBroker)Runs).SeedAttempts(runId, attempts);
        return Task.CompletedTask;
    }

    protected override void SetLoaded(Guid contentSourceId, bool isLoaded) => registry.SetLoaded(contentSourceId, isLoaded);
    protected override Task SeedHostPauseAsync(string hostKey, DateTimeOffset until)
    {
        ((FakeRunBroker)Runs).SeedHostPause(hostKey, until);
        return Task.CompletedTask;
    }
}
