using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

namespace ScfdAdapters.Tests.Integration.Comparison;

/// <summary>States what the engine's OLX broker and the typed one leave alike and where they differ.</summary>
/// <remarks>Both run in the real engine over the same recorded section; the package is also read on its own.</remarks>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class OlxBrokerComparisonTests(OlxReadings readings) : IClassFixture<OlxReadings>
{
    private static readonly TimeSpan UntilLinksAreDue = TimeSpan.FromHours(7);

    [Fact]
    public void Requests_ShouldBeTheSame_WhenTheTypedBrokerReadsTheSection()
    {
        readings.Engine.Requests.Should().HaveCount(9, "robots, two pages, four ads and two redirect hops are asked for");
        // Ads are claimed in no set order.
        readings.Typed.Requests.Should().BeEquivalentTo(readings.Engine.Requests);
        readings.Typed.Requests.Take(3).Should().Equal(readings.Engine.Requests.Take(3));
    }

    [Fact]
    public void Captures_ShouldBeTheSame_WhenTheTypedBrokerReadsTheSection()
    {
        readings.Engine.Captures.Select(capture => capture.Split(' ')[0]).Should().Equal("Aa001", "Bb002");
        readings.Typed.Captures.Should().Equal(readings.Engine.Captures);
        readings.Typed.Revisions.Should().HaveCount(2).And.Equal(readings.Engine.Revisions);
    }

    [Fact]
    public void ListingFields_ShouldBeTheSame_WhenTheTypedBrokerReadsTheSection()
    {
        readings.Engine.Fields.Should().HaveCount(2).And.OnlyContain(post => post.Contains("\"prices\":[{", StringComparison.Ordinal));
        readings.Typed.Fields.Should().Equal(readings.Engine.Fields);
    }

    [Fact]
    public void ListedAdsAndPages_ShouldBeTheSame_WhenTheTypedBrokerReadsTheSection()
    {
        readings.Engine.Listed.Select(ad => ad.Split(" revision ")[1]).Should().Equal("1 captured 0", "1 captured 0", "1 gone 0", "1 failed 1");
        readings.Typed.Listed.Should().Equal(readings.Engine.Listed);
        readings.Engine.Pages.Select(page => page.Split(' ')[0]).Should().Equal(OlxPages.Listing, OlxPages.SecondListing);
        readings.Typed.Pages.Should().Equal(readings.Engine.Pages);
    }

    [Fact]
    public void Attempts_ShouldEndTheSame_WhenTheTypedBrokerReadsTheSection()
    {
        readings.Engine.Attempts.Should().HaveCount(6)
            .And.ContainSingle(attempt => attempt.Contains("The requested ad redirected away from its identity.", StringComparison.Ordinal));
        readings.Typed.Attempts.Should().Equal(readings.Engine.Attempts);
    }

    [Fact]
    public async Task Package_ShouldReadTheSameAds_WhenAProductTakesItWithoutTheEngine()
    {
        var origin = OlxPages.Origin();
        await using var alone = BrokerPair.Olx.BuildAlone(origin);
        var olx = alone.GetRequiredService<ISourceCollectionBroker<OlxGetAllRequest>>();
        var request = new OlxGetAllRequest { ExternalCategory = OlxExternalCategoryType.RealEstateApartmentsLongTermRent, Region = "tashkent" };

        var first = (await olx.GetAllAsync(request)).ValueOrThrow();
        var second = (await olx.GetAllAsync(request with { Cursor = first.Next })).ValueOrThrow();
        var captures = new List<string>();
        var failures = new List<FetchOutcomeType?>();
        foreach (var ad in first.Items.Concat(second.Items))
        {
            var read = await olx.GetByIdAsync(new SourceGetByIdRequest { Url = new Uri(ad.Url) });
            if (read is Result<SourceCollectionItem>.Success { Value.Capture: var capture })
                captures.Add(SectionReadings.Text(capture));
            else
                failures.Add(SourceCollectionErrors.Outcome(((Result<SourceCollectionItem>.Failure)read).Error));
        }

        origin.Requests.Should().BeEquivalentTo(readings.Engine.Requests);
        second.IsComplete.Should().BeTrue();
        captures.Should().BeEquivalentTo(readings.Engine.Returned);
        failures.Should().Equal(FetchOutcomeType.Gone, FetchOutcomeType.UnexpectedContent);
    }

    [Fact]
    public async Task ChangedAd_ShouldTakeTheNextRevision_WithEitherBroker()
    {
        var (engine, typed) = await ComparedSection.PlayAsync(BrokerPair.Olx, OlxPages.Origin, async section =>
        {
            await section.CollectAsync();
            section.Origin.Page(OlxPages.Readable, OlxPages.Ad(OlxPages.Readable, "Aa001", "Чиланзар", 650));
            await section.RunAsync(WorkType.Capture);

            return await section.ReadAsync();
        });

        engine.Revisions.Should().HaveCount(3).And.ContainSingle(revision => revision.StartsWith("Aa001 live 2 ", StringComparison.Ordinal))
            .Which.Should().EndWith("{extras,prices}");
        typed.Revisions.Should().Equal(engine.Revisions);
        typed.Captures.Should().HaveCount(3).And.Equal(engine.Captures);
        typed.Fields.Should().Equal(engine.Fields);
    }

    [Fact]
    public async Task RateLimitedAd_ShouldNameTheSameWaitAndPause_WithEitherBroker()
    {
        var (engine, typed) = await ComparedSection.PlayAsync(BrokerPair.Olx, OlxPages.Origin, async section =>
            await RefreshAsync(section, HttpStatusCode.TooManyRequests, TimeSpan.FromMinutes(20)));

        engine.Should().Be("blocked rate_limited 429, retry in 1200 s; lane paused 1200 s after 1 failure; host paused 1200 s");
        typed.Should().Be(engine);
    }

    [Fact]
    public async Task InterruptedAd_ShouldBeReadAgain_WithEitherBroker()
    {
        var (engine, typed) = await ComparedSection.PlayAsync(BrokerPair.Olx, OneAd, async section =>
        {
            await section.PreviewAsync();
            await section.QueueFollowUpAsync();
            var claim = (await section.Host.ClaimAsync())!;
            using var stopping = new CancellationTokenSource();
            var arrived = section.Origin.Hold(OlxPages.Readable);
            var reading = section.Host.RunAsync<ScfdEngine, bool>(async engine =>
            {
                await engine.ExecuteAsync(claim, stopping.Token);

                return true;
            });
            await arrived.WaitAsync(TimeSpan.FromSeconds(30));
            await stopping.CancelAsync();
            await FluentActions.Awaiting(() => reading).Should().ThrowAsync<OperationCanceledException>();
            (await section.ReadAsync()).Captures.Should().BeEmpty("a stopped read stores nothing");
            section.Origin.Release(OlxPages.Readable);
            section.Host.Clock.Advance(TimeSpan.FromMinutes(4));
            await section.Host.DrainAsync();

            return await section.ReadAsync();
        });

        engine.Requests.Count(url => url == OlxPages.Readable).Should().Be(2);
        engine.Attempts.Where(attempt => attempt.StartsWith("detail", StringComparison.Ordinal)).Select(attempt => attempt.Split(" attempt ")[1].Split(' ')[1])
            .Should().Equal("interrupted", "ok");
        typed.Requests.Should().Equal(engine.Requests);
        typed.Attempts.Should().Equal(engine.Attempts);
        typed.Captures.Should().ContainSingle().And.Equal(engine.Captures);
    }

    [Fact]
    public async Task InterruptedAd_ShouldBeLeftToTheCaller_WhenAProductTakesThePackageAlone()
    {
        var origin = OlxPages.Origin();
        await using var alone = BrokerPair.Olx.BuildAlone(origin);
        using var stopping = new CancellationTokenSource();
        var arrived = origin.Hold(OlxPages.Readable);

        var reading = BrokerPair.Olx.Broker(alone).GetByIdAsync(new SourceGetByIdRequest { Url = new Uri(OlxPages.Readable) }, stopping.Token);
        await arrived.WaitAsync(TimeSpan.FromSeconds(30));
        await stopping.CancelAsync();

        await FluentActions.Awaiting(() => reading).Should().ThrowAsync<OperationCanceledException>("the package holds no work item to read again");
    }

    [Fact]
    public void FailedReads_ShouldCountTheirRequests_OnlyWithTheEngineBroker()
    {
        readings.Engine.Runs.Should().Equal(
            "post_preview_capture completed exhausted captured=0 unchanged=0 failed=0 requests=3",
            "post_follow_up_capture partial detail_failures captured=2 unchanged=0 failed=1 requests=6");
        // A typed failure names no usage: the gone ad's request and the withdrawn ad's two reach no budget.
        readings.Typed.Runs.Should().Equal(
            "post_preview_capture completed exhausted captured=0 unchanged=0 failed=0 requests=3",
            "post_follow_up_capture partial detail_failures captured=2 unchanged=0 failed=1 requests=3");
    }

    [Fact]
    public void Traces_ShouldHoldTheListingsStatusAndTheStepsParts_OnlyWithTheEngineBroker()
    {
        readings.Engine.TraceOf(OlxPages.Listing).Should().Be("200 operations fetch,parse-response,paginate,save-discoveries");
        readings.Typed.TraceOf(OlxPages.Listing).Should().Be("no status operations enumerate,save-discoveries");
        readings.Engine.TraceOf(OlxPages.Gone).Should().Be("404 operations fetch,inspect-link,save-capture");
        readings.Typed.TraceOf(OlxPages.Gone).Should().Be("404 operations detail,save-capture");
    }

    [Fact]
    public async Task GoneAd_ShouldTurnItsStoredLinkSuspect_OnlyWithTheEngineBroker()
    {
        var (engine, typed) = await ComparedSection.PlayAsync(BrokerPair.Olx, OneAd, async section =>
        {
            await section.CollectAsync();
            section.Origin.Fail(OlxPages.Readable, HttpStatusCode.NotFound, null);
            section.Host.Clock.Advance(UntilLinksAreDue);
            await section.RunAsync(WorkType.Refresh);

            return (Evidence: section.Steps[^1].Result.Links, Link: (await section.LinesAsync("SELECT external_key || ' ' || status AS line FROM scfd.post_links")).Single(),
                Run: (await section.Host.RunsAsync())[^1].Split(" requests=")[0]);
        });

        engine.Evidence.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { ExternalKey = "Aa001", SignalType = LinkSignalType.StrongNegative, Reason = "direct_404", HttpStatus = 404 });
        engine.Link.Should().Be("Aa001 suspect");
        // The typed failure says the page is gone, not which ad it proves gone nor why.
        typed.Evidence.Should().BeEmpty();
        typed.Link.Should().Be("Aa001 live");
        typed.Run.Should().Be(engine.Run).And.Be("refresh completed exhausted captured=0 unchanged=0 failed=0");
    }

    [Fact]
    public async Task ServerError_ShouldPauseTheLane_OnlyWithTheEngineBroker()
    {
        var (engine, typed) = await ComparedSection.PlayAsync(BrokerPair.Olx, OlxPages.Origin, async section =>
            await RefreshAsync(section, HttpStatusCode.InternalServerError, null));

        engine.Should().Be("failed http_error 500, retry in 300 s; lane paused 300 s after 1 failure; host paused 300 s");
        // A typed failure keeps a wait for refusals and timeouts alone; the fetch's own pause still holds the host.
        typed.Should().Be("failed http_error 500, retry in 300 s; lane open after 0 failures; host paused 300 s");
    }

    [Fact]
    public async Task AdThatMissesItsPhotos_ShouldPassTheEnginesCheck_AndFailTheTypedRead()
    {
        string page = OlxPages.Ad(OlxPages.Readable, "Aa001", "Чиланзар", 700).Replace("olxcdn.com", "example.test", StringComparison.Ordinal);
        await using var section = await ComparedSection.StartAsync(BrokerPair.Olx, isTyped: false, OneAd());
        await section.CollectAsync();
        section.Origin.Page(OlxPages.Readable, page);
        section.Host.Clock.Advance(UntilLinksAreDue);
        await section.RunAsync(WorkType.Check);
        await using var alone = BrokerPair.Olx.BuildAlone(OneAd().Page(OlxPages.Readable, page));

        var read = await BrokerPair.Olx.Broker(alone).GetByIdAsync(new SourceGetByIdRequest { Url = new Uri(OlxPages.Readable) });

        section.Steps[^1].Result.Links.Should().ContainSingle().Which.SignalType.Should().Be(LinkSignalType.Present);
        // The typed broker has no availability read, so a check through it would take a live ad for a broken one.
        var error = read.Should().BeOfType<Result<SourceCollectionItem>.Failure>().Which.Error;
        SourceCollectionErrors.Outcome(error).Should().Be(FetchOutcomeType.UnexpectedContent);
        error.Message.Should().Contain("missed images");
    }

    [Fact]
    public async Task OperatorsGapAndRobotsSetting_ShouldReachTheFetch_OnlyWithTheEngineBroker()
    {
        var (engine, typed) = await ComparedSection.PlayAsync(BrokerPair.Olx, OneAd, async section =>
        {
            await section.Host.ExecuteAsync("UPDATE scfd.content_source_settings SET robots_policy_type = 'ignore'");
            await section.SavePreviewAsync(new() { BatchSize = 10, GapMs = 9000 });
            await section.RunAsync(WorkType.PostPreviewCapture);

            return section.Fetches.Should().ContainSingle().Subject;
        });

        (engine.RobotsPolicyType, engine.Pace?.Gap, engine.MinDelay).Should().Be((RobotsPolicyType.Ignore, TimeSpan.FromSeconds(9), TimeSpan.FromSeconds(2)));
        (typed.RobotsPolicyType, typed.Pace?.Gap, typed.MinDelay).Should().Be((RobotsPolicyType.Obey, null, TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public async Task AdOnTheBareHost_ShouldBeListed_OnlyByTheTypedBroker()
    {
        const string bare = "https://olx.uz/d/obyavlenie/kvartira-IDEe005.html";

        static RecordedOrigin Origin()
        {
            return OneAd().Page(OlxPages.Listing, Grid(OlxPages.Readable, bare));
        }

        var (engine, typed) = await ComparedSection.PlayAsync(BrokerPair.Olx, Origin, async section =>
        {
            await section.PreviewAsync();

            return (Returned: section.Steps[0].Result.Next.Select(target => target.Target).ToArray(), (await section.ReadAsync()).Listed);
        });

        engine.Returned.Should().Equal(OlxPages.Readable);
        typed.Returned.Should().Equal(OlxPages.Readable, bare);
        // The engine queues only its source's own host, so the store ends the same.
        typed.Listed.Should().ContainSingle().And.Equal(engine.Listed);
    }

    [Fact]
    public async Task Cursor_ShouldBeNoAddressTheEngineCanQueue()
    {
        await using var section = await ComparedSection.StartAsync(BrokerPair.Olx, isTyped: false, OneAd());
        await using var alone = BrokerPair.Olx.BuildAlone(OlxPages.Origin());
        var pipeline = await section.Host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.GetPipelineAsync(section.PipelineId));
        var source = await section.Host.ValueAsync<IRegistrationBroker, ContentSourceModel>(registry => registry.GetContentSourceAsync(pipeline.ContentSourceId));

        string cursor = (await BrokerPair.Olx.Broker(alone).GetAllAsync(new SourceGetAllRequest { Url = new Uri(OlxPages.Listing) })).ValueOrThrow().Next!;

        cursor.Should().Be("0|" + OlxPages.SecondListing);
        RunPlanner.IsInScope(cursor, source, pipeline.Scope).Should().BeFalse();
        RunPlanner.IsInScope(CollectionStepBroker.AddressIn(cursor), source, pipeline.Scope).Should().BeTrue();
    }

    [Fact]
    public async Task Ad_ShouldNameItsCategoryMembers_OnlyFromTheTypedBroker()
    {
        await using var alone = BrokerPair.Olx.BuildAlone(OlxPages.Origin());

        var ad = (await BrokerPair.Olx.Broker(alone).GetByIdAsync(new SourceGetByIdRequest { Url = new Uri(OlxPages.Readable) })).ValueOrThrow();

        var placed = ad.Should().BeOfType<SourceCollectionItem<OlxExternalCategoryType, OlxInternalCategoryType>>().Subject;
        (placed.ExternalCategory, placed.InternalCategory).Should().Be(
            (OlxExternalCategoryType.RealEstateApartmentsLongTermRent, OlxInternalCategoryType.RealEstateApartmentsRental));
        // The engine keeps the path the page publishes, and no member.
        readings.Engine.Attempts.Should().Contain(attempt => attempt.Contains("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent", StringComparison.Ordinal)
            && attempt.Contains("IDAa001", StringComparison.Ordinal));
        string.Join('\n', readings.Engine.Fields).Should().NotContain(nameof(OlxInternalCategoryType.RealEstateApartmentsRental));
    }

    /// <summary>Builds the section with one readable ad on its one page.</summary>
    private static RecordedOrigin OneAd()
    {
        return OlxPages.Origin().Page(OlxPages.Listing, Grid(OlxPages.Readable));
    }

    private static string Grid(params string[] ads)
    {
        return "<div data-testid='listing-grid'>"
            + string.Concat(ads.Select(ad => $"<a href='{ad}'>Квартира</a>"))
            + "</div>";
    }

    /// <summary>Collects one ad, reads it again under an error and tells how the attempt, the lane and the host end.</summary>
    private static async Task<string> RefreshAsync(
        ComparedSection section,
        HttpStatusCode status,
        TimeSpan? retryAfter)
    {
        section.Origin.Page(OlxPages.Listing, Grid(OlxPages.Readable));
        await section.CollectAsync();
        section.Origin.Fail(OlxPages.Readable, status, retryAfter);
        section.Host.Clock.Advance(UntilLinksAreDue);
        await section.RunAsync(WorkType.Refresh);

        return await section.Host.ScalarAsync<string>("""
            SELECT concat(w.state, ' ', a.outcome, ' ', a.http_status, ', retry in ', round(extract(epoch FROM a.retry_at - a.finished_at)), ' s; lane ',
                coalesce('paused ' || round(extract(epoch FROM l.paused_until - a.finished_at)) || ' s', 'open'), ' after ', l.consecutive_failures,
                CASE l.consecutive_failures WHEN 1 THEN ' failure' ELSE ' failures' END,
                '; host paused ', round(extract(epoch FROM h.paused_until - a.finished_at)), ' s')
            FROM scfd.step_attempts a JOIN scfd.work_item w ON w.id = a.work_item_id JOIN scfd.runs r ON r.id = a.run_id AND r.type = 'refresh'
            JOIN scfd.host_state h ON h.host_key = w.host_key JOIN scfd.host_lane l ON l.host_key = w.host_key AND l.lane = w.lane
            """);
    }
}
