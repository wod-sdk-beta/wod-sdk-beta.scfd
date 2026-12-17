using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Api.Marketplace;
using Scfd.Api.Ocharo;
using Scfd.Api.Pipelines;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace ScfdSources.Tests.E2E;

/// <summary>A host verb checks its arguments first, syncs only to collect or provision, and stops on a failure.</summary>
public sealed class ContentPackageSyncVerbTests
{
    private const string RawText = "RAW-SYNC-ERROR-TEXT-4417";

    [Theory]
    [InlineData("run")]
    [InlineData("run --pipeline not-a-guid")]
    [InlineData("run --pipeline 5f1c0f4e-95c7-47cd-9f0a-3b0b2f2a7d11 --kind nowhere")]
    [InlineData("bogus")]
    public async Task PipelinesRun_ShouldAnswerItsUsageWithExitTwo_BeforeAnySync(string commandLine)
    {
        var sync = new FakeContentPackageSync { FailureText = RawText };
        await using var host = await SyncGateHost.BuildAsync(sync, null, "internal", null, null);

        var result = await RunAsync(PipelinesVerb.RunAsync, host, commandLine);

        result.Exit.Should().Be(2);
        result.Error.Should().Contain("Usage: pipelines run");
        sync.Calls.Should().Be(0);
    }

    [Fact]
    public async Task PipelinesRun_ShouldSyncFirstAndExitOneWithOneLine_WhenTheSyncFails()
    {
        var sync = new FakeContentPackageSync { FailureText = RawText };
        await using var host = await SyncGateHost.BuildAsync(sync, null, "internal", null, null);

        var result = await RunAsync(PipelinesVerb.RunAsync, host, $"run --pipeline {Guid.NewGuid():D}");

        result.Exit.Should().Be(1);
        result.Output.Should().BeEmpty();
        OneLine(result.Error).Should().StartWith("pipelines run: the content package sync failed (Conflict)").And.NotContain(RawText);
        sync.Calls.Should().Be(1);
        (await SyncGateHost.ScalarAsync<long>(host, "SELECT count(*) FROM scfd.runs")).Should().Be(0);
    }

    [Fact]
    public async Task Pipelines_ShouldSyncOnlyForRun_NeverForAnotherCommand()
    {
        var sync = new FakeContentPackageSync { FailureText = RawText };
        await using var host = await SyncGateHost.BuildAsync(sync, null, "internal", null, null);

        var active = await RunAsync(PipelinesVerb.RunAsync, host, "active");
        var hosts = await RunAsync(PipelinesVerb.RunAsync, host, "hosts");
        var show = await RunAsync(PipelinesVerb.RunAsync, host, $"show --pipeline {Guid.NewGuid():D}");

        active.Exit.Should().Be(0, active.Error);
        hosts.Exit.Should().Be(0, hosts.Error);
        show.Error.Should().NotContain("content package sync");
        sync.Calls.Should().Be(0, "only run syncs");
    }

    [Fact]
    public async Task PipelinesRun_ShouldStartARunOnlyForASourceItsOwnSyncAccepted()
    {
        var sync = new FakeContentPackageSync();
        await using var host = await SyncGateHost.BuildAsync(sync, null, "internal", null, null);
        var declarer = new HostSourceDeclarer(host.Services);
        var accepted = await declarer.DeclareSiteAsync("accepted.example");
        var absent = await declarer.DeclareSiteAsync("absent.example");
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var acceptedPipeline = Value(await registry.DeclarePipelineAsync(new() { ContentSourceId = accepted.Id, Name = "Accepted" }));
        var absentPipeline = Value(await registry.DeclarePipelineAsync(new() { ContentSourceId = absent.Id, Name = "Absent" }));
        host.Services.GetRequiredService<EligibleContentSources>().Publish([]);
        sync.Accepted = [accepted.Id];

        var started = await RunAsync(PipelinesVerb.RunAsync, host, $"run --pipeline {acceptedPipeline.Id:D}");
        var refused = await RunAsync(PipelinesVerb.RunAsync, host, $"run --pipeline {absentPipeline.Id:D}");

        started.Exit.Should().Be(0, started.Error);
        refused.Exit.Should().Be(1);
        refused.Output.Should().BeEmpty();
        OneLine(refused.Error).Should().Be("pipelines run: This host has not loaded the package of the source.");
        sync.Calls.Should().Be(2, "each run syncs in its own process");
        (await SyncGateHost.ScalarAsync<string>(host, "SELECT string_agg(pipeline_id::text, ',') FROM scfd.runs")).Should().Be(acceptedPipeline.Id.ToString());
    }

