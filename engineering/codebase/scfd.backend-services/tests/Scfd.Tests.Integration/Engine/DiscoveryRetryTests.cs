using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace Scfd.Tests.Integration.Engine;

/// <summary>What a gone, refused or unreadable page does to its listing, its link and the catalog's cursor.</summary>
public sealed class DiscoveryRetryTests
{
    private const string Entry = "https://mstar.uz/sitemap.xml";
    private const string First = "https://mstar.uz/events/1";
    private const string Second = "https://mstar.uz/events/2";
    private const string OlxAd = "https://www.olx.uz/d/obyavlenie/kvartira-IDab12c.html";
    private const string OtherOlxAd = "https://www.olx.uz/d/obyavlenie/kvartira-IDzz99z.html";
    private static readonly string OlxCatalog = OlxSourceAdapter.ApartmentRentCatalog;
    private static readonly string OlxSecondPage = OlxCatalog + "?page=2";

    [Fact]
    public async Task GoneDiscovery_ShouldBeReadAgain_WhenTheCatalogStillListsItADayLater()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set(Entry, Listing(First), "application/xml");
        host.Fetcher.Set(First, string.Empty, status: 410);
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        await RunAsync(host, pipeline, WorkType.PostFollowUpCapture);
        host.Fetcher.Set(First, Event(1));

