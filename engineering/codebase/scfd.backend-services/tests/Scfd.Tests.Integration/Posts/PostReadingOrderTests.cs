using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Integration.Engine;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace Scfd.Tests.Integration.Posts;

/// <summary>Checks that a link ends on its newest read when two workers store their results out of order.</summary>
[Collection("Post delivery transactions")]
public sealed class PostReadingOrderTests
{
    private const string Ad = "https://www.olx.uz/d/obyavlenie/kvartira-IDab12c.html";
    private const string AdKey = "ab12c";
    private static readonly string Catalog = OlxSourceAdapter.ApartmentRentCatalog;
    private static readonly string Page = "<html lang='ru'><div data-testid='offer_title'><h4>Первая</h4></div>"
        + "<div data-testid='ad_description'><div>Две комнаты в центре города</div></div></html>";

    [Fact]
    public async Task CaptureRun_ShouldLeaveTheLinkGone_WhenItReadThePageBeforeTheCheckDid()
    {
        var (host, pipeline, source) = await OneAdAsync();
        await using var _ = host;
        host.Clock.Advance(TimeSpan.FromDays(1));
        // The page is read while the ad is up; another worker finds it removed before this read is stored.
        host.Fetcher.Set(Ad, async (_, _) =>
        {
            var response = host.Fetcher.Response(Ad, Page);
            host.Clock.Advance(TimeSpan.FromSeconds(5));
            await ObserveGoneAsync(host, source);
            return response;
        });

        await RunAsync(host, pipeline, WorkType.Capture);

        (await StatusAsync(host)).Should().Be("gone");
        (await host.ScalarAsync<string>("SELECT string_agg(to_state,',' ORDER BY at,id) FROM scfd.link_events")).Should().Be("gone");
    }

    [Fact]
    public async Task CheckRun_ShouldLeaveTheLinkLive_WhenANewerCaptureWasStoredFirst()
    {
        var (host, pipeline, source) = await OneAdAsync();
        await using var _ = host;
        host.Clock.Advance(TimeSpan.FromDays(1));
        host.Fetcher.Set(Ad, async (_, _) =>
        {
            var response = host.Fetcher.Response(Ad, string.Empty, status: 410);
            host.Clock.Advance(TimeSpan.FromSeconds(5));
            using var scope = host.Services.CreateScope();
            EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IPostBroker>().SaveCaptureAsync(source, null, new Capture
            {
                ExternalKey = AdKey, Url = Ad, RequestUrl = Ad, FinalUrl = Ad, OriginKey = "olx.uz:ad:" + AdKey, CapturedAtUtc = host.Clock.GetUtcNow(),
                Body = "new"u8.ToArray(), ContentProjection = "restored text", HttpStatus = 200, ContentType = "text/html",
            }, PostStoreTests.Envelope("Первая", "restored text")));
            return response;
        });

        await RunAsync(host, pipeline, WorkType.Check);

