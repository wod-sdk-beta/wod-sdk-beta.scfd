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
    private readonly RunModuleFixture _fixture;
    private readonly AsyncServiceScope _scope;

    public ModuleRunConformanceTests(RunModuleFixture fixture)
    {
        _fixture = fixture;
        _scope = fixture.Services.CreateAsyncScope();
    }

    protected override IRegistrationBroker Registry => _scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => ModuleSourceDeclarer.From(_scope.ServiceProvider);
    protected override IRunBroker Runs => _scope.ServiceProvider.GetRequiredService<IRunBroker>();

    protected override Task SeedRunsAsync(IReadOnlyList<RunModel> runs)
    {
        return RunSeedWriter.WriteAsync(_fixture.ConnectionString, runs);
    }

    protected override Task SeedAttemptsAsync(Guid runId, IReadOnlyList<RunAttemptModel> attempts)
    {
        return RunSeedWriter.WriteAttemptsAsync(_fixture.ConnectionString, runId, attempts);
    }

    protected override void SetLoaded(Guid contentSourceId, bool isLoaded)
    {
        _fixture.Services.SetContentSourceEligible(contentSourceId, isLoaded);
    }

    protected override Task SeedHostPauseAsync(string hostKey, DateTimeOffset until)
    {
        return HostPause.WriteWholeHostAsync(_fixture.ConnectionString, hostKey, until);
    }

    public void Dispose()
    {
        _scope.Dispose();
    }
}

public sealed class ClientRunConformanceTests(RunClientFixture fixture) : RunBrokerConformance, IClassFixture<RunClientFixture>
{
    protected override IRegistrationBroker Registry => fixture.Services.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => fixture.Declarer;
    protected override IRunBroker Runs => fixture.Services.GetRequiredService<IRunBroker>();

    protected override Task SeedRunsAsync(IReadOnlyList<RunModel> runs)
    {
        return RunSeedWriter.WriteAsync(fixture.ConnectionString, runs);
    }

    protected override Task SeedAttemptsAsync(Guid runId, IReadOnlyList<RunAttemptModel> attempts)
    {
        return RunSeedWriter.WriteAttemptsAsync(fixture.ConnectionString, runId, attempts);
    }

    protected override void SetLoaded(Guid contentSourceId, bool isLoaded)
    {
        fixture.HostServices.SetContentSourceEligible(contentSourceId, isLoaded);
    }

    protected override Task SeedHostPauseAsync(string hostKey, DateTimeOffset until)
    {
        return HostPause.WriteWholeHostAsync(fixture.ConnectionString, hostKey, until);
    }
}

public sealed class FakeRunConformanceTests : RunBrokerConformance
{
    private readonly FakeRegistrationBroker _registry = new(SystemUtcClock.Instance);
    private FakeRunBroker? _runs;
    protected override IRegistrationBroker Registry => _registry;
    protected override IContentSourceDeclarer Declarer => _registry;
    protected override IRunBroker Runs => _runs ??= new FakeRunBroker(_registry, SystemUtcClock.Instance);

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

    protected override void SetLoaded(Guid contentSourceId, bool isLoaded)
    {
        _registry.SetLoaded(contentSourceId, isLoaded);
    }

    protected override Task SeedHostPauseAsync(string hostKey, DateTimeOffset until)
    {
        ((FakeRunBroker)Runs).SeedHostPause(hostKey, until);
        return Task.CompletedTask;
    }
}
