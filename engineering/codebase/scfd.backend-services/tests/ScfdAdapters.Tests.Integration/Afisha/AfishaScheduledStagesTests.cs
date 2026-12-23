using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using ScfdAdapters.Tests.Integration.Setup;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace ScfdAdapters.Tests.Integration.Afisha;

/// <summary>Runs Afisha's fashion section from its schedules to delivery, over the engine and PostgreSQL.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class AfishaScheduledStagesTests
{
    private const string Listing = "https://www.afisha.uz/ru/fashion";

    // The articles the recorded listing links.
    private static readonly string[] Articles =
    [
        "2026/11/14/runway-week-closing", "2026/11/13/designer-market", "2026/11/12/textile-open-call", "2026/11/11/student-collections",
        "2026/11/10/atlas-workshop", "2026/11/08/vintage-fair", "2026/11/06/accessories-talk", "2026/11/04/ikat-showcase",
    ];

    [Fact]
    public async Task FollowUp_ShouldStoreAndDeliverEveryListedEvent_WhenTheScheduledPreviewReadTheFashionListing()
    {
        var clock = SetupHost.NewClock();
        var origin = new FakeOrigin(clock);
        await using var host = await SetupHost.StartAsync(await SetupHost.NewDatabaseAsync(), clock, services =>
        {
            services.AddOcharoEventContentSources();
            services.AddSingleton<IPageFetcher>(origin);
        });
        var setup = await host.ValueAsync<OcharoContentSourceProvisioner, OcharoSetup>(provisioner => provisioner.EnsureAsync());
        var route = setup.ContentSources.Single(item => item.Seed == Listing);
        origin.Serve(Listing, await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Afisha", "Fixtures", "ru-fashion-listing.html")));
        foreach (var article in Articles)
            origin.Serve(Url(article), Page(article));
        await host.EnableStageAsync(route.PipelineId, WorkType.PostPreviewCapture, TimeSpan.FromMinutes(10));
        await host.EnableStageAsync(route.PipelineId, WorkType.PostFollowUpCapture, TimeSpan.FromMinutes(1));

        (await host.TickAsync()).Should().Be(1, "the preview is due and the follow-up has nothing to read");
        await host.DrainAsync();

        origin.Requests.Should().Equal(Listing);
        (await host.PostsAsync()).Should().BeEmpty("the preview lists articles and reads none");

        clock.Advance(TimeSpan.FromMinutes(1));
        (await host.TickAsync()).Should().Be(1, "the listed articles are due");
        await host.DrainAsync();

        origin.Requests.Skip(1).Should().BeEquivalentTo(Articles.Select(Url));
        (await host.RunsAsync()).Should().Equal(
            "post_preview_capture completed exhausted captured=0 unchanged=0 failed=0 requests=1",
            "post_follow_up_capture completed exhausted captured=8 unchanged=0 failed=0 requests=8");
        var posts = await host.PostsAsync();
        posts.Should().OnlyContain(post => post.Base.Type == PostType.Event);
        posts.Select(post => (post.Links.Single().Url, Starts: post.Base.Dates.Single(date => date.RoleType == DateRoleType.Start).Value[..10],
                Image: post.Base.Media.Single().Url))
            .Should().BeEquivalentTo(Articles.Select(article => (Url(article), Starts(article), Image(article))));
        var events = await host.EventsAsync(route.SubscriptionId);
        events.Should().OnlyContain(item => item.Type == DeliveryEventType.PostNew);
        events.Select(item => item.PostId).Should().BeEquivalentTo(posts.Select(post => (Guid?)post.Id));
        events.Select(item => (item.Data!.Value.GetProperty("starts").GetProperty("value").GetString()![..10],
                item.Data!.Value.GetProperty("media")[0].GetProperty("url").GetString()))
            .Should().BeEquivalentTo(Articles.Select(article => (Starts(article), (string?)Image(article))));
    }

    [Fact]
    public async Task FollowUp_ShouldFetchNoArticleAgain_WhenACaptureRunAlreadyStoredIt()
    {
        var clock = SetupHost.NewClock();
        var origin = new FakeOrigin(clock);
        await using var host = await SetupHost.StartAsync(await SetupHost.NewDatabaseAsync(), clock, services =>
        {
            services.AddOcharoEventContentSources();
            services.AddSingleton<IPageFetcher>(origin);
        });
        var setup = await host.ValueAsync<OcharoContentSourceProvisioner, OcharoSetup>(provisioner => provisioner.EnsureAsync());
        var route = setup.ContentSources.Single(item => item.Seed == Listing);
        origin.Serve(Listing, await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Afisha", "Fixtures", "ru-fashion-listing.html")));
        foreach (var article in Articles)
            origin.Serve(Url(article), Page(article));
        await host.ValueAsync<IRunBroker, RunModel>(runs => runs.StartAsync(route.PipelineId));
        await host.DrainAsync();
        string[] stored = [.. origin.Requests.Skip(1)];
        stored.Should().HaveCount(4, "the target's page budget of five holds the listing and four articles");
        (await host.PostsAsync()).Select(post => post.Links.Single().Url).Should().BeEquivalentTo(stored);

        await host.EnableStageAsync(route.PipelineId, WorkType.PostPreviewCapture, TimeSpan.FromMinutes(10));
        await host.EnableStageAsync(route.PipelineId, WorkType.PostFollowUpCapture, TimeSpan.FromMinutes(1));
        await host.TickAsync();
        await host.DrainAsync();
        clock.Advance(TimeSpan.FromMinutes(1));
        (await host.TickAsync()).Should().Be(1, "the other four listed articles are due");
        await host.DrainAsync();

        origin.Requests.Skip(1 + stored.Length).Should().BeEquivalentTo([Listing, .. Articles.Select(Url).Except(stored)]);
        (await host.PostsAsync()).Should().HaveCount(Articles.Length);
    }

    private static string Url(string article) => Listing + "/" + article;

    // Each event falls on the December day its article's link names in November.
    private static string Starts(string article) => "2026-12-" + article.Split('/')[2];

    private static string Image(string article) => $"https://www.afisha.uz/uploads/{article.Split('/')[^1]}.jpg";

    private static string Page(string article)
    {
        string slug = article.Split('/')[^1], name = "Fixture " + slug.Replace('-', ' ');

        return $"<html lang='ru'><article><h1>{name}</h1><img src='/uploads/{slug}.jpg' alt=''><p>A fashion event for designers.</p></article>"
            + "<script type='application/ld+json'>" + JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["@type"] = "Event", ["name"] = name, ["startDate"] = Starts(article) + "T17:00:00+05:00",
            }) + "</script></html>";
    }
}
