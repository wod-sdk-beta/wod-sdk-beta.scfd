using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>What a run's time budget counts: its own work, never the wait for its host.</summary>
public sealed class RunTimeBudgetTests
{
    private const string Entry = "https://mstar.uz/sitemap.xml";
    private const string Other = "https://mstar.uz/other";

    [Fact]
    public async Task TimeBudget_ShouldCountOnlyTheRunsOwnWork_WhenAnotherSectionPausesTheHost()
    {
        await using var host = await EngineHost.StartAsync();
        var patient = await host.RegisterAsync(limits: new() { MaxDuration = TimeSpan.FromMinutes(20) });
        var refused = await host.RegisterAsync(pipelineScope: new() { Url = Other });
        Publish(host, 5);
        host.Fetcher.Set(Other, (_, _) => Task.FromResult(new FetchResponse
        {
            OutcomeType = FetchOutcomeType.RateLimited, RetryAfter = TimeSpan.FromMinutes(20), ResourceUsage = new() { Requests = 1 },
        }));
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var waiting = EngineHost.Data(await runs.StartAsync(patient.PipelineId));
        (await host.ProcessAsync()).Should().BeTrue(); // The listing queues the five details.
        var rival = EngineHost.Data(await runs.StartAsync(refused.PipelineId));
        await host.ExecuteAsync("UPDATE scfd.work_item SET priority=4 WHERE run_id=@run", ("run", rival.Id));
        (await host.DrainAsync()).Should().Be(1, "the other section's refusal pauses the host");
        host.Clock.Advance(TimeSpan.FromMinutes(31));

        await host.DrainAsync();

        var run = EngineHost.Data(await runs.GetAsync(waiting.Id));
        run.Status.Should().Be(RunStatus.Completed);
        run.CompletionReasonType.Should().Be(RunReasonType.Exhausted);
        run.Captured.Should().Be(5);
    }

    [Fact]
    public async Task TimeBudget_ShouldCountALostClaimOnlyUntilItsLeaseEnded()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxDuration = TimeSpan.FromMinutes(1) });
        Publish(host, 2);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        (await host.ProcessAsync()).Should().BeTrue();
        (await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None))
            .Should().NotBeNull("this claim's worker dies");
        host.Clock.Advance(TimeSpan.FromHours(2));

        await host.DrainAsync();

        EngineHost.Data(await runs.GetAsync(queued.Id)).Status.Should().Be(RunStatus.Completed);
    }

    [Fact]
    public async Task TimeBudget_ShouldCountFetchesAtTheSameTimeOnce()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxDuration = TimeSpan.FromSeconds(30) }, schedules:
        [
            new() { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 1 } },
            new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 4, Parallel = 3 } },
        ]);
        Publish(host, 4);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture));
        await host.DrainAsync();
        var queued = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostFollowUpCapture));
        var claims = new List<ScfdEngine.WorkClaim>();
        while (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Parallel, CancellationToken.None) is { } claim)
            claims.Add(claim);
        claims.Should().HaveCount(3);
        host.Clock.Advance(TimeSpan.FromSeconds(20));

        foreach (var claim in claims)
            await engine.ExecuteAsync(claim, CancellationToken.None);
        await host.DrainAsync();

        var run = EngineHost.Data(await runs.GetAsync(queued.Id));
        run.Status.Should().Be(RunStatus.Completed, "three fetches over the same 20 seconds are 20 seconds of work");
        run.Captured.Should().Be(4);
    }

    private static void Publish(EngineHost host, int count)
    {
        host.Fetcher.Set(Entry, "<urlset>" + string.Concat(Enumerable.Range(1, count)
            .Select(index => $"<url><loc>https://mstar.uz/events/{index}</loc></url>")) + "</urlset>", "application/xml");
        for (int index = 1; index <= count; index++)
            host.Fetcher.Set($"https://mstar.uz/events/{index}", $$"""
                <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
                "name":"The fixture {{index}}","description":"An event with music.","startDate":"2026-11-0{{index}}T19:00:00+05:00"}</script></html>
                """);
    }
}
