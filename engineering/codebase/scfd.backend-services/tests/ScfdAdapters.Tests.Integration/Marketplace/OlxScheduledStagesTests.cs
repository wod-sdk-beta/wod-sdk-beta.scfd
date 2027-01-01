using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ScfdAdapters.Tests.Integration.Setup;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Integration.Marketplace;

/// <summary>Runs an OLX section from its schedules to delivery, over the real engine and PostgreSQL.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class OlxScheduledStagesTests
{
    [Fact]
    public async Task FollowUp_ShouldStoreAndDeliverEveryReadableAd_WhenTheScheduledPreviewWalkedTwoPages()
    {
        await using var section = await OlxSection.StartAsync();
        var host = section.Host;
        (string Id, string Price, string District)[] ads =
            [("Aa001", "700 USD", "Chilanzar"), ("Bb002", "9 000 000 сум", "Yunusabad"), ("Cc003", "550 USD", "Sergeli")];
        string unreadable = OlxSection.AdUrl("Dd004");
        section.Origin.Serve(OlxSection.Catalog, OlxSection.GridWithNextPage(OlxSection.AdUrl("Aa001"), OlxSection.AdUrl("Bb002")));
        section.Origin.Serve(OlxSection.SecondPage, OlxSection.Grid(OlxSection.AdUrl("Cc003"), unreadable));
        foreach (var ad in ads)
            section.Origin.Serve(OlxSection.AdUrl(ad.Id), OlxSection.Ad(ad.Id, ad.Price, ad.District));
        section.Origin.Serve(unreadable, "<h1>Unrecognized source layout</h1>");

        await section.RunPreviewAsync();

        section.Origin.Requests.Should().Equal(OlxSection.Catalog, OlxSection.SecondPage);
        (await host.PostsAsync()).Should().BeEmpty("the preview lists ads and reads none");

        await section.QueueFollowUpAsync();
        await host.DrainAsync();

        (await host.RunsAsync()).Should().Equal(
            "post_preview_capture completed exhausted captured=0 unchanged=0 failed=0 requests=2",
            "post_follow_up_capture partial detail_failures captured=3 unchanged=0 failed=1 requests=4");
        (await host.ScalarAsync<string>("SELECT string_agg(detail_state || ' ' || detail_attempts, ',' ORDER BY url) FROM scfd.discoveries"))
            .Should().Be("captured 0,captured 0,captured 0,failed 1");
        var posts = (await host.PostsAsync()).OrderBy(post => post.Links.Single().Url, StringComparer.Ordinal).ToArray();
        posts.Select(post => (post.Links.Single().Url, post.Base.Prices.Single().Amount, post.Base.Prices.Single().Currency,
                Address: Mention(post, LocationType.Venue), City: Mention(post, LocationType.City)))
            .Should().Equal(
                (OlxSection.AdUrl("Aa001"), 700m, "USD", "Tashkent, Chilanzar", "Tashkent"),
                (OlxSection.AdUrl("Bb002"), 9_000_000m, "UZS", "Tashkent, Yunusabad", "Tashkent"),
                (OlxSection.AdUrl("Cc003"), 550m, "USD", "Tashkent, Sergeli", "Tashkent"));
        // A post's evidence is the page it was read from.
        (await host.ScalarAsync<string>("""
            SELECT string_agg(c.final_url || ' ' || encode(c.raw_hash, 'hex'), ',' ORDER BY c.final_url)
            FROM scfd.post_links l JOIN scfd.captures c ON c.id = l.latest_capture_id
            """)).Should().Be(string.Join(',', ads.Select(ad => OlxSection.AdUrl(ad.Id) + " " + Hash(OlxSection.Ad(ad.Id, ad.Price, ad.District)))));
        var events = await host.EventsAsync(section.SubscriptionId);
        events.Should().OnlyContain(item => item.Type == DeliveryEventType.PostNew);
        events.Select(item => item.PostId).Should().BeEquivalentTo(posts.Select(post => (Guid?)post.Id));
        events.Select(item => item.Data!.Value.GetProperty("base").GetProperty("prices")[0].GetProperty("currency").GetString())
            .Should().BeEquivalentTo("USD", "UZS", "USD");
    }

    [Theory]
    [InlineData(null)] // The second page is empty.
    [InlineData("flat")] // It lists the same ad under the same link.
    [InlineData("renamed-flat")] // It lists the same ad under the link of a new title.
    public async Task FollowUp_ShouldReadTheAdOnce_WhenTheSecondPageIsEmptyOrRepeatsIt(string? repeatedSlug)
    {
        await using var section = await OlxSection.StartAsync();
        var host = section.Host;
        section.Origin.Serve(OlxSection.Catalog, OlxSection.GridWithNextPage(OlxSection.AdUrl("Aa001")));
        section.Origin.Serve(OlxSection.SecondPage, repeatedSlug is null ? "<div data-testid='no-results'>none</div>"
            : OlxSection.Grid(OlxSection.AdUrl("Aa001", repeatedSlug)));
        section.Origin.Serve(OlxSection.AdUrl("Aa001"), OlxSection.Ad("Aa001"));
        if (repeatedSlug is not null)
            section.Origin.Serve(OlxSection.AdUrl("Aa001", repeatedSlug), OlxSection.Ad("Aa001"));

        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();
        await host.DrainAsync();

        section.Origin.Requests.Should().ContainSingle(url => url.Contains("/d/", StringComparison.Ordinal));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries")).Should().Be(1);
        (await host.RunsAsync()).Should().Equal(
            "post_preview_capture completed exhausted captured=0 unchanged=0 failed=0 requests=2",
            "post_follow_up_capture completed exhausted captured=1 unchanged=0 failed=0 requests=1");
        (await host.PostsAsync()).Should().ContainSingle();
        (await host.EventsAsync(section.SubscriptionId)).Should().ContainSingle().Which.Type.Should().Be(DeliveryEventType.PostNew);
    }

    [Theory]
    [InlineData(false)] // The late result arrives while the second worker holds the ad.
    [InlineData(true)] // It arrives after the second worker saved the ad.
    public async Task FollowUp_ShouldRejectTheLateResult_WhenASecondWorkerTookTheAd(bool hasSecondFinished)
    {
        await using var section = await OlxSection.StartAsync();
        var host = section.Host;
        section.Origin.Serve(OlxSection.Catalog, OlxSection.Grid(OlxSection.AdUrl("Aa001"), OlxSection.AdUrl("Bb002")));
        section.Origin.Serve(OlxSection.AdUrl("Aa001"), OlxSection.Ad("Aa001"));
        section.Origin.Serve(OlxSection.AdUrl("Bb002"), OlxSection.Ad("Bb002"));
        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();

        var first = (await host.ClaimAsync())!;
        (await host.ClaimAsync()).Should().BeNull("the first worker's lease holds the source's lane");
        host.Clock.Advance(TimeSpan.FromMinutes(4));
        var second = (await host.ClaimAsync())!;
        second.Item.WorkItemId.Should().Be(first.Item.WorkItemId);

        string ad = first.Item.Target;
        string id = ad == OlxSection.AdUrl("Aa001") ? "Aa001" : "Bb002";

        // The first worker answers with another price than the second one reads.
        async Task ReportFirstAsync()
        {
            host.Clock.Advance(TimeSpan.FromSeconds(3));
            section.Origin.Serve(ad, OlxSection.Ad(id, "600 USD", "Chilanzar"));
            await host.FinishAsync(first);
            section.Origin.Serve(ad, OlxSection.Ad(id));
        }

        if (!hasSecondFinished)
            await ReportFirstAsync();
        await host.FinishAsync(second);
        if (hasSecondFinished)
            await ReportFirstAsync();
        await host.DrainAsync();

        var posts = await host.PostsAsync();
        posts.Should().HaveCount(2);
        var post = posts.Single(item => item.Links.Single().Url == ad);
        (post.Revision, post.Base.Prices.Single().Amount).Should().Be((1, 700m));
        (await host.EventsAsync(section.SubscriptionId)).Should().HaveCount(2).And.OnlyContain(item => item.Type == DeliveryEventType.PostNew);
        (await host.ScalarAsync<string>(
                $"SELECT string_agg(outcome, ',' ORDER BY attempt) FROM scfd.step_attempts WHERE work_item_id = '{first.Item.WorkItemId}'"))
            .Should().Be("interrupted,ok");
        (await host.RunsAsync())[1].Should().Be("post_follow_up_capture completed exhausted captured=2 unchanged=0 failed=0 requests=3",
            "the site also answered the late worker");
    }

    [Fact]
    public async Task Capture_ShouldKeepItsItemLimit_WhenTheLimitChangesWhileItRuns()
    {
        await using var section = await OlxSection.StartAsync();
        var host = section.Host;
        string[] listed = ["Aa001", "Bb002", "Cc003"], listedLater = ["Dd004", "Ee005", "Ff006"];
        foreach (var id in listed.Concat(listedLater))
            section.Origin.Serve(OlxSection.AdUrl(id), OlxSection.Ad(id));
        section.Origin.Serve(OlxSection.Catalog, OlxSection.Grid([.. listed.Select(OlxSection.AdUrl)]));
        await section.SaveCaptureAsync(maxItems: 60);
        (await host.TickAsync()).Should().Be(1);
        (await host.WorkAsync()).Should().BeTrue("the search page is read and its ads are queued");

        await section.SaveCaptureAsync(maxItems: 1);
        await host.DrainAsync();

        (await host.PostsAsync()).Should().HaveCount(3, "the running capture keeps the limit it was queued with");

        section.Origin.Serve(OlxSection.Catalog, OlxSection.Grid([.. listedLater.Select(OlxSection.AdUrl)]));
        host.Clock.Advance(TimeSpan.FromHours(2));
        (await host.TickAsync()).Should().Be(1);
        await host.DrainAsync();

        (await host.PostsAsync()).Should().HaveCount(4, "the next capture stops at the new limit");
        (await host.EventsAsync(section.SubscriptionId)).Should().HaveCount(4).And.OnlyContain(item => item.Type == DeliveryEventType.PostNew);
        (await host.RunsAsync()).Should().Equal(
            "capture completed exhausted captured=3 unchanged=0 failed=0 requests=4",
            "capture partial item_limit captured=1 unchanged=0 failed=0 requests=2");
    }

    [Fact]
    public async Task FollowUp_ShouldDeliverOnePost_WhenAManualCaptureReadsTheSameAd()
    {
        await using var section = await OlxSection.StartAsync();
        var host = section.Host;
        section.Origin.Serve(OlxSection.Catalog, OlxSection.Grid(OlxSection.AdUrl("Aa001")));
        section.Origin.Serve(OlxSection.AdUrl("Aa001"), OlxSection.Ad("Aa001"));
        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();
        await host.ValueAsync<IRunBroker, RunModel>(runs => runs.StartAsync(section.PipelineId));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE status = 'queued'")).Should().Be(2, "neither run has read the ad yet");

        await host.DrainAsync();

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE status = 'completed' AND failed = 0")).Should().Be(3);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_links")).Should().Be(1);
        (await host.PostsAsync()).Should().ContainSingle();
        (await host.EventsAsync(section.SubscriptionId)).Should().ContainSingle().Which.Type.Should().Be(DeliveryEventType.PostNew);
    }

    [Fact]
    public async Task Engine_ShouldHoldTheWorkAndKeepPostsReadable_WhenTheHostDoesNotAcceptThePackage()
    {
        await using var section = await OlxSection.StartAsync();
        var host = section.Host;
        section.Origin.Serve(OlxSection.Catalog, OlxSection.Grid(OlxSection.AdUrl("Aa001"), OlxSection.AdUrl("Bb002")));
        section.Origin.Serve(OlxSection.AdUrl("Aa001"), OlxSection.Ad("Aa001"));
        section.Origin.Serve(OlxSection.AdUrl("Bb002"), OlxSection.Ad("Bb002"));
        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();
        (await host.WorkAsync()).Should().BeTrue("one ad is stored, the other stays queued");
        var eligible = host.Provider.GetRequiredService<EligibleContentSources>();
        Guid[] accepted = [.. eligible.Ids];
        int requested = section.Origin.Requests.Count;

        // The host keeps another source: with none at all it would not look at the queue.
        eligible.Publish([Guid.CreateVersion7()]);
        host.Clock.Advance(OlxSection.PreviewEvery);
        var stored = await SchemaSnapshot.TakeAsync(host.ConnectionString);

        (await host.TickAsync()).Should().Be(0, "the preview is due, but this host may not collect");
        (await host.WorkAsync()).Should().BeFalse("a queued item is not claimed");
        section.Origin.Requests.Should().HaveCount(requested);
        (await SchemaSnapshot.TakeAsync(host.ConnectionString)).Should().Equal(stored, "no run was queued and no item claimed");
        (await host.PostsAsync()).Should().ContainSingle();
        (await host.EventsAsync(section.SubscriptionId)).Should().ContainSingle();

        eligible.Publish(accepted);
        await host.TickAsync();
        await host.DrainAsync();

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE type = 'post_preview_capture' AND status = 'completed'"))
            .Should().Be(2);
        (await host.PostsAsync()).Should().HaveCount(2);
        (await host.EventsAsync(section.SubscriptionId)).Should().HaveCount(2).And.OnlyContain(item => item.Type == DeliveryEventType.PostNew);
    }

    [Fact]
    public async Task FollowUp_ShouldRecordOneSectionReadAndOneRefused_WhenItsAdsCameFromTwoListings()
    {
        var clock = SetupHost.NewClock();
        var origin = new FakeOrigin(clock);
        await using var host = await SetupHost.StartAsync(clock, services =>
        {
            services.AddScfdListingContentSources();
            services.AddSingleton<IPageFetcher>(origin);
            // Without the plan no pipeline holds a published section, so an operator's own one can move between two.
            services.RemoveAll<PipelinePlanDeclaration>();
        });
        var olx = (await host.ValueAsync<IRegistrationBroker, IReadOnlyList<ContentSourceModel>>(registry => registry.GetAllContentSourcesAsync()))
            .Single(source => source.Url.Host == "www.olx.uz");
        var pipeline = await host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = olx.Id, Name = "OLX rent", Scope = new() { Url = OlxSection.Catalog },
        }));
        const string houses = OlxSourceAdapter.HouseRentCatalog;
        string flat = OlxSection.AdUrl("Aa001"), house = OlxSection.AdUrl("Bb002");
        origin.Serve(OlxSection.Catalog, OlxSection.Grid(flat));
        origin.Serve(houses, OlxSection.Grid(house));
        origin.Serve(flat, OlxSection.Ad("Aa001"));
        // A robots rule ends its own item alone, so the other ad is read whichever of the two is claimed first.
        origin.Refuse(house, FetchOutcomeType.RobotsDisallowed);

        await host.EnableStageAsync(pipeline.Id, WorkType.PostPreviewCapture, CollectedSection.PreviewEvery);
        await host.TickAsync();
        await host.DrainAsync();
        // The operator moves the pipeline to the houses listing while the flat it listed is still to be read.
        await host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.UpdatePipelineAsync(pipeline.Id,
            new() { Name = pipeline.Name, Scope = new() { Url = houses }, Schedules = [] }));
        await host.EnableStageAsync(pipeline.Id, WorkType.PostPreviewCapture, CollectedSection.PreviewEvery);
        host.Clock.Advance(CollectedSection.PreviewEvery);
        await host.TickAsync();
        await host.DrainAsync();
        await host.EnableStageAsync(pipeline.Id, WorkType.PostFollowUpCapture, TimeSpan.FromMinutes(1));
        await host.TickAsync();
        await host.DrainAsync();

        var followUp = await RunOfAsync(host, pipeline.Id, WorkType.PostFollowUpCapture);
        (followUp.Status, followUp.Captured, followUp.Failed).Should().Be((RunStatus.Partial, 1, 1));
        // The run's pipeline selects no category, so each listing keeps its address alone.
        followUp.Sections.Should().Equal(
            new RunSectionModel
            {
                Url = houses, Status = RunSectionStatus.Refused, StopReasonType = RunReasonType.DetailFailures,
                FetchOutcomeType = FetchOutcomeType.RobotsDisallowed,
            },
            new RunSectionModel { Url = OlxSection.Catalog, Status = RunSectionStatus.Read });
        (await AuditAsync(host, followUp.Id)).Select(attempt => (attempt.Target, attempt.SectionUrl)).Should().BeEquivalentTo(
            [(flat, OlxSection.Catalog), (house, houses)]);
    }

    [Fact]
    public async Task FollowUp_ShouldKeepTheRequestedCategoryApartFromTheOneTheAdNames()
    {
        await using var section = await OlxSection.StartAsync();
        var host = section.Host;
        section.Origin.Serve(OlxSection.Catalog, OlxSection.Grid(OlxSection.AdUrl("Aa001")));
        // The apartments listing shows an ad whose own page files it under houses.
        section.Origin.Serve(OlxSection.AdUrl("Aa001"), OlxSection.Ad("Aa001")
            .Replace("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/", "/nedvizhimost/doma/arenda-dolgosrochnaya/", StringComparison.Ordinal));

        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();
        await host.DrainAsync();

        var category = await host.ScalarAsync<Guid>(
            "SELECT id FROM scfd.content_source_categories WHERE external_key = 'real_estate_apartments_long_term_rent'");
        var preview = await RunOfAsync(host, section.PipelineId, WorkType.PostPreviewCapture);
        var followUp = await RunOfAsync(host, section.PipelineId, WorkType.PostFollowUpCapture);
        var expected = new RunSectionModel { Url = OlxSection.Catalog, CategoryId = category, Status = RunSectionStatus.Read };
        preview.Sections.Should().Equal(expected);
        followUp.Sections.Should().Equal(expected);
        var attempt = (await AuditAsync(host, followUp.Id)).Should().ContainSingle().Subject;
        (attempt.SectionUrl, attempt.CategoryId, attempt.ObservedCategoryPath)
            .Should().Be((OlxSection.Catalog, category, "/nedvizhimost/doma/arenda-dolgosrochnaya"));
        (await AuditAsync(host, preview.Id)).Should().ContainSingle().Which.ObservedCategoryPath.Should().BeNull("a results page is no ad");
    }

    [Fact]
    public async Task Preview_ShouldRecordItsSectionAsStopped_WhenTheHostRefusesItsSecondPage()
    {
        await using var section = await OlxSection.StartAsync();
        var host = section.Host;
        section.Origin.Serve(OlxSection.Catalog, OlxSection.GridWithNextPage(OlxSection.AdUrl("Aa001")));
        section.Origin.Refuse(OlxSection.SecondPage, FetchOutcomeType.Blocked);

        await section.RunPreviewAsync();

        var preview = await RunOfAsync(host, section.PipelineId, WorkType.PostPreviewCapture);
        preview.Sections.Should().ContainSingle().Which.Should().Match<RunSectionModel>(listing =>
            listing.Url == OlxSection.Catalog && listing.Status == RunSectionStatus.Stopped
            && listing.StopReasonType == RunReasonType.SourceOutcome && listing.FetchOutcomeType == FetchOutcomeType.Blocked);
    }

    private static async Task<RunModel> RunOfAsync(
        SetupHost host,
        Guid pipelineId,
        WorkType type)
    {
        var listed = await host.ValueAsync<IRunBroker, IReadOnlyList<RunModel>>(runs => runs.GetAllAsync([pipelineId], 50));
        var newest = listed.First(run => run.Type == type);

        return await host.ValueAsync<IRunBroker, RunModel>(runs => runs.GetAsync(newest.Id));
    }

    private static Task<IReadOnlyList<RunAttemptModel>> AuditAsync(SetupHost host, Guid runId)
    {
        return host.RunAsync<PipelineStages, IReadOnlyList<RunAttemptModel>>(stages => stages.AuditAsync(runId, 0, 50, CancellationToken.None));
    }

    private static string Mention(PostModel post, LocationType type)
    {
        return post.Base.Location!.Mentions.Single(mention => mention.Type == type).Text;
    }

    private static string Hash(string page)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(page)));
    }
}
