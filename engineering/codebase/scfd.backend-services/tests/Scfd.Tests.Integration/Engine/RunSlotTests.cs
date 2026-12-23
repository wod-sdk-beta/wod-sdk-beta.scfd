using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>What happens when a slot already has its run, finished or still active.</summary>
public sealed class RunSlotTests
{
    private const string Entry = "https://mstar.uz/sitemap.xml";

    [Fact]
    public async Task Start_ShouldGiveAFinishedRunNoMoreWork_WhenItsSlotIsTaken()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        host.Fetcher.Set(Entry, "<urlset><url><loc>https://mstar.uz/events/1</loc></url></urlset>", "application/xml");
        host.Fetcher.Set("https://mstar.uz/events/1", string.Empty, status: 404);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var preview = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostFollowUpCapture));
        preview.CompletionReasonType.Should().Be(RunReasonType.NoItems, "nothing is discovered yet");
        EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture));
        (await host.DrainAsync()).Should().Be(1);

        // The clock has not moved, so this start asks for the slot of the finished run.
        var again = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostFollowUpCapture));

        again.Id.Should().Be(preview.Id);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE run_id=@run", ("run", again.Id)))
            .Should().Be(0, "no worker claims the work of a finished run");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries WHERE reserved_run_id IS NOT NULL")).Should().Be(0);
    }

    [Fact]
    public async Task Scheduler_ShouldNotCountASlotAsQueued_WhenTheRunBeforeItIsStillActive()
    {
        await using var host = await EngineHost.StartAsync();
        await host.RegisterAsync(schedules: [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(5) }]);
        using var scope = host.Services.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        (await engine.QueueDueAsync()).Should().Be(1);
        host.Clock.Advance(TimeSpan.FromMinutes(5));

        (await engine.QueueDueAsync()).Should().Be(0);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs")).Should().Be(1);
    }
}
