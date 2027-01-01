using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Integration.ContentPackages;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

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
        await using var host = await EngineHost.StartAsync(services => services.AddScfdWebBroker<OlxSourceAdapter, OlxCaptureReader>(ContentSourceKeys.SourceKey("www.olx.uz")));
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

    [Fact]
    public async Task CheckRun_ShouldLeaveALink_WhenAPausedPipelinesWorkerStillReadsIt()
    {
        await using var host = await EngineHost.StartAsync();
        var paused = await StartWithTwoLinksAsync(host, new(), ManualCheck());
        var active = await host.RegisterAsync(schedules: [ManualCheck()], pipelineScope: new() { Url = "https://mstar.uz/other" });
        host.Clock.Advance(TimeSpan.FromHours(6));
        host.Fetcher.Calls.Clear();
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        EngineHost.Data(await runs.StartAsync(paused, WorkType.Check));
        var reading = await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None);
        EngineHost.Data(await runs.SetPausedAsync(paused, true));

        EngineHost.Data(await runs.StartAsync(active.PipelineId, WorkType.Check));
        await engine.ExecuteAsync(reading!, CancellationToken.None);
        await host.DrainAsync();

        host.Fetcher.Calls.Should().BeEquivalentTo([First, Second], "only the link nobody reads yet is due to the others");
    }

    [Fact]
    public async Task Check_ShouldNotAskForALinkAgain_WhenItWasCheckedWhileItsRunWasPaused()
    {
        await using var host = await EngineHost.StartAsync();
        var paused = await StartWithTwoLinksAsync(host, new(), ManualCheck());
        var active = await host.RegisterAsync(schedules: [ManualCheck()], limits: new() { MaxProbes = 1 },
            pipelineScope: new() { Url = "https://mstar.uz/other" });
        host.Clock.Advance(TimeSpan.FromHours(6));
        host.Fetcher.Calls.Clear();
        host.Fetcher.Set(First, string.Empty, status: 404);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var held = EngineHost.Data(await runs.StartAsync(paused, WorkType.Check));
        EngineHost.Data(await runs.SetPausedAsync(paused, true));
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await RunAsync(host, active.PipelineId, WorkType.Check);

        EngineHost.Data(await runs.SetPausedAsync(paused, false));
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await host.DrainAsync();

        host.Fetcher.Calls.Should().Equal([First, Second], "the first link was checked after the paused run queued it");
        (await host.ScalarAsync<string>("SELECT l.status||' '||s.consecutive_missing FROM scfd.post_links l JOIN scfd.link_schedule s ON s.link_id=l.id WHERE l.url=@url",
            ("url", First))).Should().Be("suspect 1", "one missing read is not two");
        var run = EngineHost.Data(await runs.GetAsync(held.Id));
        (run.Status, run.Failed, run.Pages).Should().Be((RunStatus.Completed, 0, 1));
        (await host.ScalarAsync<string>("""
            SELECT w.state||' '||a.outcome||' '||a.message FROM scfd.work_item w JOIN scfd.step_attempts a ON a.work_item_id=w.id
            WHERE w.run_id=@run AND w.target=@url
            """, ("run", held.Id), ("url", First))).Should().Be("done ok The link was checked after this item was queued; nothing was requested.");
    }

    [Fact]
    public async Task CheckRun_ShouldReachTheNextLink_WhenTheOldestDueAddressIsTooLongToQueue()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = await StartWithTwoLinksAsync(host, new() { MaxProbes = 1 }, ManualCheck());
        await host.ExecuteAsync("UPDATE scfd.post_links SET url=@long WHERE url=@url",
            ("long", "https://mstar.uz/events/" + new string('x', RunPlanner.MaxAddressLength)), ("url", First));
        host.Clock.Advance(TimeSpan.FromDays(1));
        host.Fetcher.Calls.Clear();

        await RunAsync(host, pipeline, WorkType.Check);

        host.Fetcher.Calls.Should().Equal([Second], "an address no run can queue takes no place in the limit");
    }

    [Fact]
    public async Task CheckRun_ShouldReachItsOwnLinks_BehindEveryLinkOfAnotherSection()
    {
        await using var host = await EngineHost.StartAsync();
        await StartWithTwoLinksAsync(host, new(), ManualCheck());
        var section = await host.RegisterAsync(schedules: [ManualCheck()], limits: new() { MaxProbes = 1 },
            pipelineScope: new() { Url = "https://mstar.uz/events", IsRestrictedToPath = true });
        // More links than one read takes, each due before the section's own.
        await host.ExecuteAsync("""
            WITH foreign_links AS (
                INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,role_type,state_since,first_seen_at,last_updated_at,check_capability)
                SELECT gen_random_uuid(),l.content_source_id,l.post_id,'news-'||n,'https://mstar.uz/news/'||n,decode(md5(n::text),'hex'),l.role_type,l.state_since,
                    l.first_seen_at,l.last_updated_at,'full' FROM (SELECT * FROM scfd.post_links LIMIT 1) l CROSS JOIN generate_series(1,2001) n RETURNING id)
            INSERT INTO scfd.link_schedule(link_id,next_check_at,last_seen_at) SELECT id,@due,@due FROM foreign_links
            """, ("due", host.Clock.GetUtcNow().AddDays(-1)));
        host.Clock.Advance(TimeSpan.FromDays(1));
        host.Fetcher.Calls.Clear();

        (await RunAsync(host, section.PipelineId, WorkType.Check)).Status.Should().Be(RunStatus.Completed);

        host.Fetcher.Calls.Should().Equal(First);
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

    [Theory]
    [InlineData("added")]
    [InlineData("declared on another pipeline")]
    [InlineData("turned on")]
    [InlineData("turned on by a setup")]
    public async Task Links_ShouldBecomeCheckable_WhenACheckScheduleIsDeclaredLater(string arrival)
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: arrival == "turned on" ? [ManualCheck() with { IsEnabled = false }] : []);
        PublishTwoEvents(host);
        (await RunAsync(host, registration.PipelineId, WorkType.Capture)).Captured.Should().Be(2);
        // A stored row can stand over links saved unchecked, so turning it on upgrades them too.
        if (arrival == "turned on")
            await host.ExecuteAsync("UPDATE scfd.post_links SET check_capability='none'");
        Guid checking = registration.PipelineId;

        if (arrival == "declared on another pipeline")
            checking = (await host.RegisterAsync(schedules: [ManualCheck()], pipelineScope: new() { Url = "https://mstar.uz/other" })).PipelineId;
        else if (arrival == "turned on by a setup")
        {
            using var scope = host.Services.CreateScope();
            (await scope.ServiceProvider.GetRequiredService<IPipelineScheduleService>().TurnOnAsync(checking, [ManualCheck()])).Should().BeOfType<Result.Success>();
        }
        else
            await SetSchedulesAsync(host, checking, ManualCheck());

        host.Fetcher.Set(Second, string.Empty, status: 410);
        host.Clock.Advance(TimeSpan.FromHours(6));
        await RunAsync(host, checking, WorkType.Check);
        (await StatusAsync(host, Second)).Should().Be("gone");
        (await StatusAsync(host, First)).Should().Be("live");
    }

    [Theory]
    [InlineData("https://ads.example/", ContentSourceReadMethod.Page, "none")] // its adapter plans no checks
    [InlineData("https://www.olx.uz/import", ContentSourceReadMethod.Page, "none")] // an adapter serves the host, no run reads an import
    [InlineData("https://mstar.uz/", ContentSourceReadMethod.Api, "full")] // this host lacks the adapter: a worker that has it runs the schedule
    public async Task Links_ShouldGetOneCapability_WhetherSavedBeforeOrUnderACheckSchedule(
        string address,
        ContentSourceReadMethod readMethod,
        string expected)
    {
        await using var host = await EngineHost.StartAsync(services =>
        {
            services.AddScfdWebBroker<OlxSourceAdapter, OlxCaptureReader>(ContentSourceKeys.SourceKey("www.olx.uz"));
            services.UseReader(new PlanSamples.SiteAdapter { Types = [WorkType.Capture] }, "ads_example_source");
        });
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var url = new Uri(address);
        var source = EngineHost.Data(await registry.Declarer(host.Services).DeclareContentSourceAsync(new()
        {
            Spec = ContentSourceSpecs.Web(url.Host, readMethod) with { Url = url, ContentPublisherKey = await registry.Declarer().PublisherKeyAsync(url.Host) },
        }));
        var pipeline = EngineHost.Data(await registry.DeclarePipelineAsync(new() { ContentSourceId = source.Id, Name = "Offline fixture" }));

        await SaveAsync("before");
        await SetSchedulesAsync(host, pipeline.Id, ManualCheck());
        await SaveAsync("after");

        (await host.ScalarAsync<string>("SELECT string_agg(external_key || ':' || check_capability, ',' ORDER BY external_key) FROM scfd.post_links"))
            .Should().Be($"after:{expected},before:{expected}");

        async Task SaveAsync(string key)
        {
            var ad = new Uri(url, "/" + key).AbsoluteUri;
            EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IPostBroker>().SaveCaptureAsync(source.Id, null, new Capture
            {
                ExternalKey = key, Url = ad, RequestUrl = ad, FinalUrl = ad, CapturedAtUtc = host.Clock.GetUtcNow(),
                Body = "text"u8.ToArray(), ContentProjection = key, HttpStatus = 200, ContentType = "text/html",
            }, PostStoreTests.Envelope("The fixture", key)));
        }
    }

    [Fact]
    public async Task Links_ShouldBecomeCheckable_WhenOneIsBeingSavedWhileTheScheduleIsAdded()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        PublishTwoEvents(host);
        await RunAsync(host, registration.PipelineId, WorkType.Capture);
        // A capture's save in flight: it holds the posts lock and its new link is not committed.
        await using var saving = new NpgsqlConnection(host.ConnectionString);
        await saving.OpenAsync();
        await using var transaction = await saving.BeginTransactionAsync();
        await ExecuteAsync(saving, """
            SELECT pg_advisory_xact_lock(hashtextextended('posts',0));
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,role_type,state_since,first_seen_at,last_updated_at,check_capability)
            SELECT gen_random_uuid(),content_source_id,post_id,'in-flight',url || '/in-flight',url_key,role_type,state_since,first_seen_at,last_updated_at,'none'
            FROM scfd.post_links LIMIT 1
            """);

        var updating = Task.Run(() => SetSchedulesAsync(host, registration.PipelineId, ManualCheck()));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!updating.IsCompleted && await host.ScalarAsync<long>(AdvisoryWaiters) == 0)
            await Task.Delay(10, deadline.Token);
        updating.IsCompleted.Should().BeFalse("the update waits for the save in flight");
        // The save also records the pipeline that found its link, which takes a key share of the pipeline row.
        await ExecuteAsync(saving, "SELECT 1 FROM scfd.pipelines FOR KEY SHARE");
        await transaction.CommitAsync();
        await updating.WaitAsync(TimeSpan.FromSeconds(30));

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_links WHERE check_capability='full'")).Should().Be(3);
    }

    // pg_locks spans the whole server, so the count keeps to this test's database.
    private const string AdvisoryWaiters = """
        SELECT count(*) FROM pg_locks WHERE locktype='advisory' AND NOT granted
            AND database=(SELECT oid FROM pg_database WHERE datname=current_database())
        """;

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task SetSchedulesAsync(
        EngineHost host,
        Guid pipelineId,
        params ScheduleDeclaration[] schedules)
    {
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var pipeline = EngineHost.Data(await registry.GetPipelineAsync(pipelineId));
        EngineHost.Data(await registry.UpdatePipelineAsync(pipelineId, new() { Name = pipeline.Name, Scope = pipeline.Scope, Schedules = schedules }));
    }

    /// <summary>Registers a pipeline with a check row and captures two events, both due a check in six hours.</summary>
    private static async Task<Guid> StartWithTwoLinksAsync(
        EngineHost host,
        PipelineLimits limits,
        ScheduleDeclaration check)
    {
        var registration = await host.RegisterAsync(schedules: [check], limits: limits);
        PublishTwoEvents(host);
        (await RunAsync(host, registration.PipelineId, WorkType.Capture)).Captured.Should().Be(2);
        // The first link is the oldest one due.
        await host.ExecuteAsync("UPDATE scfd.link_schedule SET next_check_at=next_check_at-interval '1 second' WHERE link_id=(SELECT id FROM scfd.post_links WHERE url=@url)",
            ("url", First));

        return registration.PipelineId;
    }

    private static ScheduleDeclaration ManualCheck()
    {
        return new() { Type = WorkType.Check, ModeType = ScheduleModeType.Manual };
    }

    private static void PublishTwoEvents(EngineHost host)
    {
        host.Fetcher.Set(Sitemap, $"<urlset><url><loc>{First}</loc></url><url><loc>{Second}</loc></url></urlset>", "application/xml");
        host.Fetcher.Set(First, Event(1));
        host.Fetcher.Set(Second, Event(2));
    }

    /// <summary>Makes a page answer with something no check can read as evidence.</summary>
    private static void Fail(
        EngineHost host,
        string url,
        string answer)
    {
        host.Fetcher.Set(url, (_, _) =>
        {
            var elsewhere = host.Fetcher.Response(url, "<html></html>");

            return Task.FromResult(answer switch
            {
                "redirect" => elsewhere with { Document = elsewhere.Document! with { FinalUrl = new Uri("https://mstar.uz/events") } },
                "network_error" => new FetchResponse { OutcomeType = FetchOutcomeType.NetworkError, ResourceUsage = new() { Requests = 1 } },
                _ => new FetchResponse
                {
                    OutcomeType = FetchOutcomeType.Blocked,
                    ResourceUsage = new() { Requests = 1 }
                },
            });
        });
    }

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

    private static Task<string> StatusAsync(EngineHost host, string url)
    {
        return host.ScalarAsync<string>("SELECT status FROM scfd.post_links WHERE url=@url", ("url", url));
    }

    /// <summary>Reads how long from now the link's next check waits.</summary>
    private static async Task<TimeSpan> WaitAsync(EngineHost host, string url)
    {
        return await host.ScalarAsync<DateTimeOffset>("SELECT next_check_at FROM scfd.link_schedule s JOIN scfd.post_links l ON l.id=s.link_id WHERE l.url=@url", ("url", url))
            - host.Clock.GetUtcNow();
    }

    private static string Event(int index)
    {
        return
            $$"""
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
            "name":"The fixture {{index}}","description":"An event with music.","startDate":"2026-11-0{{index}}T19:00:00+05:00"}</script></html>
            """;
    }
}