    [Theory]
    [InlineData("marketplace")]
    [InlineData("setup")]
    [InlineData("setup --profile")]
    [InlineData("setup --profile nowhere")]
    [InlineData("status --profile haven --run")]
    [InlineData("setup --profile haven --issue-key --rotate-key")]
    public async Task MarketplaceSetup_ShouldAnswerItsUsageWithExitTwo_BeforeAnySync(string commandLine)
    {
        var sync = new FakeContentPackageSync { FailureText = RawText };
        await using var host = await SyncGateHost.BuildAsync(sync, null, "internal", null, null);

        var result = await RunAsync(MarketplaceSetupVerb.RunAsync, host, commandLine);

        result.Exit.Should().Be(2);
        result.Error.Should().Contain("Usage: marketplace setup");
        sync.Calls.Should().Be(0);
    }

    [Fact]
    public async Task MarketplaceSetup_ShouldRunStatusWithoutASync_AndRefuseAPublicHostBeforeIt()
    {
        var sync = new FakeContentPackageSync { RunsHostSync = true };
        await using var host = await SyncGateHost.BuildAsync(sync, null, "internal", null, null);
        await using var publicHost = await SyncGateHost.BuildAsync(sync, null, "public", null, null);
        (await RunAsync(MarketplaceSetupVerb.RunAsync, host, "setup --profile haven")).Exit.Should().Be(0);
        sync.FailureText = RawText;

        var status = await RunAsync(MarketplaceSetupVerb.RunAsync, host, "status --profile haven");
        var refused = await RunAsync(MarketplaceSetupVerb.RunAsync, publicHost, "setup --profile haven");

        status.Exit.Should().Be(0, status.Error);
        refused.Exit.Should().Be(1);
        refused.Error.Should().Contain("runs on the internal source host");
        sync.Calls.Should().Be(1, "only the first setup synced");
    }

    [Fact]
    public async Task MarketplaceSetup_ShouldExitOneWithOneLineAndProvisionNothing_WhenTheSyncFails()
    {
        var sync = new FakeContentPackageSync { FailureText = RawText };
        await using var host = await SyncGateHost.BuildAsync(sync, null, "internal", null, null);

        var result = await RunAsync(MarketplaceSetupVerb.RunAsync, host, "setup --profile haven --schedules --run");

        result.Exit.Should().Be(1);
        result.Output.Should().BeEmpty();
        OneLine(result.Error).Should().StartWith("marketplace setup: the content package sync failed (Conflict)").And.NotContain(RawText);
        sync.Calls.Should().Be(1);
        await AssertNothingProvisionedAsync(host);
    }

    [Fact]
    public async Task MarketplaceSetup_ShouldProvisionAfterASuccessfulSync()
    {
        var sync = new FakeContentPackageSync { RunsHostSync = true };
        await using var host = await SyncGateHost.BuildAsync(sync, null, "internal", null, null);

        var result = await RunAsync(MarketplaceSetupVerb.RunAsync, host, "setup --profile haven");

        result.Exit.Should().Be(0, result.Error);
        sync.Calls.Should().Be(1);
        (await SyncGateHost.ScalarAsync<long>(host, "SELECT count(*) FROM scfd.pipelines")).Should().BePositive();
    }

    [Theory]
    [InlineData("ocharo")]
    [InlineData("setup --force")]
    [InlineData("setup --publisher")]
    [InlineData("setup --selector-reset")]
    [InlineData("setup --instagram --refresh")]
    [InlineData("status --bogus")]
    public async Task OcharoSetup_ShouldAnswerItsUsageOrRefusalWithExitTwo_BeforeAnySync(string commandLine)
    {
        var sync = new FakeContentPackageSync { FailureText = RawText };
        await using var host = await SyncGateHost.BuildAsync(sync, null, "internal", null, null);

        var result = await RunAsync(OcharoSetupVerb.RunAsync, host, commandLine);

        result.Exit.Should().Be(2);
        result.Error.Should().NotBeEmpty();
        sync.Calls.Should().Be(0);
    }

