using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Which known links a check run takes, and what an unreadable link does to the queue and the run.</summary>
public sealed class LinkCheckQueueTests
{
    private const string Sitemap = "https://mstar.uz/sitemap.xml";
    private const string First = "https://mstar.uz/events/1";
    private const string Second = "https://mstar.uz/events/2";

    [Fact]
    public async Task CheckRuns_ShouldQueueEachDueLinkOnce_WhenSevenSectionsShareTheSource()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdWebBroker<OlxSourceAdapter, OlxCaptureReader>());
        string[] sections =
        [
            OlxSourceAdapter.ApartmentRentCatalog, OlxSourceAdapter.HouseRentCatalog, OlxSourceAdapter.DailyRentCatalog,
            OlxSourceAdapter.ApartmentSaleCatalog, OlxSourceAdapter.HouseSaleCatalog, OlxSourceAdapter.CommercialRentCatalog,
            OlxSourceAdapter.CommercialSaleCatalog,
        ];
        foreach (string section in sections)
            await host.RegisterAsync("www.olx.uz", ContentSourceReadMethod.Page, pipelineScope: new() { Url = section }, limits: new() { MaxProbes = 2 },
                schedules: [new() { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(24) }]);
        // Fourteen ads of one section: two for each of the seven daily check runs of the source.
        string[] ads = [.. Enumerable.Range(1, 14).Select(index => $"https://www.olx.uz/d/obyavlenie/kvartira-IDad{index:00}.html")];
        host.Fetcher.Set(sections[0], "<html lang='ru'><div data-testid='listing-grid'>"
            + string.Concat(ads.Select(ad => $"<a href='{new Uri(ad).AbsolutePath}'>Ad</a>")) + "</div></html>");
        foreach (string ad in ads)
            host.Fetcher.Set(ad, $"<html lang='ru'><div data-testid='offer_title'><h4>{ad}</h4></div><div data-testid='ad_description'><div>{ad}</div></div></html>");
        var pipeline = await host.ScalarAsync<Guid>("SELECT id FROM scfd.pipelines WHERE scope->>'url'=@url", ("url", sections[0]));
        (await RunAsync(host, pipeline, WorkType.Capture)).Captured.Should().Be(14);
        host.Clock.Advance(TimeSpan.FromHours(24));
        host.Fetcher.Calls.Clear();

        using (var scope = host.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ScfdEngine>().QueueDueAsync();

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id WHERE r.type='check'"))
            .Should().Be(14, "seven runs of two probes cover the fourteen due links");
        await host.DrainAsync();
        host.Fetcher.Calls.Should().BeEquivalentTo(ads, "each ad is asked for once");
    }

    [Fact]
    public async Task CheckRun_ShouldTakeALink_WhenOnlyAPausedPipelineStillHoldsIt()
    {
        await using var host = await EngineHost.StartAsync();
        var paused = await StartWithTwoLinksAsync(host, new(), ManualCheck());
        var active = await host.RegisterAsync(schedules: [ManualCheck()], pipelineScope: new() { Url = "https://mstar.uz/other" });
        host.Clock.Advance(TimeSpan.FromHours(6));
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        EngineHost.Data(await runs.StartAsync(paused, WorkType.Check));

        EngineHost.Data(await runs.StartAsync(active.PipelineId, WorkType.Check)).CompletionReasonType
            .Should().Be(RunReasonType.NoItems, "the first run already holds both links");

        EngineHost.Data(await runs.SetPausedAsync(paused, true));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        EngineHost.Data(await runs.StartAsync(active.PipelineId, WorkType.Check));

        (await host.DrainAsync()).Should().Be(2, "nobody works a paused pipeline's run, so its links are due to the others");
    }

    [Theory]
    [InlineData("redirect")]
    [InlineData("network_error")]
    [InlineData("blocked")]
    public async Task Check_ShouldReachTheNextLink_WhenTheOldestLinkCannotBeRead(string answer)
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = await StartWithTwoLinksAsync(host, new() { MaxProbes = 1 }, ManualCheck());
        Fail(host, First, answer);
        host.Fetcher.Set(Second, string.Empty, status: 410);

        host.Clock.Advance(TimeSpan.FromDays(1));
        await RunAsync(host, pipeline, WorkType.Check);
        host.Clock.Advance(TimeSpan.FromDays(1));
        await RunAsync(host, pipeline, WorkType.Check);

        (await StatusAsync(host, Second)).Should().Be("gone", "the link that cannot be read does not hold the head of the queue");
        (await StatusAsync(host, First)).Should().Be("live", "a page that cannot be read is no evidence against its link");
    }

    [Fact]
    public async Task Check_ShouldWaitLongerForEachUnreadableAnswer_UpToTwoDays_AndStartAgainOnceTheLinkIsRead()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = await StartWithTwoLinksAsync(host, new(), ManualCheck());
        Fail(host, First, "redirect");
        foreach (int hours in new[] { 6, 12, 24, 48, 48 })
        {
            host.Clock.Advance(TimeSpan.FromHours(48));

            await RunAsync(host, pipeline, WorkType.Check);

            (await WaitAsync(host, First)).Should().Be(TimeSpan.FromHours(hours));
            (await host.ScalarAsync<int>("SELECT check_count FROM scfd.link_schedule s JOIN scfd.post_links l ON l.id=s.link_id WHERE l.url=@url", ("url", First)))
                .Should().Be(1, "only the capture's sighting ever checked it");
        }

        host.Fetcher.Set(First, Event(1));
        host.Clock.Advance(TimeSpan.FromHours(48));
        await RunAsync(host, pipeline, WorkType.Check);
        (await WaitAsync(host, First)).Should().Be(TimeSpan.FromHours(6));

        Fail(host, First, "redirect");
        host.Clock.Advance(TimeSpan.FromHours(48));
        await RunAsync(host, pipeline, WorkType.Check);

        (await WaitAsync(host, First)).Should().Be(TimeSpan.FromHours(6), "a readable answer ended the failures in a row");
    }

    [Fact]
    public async Task Check_ShouldMoveTheLinkOn_WhenItsWorkerDiesOnEveryClaim()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = await StartWithTwoLinksAsync(host, new() { MaxProbes = 1 }, ManualCheck());
        host.Clock.Advance(TimeSpan.FromDays(1));
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline, WorkType.Check));
        string held = await host.ScalarAsync<string>("SELECT w.target FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id WHERE r.type='check'");

        await LoseEveryClaimAsync(host);

        (await WaitAsync(host, held)).Should().Be(TimeSpan.FromHours(6));
    }

    [Fact]
    public async Task CheckRun_ShouldEndPartial_WhenItReadOneLinkAndNotTheOther()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = await StartWithTwoLinksAsync(host, new(), ManualCheck());
        Fail(host, First, "redirect");
        host.Clock.Advance(TimeSpan.FromDays(1));

        var run = await RunAsync(host, pipeline, WorkType.Check);

        run.Status.Should().Be(RunStatus.Partial);
        run.CompletionReasonType.Should().Be(RunReasonType.DetailFailures);
        run.Failed.Should().Be(1);
        run.Unchanged.Should().Be(0, "a check never uses up the item limit");
    }

    [Fact]
    public async Task CheckRun_ShouldEndPartial_WhenItsLastItemCannotBeClaimed()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = await StartWithTwoLinksAsync(host, new(), ManualCheck());
        host.Clock.Advance(TimeSpan.FromDays(1));
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(pipeline, WorkType.Check));
        (await host.ProcessAsync()).Should().BeTrue();

        await LoseEveryClaimAsync(host);

        EngineHost.Data(await runs.GetAsync(queued.Id)).Status.Should().Be(RunStatus.Partial, "the claimer judges the run as its completion does");
    }

    [Fact]
    public async Task CheckRuns_ShouldKeepTheSchedulesOn_WhenOneLinkStaysUnreadable()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = await StartWithTwoLinksAsync(host, new(),
            new() { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) });
        Fail(host, First, "redirect");

        for (int run = 0; run < 10; run++)
        {
            host.Clock.Advance(TimeSpan.FromHours(48));
            (await RunAsync(host, pipeline, WorkType.Check)).Failed.Should().Be(1);
        }

        (await host.ScalarAsync<bool>("SELECT is_enabled FROM scfd.schedules WHERE pipeline_id=@p AND type='check'", ("p", pipeline)))
            .Should().BeTrue("the other link was checked in every run");
    }

    [Fact]
    public async Task RefusedRuns_ShouldStillTurnTheSchedulesOff_WhenOnlyTheirListingAnswers()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }]);
        PublishTwoEvents(host);
        Fail(host, First, "blocked");
        Fail(host, Second, "blocked");

        for (int run = 0; run < 10; run++)
        {
            host.Clock.Advance(TimeSpan.FromHours(17));
            await RunAsync(host, registration.PipelineId, WorkType.Capture);
        }

        (await host.ScalarAsync<bool>("SELECT is_enabled FROM scfd.schedules WHERE pipeline_id=@p", ("p", registration.PipelineId)))
            .Should().BeFalse("a listing the host still serves does not hide that it refuses every detail");
    }

    /// <summary>Registers a pipeline with a check row and captures two events, both due a check in six hours.</summary>
    private static async Task<Guid> StartWithTwoLinksAsync(EngineHost host, PipelineLimits limits, ScheduleDeclaration check)
    {
        var registration = await host.RegisterAsync(schedules: [check], limits: limits);
        PublishTwoEvents(host);
        (await RunAsync(host, registration.PipelineId, WorkType.Capture)).Captured.Should().Be(2);
        // The first link is the oldest one due.
        await host.ExecuteAsync("UPDATE scfd.link_schedule SET next_check_at=next_check_at-interval '1 second' WHERE link_id=(SELECT id FROM scfd.post_links WHERE url=@url)",
            ("url", First));

        return registration.PipelineId;
    }

    private static ScheduleDeclaration ManualCheck() => new() { Type = WorkType.Check, ModeType = ScheduleModeType.Manual };

    private static void PublishTwoEvents(EngineHost host)
    {
        host.Fetcher.Set(Sitemap, $"<urlset><url><loc>{First}</loc></url><url><loc>{Second}</loc></url></urlset>", "application/xml");
        host.Fetcher.Set(First, Event(1));
        host.Fetcher.Set(Second, Event(2));
    }

    /// <summary>Makes a page answer with something no check can read as evidence.</summary>
    private static void Fail(EngineHost host, string url, string answer) => host.Fetcher.Set(url, (_, _) =>
    {
        var elsewhere = host.Fetcher.Response(url, "<html></html>");

        return Task.FromResult(answer switch
        {
            "redirect" => elsewhere with { Document = elsewhere.Document! with { FinalUrl = new Uri("https://mstar.uz/events") } },
            "network_error" => new FetchResponse { OutcomeType = FetchOutcomeType.NetworkError, ResourceUsage = new() { Requests = 1 } },
            _ => new FetchResponse { OutcomeType = FetchOutcomeType.Blocked, ResourceUsage = new() { Requests = 1 } },
        });
    });

    /// <summary>Claims the next item until the engine gives up on it, each claim lost with its worker.</summary>
    private static async Task LoseEveryClaimAsync(EngineHost host)
    {
        using var scope = host.Services.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        for (int claim = 0; claim < ScfdEngine.MaxAttemptsPerItem; claim++)
        {
            (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None)).Should().NotBeNull();
            host.Clock.Advance(TimeSpan.FromSeconds(31));
        }

        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None)).Should().BeNull("the item is failed instead of claimed again");
    }

    private static async Task<RunModel> RunAsync(EngineHost host, Guid pipeline, WorkType kind)
    {
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(pipeline, kind));
        await host.DrainAsync();

        return EngineHost.Data(await runs.GetAsync(queued.Id));
    }

    private static Task<string> StatusAsync(EngineHost host, string url) =>
        host.ScalarAsync<string>("SELECT status FROM scfd.post_links WHERE url=@url", ("url", url));

    /// <summary>Reads how long from now the link's next check waits.</summary>
    private static async Task<TimeSpan> WaitAsync(EngineHost host, string url) =>
        await host.ScalarAsync<DateTimeOffset>("SELECT next_check_at FROM scfd.link_schedule s JOIN scfd.post_links l ON l.id=s.link_id WHERE l.url=@url", ("url", url))
        - host.Clock.GetUtcNow();

    private static string Event(int index) => $$"""
        <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
        "name":"The fixture {{index}}","description":"An event with music.","startDate":"2026-11-0{{index}}T19:00:00+05:00"}</script></html>
        """;
}