        (await StatusAsync(host)).Should().Be("live");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.link_check_log WHERE outcome='StrongNegative'")).Should().Be(1, "the evidence is logged");
        (await host.ScalarAsync<int>("SELECT consecutive_missing FROM scfd.link_schedule")).Should().Be(0);
    }

    [Fact]
    public async Task CaptureRun_ShouldRestoreAGoneLinkInOneRevision()
    {
        var (host, pipeline, source) = await OneAdAsync();
        await using var _ = host;
        host.Clock.Advance(TimeSpan.FromDays(1));
        await ObserveGoneAsync(host, source);
        int before = await host.ScalarAsync<int>("SELECT revision FROM scfd.posts");
        // A clock with ticks below a microsecond, as a real host has and PostgreSQL does not keep.
        host.Clock.Advance(TimeSpan.FromDays(1) + TimeSpan.FromTicks(7));

        await RunAsync(host, pipeline, WorkType.Capture);

        (await StatusAsync(host)).Should().Be("relisted");
        (await host.ScalarAsync<int>("SELECT revision FROM scfd.posts")).Should().Be(before + 1);
        (await host.ScalarAsync<string>("SELECT string_agg(to_state,',' ORDER BY at,id) FROM scfd.link_events")).Should().Be("gone,relisted");
        (await host.ScalarAsync<string>("SELECT string_agg(type,',' ORDER BY occurred_at,type) FROM scfd.subscription_event")).Should()
            .Be("post.new,link.state,post.changed");
    }

    [Fact]
    public async Task SaveCapture_ShouldRefreshMedia_WhenOnlyACheckSawThePageLater()
    {
        await using var host = await PostHost.StartAsync();

        static PostMedia[] Media(string signature)
        {
            return [new() { Type = MediaType.Image, Url = "https://images.example/one.jpg?signature=" + signature }];
        }

        var capture = PostStoreTests.Capture(host, "media", "A stable text whose image address expires.");
        var envelope = PostStoreTests.Envelope("Media", capture.ContentProjection);
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope with { Media = Media("first") })).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromHours(2));
        (await host.Posts.ObserveLinkAsync(host.ContentSourceId, new LinkObservation
        {
            ExternalKey = "media", SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 200, ObservedAtUtc = host.Clock.GetUtcNow(),
        })).ValueOrThrow();

        var refreshed = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            capture with { CapturedAtUtc = capture.CapturedAtUtc.AddHours(1) }, envelope with { Media = Media("second") })).ValueOrThrow();

        refreshed.IsUpdated.Should().BeFalse();
        refreshed.Post.Base.Media.Should().Equal(Media("second"));
    }

    [Fact]
    public async Task SaveCapture_ShouldNotCountARelisting_WhenASuspectLinkIsSeenAgain()
    {
        await using var host = await PostHost.StartAsync();
        var capture = PostStoreTests.Capture(host, "ad", "Still here");
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, PostStoreTests.Envelope("Ad", "Still here"))).ValueOrThrow();
        (await host.Posts.ObserveLinkAsync(host.ContentSourceId,
            new LinkObservation { ExternalKey = "ad", SignalType = LinkSignalType.StrongNegative, Reason = "direct_404", HttpStatus = 404 })).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromHours(1));

        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture with { CapturedAtUtc = host.Clock.GetUtcNow() }, PostStoreTests.Envelope("Ad", "Still here"))).ValueOrThrow();

        (await host.ScalarAsync<int>("SELECT relist_count FROM scfd.post_links")).Should().Be(0);
    }

    [Fact]
    public async Task SaveCapture_ShouldIgnoreAnOlderRead_WhenTheNewestWasStoredWithoutAReadTime()
    {
        await using var host = await PostHost.StartAsync();
        var capture = PostStoreTests.Capture(host, "ad", "First");
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, PostStoreTests.Envelope("Ad", "First"))).ValueOrThrow();
        // A host of the previous version stores a changed text and knows only the capture's time.
        await host.ScalarAsync<DateTime>("UPDATE scfd.post_links SET latest_captured_at=@at RETURNING latest_captured_at", ("at", capture.CapturedAtUtc.AddMinutes(10)));

        var older = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(5), ContentProjection = "Between" }, PostStoreTests.Envelope("Ad", "Between"))).ValueOrThrow();

        older.IsUpdated.Should().BeFalse();
        older.Post.Base.Text.Should().Be("First");
    }

    [Fact]
    public async Task ObserveLink_ShouldApplyAnUntimedAbsence_WhenTheCapturingHostsClockRunsAhead()
    {
        await using var host = await PostHost.StartAsync();
        var capture = PostStoreTests.Capture(host, "ad", "Read by a host five seconds ahead") with { CapturedAtUtc = host.Clock.GetUtcNow().AddSeconds(5) };
        var envelope = PostStoreTests.Envelope("Ad", capture.ContentProjection);
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope)).ValueOrThrow();

        (await host.Posts.ObserveLinkAsync(host.ContentSourceId,
            new LinkObservation { ExternalKey = "ad", SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410 })).ValueOrThrow().Status.Should().Be(PostStatus.Gone);

        var replayed = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope)).ValueOrThrow();
        replayed.Post.Status.Should().Be(PostStatus.Gone, "the capture was there before the absence");
        replayed.Post.Links.Single().LastCheckedAtUtc.Should().Be(capture.CapturedAtUtc);
        replayed.Post.Links.Single().LastCheckHttpStatus.Should().Be(410);
    }

    [Fact]
    public async Task Completion_ShouldChangeNothing_WhenItIsReplayedAfterANewerAbsence()
    {
        await using var host = await PostHost.StartAsync();
        var capture = PostStoreTests.Capture(host, "ad", "Read once, stored twice");
        var envelope = PostStoreTests.Envelope("Ad", capture.ContentProjection);
        var seen = new LinkObservation { ExternalKey = "ad", SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 200, ObservedAtUtc = capture.CapturedAtUtc };
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope)).ValueOrThrow();
        (await host.Posts.ObserveLinkAsync(host.ContentSourceId, seen)).ValueOrThrow();
        var gone = (await host.Posts.ObserveLinkAsync(host.ContentSourceId, new LinkObservation
        {
            ExternalKey = "ad", SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410, ObservedAtUtc = capture.CapturedAtUtc.AddSeconds(1),
        })).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromMinutes(1));

        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope)).ValueOrThrow().IsUpdated.Should().BeFalse();
        var replayed = (await host.Posts.ObserveLinkAsync(host.ContentSourceId, seen)).ValueOrThrow();

        gone.Status.Should().Be(PostStatus.Gone);
        replayed.Should().BeEquivalentTo(gone);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(1);
    }

    private static async Task<(EngineHost Host, Guid Pipeline, Guid ContentSource)> OneAdAsync()
    {
        var host = await EngineHost.StartAsync(services => services.AddScfdWebBroker<OlxSourceAdapter, OlxCaptureReader>(ContentSourceKeys.SourceKey("www.olx.uz")));
        var registration = await host.RegisterAsync("www.olx.uz", ContentSourceReadMethod.Page, pipelineScope: new() { Url = Catalog },
            schedules: [new() { Type = WorkType.Check, ModeType = ScheduleModeType.Manual }]);
        host.Fetcher.Set(Catalog, $"<html lang='ru'><div data-testid='listing-grid'><a href='{new Uri(Ad).AbsolutePath}'>Ad</a></div></html>");
        host.Fetcher.Set(Ad, Page);
        await RunAsync(host, registration.PipelineId, WorkType.Capture);
        (await StatusAsync(host)).Should().Be("live");

        return (host, registration.PipelineId, await host.ScalarAsync<Guid>("SELECT content_source_id FROM scfd.pipelines WHERE id=@id", ("id", registration.PipelineId)));
    }

    private static async Task RunAsync(
        EngineHost host,
        Guid pipeline,
        WorkType type)
    {
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline, type));
        await host.DrainAsync();
    }

    private static async Task ObserveGoneAsync(EngineHost host, Guid source)
    {
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IPostBroker>().ObserveLinkAsync(source, new LinkObservation
        {
            ExternalKey = AdKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410, ObservedAtUtc = host.Clock.GetUtcNow(),
        }));
    }

    private static Task<string> StatusAsync(EngineHost host)
    {
        return host.ScalarAsync<string>("SELECT status FROM scfd.post_links WHERE external_key=@key", ("key", AdKey));
    }
}
