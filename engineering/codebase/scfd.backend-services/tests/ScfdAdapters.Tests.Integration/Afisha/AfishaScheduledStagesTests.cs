using AwesomeAssertions;
using Npgsql;
using ScfdAdapters.Tests.Integration.Setup;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace ScfdAdapters.Tests.Integration.Afisha;

/// <summary>Runs Afisha's fashion section from its schedules to delivery, over the engine and PostgreSQL.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class AfishaScheduledStagesTests
{
    private const string Runway = "2026/11/14/runway-week-closing";
    private const string Market = "2026/11/13/designer-market";
    private const string OpenCall = "2026/11/12/textile-open-call";

    // The articles the recorded listing links.
    private static readonly string[] Articles =
    [
        Runway, Market, OpenCall, "2026/11/11/student-collections",
        "2026/11/10/atlas-workshop", "2026/11/08/vintage-fair", "2026/11/06/accessories-talk", "2026/11/04/ikat-showcase",
    ];

    [Fact]
    public async Task FollowUp_ShouldStoreAndDeliverEveryListedEvent_WhenTheScheduledPreviewReadTheFashionListing()
    {
        await using var section = await StartWithTheRecordedListingAsync();
        var host = section.Host;

        await section.RunPreviewAsync();

        section.Origin.Requests.Should().Equal(AfishaSection.Fashion);
        (await host.PostsAsync()).Should().BeEmpty("the preview lists articles and reads none");

        await section.QueueFollowUpAsync();
        await host.DrainAsync();

        section.Origin.Requests.Skip(1).Should().BeEquivalentTo(Articles.Select(AfishaSection.ArticleUrl));
        (await host.RunsAsync()).Should().Equal(
            "post_preview_capture completed exhausted captured=0 unchanged=0 failed=0 requests=1",
            "post_follow_up_capture completed exhausted captured=8 unchanged=0 failed=0 requests=8");
        var posts = await host.PostsAsync();
        posts.Should().OnlyContain(post => post.Base.Type == PostType.Event);
        posts.Select(post => (post.Links.Single().Url, Starts: StartsOn(post), Image: post.Base.Media.Single().Url))
            .Should().BeEquivalentTo(Articles.Select(article => (AfishaSection.ArticleUrl(article), AfishaSection.StartsOn(article), Image(article))));
        var events = await host.EventsAsync(section.SubscriptionId);
        events.Should().OnlyContain(item => item.Type == DeliveryEventType.PostNew);
        events.Select(item => item.PostId).Should().BeEquivalentTo(posts.Select(post => (Guid?)post.Id));
        events.Select(item => (item.Data!.Value.GetProperty("starts").GetProperty("value").GetString()![..10],
                item.Data!.Value.GetProperty("media")[0].GetProperty("url").GetString()))
            .Should().BeEquivalentTo(Articles.Select(article => (AfishaSection.StartsOn(article), (string?)Image(article))));
    }

    [Fact]
    public async Task FollowUp_ShouldFetchNoArticleAgain_WhenACaptureRunAlreadyStoredIt()
    {
        await using var section = await StartWithTheRecordedListingAsync();
        var host = section.Host;
        await host.ValueAsync<IRunBroker, RunModel>(runs => runs.StartAsync(section.PipelineId));
        await host.DrainAsync();
        string[] stored = [.. section.Origin.Requests.Skip(1)];
        stored.Should().HaveCount(4, "the target's page budget of five holds the listing and four articles");
        (await host.PostsAsync()).Select(post => post.Links.Single().Url).Should().BeEquivalentTo(stored);

        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();
        await host.DrainAsync();

        section.Origin.Requests.Skip(1 + stored.Length).Should()
            .BeEquivalentTo([AfishaSection.Fashion, .. Articles.Select(AfishaSection.ArticleUrl).Except(stored)]);
        (await host.PostsAsync()).Should().HaveCount(Articles.Length);
    }

    [Fact]
    public async Task Preview_ShouldFailAndKeepWhatIsStored_WhenTheListingPageIsEmpty()
    {
        await using var section = await AfishaSection.StartAsync();
        var host = section.Host;
        section.ServeItem();
        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();
        await host.DrainAsync();
        section.Origin.Serve(AfishaSection.Fashion, AfishaSection.ListingPage());

        host.Clock.Advance(CollectedSection.PreviewEvery);
        (await host.TickAsync()).Should().Be(1, "only the preview is due");
        await host.DrainAsync();

        // Afisha's listing always links something, so a page without an article is no answer.
        (await host.RunsAsync())[2].Should().Be("post_preview_capture failed detail_failures captured=0 unchanged=0 failed=1 requests=1");
        (await DiscoveriesAsync(host)).Should().Be("captured 0");
        (await host.PostsAsync()).Should().ContainSingle();

        section.Origin.Serve(AfishaSection.Fashion, AfishaSection.ListingPage(AfishaSection.ArticleUrl(Market)));
        section.Origin.Serve(AfishaSection.ArticleUrl(Market), AfishaSection.ArticlePage(Market));
        host.Clock.Advance(CollectedSection.PreviewEvery);
        (await host.TickAsync()).Should().Be(1, "the next preview reads the listing again");
        await host.DrainAsync();
        await section.QueueFollowUpAsync();
        await host.DrainAsync();

        (await host.PostsAsync()).Should().HaveCount(2);
        (await host.EventsAsync(section.SubscriptionId)).Should().HaveCount(2).And.OnlyContain(item => item.Type == DeliveryEventType.PostNew);
    }

    [Theory]
    [InlineData(false)] // One page links the article in several forms.
    [InlineData(true)] // The next preview lists the stored article again.
    public async Task FollowUp_ShouldReadTheArticleOnce_WhenTheListingRepeatsIt(bool isNextPreview)
    {
        await using var section = await AfishaSection.StartAsync();
        var host = section.Host;
        string article = AfishaSection.ArticleUrl(Runway), path = new Uri(article).AbsolutePath;
        section.Origin.Serve(AfishaSection.Fashion, isNextPreview ? AfishaSection.ListingPage(article)
            : AfishaSection.ListingPage(article, article + "/", path + "?utm_source=grid", path + "#photo", "https://afisha.uz" + path));
        section.Origin.Serve(article, AfishaSection.ArticlePage(Runway));
        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();
        await host.DrainAsync();
        if (isNextPreview)
        {
            host.Clock.Advance(CollectedSection.PreviewEvery);
            (await host.TickAsync()).Should().Be(1, "only the preview is due");
            await host.DrainAsync();
            host.Clock.Advance(CollectedSection.PreviewEvery / 2);
            (await host.TickAsync()).Should().Be(0, "the listed article is stored");
        }

        section.Origin.Requests.Should().ContainSingle(url => url != AfishaSection.Fashion).Which.Should().Be(article);
        (await DiscoveriesAsync(host)).Should().Be("captured 0");
        (await host.PostsAsync()).Should().ContainSingle();
        (await host.EventsAsync(section.SubscriptionId)).Should().ContainSingle().Which.Type.Should().Be(DeliveryEventType.PostNew);
    }

    [Fact]
    public async Task FollowUp_ShouldStoreTheNeighboursAndAskAgain_WhenOneArticleCannotBeRead()
    {
        await using var section = await AfishaSection.StartAsync();
        var host = section.Host;
        string unreadable = AfishaSection.ArticleUrl(Market);
        section.Origin.Serve(AfishaSection.Fashion, AfishaSection.ListingPage([.. new[] { Runway, Market, OpenCall }.Select(AfishaSection.ArticleUrl)]));
        foreach (string article in new[] { Runway, OpenCall })
            section.Origin.Serve(AfishaSection.ArticleUrl(article), AfishaSection.ArticlePage(article));
        section.Origin.Serve(unreadable, "<html lang='ru'><main>An article without a title</main></html>");
        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();
        await host.DrainAsync();

        (await host.RunsAsync())[1].Should().Be("post_follow_up_capture partial detail_failures captured=2 unchanged=0 failed=1 requests=3");
        (await DiscoveriesAsync(host)).Should().Be("captured 0,failed 1,captured 0");
        (await host.EventsAsync(section.SubscriptionId)).Should().HaveCount(2);

        section.Origin.Serve(unreadable, AfishaSection.ArticlePage(Market));
        int requested = section.Origin.Requests.Count;
        host.Clock.Advance(TimeSpan.FromMinutes(5));
        (await host.TickAsync()).Should().Be(1, "the failed article is due again");
        await host.DrainAsync();

        section.Origin.Requests.Skip(requested).Should().Equal([unreadable], "the stored neighbours are not read again");
        (await host.RunsAsync())[2].Should().Be("post_follow_up_capture completed exhausted captured=1 unchanged=0 failed=0 requests=1");
        var posts = await host.PostsAsync();
        posts.Select(post => post.Links.Single().Url).Should().BeEquivalentTo(new[] { Runway, Market, OpenCall }.Select(AfishaSection.ArticleUrl));
        var events = await host.EventsAsync(section.SubscriptionId);
        events.Should().OnlyContain(item => item.Type == DeliveryEventType.PostNew);
        events.Select(item => item.PostId).Should().BeEquivalentTo(posts.Select(post => (Guid?)post.Id));
    }

    [Theory]
    [InlineData(false)] // The late result arrives while the second worker holds the article.
    [InlineData(true)] // It arrives after the second worker saved the article.
    public async Task FollowUp_ShouldRejectTheLateResult_WhenASecondWorkerTookTheArticle(bool hasSecondFinished)
    {
        await using var section = await AfishaSection.StartAsync();
        var host = section.Host;
        section.Origin.Serve(AfishaSection.Fashion, AfishaSection.ListingPage(AfishaSection.ArticleUrl(Runway), AfishaSection.ArticleUrl(Market)));
        section.Origin.Serve(AfishaSection.ArticleUrl(Runway), AfishaSection.ArticlePage(Runway));
        section.Origin.Serve(AfishaSection.ArticleUrl(Market), AfishaSection.ArticlePage(Market));
        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();

        var first = (await host.ClaimAsync())!;
        (await host.ClaimAsync()).Should().BeNull("the first worker's lease holds the source's lane");
        host.Clock.Advance(TimeSpan.FromMinutes(4));
        var second = (await host.ClaimAsync())!;
        second.Item.WorkItemId.Should().Be(first.Item.WorkItemId);

        string url = first.Item.Target;
        string article = url == AfishaSection.ArticleUrl(Runway) ? Runway : Market;

        // The first worker answers with another day than the second one reads.
        async Task ReportFirstAsync()
        {
            host.Clock.Advance(TimeSpan.FromSeconds(3));
            section.Origin.Serve(url, AfishaSection.ArticlePage(article, "2026-12-30"));
            await host.FinishAsync(first);
            section.Origin.Serve(url, AfishaSection.ArticlePage(article));
        }

        if (!hasSecondFinished)
            await ReportFirstAsync();
        await host.FinishAsync(second);
        if (hasSecondFinished)
            await ReportFirstAsync();
        await host.DrainAsync();

        var posts = await host.PostsAsync();
        posts.Should().HaveCount(2);
        var post = posts.Single(item => item.Links.Single().Url == url);
        (post.Revision, StartsOn(post)).Should().Be((1, AfishaSection.StartsOn(article)));
        (await host.EventsAsync(section.SubscriptionId)).Should().HaveCount(2).And.OnlyContain(item => item.Type == DeliveryEventType.PostNew);
        (await host.ScalarAsync<string>(
                $"SELECT string_agg(outcome, ',' ORDER BY attempt) FROM scfd.step_attempts WHERE work_item_id = '{first.Item.WorkItemId}'"))
            .Should().Be("interrupted,ok");
        (await host.RunsAsync())[1].Should().Be("post_follow_up_capture completed exhausted captured=2 unchanged=0 failed=0 requests=3",
            "the site also answered the late worker");
    }

    [Fact]
    public async Task FollowUp_ShouldDeliverOnce_WhenTheWorkerDiesInsideItsCompletion()
    {
        await using var section = await AfishaSection.StartAsync();
        var host = section.Host;
        string url = section.ServeItem();
        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();
        // The post and its event are written in the transaction that finishes the item, so a refused finish keeps neither.
        await host.ExecuteAsync("""
            CREATE FUNCTION scfd.stop_worker() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'worker stopped'; END $$;
            CREATE TRIGGER stop_worker BEFORE UPDATE ON scfd.work_item FOR EACH ROW
                WHEN (OLD.state = 'running' AND NEW.state <> 'running') EXECUTE FUNCTION scfd.stop_worker();
            """);
        await FluentActions.Awaiting(() => host.WorkAsync()).Should().ThrowAsync<PostgresException>().WithMessage("*worker stopped*");
        await host.ExecuteAsync("DROP TRIGGER stop_worker ON scfd.work_item");
        (await host.EventsAsync(section.SubscriptionId)).Should().BeEmpty("nothing of a failed completion is stored");
        (await DiscoveriesAsync(host)).Should().Be("pending 0", "the item was not finished");

        host.Clock.Advance(TimeSpan.FromMinutes(4));
        await host.DrainAsync();

        section.Origin.Requests.Count(request => request == url).Should().Be(2, "the retry reads the article again");
        (await host.PostsAsync()).Should().ContainSingle().Which.Revision.Should().Be(1);
        (await host.EventsAsync(section.SubscriptionId)).Should().ContainSingle();
        (await DiscoveriesAsync(host)).Should().Be("captured 0");
        (await host.RunsAsync())[1].Should().Be("post_follow_up_capture completed exhausted captured=1 unchanged=0 failed=0 requests=1");
    }

    [Fact]
    public async Task Capture_ShouldKeepItsItemLimit_WhenTheLimitChangesWhileItRuns()
    {
        await using var section = await AfishaSection.StartAsync();
        var host = section.Host;
        string[] listed = [.. Articles.Take(3)], listedLater = [.. Articles.Skip(3).Take(3)];
        foreach (string article in listed.Concat(listedLater))
            section.Origin.Serve(AfishaSection.ArticleUrl(article), AfishaSection.ArticlePage(article));
        section.Origin.Serve(AfishaSection.Fashion, AfishaSection.ListingPage([.. listed.Select(AfishaSection.ArticleUrl)]));
        await section.SaveCaptureAsync(maxItems: 60);
        host.Clock.Advance(TimeSpan.FromHours(5));
        (await host.TickAsync()).Should().Be(1, "Afisha is captured at 19:00 in Tashkent");
        (await host.WorkAsync()).Should().BeTrue("the listing is read and its articles are queued");

        await section.SaveCaptureAsync(maxItems: 1);
        await host.DrainAsync();

        (await host.PostsAsync()).Should().HaveCount(3, "the running capture keeps the limit it was queued with");

        section.Origin.Serve(AfishaSection.Fashion, AfishaSection.ListingPage([.. listedLater.Select(AfishaSection.ArticleUrl)]));
        host.Clock.Advance(TimeSpan.FromHours(6));
        (await host.TickAsync()).Should().Be(1);
        await host.DrainAsync();

        (await host.PostsAsync()).Should().HaveCount(4, "the next capture stops at the new limit");
        (await host.EventsAsync(section.SubscriptionId)).Should().HaveCount(4).And.OnlyContain(item => item.Type == DeliveryEventType.PostNew);
        (await host.RunsAsync()).Should().Equal(
            "capture completed exhausted captured=3 unchanged=0 failed=0 requests=4",
            "capture partial item_limit captured=1 unchanged=0 failed=0 requests=2");
    }

    [Fact]
    public async Task FollowUp_ShouldDeliverOnePost_WhenAManualCaptureReadsTheSameArticle()
    {
        await using var section = await AfishaSection.StartAsync();
        var host = section.Host;
        section.ServeItem();
        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();
        await host.ValueAsync<IRunBroker, RunModel>(runs => runs.StartAsync(section.PipelineId));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE status = 'queued'")).Should().Be(2, "neither run has read the article yet");

        await host.DrainAsync();

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE status = 'completed' AND failed = 0")).Should().Be(3);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_links")).Should().Be(1);
        (await host.PostsAsync()).Should().ContainSingle();
        (await host.EventsAsync(section.SubscriptionId)).Should().ContainSingle().Which.Type.Should().Be(DeliveryEventType.PostNew);
    }

    /// <summary>Boots the section over the recorded listing, with a readable page for each article it links.</summary>
    private static async Task<AfishaSection> StartWithTheRecordedListingAsync()
    {
        var section = await AfishaSection.StartAsync();
        section.Origin.Serve(AfishaSection.Fashion,
            await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Afisha", "Fixtures", "ru-fashion-listing.html")));
        foreach (string article in Articles)
            section.Origin.Serve(AfishaSection.ArticleUrl(article), AfishaSection.ArticlePage(article));

        return section;
    }

    /// <summary>Reads each listed article's state and failed reads, by URL.</summary>
    private static Task<string> DiscoveriesAsync(SetupHost host)
    {
        return host.ScalarAsync<string>("SELECT string_agg(detail_state || ' ' || detail_attempts, ',' ORDER BY url) FROM scfd.discoveries");
    }

    private static string StartsOn(PostModel post)
    {
        return post.Base.Dates.Single(date => date.RoleType == DateRoleType.Start).Value[..10];
    }

    private static string Image(string article)
    {
        return $"https://www.afisha.uz/uploads/{article.Split('/')[^1]}.jpg";
    }
}
