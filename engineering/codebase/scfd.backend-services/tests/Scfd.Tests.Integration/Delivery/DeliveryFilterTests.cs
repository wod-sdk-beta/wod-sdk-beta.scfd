using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Integration.Delivery;

[Collection("Post delivery transactions")]
public sealed class DeliveryFilterTests
{
    private const string FilterKey = "test-title-v1";

    [Fact]
    public async Task Capture_ShouldFilterDeliveryAndKeepRawPosts_WhenSubscriptionsHaveDifferentInterests()
    {
        await using var host = await PostHost.StartAsync();
        await using var filtered = Open(host, new TitleFilter());
        var subscription = (await filtered.Delivery.SubscribeAsync(Declaration(host) with { BackfillModeType = BackfillModeType.None })).ValueOrThrow();
        var unfiltered = (await host.Delivery.SubscribeAsync(Declaration(host) with { FilterKey = null })).ValueOrThrow();
        var concert = PostStoreTests.Capture(host, "concert", "A concert with live music.");
        var excluded = (await filtered.Posts.SaveCaptureAsync(host.ContentSourceId, null, concert,
            PostStoreTests.Envelope("Evening concert", concert.ContentProjection))).ValueOrThrow();
        var fashion = PostStoreTests.Capture(host, "fashion", "A fashion exhibition for designers and clothing sellers.");
        var included = (await filtered.Posts.SaveCaptureAsync(host.ContentSourceId, null, fashion,
            PostStoreTests.Envelope("Fashion exhibition", fashion.ContentProjection))).ValueOrThrow();
        var repeated = (await filtered.Posts.SaveCaptureAsync(host.ContentSourceId, null, fashion,
            PostStoreTests.Envelope("Fashion exhibition", fashion.ContentProjection))).ValueOrThrow();

        repeated.IsUpdated.Should().BeFalse();
        host.Clock.Advance(TimeSpan.FromHours(1));
        var changed = fashion with { ContentProjection = "Fashion exhibition with an updated programme.", CapturedAtUtc = host.Clock.GetUtcNow() };
        (await filtered.Posts.SaveCaptureAsync(host.ContentSourceId, null, changed,
            PostStoreTests.Envelope("Fashion exhibition updated", changed.ContentProjection))).ValueOrThrow();

        var first = await host.PullUntilAsync(subscription.Id, page => page.HasMore, limit: 1);

        first.Data.Should().ContainSingle(); first.Data[0].PostId.Should().Be(included.Post.Id);
        first.Data[0].Context["catalog"].Should().Be("opaque-routing-data");

        var second = await host.PullUntilAsync(subscription.Id, page => page.Data.Count == 1, first.Next, limit: 1);

        second.Data[0].Revision.Should().Be(2);

        var replay = (await filtered.Delivery.PullAsync(subscription.Id, limit: 1)).ValueOrThrow();

        replay.Data[0].EventId.Should().Be(first.Data[0].EventId);

        var empty = (await filtered.Delivery.PullAsync(subscription.Id, second.Next)).ValueOrThrow();

        empty.Data.Should().BeEmpty(); empty.Next.Should().Be(second.Next);

        var all = await host.PullUntilAsync(unfiltered.Id, page => page.Data.Count == 3);

        all.Data.Select(item => item.PostId).Should().Contain(excluded.Post.Id);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.posts")).Should().Be(2);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(3);
        (await host.ScalarAsync<byte[]>("SELECT body_inline FROM scfd.captures WHERE id=@id", ("id", excluded.CaptureId!.Value)))
            .Should().Equal(concert.Body.ToArray());
        (await filtered.Delivery.GetSubscriptionAsync(subscription.Id)).ValueOrThrow().FilterKey.Should().Be(FilterKey);
        (await filtered.Delivery.GetAllSubscriptionsAsync(host.TenantId)).ValueOrThrow().Single(item => item.Id == subscription.Id)
            .FilterKey.Should().Be(FilterKey);
    }

