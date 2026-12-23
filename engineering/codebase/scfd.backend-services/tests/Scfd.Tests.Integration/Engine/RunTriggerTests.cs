using Scfd.Tests.Shared;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Engine;

/// <summary>What a run records about what queued it, and how the pauses treat a started scheduled run.</summary>
public sealed class RunTriggerTests
{
    [Fact]
    public async Task Runs_ShouldRecordManual_ForCollectNow_AndSchedule_ForTheScheduler()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdContentSources());
        var registration = await host.RegisterAsync(schedules:
            [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }]);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var overview = scope.ServiceProvider.GetRequiredService<IContentSourceOverviewBroker>();

        (await engine.QueueDueAsync()).Should().Be(1);
        var scheduled = EngineHost.Data(await runs.ListAsync([registration.PipelineId], RunListConstants.DefaultLimit)).Should().ContainSingle().Subject;
        var first = EngineHost.Data(await overview.ListOverviewAsync()).Single();

        scheduled.TriggerType.Should().Be(RunTriggerType.Schedule);
        first.LastPostFollowUpCapture.Should().Match<ContentSourcePostFollowUpCaptureModel>(last => last.RunId == scheduled.Id && last.TriggerType == RunTriggerType.Schedule);
        first.Sections.Single().LastRun!.TriggerType.Should().Be(RunTriggerType.Schedule);

        // The scheduler's slot holds the current second; a Post FollowUp Capture a second later gets its own.
        EngineHost.Data(await runs.CancelAsync(scheduled.Id));
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        var manual = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        var second = EngineHost.Data(await overview.ListOverviewAsync()).Single();

        manual.Id.Should().NotBe(scheduled.Id);
        manual.TriggerType.Should().Be(RunTriggerType.Manual);
        EngineHost.Data(await runs.GetAsync(manual.Id)).TriggerType.Should().Be(RunTriggerType.Manual);
        EngineHost.Data(await runs.GetAsync(scheduled.Id)).TriggerType.Should().Be(RunTriggerType.Schedule);
        second.LastPostFollowUpCapture.Should().Match<ContentSourcePostFollowUpCaptureModel>(last => last.RunId == manual.Id && last.TriggerType == RunTriggerType.Manual);
        second.Sections.Single().LastRun!.TriggerType.Should().Be(RunTriggerType.Manual);
    }

    [Fact]
    public async Task MasterPause_ShouldLetAStartedScheduledRunFinish_AndHoldARunThatHasNotStarted()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
            [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }]);
        Fixtures(host, count: 2);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var pipeline = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId));
        var other = EngineHost.Data(await registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = pipeline.ContentSourceId, Scope = new() { Url = "https://mstar.uz/other" },
        }));
        (await engine.QueueDueAsync()).Should().Be(1);
        var scheduled = EngineHost.Data(await runs.ListAsync([pipeline.Id], RunListConstants.DefaultLimit)).Single();
        (await host.ProcessAsync()).Should().BeTrue(); // The sitemap starts the run and queues its two details.
        var waiting = EngineHost.Data(await runs.StartAsync(other.Id));

        EngineHost.Data(await ContentSourceRunControls.SetAsync(scope.ServiceProvider, pipeline.ContentSourceId, isPaused: true)).Status.Should().Be(ContentSourceStatus.Paused);

        (await host.DrainAsync()).Should().Be(2, "the started run finishes the details it queued");
        var finished = EngineHost.Data(await runs.GetAsync(scheduled.Id));
        finished.Status.Should().Be(RunStatus.Completed);
        finished.TriggerType.Should().Be(RunTriggerType.Schedule);
        finished.Captured.Should().Be(2);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE run_id=@id AND state<>'done'",
            ("id", scheduled.Id))).Should().Be(0);
        EngineHost.Data(await runs.GetAsync(waiting.Id)).Status.Should().Be(RunStatus.Queued);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE run_id=@id AND state='queued'",
            ("id", waiting.Id))).Should().BePositive();
        host.Fetcher.Calls.Should().HaveCount(3, "the run that had not started fetched nothing");

        (await runs.StartAsync(pipeline.Id)).Should().BeOfType<Result<RunModel>.Failure>()
            .Subject.Error.Type.Should().Be(AppErrorType.Forbidden);
        host.Clock.Advance(TimeSpan.FromHours(1));
        (await engine.QueueDueAsync()).Should().Be(0, "a paused source's due schedule queues nothing");

        var stopped = EngineHost.Data(await runs.CancelAsync(waiting.Id));

        stopped.Status.Should().Be(RunStatus.Cancelled);
        stopped.TriggerType.Should().Be(RunTriggerType.Manual);
    }

    [Theory]
    [InlineData("scfd.host_lane")]
    [InlineData("scfd.host_state")]
    public async Task MasterPause_ShouldKeepAProtectivePauseHoldingAStartedRun(string table)
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
            [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }]);
        Fixtures(host, count: 2);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var source = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId)).ContentSourceId;
        (await engine.QueueDueAsync()).Should().Be(1);
        var scheduled = EngineHost.Data(await runs.ListAsync([registration.PipelineId], RunListConstants.DefaultLimit)).Single();
        (await host.ProcessAsync()).Should().BeTrue();
        EngineHost.Data(await ContentSourceRunControls.SetAsync(scope.ServiceProvider, source, isPaused: true));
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
            [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }]);
        Fixtures(host, count: 2);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var source = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId)).ContentSourceId;
        (await engine.QueueDueAsync()).Should().Be(1);
        var scheduled = EngineHost.Data(await runs.ListAsync([registration.PipelineId], RunListConstants.DefaultLimit)).Single();
        (await host.ProcessAsync()).Should().BeTrue();
        // A rate-limited capture waits out the provider's cooldown as a paused run, its item queued again behind it.
        await host.ExecuteAsync("""
            UPDATE scfd.runs SET status='paused',fetch_outcome_type='rate_limited' WHERE id=@run;
            UPDATE scfd.work_item SET outcome='rate_limited',not_before=@until
              WHERE id=(SELECT id FROM scfd.work_item WHERE run_id=@run AND state='queued' ORDER BY id LIMIT 1)
            """, ("run", scheduled.Id), ("until", host.Clock.GetUtcNow().AddMinutes(5)));
        EngineHost.Data(await ContentSourceRunControls.SetAsync(scope.ServiceProvider, source, isPaused: true));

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
            [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }]);
        Fixtures(host, count: 2);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var source = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId)).ContentSourceId;
        (await engine.QueueDueAsync()).Should().Be(1);
        var scheduled = EngineHost.Data(await runs.ListAsync([registration.PipelineId], RunListConstants.DefaultLimit)).Single();
        (await host.ProcessAsync()).Should().BeTrue();
        // A rate limit's Retry-After holds the whole host; the queued item keeps no cooldown of its own.
        await host.ExecuteAsync("""
            UPDATE scfd.runs SET status='paused',fetch_outcome_type='rate_limited' WHERE id=@run;
            UPDATE scfd.work_item SET outcome='rate_limited'
              WHERE id=(SELECT id FROM scfd.work_item WHERE run_id=@run AND state='queued' ORDER BY id LIMIT 1);
            UPDATE scfd.host_state SET retry_after_until=@until WHERE host_key='mstar.uz'
            """, ("run", scheduled.Id), ("until", host.Clock.GetUtcNow().AddMinutes(5)));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE run_id=@run AND not_before>@now",
            ("run", scheduled.Id), ("now", host.Clock.GetUtcNow()))).Should().Be(0, "only the host's retry-after holds the run");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.host_state WHERE host_key='mstar.uz' AND retry_after_until>@now",
            ("now", host.Clock.GetUtcNow()))).Should().Be(1);
        EngineHost.Data(await ContentSourceRunControls.SetAsync(scope.ServiceProvider, source, isPaused: true));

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