    [Fact]
    public async Task OcharoSetup_ShouldRunStatusWithoutASync_AndRefuseAPublicHostBeforeIt()
    {
        var sync = new FakeContentPackageSync { RunsHostSync = true };
        await using var host = await SyncGateHost.BuildAsync(sync, null, "internal", null, null);
        await using var publicHost = await SyncGateHost.BuildAsync(sync, null, "public", null, null);
        (await RunAsync(OcharoSetupVerb.RunAsync, host, "setup --publisher afisha")).Exit.Should().Be(0);
        sync.FailureText = RawText;

        var status = await RunAsync(OcharoSetupVerb.RunAsync, host, "status");
        var refused = await RunAsync(OcharoSetupVerb.RunAsync, publicHost, "setup --publisher afisha");
        var refusedStatus = await RunAsync(OcharoSetupVerb.RunAsync, publicHost, "status");

        status.Exit.Should().Be(0, status.Error);
        refused.Exit.Should().Be(1);
        refused.Error.Should().Contain("runs on the internal source host");
        refusedStatus.Exit.Should().Be(1);
        sync.Calls.Should().Be(1, "only the first setup synced");
    }

    [Fact]
    public async Task OcharoSetup_ShouldExitOneWithOneLineAndProvisionNothing_WhenTheSyncFails()
    {
        var sync = new FakeContentPackageSync { FailureText = RawText };
        await using var host = await SyncGateHost.BuildAsync(sync, null, "internal", null, null);

        var result = await RunAsync(OcharoSetupVerb.RunAsync, host, "setup --publisher afisha --schedules --run");

        result.Exit.Should().Be(1);
        result.Output.Should().BeEmpty();
        OneLine(result.Error).Should().StartWith("ocharo setup: the content package sync failed (Conflict)").And.NotContain(RawText);
        sync.Calls.Should().Be(1);
        await AssertNothingProvisionedAsync(host);
    }

    [Fact]
    public async Task OcharoSetup_ShouldProvisionAfterASuccessfulSync()
    {
        var sync = new FakeContentPackageSync { RunsHostSync = true };
        await using var host = await SyncGateHost.BuildAsync(sync, null, "internal", null, null);

        var result = await RunAsync(OcharoSetupVerb.RunAsync, host, "setup --publisher afisha");

        result.Exit.Should().Be(0, result.Error);
        sync.Calls.Should().Be(1);
        (await SyncGateHost.ScalarAsync<long>(host, "SELECT count(*) FROM scfd.pipelines")).Should().BePositive();
    }

    private static async Task AssertNothingProvisionedAsync(WebApplication host)
    {
        foreach (string table in new[] { "tenants", "content_publishers", "content_sources", "pipelines", "schedules", "runs", "subscriptions" })
            (await SyncGateHost.ScalarAsync<long>(host, $"SELECT count(*) FROM scfd.{table}")).Should().Be(0, $"a failed sync provisions no {table}");
    }

    private static string OneLine(string error)
    {
        string text = error.TrimEnd();
        text.Should().NotContain("\n", "the reason is one line");

        return text;
    }

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value
        : throw new InvalidOperationException(((Result<T>.Failure)result).Error.Message);

    private static async Task<(int Exit, string Output, string Error)> RunAsync(
        Func<IServiceProvider, IReadOnlyList<string>, TextWriter, TextWriter, CancellationToken, Task<int>> verb,
        WebApplication host, string commandLine)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        string[] arguments = commandLine.Split(' ');
        // A command line that names the verb first stands for the process arguments; the verb receives what follows.
        int exit = await verb(host.Services, arguments[0] is "ocharo" or "marketplace" or "pipelines" ? arguments[1..] : arguments, output, error, CancellationToken.None);

        return (exit, output.ToString(), error.ToString());
    }
}
