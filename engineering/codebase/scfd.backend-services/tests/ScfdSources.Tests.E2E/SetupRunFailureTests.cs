using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Api.Marketplace;
using Scfd.Api.Ocharo;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Meta;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using Scfd.Tests.Shared;

namespace ScfdSources.Tests.E2E;

/// <summary>What a setup verb prints when a run is not queued after setup has already written the store.</summary>
public sealed class SetupRunFailureTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MarketplaceSetup_ShouldPrintTheNewSecretAndExitOne_WhenARunIsRefused(bool isStoreError)
    {
        var runs = new ScriptedRunBroker(call => call == 1 ? Run(RunStatus.Queued)
            : isStoreError ? throw new NpgsqlException("Exception while reading from stream") : Refusal());
        await using var host = await HostAsync(runs);
        var issued = await MarketplaceAsync(host, "setup", "--profile", "haven", "--issue-key");
        issued.Exit.Should().Be(0, issued.Error);

        var rotated = await MarketplaceAsync(host, "setup", "--profile", "haven", "--rotate-key", "--run");

        rotated.Exit.Should().Be(1);
        var line = Last(rotated.Output);
        line.GetProperty("consumerKey").GetProperty("secret").GetString().Should().NotBeNullOrEmpty("the old key is revoked already");
        line.GetProperty("runs").GetArrayLength().Should().Be(1, "the run queued before the trouble is reported");
        rotated.Error.Should().Contain(isStoreError ? "the store failed" : "The pipeline is not active.");
        rotated.Error.Should().NotContain(line.GetProperty("consumerKey").GetProperty("secret").GetString());
    }

    [Fact]
    public async Task MarketplaceSetup_ShouldExitOne_WhenARunFailedAtCreation()
    {
        await using var host = await HostAsync(new ScriptedRunBroker(call => Run(call == 1 ? RunStatus.Failed : RunStatus.Queued)));

        var setup = await MarketplaceAsync(host, "setup", "--profile", "haven", "--run");

        setup.Exit.Should().Be(1);
        var line = Last(setup.Output);
        int capturable = line.GetProperty("searches").EnumerateArray().Count(search => search.GetProperty("canCapture").GetBoolean());
        capturable.Should().BeGreaterThan(1, "the queueing must have something left after the failed run");
        line.GetProperty("runs").GetArrayLength().Should().Be(capturable - 1, "a failed run is not a queued one; the rest still queue");
        setup.Error.Should().Contain("No registered adapter offers this work kind.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OcharoSetup_ShouldReportTheQueuedRunsAndExitOne_WhenALaterRunIsNotQueued(bool isFailedAtCreation)
    {
        var runs = new ScriptedRunBroker(call => call == 1 ? Run(RunStatus.Queued)
            : isFailedAtCreation ? Run(RunStatus.Failed) : Refusal());
        await using var host = await HostAsync(runs);
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exit = await OcharoSetupVerb.RunAsync(host.Services, ["setup", "--publisher", "afisha", "--run", "--refresh"], output, error,
            CancellationToken.None);

        exit.Should().Be(1, error.ToString());
        Last(output.ToString()).GetProperty("runs").GetArrayLength().Should().Be(1);
        error.ToString().Should().Contain(isFailedAtCreation ? "No registered adapter offers this work kind." : "The pipeline is not active.");
    }

    private static Task<WebApplication> HostAsync(IRunBroker runs)
    {
        return SyncGateHost.BuildAsync(new FakeContentPackageSync { RunsHostSync = true }, null, "internal", null,
            services => services.AddScoped(_ => runs));
    }

    /// <summary>Runs the marketplace verb behind the guard, as the process does.</summary>
    private static Task<(int Exit, string Output, string Error)> MarketplaceAsync(WebApplication host, params string[] arguments)
    {
        return VerbOutput.CaptureAsync((output, error) => ServiceVerbGuard.GuardAsync(MarketplaceSetupVerb.Name, ct => MarketplaceSetupVerb.RunAsync(host.Services, arguments, output, error, ct), error, CancellationToken.None));
    }

    private static JsonElement Last(string output)
    {
        return JsonDocument.Parse(output.TrimEnd().Split('\n')[^1]).RootElement.Clone();
    }

    private static Result<RunModel> Run(RunStatus status)
    {
        return Result<RunModel>.Ok(new()
        {
            Id = Guid.CreateVersion7(), PipelineId = Guid.CreateVersion7(), Type = WorkType.Capture, Status = status,
            QueuedAtUtc = DateTimeOffset.UtcNow,
            Message = status == RunStatus.Failed ? "No registered adapter offers this work kind." : null,
        });
    }

    private static Result<RunModel> Refusal()
    {
        return Result<RunModel>.Fail(AppErrorFactory.Conflict("The pipeline is not active."));
    }

    /// <summary>Answers each start by its call number, from 1; a setup verb starts runs and nothing else.</summary>
    private sealed class ScriptedRunBroker(Func<int, Result<RunModel>> start) : IRunBroker
    {
        private int _calls;

        /// <inheritdoc />
        Task<Result<RunModel>> IRunBroker.StartAsync(
            Guid pipelineId,
            WorkType kind,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(start(++_calls));
        }

        /// <inheritdoc />
        Task<Result<RunModel>> IRunBroker.GetAsync(Guid runId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        Task<Result<IReadOnlyList<RunModel>>> IRunBroker.GetAllAsync(
            IReadOnlyCollection<Guid> pipelineIds,
            int limit,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        Task<Result<ContentSourceRunPage>> IRunBroker.GetAllByContentSourceAsync(
            Guid contentSourceId,
            ContentSourceRunQuery query,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        Task<Result<IReadOnlyList<RunStepModel>>> IRunBroker.GetAllStepsAsync(Guid runId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        Task<Result<RunModel>> IRunBroker.CancelAsync(Guid runId, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        Task<Result<PipelineModel>> IRunBroker.SetPausedAsync(
            Guid pipelineId,
            bool isPaused,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        Task<Result<IReadOnlyList<HostHealthModel>>> IRunBroker.HostsAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        Task<Result<ContentSourceHealthModel>> IRunBroker.SetReadingPaceAsync(
            Guid contentSourceId,
            int minDelayMs,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }
}
