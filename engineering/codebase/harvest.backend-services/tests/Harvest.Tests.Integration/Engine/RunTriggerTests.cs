using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Runs;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;

namespace Harvest.Tests.Integration.Engine;

/// <summary>Verifies what a run records about what queued it, and that the source's master pause lets a scheduled run that
/// already started finish while the host's own pauses still hold it, over the real registry, scheduler and queue.</summary>
public sealed class RunTriggerTests
{
    [Fact]
    public async Task Runs_ShouldRecordManual_ForHarvestNow_AndSchedule_ForTheScheduler()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddHarvestSources());
        var registration = await host.RegisterAsync(schedules:
            [new() { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1) }]);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<HarvestEngine>();
        var overview = scope.ServiceProvider.GetRequiredService<ISourceOverviewBroker>();

        (await engine.QueueDueAsync()).Should().Be(1);
        var scheduled = EngineHost.Data(await runs.ListAsync(registration.PipelineId)).Should().ContainSingle().Subject;
        var first = EngineHost.Data(await overview.ListOverviewAsync(registration.ContainerId)).Single();

        scheduled.Trigger.Should().Be(RunTrigger.Schedule);
        first.LastHarvest.Should().Match<SourceHarvestModel>(last => last.RunId == scheduled.Id && last.Trigger == RunTrigger.Schedule);
        first.Sections.Single().LastRun!.Trigger.Should().Be(RunTrigger.Schedule);

        // The scheduler's slot holds the current second; a harvest now a second later takes a slot of its own.
        EngineHost.Data(await runs.CancelAsync(scheduled.Id));
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        var manual = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        var second = EngineHost.Data(await overview.ListOverviewAsync(registration.ContainerId)).Single();

        manual.Id.Should().NotBe(scheduled.Id);
        manual.Trigger.Should().Be(RunTrigger.Manual);
        EngineHost.Data(await runs.GetAsync(manual.Id)).Trigger.Should().Be(RunTrigger.Manual);
        EngineHost.Data(await runs.GetAsync(scheduled.Id)).Trigger.Should().Be(RunTrigger.Schedule);
        second.LastHarvest.Should().Match<SourceHarvestModel>(last => last.RunId == manual.Id && last.Trigger == RunTrigger.Manual);
        second.Sections.Single().LastRun!.Trigger.Should().Be(RunTrigger.Manual);
    }

    [Fact]
    public async Task MasterPause_ShouldLetAStartedScheduledRunFinish_AndHoldARunThatHasNotStarted()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
            [new() { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1) }]);
        Fixtures(host, count: 2);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<HarvestEngine>();
        var pipeline = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId));
        var other = EngineHost.Data(await registry.DeclarePipelineAsync(new()
        {
            ContainerId = pipeline.ContainerId, SourceId = pipeline.SourceId, Scope = new() { Url = "https://mstar.uz/other" },
        }));
        (await engine.QueueDueAsync()).Should().Be(1);
        var scheduled = EngineHost.Data(await runs.ListAsync(pipeline.Id)).Single();
        (await host.ProcessAsync()).Should().BeTrue(); // The sitemap starts the run and queues its two details.
        var waiting = EngineHost.Data(await runs.StartAsync(other.Id));

        EngineHost.Data(await registry.UpdateSourceAsync(pipeline.SourceId, new() { Paused = true })).State.Should().Be(SourceState.Paused);

        (await host.DrainAsync()).Should().Be(2, "the started run finishes the details it queued");
        var finished = EngineHost.Data(await runs.GetAsync(scheduled.Id));
        finished.Status.Should().Be(RunStatus.Completed);
        finished.Trigger.Should().Be(RunTrigger.Schedule);
        finished.Captured.Should().Be(2);
        (await host.ScalarAsync<long>("SELECT count(*) FROM harvest_work_item WHERE run_id=@id AND state<>'done'",
            ("id", scheduled.Id))).Should().Be(0);
        EngineHost.Data(await runs.GetAsync(waiting.Id)).Status.Should().Be(RunStatus.Queued);
        (await host.ScalarAsync<long>("SELECT count(*) FROM harvest_work_item WHERE run_id=@id AND state='queued'",
            ("id", waiting.Id))).Should().BePositive();
        host.Fetcher.Calls.Should().HaveCount(3, "the run that had not started fetched nothing");

        (await runs.StartAsync(pipeline.Id)).Should().BeOfType<Result<RunModel>.Failure>()
            .Subject.Error.Type.Should().Be(AppErrorType.Forbidden);
        host.Clock.Advance(TimeSpan.FromHours(1));
        (await engine.QueueDueAsync()).Should().Be(0, "a paused source's due schedule queues nothing");

        var stopped = EngineHost.Data(await runs.CancelAsync(waiting.Id));

        stopped.Status.Should().Be(RunStatus.Cancelled);
        stopped.Trigger.Should().Be(RunTrigger.Manual);
    }

    [Theory]
    [InlineData("harvest_host_lane")]
    [InlineData("harvest_host_state")]
    public async Task MasterPause_ShouldKeepAProtectivePauseHoldingAStartedRun(string table)
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
            [new() { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1) }]);
        Fixtures(host, count: 2);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<HarvestEngine>();
        var source = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId)).SourceId;
        (await engine.QueueDueAsync()).Should().Be(1);
        var scheduled = EngineHost.Data(await runs.ListAsync(registration.PipelineId)).Single();
        (await host.ProcessAsync()).Should().BeTrue();
        EngineHost.Data(await registry.UpdateSourceAsync(source, new() { Paused = true }));
        // A challenge, block or rate limit pauses the host or its lane, never the source's state.
        await host.ExecuteAsync($"UPDATE {table} SET paused_until=@until WHERE host_key='mstar.uz'",
            ("until", host.Clock.GetUtcNow().AddMinutes(20)));

        (await host.ProcessAsync()).Should().BeFalse("the protective pause holds the started run");
        EngineHost.Data(await runs.GetAsync(scheduled.Id)).Status.Should().Be(RunStatus.Running);

        host.Clock.Advance(TimeSpan.FromMinutes(21));

        (await host.DrainAsync()).Should().Be(2);
        EngineHost.Data(await runs.GetAsync(scheduled.Id)).Status.Should().Be(RunStatus.Completed);
    }

    [Fact]
    public async Task MasterPause_ShouldLetAStartedRunResume_OnceItsRateLimitCooldownEnds()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
            [new() { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1) }]);
        Fixtures(host, count: 2);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<HarvestEngine>();
        var source = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId)).SourceId;
        (await engine.QueueDueAsync()).Should().Be(1);
        var scheduled = EngineHost.Data(await runs.ListAsync(registration.PipelineId)).Single();
        (await host.ProcessAsync()).Should().BeTrue();
        // A rate-limited capture waits out the provider's cooldown as a paused run, its item queued again behind the cooldown.
        await host.ExecuteAsync("""
            UPDATE harvest_runs SET status='paused',fetch_outcome='rate_limited' WHERE id=@run;
            UPDATE harvest_work_item SET outcome='rate_limited',not_before=@until
              WHERE id=(SELECT id FROM harvest_work_item WHERE run_id=@run AND state='queued' ORDER BY id LIMIT 1)
            """, ("run", scheduled.Id), ("until", host.Clock.GetUtcNow().AddMinutes(5)));
        EngineHost.Data(await registry.UpdateSourceAsync(source, new() { Paused = true }));

        (await host.ProcessAsync()).Should().BeFalse("the cooldown still holds the run");

        host.Clock.Advance(TimeSpan.FromMinutes(6));

        (await host.DrainAsync()).Should().Be(2);
        EngineHost.Data(await runs.GetAsync(scheduled.Id)).Status.Should().Be(RunStatus.Completed);
    }

    [Fact]
    public async Task MasterPause_ShouldLetAStartedRunResume_OnceTheHostsRetryAfterEnds()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
            [new() { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1) }]);
        Fixtures(host, count: 2);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<HarvestEngine>();
        var source = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId)).SourceId;
        (await engine.QueueDueAsync()).Should().Be(1);
        var scheduled = EngineHost.Data(await runs.ListAsync(registration.PipelineId)).Single();
        (await host.ProcessAsync()).Should().BeTrue();
        // A rate limit's Retry-After holds the whole host; the queued item keeps no cooldown of its own.
        await host.ExecuteAsync("""
            UPDATE harvest_runs SET status='paused',fetch_outcome='rate_limited' WHERE id=@run;
            UPDATE harvest_work_item SET outcome='rate_limited'
              WHERE id=(SELECT id FROM harvest_work_item WHERE run_id=@run AND state='queued' ORDER BY id LIMIT 1);
            UPDATE harvest_host_state SET retry_after_until=@until WHERE host_key='mstar.uz'
            """, ("run", scheduled.Id), ("until", host.Clock.GetUtcNow().AddMinutes(5)));
        (await host.ScalarAsync<long>("SELECT count(*) FROM harvest_work_item WHERE run_id=@run AND not_before>@now",
            ("run", scheduled.Id), ("now", host.Clock.GetUtcNow()))).Should().Be(0, "only the host's retry-after holds the run");
        (await host.ScalarAsync<long>("SELECT count(*) FROM harvest_host_state WHERE host_key='mstar.uz' AND retry_after_until>@now",
            ("now", host.Clock.GetUtcNow()))).Should().Be(1);
        EngineHost.Data(await registry.UpdateSourceAsync(source, new() { Paused = true }));

        (await host.ProcessAsync()).Should().BeFalse("the host's retry-after still holds the run");
        host.Fetcher.Calls.Should().HaveCount(1, "only the sitemap was fetched before the hold");

        host.Clock.Advance(TimeSpan.FromMinutes(6));

        (await host.DrainAsync()).Should().Be(2);
        EngineHost.Data(await runs.GetAsync(scheduled.Id)).Status.Should().Be(RunStatus.Completed);
    }

    private static void Fixtures(EngineHost host, int count)
    {
        host.Fetcher.Set("https://mstar.uz/sitemap.xml", "<urlset>" + string.Concat(Enumerable.Range(1, count)
            .Select(index => $"<url><loc>https://mstar.uz/events/{index}</loc></url>")) + "</urlset>", "application/xml");
        for (var index = 1; index <= count; index++) host.Fetcher.Set($"https://mstar.uz/events/{index}", Event(index));
    }

    private static string Event(int index) => $$"""
        <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
        "name":"The fixture {{index}}","description":"An event with music.","startDate":"2026-11-0{{index}}T19:00:00+05:00"}</script></html>
        """;
}
