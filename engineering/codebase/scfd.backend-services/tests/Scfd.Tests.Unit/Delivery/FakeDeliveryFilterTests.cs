using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Unit.Delivery;

public sealed class FakeDeliveryFilterTests
{
    private const string FilterKey = "test-title-v1";

    [Fact]
    public async Task Capture_ShouldWithholdNonmatchingDeliveryAndKeepPosts_WhenAFilterIsSelected()
    {
        var host = await CreateAsync(new TitleFilter());
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host))).ValueOrThrow();
        var concert = (await SaveAsync(host, "concert", "Concert")).ValueOrThrow();
        var fashion = (await SaveAsync(host, "fashion", "Fashion market")).ValueOrThrow();

        var page = (await host.Delivery.PullAsync(subscription.Id)).ValueOrThrow();

        page.Data.Should().ContainSingle(); page.Data[0].PostId.Should().Be(fashion.Post.Id);
        page.Data[0].Context["catalog"].Should().Be("opaque-routing-data");
        (await host.Posts.GetPostAsync(concert.Post.Id)).ValueOrThrow().Base.Title.Should().Be("Concert");
        (await host.Delivery.GetSubscriptionAsync(subscription.Id)).ValueOrThrow().FilterKey.Should().Be(FilterKey);
    }

    [Fact]
    public async Task Subscribe_ShouldFilterBackfillAndReplayStableEvents_WhenPostsAlreadyExist()
    {
        var host = await CreateAsync(new TitleFilter());
        (await SaveAsync(host, "concert", "Concert")).ValueOrThrow();
        var capture = Capture(host, "fashion", "Fashion market");
        var saved = (await host.Posts.SaveCaptureAsync(host.ContentSource, null, capture, Envelope("Fashion market"))).ValueOrThrow();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host))).ValueOrThrow();
        var repeated = (await host.Posts.SaveCaptureAsync(host.ContentSource, null, capture, Envelope("Fashion market"))).ValueOrThrow();

        var page = (await host.Delivery.PullAsync(subscription.Id)).ValueOrThrow();

        repeated.IsUpdated.Should().BeFalse();
        page.Data.Should().ContainSingle(); page.Data[0].PostId.Should().Be(saved.Post.Id); page.Data[0].Reason.Should().Be("backfill");
        (await host.Delivery.PullAsync(subscription.Id)).ValueOrThrow().Data[0].EventId.Should().Be(page.Data[0].EventId);

        var empty = (await host.Delivery.PullAsync(subscription.Id, page.Next)).ValueOrThrow();

        empty.Data.Should().BeEmpty(); empty.Next.Should().Be(page.Next);
    }

    [Fact]
    public async Task Subscribe_ShouldRejectMissingFilterAndPreserveUnfilteredBehavior_WhenNoFiltersAreRegistered()
    {
        var host = await CreateAsync();

        (await host.Delivery.SubscribeAsync(Declaration(host))).Should().BeOfType<Result<SubscriptionModel>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.Validation);

        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host) with { FilterKey = null })).ValueOrThrow();

        var saved = (await SaveAsync(host, "concert", "Concert")).ValueOrThrow();

        (await host.Delivery.PullAsync(subscription.Id)).ValueOrThrow().Data.Should().ContainSingle().Which.PostId.Should().Be(saved.Post.Id);
    }

    [Fact]
    public async Task Capture_ShouldSendUnmatchedThenOnlyLifecycle_WhenAKnownPostStopsMatching()
    {
        var host = await CreateAsync(new TitleFilter());
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host))).ValueOrThrow();
        var capture = Capture(host, "known", "Fashion market");
        var known = (await host.Posts.SaveCaptureAsync(host.ContentSource, null, capture, Envelope("Fashion market"))).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromHours(1));
        var changed = capture with { ContentProjection = "Concert instead", CapturedAtUtc = host.Clock.GetUtcNow() };
        (await host.Posts.SaveCaptureAsync(host.ContentSource, null, changed, Envelope("Concert"))).ValueOrThrow();
        (await host.Posts.ObserveLinkAsync(host.ContentSource,
            new LinkObservation { ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410 })).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromHours(1));
        (await host.Posts.SaveCaptureAsync(host.ContentSource, null, changed with { CapturedAtUtc = host.Clock.GetUtcNow() }, Envelope("Concert"))).ValueOrThrow();
        var survivor = (await SaveAsync(host, "survivor", "Another concert")).ValueOrThrow();
        (await host.Posts.MergeAsync(survivor.Post.Id, known.Post.Id)).ValueOrThrow();

        var page = (await host.Delivery.PullAsync(subscription.Id)).ValueOrThrow();

        // The restore from gone is a failing revision of an unmatched post, so it waits for a revision that passes.
        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostUnmatched,
            DeliveryEventType.LinkState, DeliveryEventType.PostMerged);
        page.Data.Should().OnlyContain(item => item.PostId == known.Post.Id);
        page.Data[1].Data!.Value.GetProperty("base").GetProperty("title").GetString().Should().Be("Concert");
        page.Data[2].Data!.Value.GetProperty("status").GetString().Should().Be("gone");
        page.Data[3].Data!.Value.GetProperty("mergedInto").GetGuid().Should().Be(survivor.Post.Id);
    }

    [Fact]
    public async Task Capture_ShouldKeepPostAndWithholdDelivery_WhenTheFilterThrows()
    {
        var host = await CreateAsync(new ThrowingFilter());
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host))).ValueOrThrow();

        var saved = (await SaveAsync(host, "fashion", "Fashion market")).ValueOrThrow();

        (await host.Delivery.PullAsync(subscription.Id)).ValueOrThrow().Data.Should().BeEmpty();
        (await host.Posts.GetPostAsync(saved.Post.Id)).ValueOrThrow().Base.Title.Should().Be("Fashion market");
    }

    [Fact]
    public async Task Pull_ShouldPreserveMappedContentLinks_WhenProjectingTheEventSchema()
    {
        var host = await CreateAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host) with { FilterKey = null, Schema = "wod.event.v1" })).ValueOrThrow();
        var capture = Capture(host, "event", "Event description");
        var envelope = Envelope("Event") with
        {
            Extras = new Dictionary<string, JsonElement>
            {
                ["event"] = JsonSerializer.SerializeToElement(new
                {
                    schema = "wod.event.v1", title = "Event",
                    links = new[] { new { url = "https://organizer.example/register", rel = "registration" } },
                }),
            },
        };
        (await host.Posts.SaveCaptureAsync(host.ContentSource, null, capture, envelope)).ValueOrThrow();

        var payload = (await host.Delivery.PullAsync(subscription.Id)).ValueOrThrow().Data.Single().Data!.Value;

        payload.GetProperty("links")[0].GetProperty("url").GetString().Should().Be(capture.Url);
        payload.GetProperty("contentLinks")[0].GetProperty("url").GetString().Should().Be("https://organizer.example/register");
        payload.GetProperty("contentLinks")[0].GetProperty("rel").GetString().Should().Be("registration");
    }

    [Fact]
    public async Task Capture_ShouldNotDeliverANewTag_WhenTheFilterIgnoresTagOnlyUpdates()
    {
        var host = await CreateAsync(new TitleFilter { ShouldIgnoreTagOnlyUpdate = true });
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host))).ValueOrThrow();
        var capture = Capture(host, "fashion", "Fashion market");
        (await host.Posts.SaveCaptureAsync(host.ContentSource, null, capture, Envelope("Fashion market"))).ValueOrThrow();
        var tagged = Envelope("Fashion market") with { Tags = [new PostTag { Tag = "type:event", TierLevel = ExtractionTierLevel.SmallModel }] };

        (await host.Posts.SaveCaptureAsync(host.ContentSource, null, capture with { ContentProjection = "tagged" }, tagged)).ValueOrThrow().Post.Revision.Should().Be(2);
        (await host.Posts.SaveCaptureAsync(host.ContentSource, null, capture with { ContentProjection = "retitled" }, tagged with { Title = "Fashion market, new dates" })).ValueOrThrow();

        (await host.Delivery.PullAsync(subscription.Id)).ValueOrThrow().Data.Select(item => (item.Type, item.Revision))
            .Should().Equal((DeliveryEventType.PostNew, 1), (DeliveryEventType.PostChanged, 3));
    }

    private static async Task<Context> CreateAsync(params IDeliveryPostFilter[] filters)
    {
        var clock = new Clock();
        var utc = new UtcClock(clock);
        var registry = new FakeRegistrationBroker(utc);
        var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" })).ValueOrThrow();
        var source = (await registry.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("fixture.example", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await registry.PublisherKeyAsync("fixture.example") },
        })).ValueOrThrow();
        var pipeline = (await registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source.Id,
            Schedules = [new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }, new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) }],
        })).ValueOrThrow();
        var posts = new FakePostBroker(registry, utc);
        return new Context(tenant.Id, source.Id, pipeline.Id, clock, posts, new FakeDeliveryBroker(posts, registry, utc, filters));
    }

    private static Task<Result<CaptureSaveResult>> SaveAsync(
        Context host,
        string key,
        string title)
    {
        return host.Posts.SaveCaptureAsync(host.ContentSource, null, Capture(host, key, title), Envelope(title));
    }

    private static Capture Capture(
        Context host,
        string key,
        string text)
    {
        return new()
        {
            ExternalKey = key, Url = $"https://fixture.example/{key}", RequestUrl = $"https://fixture.example/{key}", FinalUrl = $"https://fixture.example/{key}",
            CapturedAtUtc = host.Clock.GetUtcNow(), Body = Encoding.UTF8.GetBytes(text), ContentProjection = text, HttpStatus = 200, ContentType = "text/html",
        };
    }

    private static PostEnvelope Envelope(string title)
    {
        return new()
        {
            Type = PostType.Event, Title = title, Text = title, Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };
    }

    private static SubscriptionDeclaration Declaration(Context host)
    {
        return new()
        {
            TenantId = host.Tenant, PipelineId = host.Pipeline, FilterKey = FilterKey,
            Context = new Dictionary<string, string> { ["catalog"] = "opaque-routing-data" },
        };
    }

    private sealed record Context(
        Guid Tenant,
        Guid ContentSource,
        Guid Pipeline,
        Clock Clock,
        FakePostBroker Posts,
        FakeDeliveryBroker Delivery);
    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 10, 27, 9, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }

        internal void Advance(TimeSpan amount)
        {
            _now += amount;
        }
    }
    private sealed class TitleFilter : IDeliveryPostFilter
    {
        public string Key => FilterKey;
        public bool ShouldIgnoreTagOnlyUpdate { get; init; }

        public bool IsMatch(PostEnvelope envelope)
        {
            return envelope.Title?.Contains("fashion", StringComparison.OrdinalIgnoreCase) is true;
        }
    }
    private sealed class ThrowingFilter : IDeliveryPostFilter
    {
        public string Key => FilterKey;

        public bool IsMatch(PostEnvelope envelope)
        {
            throw new InvalidOperationException("Filter failed.");
        }
    }
}