        // Each sighting before the wait ends leaves the listing gone and the wait as it is.
        foreach (var step in new[] { TimeSpan.FromHours(12), TimeSpan.FromHours(12) - TimeSpan.FromSeconds(1) })
        {
            host.Clock.Advance(step);
            await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
            (await RunAsync(host, pipeline, WorkType.PostFollowUpCapture)).CompletionReasonType.Should().Be(RunReasonType.NoItems);
        }
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);

        (await RunAsync(host, pipeline, WorkType.PostFollowUpCapture)).Captured.Should().Be(1);
        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries")).Should().Be("captured");
        host.Fetcher.Calls.Count(url => url == First).Should().Be(2, "once found gone, once a day later");
    }

    [Fact]
    public async Task GoneOlxAd_ShouldBecomeAPost_WhenItIsActiveAndListedAgain()
    {
        await using var host = await StartOlxAsync();
        var pipeline = (await host.RegisterAsync("www.olx.uz", ContentSourceReadMethod.Page, pipelineScope: new() { Url = OlxCatalog })).PipelineId;
        host.Fetcher.Set(OlxCatalog, OlxGrid(OlxAd, string.Empty));
        host.Fetcher.Set(OlxAd, "<html><div data-testid='ad-inactive'>Объявление неактивно</div></html>");

        await AssertReadAgainAsync(host, pipeline, OlxAd, OlxPage("Квартира"));
    }

    [Fact]
    public async Task GoneAfishaArticle_ShouldBecomeAPost_WhenItAnswersAndIsListedAgain()
    {
        const string catalog = "https://www.afisha.uz/ru/concerts";
        const string article = "https://www.afisha.uz/ru/concerts/2026/10/14/show";
        await using var host = await EngineHost.StartAsync(services => services.AddScfdWebBroker<AfishaSourceAdapter, AfishaCaptureReader>(ContentSourceKeys.SourceKey("www.afisha.uz")));
        var pipeline = (await host.RegisterAsync("www.afisha.uz", ContentSourceReadMethod.Page, pipelineScope: new() { Url = catalog })).PipelineId;
        host.Fetcher.Set(catalog, $"<html lang='ru'><a href='{article}'>Show</a></html>");
        host.Fetcher.Set(article, string.Empty, status: 404);

        await AssertReadAgainAsync(host, pipeline, article, "<html lang='ru'><article><h1>Show</h1><p>Концерт</p></article></html>");
    }

    [Fact]
    public async Task FollowUp_ShouldRecordGoneEvidence_WhenTheDiscoveryHasALink()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync(schedules: [new() { Type = WorkType.Check, ModeType = ScheduleModeType.Manual }])).PipelineId;
        host.Fetcher.Set(Entry, Listing(First), "application/xml");
        host.Fetcher.Set(First, Event(1));
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        (await RunAsync(host, pipeline, WorkType.PostFollowUpCapture)).Captured.Should().Be(1);
        (await host.ScalarAsync<bool>("SELECT d.external_key<>l.external_key FROM scfd.discoveries d JOIN scfd.post_links l ON l.id=d.link_id"))
            .Should().BeTrue("the catalog and the page name the event by different keys");

        host.Clock.Advance(TimeSpan.FromDays(1));
        host.Fetcher.Set(Entry, $"<urlset><url><loc>{First}</loc><lastmod>2026-10-28T09:00:00Z</lastmod></url></urlset>", "application/xml");
        host.Fetcher.Set(First, string.Empty, status: 410);
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        var run = await RunAsync(host, pipeline, WorkType.PostFollowUpCapture);

        run.Status.Should().Be(RunStatus.Completed);
        (await host.ScalarAsync<string>("SELECT status FROM scfd.post_links")).Should().Be("gone");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.link_check_log WHERE run_id=@run AND http_status=410", ("run", run.Id))).Should().Be(1);
        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries")).Should().Be("gone");
    }

    [Fact]
    public async Task CaptureRun_ShouldRecordGone_WhenAnOlxAdWasRemoved()
    {
        await using var host = await StartOlxAsync();
        var pipeline = (await host.RegisterAsync("www.olx.uz", ContentSourceReadMethod.Page, pipelineScope: new() { Url = OlxCatalog },
            schedules: [new() { Type = WorkType.Check, ModeType = ScheduleModeType.Manual }])).PipelineId;
        host.Fetcher.Set(OlxCatalog, OlxGrid(OlxAd, string.Empty));
        host.Fetcher.Set(OlxAd, string.Empty, status: 410);

        var unknown = await RunAsync(host, pipeline, WorkType.Capture);

        unknown.Status.Should().Be(RunStatus.Completed);
        unknown.Failed.Should().Be(0);
        (await host.ScalarAsync<string>("SELECT outcome FROM scfd.work_item WHERE step='detail'")).Should().Be("gone");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_links")).Should().Be(0, "an ad never saved leaves no link behind");

        host.Fetcher.Set(OlxAd, OlxPage("Квартира"));
        host.Clock.Advance(TimeSpan.FromHours(1));
        (await RunAsync(host, pipeline, WorkType.Capture)).Captured.Should().Be(1);
        host.Fetcher.Set(OlxAd, string.Empty, status: 410);
        host.Clock.Advance(TimeSpan.FromHours(1));
        var known = await RunAsync(host, pipeline, WorkType.Capture);

        known.Failed.Should().Be(0);
        (await host.ScalarAsync<string>("SELECT status FROM scfd.post_links")).Should().Be("gone", "the ad's own page says so");
    }

    [Theory]
    [InlineData(FetchOutcomeType.RateLimited)]
    [InlineData(FetchOutcomeType.Blocked)]
    [InlineData(FetchOutcomeType.Challenge)]
    public async Task Detail_ShouldNotCountAnAttempt_WhenTheHostRefuses(FetchOutcomeType refusal)
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set(Entry, Listing(First), "application/xml");
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        Answer(host, First, refusal);

        for (int run = 0; run < PostgresDiscoveryRepository.DetailAttemptLimit; run++)
        {
            await RunAsync(host, pipeline, WorkType.PostFollowUpCapture);
            host.Clock.Advance(TimeSpan.FromHours(17));
        }

        (await host.ScalarAsync<int>("SELECT detail_attempts FROM scfd.discoveries")).Should().Be(0, "the host answered for itself, not for the ad");
        host.Fetcher.Set(First, Event(1));
        (await RunAsync(host, pipeline, WorkType.PostFollowUpCapture)).Captured.Should().Be(1, "the refusals did not park the listing");
    }

    [Fact]
    public async Task RefusedDetail_ShouldGoBehindTheOtherDueOnes()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync(schedules:
            [new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 1 } }])).PipelineId;
        host.Fetcher.Set(Entry, Listing(First, Second), "application/xml");
        host.Fetcher.Set(Second, Event(2));
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        await host.ExecuteAsync("UPDATE scfd.discoveries SET next_detail_at=next_detail_at-interval '1 second' WHERE url=@url", ("url", First));
        Answer(host, First, FetchOutcomeType.Blocked);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await RunAsync(host, pipeline, WorkType.PostFollowUpCapture);
        host.Clock.Advance(TimeSpan.FromHours(17));

        await RunAsync(host, pipeline, WorkType.PostFollowUpCapture);

        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries WHERE url=@url", ("url", Second))).Should().Be("captured");
    }

    [Fact]
    public async Task PageNoReaderMayTake_ShouldStillParkItsListing()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set(Entry, Listing(First), "application/xml");
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        Answer(host, First, FetchOutcomeType.LoginRequired);

        for (int run = 0; run < PostgresDiscoveryRepository.DetailAttemptLimit; run++)
        {
            await RunAsync(host, pipeline, WorkType.PostFollowUpCapture);
            host.Clock.Advance(TimeSpan.FromHours(17));
        }

        (await host.ScalarAsync<bool>("SELECT next_detail_at='infinity' FROM scfd.discoveries")).Should().BeTrue("the page itself stays out of reach");
    }

    [Theory]
    [InlineData(FetchOutcomeType.UnexpectedContent)]
    [InlineData(FetchOutcomeType.HttpError)]
    [InlineData(FetchOutcomeType.ResponseTooLarge)]
    public async Task Preview_ShouldStartAgainAtTheFirstPage_WhenALaterPageCannotBeRead(FetchOutcomeType failure)
    {
        await using var host = await StartOlxAsync();
        var pipeline = (await host.RegisterAsync("www.olx.uz", ContentSourceReadMethod.Page, pipelineScope: new() { Url = OlxCatalog })).PipelineId;
        host.Fetcher.Set(OlxCatalog, OlxGrid(OlxAd, "?page=2"));
        Answer(host, OlxSecondPage, failure);

        (await RunAsync(host, pipeline, WorkType.PostPreviewCapture)).Failed.Should().Be(1, "the run still reports the page");

        host.Fetcher.Calls.Clear();
        host.Fetcher.Set(OlxCatalog, OlxGrid(OtherOlxAd, "?page=2"));
        host.Clock.Advance(TimeSpan.FromHours(2));
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);

        host.Fetcher.Calls.Should().Equal(OlxCatalog, OlxSecondPage);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries")).Should().Be(2, "the new ad on the first page is found");
    }

    [Theory]
    [InlineData(FetchOutcomeType.NetworkError)]
    [InlineData(FetchOutcomeType.FetchTimeout)]
    [InlineData(FetchOutcomeType.RateLimited)]
    [InlineData(FetchOutcomeType.Blocked)]
    public async Task Preview_ShouldResumeAtThePage_WhenTheHostOrTheNetworkFailed(FetchOutcomeType failure)
    {
        await using var host = await StartOlxAsync();
        var pipeline = (await host.RegisterAsync("www.olx.uz", ContentSourceReadMethod.Page, pipelineScope: new() { Url = OlxCatalog })).PipelineId;
        host.Fetcher.Set(OlxCatalog, OlxGrid(OlxAd, "?page=2"));
        Answer(host, OlxSecondPage, failure);
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        host.Fetcher.Calls.Clear();
        host.Fetcher.Set(OlxSecondPage, OlxGrid(OtherOlxAd, string.Empty));
        host.Clock.Advance(TimeSpan.FromHours(17));

        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);

        host.Fetcher.Calls.Should().Equal(OlxSecondPage);
    }

    [Theory]
    [InlineData(FetchOutcomeType.RobotsDisallowed)]
    [InlineData(FetchOutcomeType.LoginRequired)]
    [InlineData(FetchOutcomeType.Restricted)]
    public async Task Preview_ShouldStartAgainAtTheFirstPage_WhenALaterPageIsKeptOutOfReach(FetchOutcomeType refusal)
    {
        await using var host = await StartOlxAsync();
        var pipeline = (await host.RegisterAsync("www.olx.uz", ContentSourceReadMethod.Page, pipelineScope: new() { Url = OlxCatalog })).PipelineId;
        host.Fetcher.Set(OlxCatalog, OlxGrid(OlxAd, "?page=2"));
        Answer(host, OlxSecondPage, refusal);
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        host.Fetcher.Calls.Clear();
        host.Fetcher.Set(OlxCatalog, OlxGrid(OtherOlxAd, "?page=2"));
        host.Clock.Advance(TimeSpan.FromHours(17));

        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);

        host.Fetcher.Calls.Should().Equal(OlxCatalog, OlxSecondPage);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries")).Should().Be(2, "the new ad on the first page is found");
    }

    [Theory]
    [InlineData(FetchOutcomeType.Blocked)]
    [InlineData(FetchOutcomeType.Challenge)]
    public async Task Detail_ShouldBeParkedAndPauseTheLaneNoMore_WhenOnlyItIsRefused(FetchOutcomeType refusal)
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;

        // The first refusal counts nothing: no other listing was read between it and an earlier one.
        await RefuseBesideReadListingsAsync(host, pipeline, refusal, PostgresDiscoveryRepository.DetailAttemptLimit + 1);

        (await host.ScalarAsync<bool>("SELECT next_detail_at='infinity' FROM scfd.discoveries WHERE url=@url", ("url", First))).Should().BeTrue();
        host.Fetcher.Calls.Clear();
        for (int cycle = 0; cycle < 3; cycle++)
        {
            await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
            (await RunAsync(host, pipeline, WorkType.PostFollowUpCapture)).CompletionReasonType.Should().Be(RunReasonType.NoItems);
            host.Clock.Advance(TimeSpan.FromHours(25));
        }

        host.Fetcher.Calls.Should().Equal(Entry, Entry, Entry);
        (await host.ScalarAsync<int>("SELECT max(consecutive_failures) FROM scfd.host_lane")).Should().Be(0, "nothing pauses the lane again");
    }

    [Fact]
    public async Task Detail_ShouldStartItsCountAgain_WhenItIsReadAfterItsOwnRefusals()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        await RefuseBesideReadListingsAsync(host, pipeline, FetchOutcomeType.Blocked, cycles: 3);
        (await host.ScalarAsync<int>("SELECT detail_attempts FROM scfd.discoveries WHERE url=@url", ("url", First))).Should().Be(2);
        host.Fetcher.Set(First, Event(1));

        await RunAsync(host, pipeline, WorkType.PostFollowUpCapture);

        (await host.ScalarAsync<bool>("SELECT detail_state='captured' AND detail_attempts=0 AND refused_at IS NULL FROM scfd.discoveries WHERE url=@url", ("url", First)))
            .Should().BeTrue();
    }

    [Fact]
    public async Task Details_ShouldAllBeRead_WhenTheHostRefusedEachOfThemForLongButServedItsCatalog()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set(Entry, Listing(First, Second), "application/xml");
        Answer(host, First, FetchOutcomeType.Blocked);
        Answer(host, Second, FetchOutcomeType.Blocked);

        // Each run ends at its first refusal, so both are refused half as often as the runs go.
        for (int cycle = 0; cycle < PostgresDiscoveryRepository.DetailAttemptLimit; cycle++)
        {
            await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            (await RunAsync(host, pipeline, WorkType.PostFollowUpCapture)).FetchOutcomeType.Should().Be(FetchOutcomeType.Blocked);
            host.Clock.Advance(TimeSpan.FromHours(25));
        }

        (await host.ScalarAsync<long>("SELECT sum(detail_attempts) FROM scfd.discoveries")).Should().Be(0, "a results page says nothing about the ads");
        host.Fetcher.Set(First, Event(1));
        host.Fetcher.Set(Second, Event(2));
        (await RunAsync(host, pipeline, WorkType.PostFollowUpCapture)).Captured.Should().Be(2);
    }

    /// <summary>Refuses the first listing in each cycle, after the run read a new one beside it.</summary>
    private static async Task RefuseBesideReadListingsAsync(
        EngineHost host,
        Guid pipeline,
        FetchOutcomeType refusal,
        int cycles)
    {
        Answer(host, First, refusal);
        List<string> listed = [First];
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        for (int cycle = 0; cycle < cycles; cycle++)
        {
            (await host.ScalarAsync<long>("SELECT coalesce(max(detail_attempts),0)::bigint FROM scfd.discoveries WHERE url=@url", ("url", First)))
                .Should().Be(Math.Max(0, cycle - 1));
            listed.Add($"https://mstar.uz/events/other-{cycle}");
            host.Fetcher.Set(listed[^1], Event(2));
            host.Fetcher.Set(Entry, Listing([.. listed]), "application/xml");
            await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
            var run = EngineHost.Data(await runs.StartAsync(pipeline, WorkType.PostFollowUpCapture));
            // A refusal ends the run, and items queued at one time have no order of their own.
            await host.ExecuteAsync("UPDATE scfd.work_item SET priority=priority-1 WHERE run_id=@run AND target=@url", ("run", run.Id), ("url", First));
            await host.DrainAsync();
            host.Clock.Advance(TimeSpan.FromHours(25));
        }
    }

    /// <summary>Finds the listing gone, publishes its page two days later and expects a saved post.</summary>
    private static async Task AssertReadAgainAsync(
        EngineHost host,
        Guid pipeline,
        string detail,
        string page)
    {
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        await RunAsync(host, pipeline, WorkType.PostFollowUpCapture);
        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries")).Should().Be("gone");
        host.Clock.Advance(TimeSpan.FromDays(2));
        host.Fetcher.Set(detail, page);

        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        await RunAsync(host, pipeline, WorkType.PostFollowUpCapture);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.posts")).Should().Be(1);
    }

    private static Task<EngineHost> StartOlxAsync()
    {
        return EngineHost.StartAsync(services => services.AddScfdWebBroker<OlxSourceAdapter, OlxCaptureReader>(ContentSourceKeys.SourceKey("www.olx.uz")));
    }

    private static void Answer(
        EngineHost host,
        string url,
        FetchOutcomeType outcome)
    {
        host.Fetcher.Set(url, (_, _) => Task.FromResult(new FetchResponse { OutcomeType = outcome, ResourceUsage = new() { Requests = 1 } }));
    }

    private static string Listing(params string[] urls)
    {
        return "<urlset>" + string.Concat(urls.Select(url => $"<url><loc>{url}</loc></url>")) + "</urlset>";
    }

    private static string Event(int index)
    {
        return
            $$"""
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
            "name":"The fixture {{index}}","description":"An event with music.","startDate":"2026-11-0{{index}}T19:00:00+05:00"}</script></html>
            """;
    }

    /// <summary>Builds a results page of one ad, with a link to the next page unless there is none.</summary>
    private static string OlxGrid(string ad, string next)
    {
        return $"<html lang='ru'><div data-testid='listing-grid'><a href='{new Uri(ad).AbsolutePath}'>Ad</a></div>"
            + (next.Length == 0 ? "</html>" : $"<a data-testid='pagination-forward' href='{next}'>Next</a></html>");
    }

    private static string OlxPage(string title)
    {
        return $"<html lang='ru'><div data-testid='offer_title'><h4>{title}</h4></div><div data-testid='ad_description'><div>Две комнаты в центре города</div></div></html>";
    }

    private static async Task<RunModel> RunAsync(
        EngineHost host,
        Guid pipeline,
        WorkType kind)
    {
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(pipeline, kind));
        await host.DrainAsync();

        return EngineHost.Data(await runs.GetAsync(queued.Id));
    }
}