    [Fact]
    public async Task Subscribe_ShouldBackfillOnlyMatchingPosts_WhenTheyWereCapturedBeforeSubscription()
    {
        await using var host = await PostHost.StartAsync();
        foreach (var title in new[] { "Concert", "Fashion market" })
        {
            var capture = PostStoreTests.Capture(host, title.Replace(' ', '-'), title);
            (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, PostStoreTests.Envelope(title, title))).ValueOrThrow();
        }
        await using var filtered = Open(host, new TitleFilter());
        var subscription = (await filtered.Delivery.SubscribeAsync(Declaration(host))).ValueOrThrow();

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count == 1);

        page.Data.Should().ContainSingle(); page.Data[0].Reason.Should().Be("backfill");
        page.Data[0].Data!.Value.GetProperty("base").GetProperty("title").GetString().Should().Be("Fashion market");

        var replay = (await filtered.Delivery.PullAsync(subscription.Id)).ValueOrThrow();

        replay.Data[0].EventId.Should().Be(page.Data[0].EventId);

        var empty = (await filtered.Delivery.PullAsync(subscription.Id, page.Next)).ValueOrThrow();

        empty.Data.Should().BeEmpty(); empty.Next.Should().Be(page.Next);
    }

    [Fact]
    public async Task Subscribe_ShouldRejectUnknownFilter_WhenTheHostCannotResolveIt()
    {
        await using var host = await PostHost.StartAsync();

        var result = await host.Delivery.SubscribeAsync(Declaration(host));

        result.Should().BeOfType<Result<SubscriptionModel>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.Validation);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscriptions")).Should().Be(0);
    }

    [Fact]
    public async Task Subscribe_ShouldApplyPostTagToBackfillAndNewPosts()
    {
        await using var host = await PostHost.StartAsync();
        var prior = PostStoreTests.Capture(host, "concert-before", "Concert before subscribing.");
        var matched = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, prior,
            PostStoreTests.Envelope("Concert before subscribing", prior.ContentProjection) with { SourceTags = ["Concert"] })).ValueOrThrow();
        var unrelated = PostStoreTests.Capture(host, "unrelated", "Unrelated article.");
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, unrelated,
            PostStoreTests.Envelope("Unrelated article", unrelated.ContentProjection) with { SourceTags = ["concerts"] })).ValueOrThrow();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host) with { FilterKey = "tag:concert" })).ValueOrThrow();

        var current = PostStoreTests.Capture(host, "concert-after", "Concert after subscribing.");
        var live = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, current,
            PostStoreTests.Envelope("Concert after subscribing", current.ContentProjection) with { SourceTags = ["concert"] })).ValueOrThrow();
        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 2);

        page.Data.Select(item => item.PostId).Should().Equal(matched.Post.Id, live.Post.Id);
        page.Data[0].Reason.Should().Be("backfill");
    }

    [Fact]
    public async Task Capture_ShouldFailClosedAndStillDeliverLifecycle_WhenTheConfiguredFilterDisappearsAfterRestart()
    {
        await using var host = await PostHost.StartAsync();
        var original = PostStoreTests.Capture(host, "known", "Fashion market before the host restarts.");
        SubscriptionModel subscription;
        CaptureSaveResult saved;
        await using (var filtered = Open(host, new TitleFilter()))
        {
            subscription = (await filtered.Delivery.SubscribeAsync(Declaration(host))).ValueOrThrow();
            saved = (await filtered.Posts.SaveCaptureAsync(host.ContentSourceId, null, original,
                PostStoreTests.Envelope("Fashion market", original.ContentProjection))).ValueOrThrow();
        }

        host.Clock.Advance(TimeSpan.FromHours(1));
        var unseen = PostStoreTests.Capture(host, "unseen", "A new fashion event after restart.");
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, unseen,
            PostStoreTests.Envelope("Fashion show", unseen.ContentProjection))).ValueOrThrow();
        var changed = original with { CapturedAtUtc = host.Clock.GetUtcNow(), ContentProjection = "A changed fashion event after restart." };
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, changed,
            PostStoreTests.Envelope("Fashion market updated", changed.ContentProjection))).ValueOrThrow();
        (await host.Posts.ObserveLinkAsync(host.ContentSourceId,
            new LinkObservation { ExternalKey = original.ExternalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410 })).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromHours(1));
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            changed with { CapturedAtUtc = host.Clock.GetUtcNow() }, PostStoreTests.Envelope("Fashion market updated", changed.ContentProjection))).ValueOrThrow();

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count == 3);

        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.LinkState, DeliveryEventType.PostChanged);
        page.Data.Should().OnlyContain(item => item.PostId == saved.Post.Id);
        page.Data[1].Data!.Value.GetProperty("status").GetString().Should().Be("gone");
        page.Data[2].Data!.Value.GetProperty("status").GetString().Should().Be("live");
        (await host.Delivery.GetSubscriptionAsync(subscription.Id)).ValueOrThrow().FilterKey.Should().Be(FilterKey);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(3);
    }

    [Fact]
    public async Task ObserveAndMerge_ShouldKeepConsumerStateCurrent_WhenAnEarlierPostNoLongerMatches()
    {
        await using var host = await PostHost.StartAsync();
        await using var filtered = Open(host, new TitleFilter());
        var subscription = (await filtered.Delivery.SubscribeAsync(Declaration(host))).ValueOrThrow();
        var capture = PostStoreTests.Capture(host, "known", "Fashion market originally announced here.");
        var original = (await filtered.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture,
            PostStoreTests.Envelope("Fashion market", capture.ContentProjection))).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromHours(1));
        var changed = capture with { CapturedAtUtc = host.Clock.GetUtcNow(), ContentProjection = "This is now a concert announcement." };
        (await filtered.Posts.SaveCaptureAsync(host.ContentSourceId, null, changed,
            PostStoreTests.Envelope("Concert", changed.ContentProjection))).ValueOrThrow();
        (await filtered.Posts.ObserveLinkAsync(host.ContentSourceId,
            new LinkObservation { ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410 })).ValueOrThrow();
        var survivorCapture = PostStoreTests.Capture(host, "survivor", "Another concert announcement.");
        var survivor = (await filtered.Posts.SaveCaptureAsync(host.ContentSourceId, null, survivorCapture,
            PostStoreTests.Envelope("Another concert", survivorCapture.ContentProjection))).ValueOrThrow();
        (await filtered.Posts.MergeAsync(survivor.Post.Id, original.Post.Id)).ValueOrThrow();

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count == 4);

        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostUnmatched,
            DeliveryEventType.LinkState, DeliveryEventType.PostMerged);
        page.Data.Should().OnlyContain(item => item.PostId == original.Post.Id);
        page.Data[1].Revision.Should().Be(2);
        page.Data[3].Data!.Value.GetProperty("mergedInto").GetGuid().Should().Be(survivor.Post.Id);
    }

    [Fact]
    public async Task Capture_ShouldKeepRawEvidenceAndWithholdDelivery_WhenTheRegisteredFilterThrows()
    {
        await using var host = await PostHost.StartAsync();
        await using var filtered = Open(host, new ThrowingFilter());
        var subscription = (await filtered.Delivery.SubscribeAsync(Declaration(host))).ValueOrThrow();
        var capture = PostStoreTests.Capture(host, "failure", "Raw evidence survives a faulty delivery extension.");

        var saved = (await filtered.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture,
            PostStoreTests.Envelope("Fashion market", capture.ContentProjection))).ValueOrThrow();

        saved.IsUpdated.Should().BeTrue();
        (await filtered.Delivery.PullAsync(subscription.Id)).ValueOrThrow().Data.Should().BeEmpty();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.posts")).Should().Be(1);
    }

    private static SubscriptionDeclaration Declaration(PostHost host)
    {
        return new()
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId, FilterKey = FilterKey,
            Context = new Dictionary<string, string> { ["catalog"] = "opaque-routing-data" },
        };
    }

    private static FilterScope Open(PostHost host, IDeliveryPostFilter filter)
    {
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(host.Clock).AddSingleton(filter);
        services.AddScfd().Configure(options => options.ConnectionString = host.ConnectionString);
        services.AddFakeFiles();
        services.AddScfdPosts().AddScfdDelivery();
        var provider = services.BuildServiceProvider(validateScopes: true);
        return new FilterScope(provider, provider.CreateAsyncScope());
    }

    private sealed class FilterScope(ServiceProvider provider, AsyncServiceScope scope) : IAsyncDisposable
    {
        internal IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
        internal IDeliveryBroker Delivery => scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        public async ValueTask DisposeAsync() { await scope.DisposeAsync(); await provider.DisposeAsync(); }
    }

    private sealed class TitleFilter : IDeliveryPostFilter
    {
        public string Key => FilterKey;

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
