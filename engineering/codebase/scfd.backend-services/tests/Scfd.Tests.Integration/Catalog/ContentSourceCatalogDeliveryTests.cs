using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Integration.Catalog;

/// <summary>Delivery for a source whose entry is off: no event for a post whose every link is off.</summary>
[Collection("Post delivery transactions")]
public sealed class ContentSourceCatalogDeliveryTests
{
    private static readonly string[] FashionTags = ["type:event", "domain:style-fashion", "topic:fashion-week"];
    private static readonly SubscriptionSelector Fashion = new() { SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "style-fashion" }] };
    private static readonly SubscriptionSelector Sports = new() { SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "sports" }] };

    [Fact]
    public async Task ChannelSubscription_ShouldReceiveNoEventForAnOffContentSource_NeitherFromIngestNorFromBackfill()
    {
        await using var host = await PostHost.StartAsync();
        var held = PostHost.Value(await host.Delivery.SubscribeAsync(Channel(host, BackfillModeType.None)));
        var saved = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            PostStoreTests.Capture(host, "one", "A fair."), PostStoreTests.Envelope("One", "A fair.")));

        (await host.PullUntilAsync(held.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Which.Type.Should().Be(DeliveryEventType.PostNew);

        await CatalogSql.TurnOffAsync(host.ConnectionString, host.ContentSourceId);

        await IngestAsync(host, saved.Post.Id, DeliveryEventType.PostChanged);
        var late = PostHost.Value(await host.Delivery.SubscribeAsync(Channel(host, BackfillModeType.Live) with
        {
            Name = null, Context = new Dictionary<string, string> { ["reader"] = "late" },
        }));

        PostHost.Value(await host.Delivery.PullAsync(held.Id)).Data.Should().ContainSingle("the write for an off source's post appends nothing");
        PostHost.Value(await host.Delivery.PullAsync(late.Id)).Data.Should().BeEmpty("a replay writes no event for an off source's post");

        await CatalogSql.SetAsync(host.ConnectionString, CatalogSql.Key, true);
        await IngestAsync(host, saved.Post.Id, DeliveryEventType.PostChanged);
        var page = await host.PullUntilAsync(held.Id, page => page.Data.Count >= 2);

        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostChanged);
    }

    [Fact]
    public async Task SelectorSubscription_ShouldReceiveNoEventForAnOffContentSource_AndAChangeUnmatchesNoHeldPost()
    {
        await using var host = await PostHost.StartAsync();
        var saved = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            PostStoreTests.Capture(host, "fw", "A fashion week."), Tagged("Fashion week", "A fashion week.", FashionTags)));
        var subscription = PostHost.Value(await host.Delivery.SubscribeAsync(Selector(host, "ocharo-events", Fashion)));

        (await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Which.PostId.Should().Be(saved.Post.Id);

        await CatalogSql.TurnOffAsync(host.ConnectionString, host.ContentSourceId);

        var change = PostHost.Value(await host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports, UpdatedBy = "operator" }));
        var later = PostHost.Value(await host.Delivery.SubscribeAsync(Selector(host, "second", Fashion)));
        await IngestAsync(host, saved.Post.Id, DeliveryEventType.PostChanged);

        change.IsUpdated.Should().BeTrue();
        change.Unmatched.Should().Be(0, "the selector scope never unmatches a post of an off source");
        PostHost.Value(await host.Delivery.PullAsync(subscription.Id)).Data.Should().ContainSingle().Which.Type.Should().Be(DeliveryEventType.PostNew);
        PostHost.Value(await host.Delivery.PullAsync(later.Id)).Data.Should().BeEmpty("a new selector subscription's backfill writes nothing for an off source");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE type='post.unmatched'")).Should().Be(0);

        await CatalogSql.SetAsync(host.ConnectionString, CatalogSql.Key, true);
        var resumed = PostHost.Value(await host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Fashion, UpdatedBy = "operator" }));
        var away = PostHost.Value(await host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports, UpdatedBy = "operator" }));

        resumed.Unmatched.Should().Be(0);
        away.Unmatched.Should().Be(1, "with the source on, the selector change unmatches its held post as before");

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 2);

        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostUnmatched);
    }

    [Fact]
    public async Task Delivery_ShouldStillWrite_ForAPostWithALinkFromAContentSourceThatIsOn()
    {
        await using var host = await PostHost.StartAsync();
        var other = await host.ContentSourceAsync("other.uz");
        var held = PostHost.Value(await host.Delivery.SubscribeAsync(Channel(host, BackfillModeType.None)));
        var saved = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            PostStoreTests.Capture(host, "shared", "A shared fair."), PostStoreTests.Envelope("Shared", "A shared fair.")));
        await host.PullUntilAsync(held.Id, page => page.Data.Count >= 1);
        await CatalogSql.TurnOffAsync(host.ConnectionString, host.ContentSourceId);
        await CatalogSql.ExecuteAsync(host.ConnectionString, """
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,origin_key,role_type,state_since,first_seen_at,last_updated_at,check_capability)
            SELECT gen_random_uuid(),@other,post_id,'second-link',url || '/second',url_key,origin_key,role_type,state_since,first_seen_at,last_updated_at,check_capability
            FROM scfd.post_links WHERE post_id=@post
            """, ("other", other), ("post", saved.Post.Id));

        await IngestAsync(host, saved.Post.Id, DeliveryEventType.PostChanged);

        (await host.PullUntilAsync(held.Id, page => page.Data.Count >= 2)).Data.Should().HaveCount(2,
            "a post another source still supplies is not a post whose every link is off");
    }

    private static async Task IngestAsync(PostHost host, Guid postId, DeliveryEventType type)
    {
        var post = PostHost.Value(await host.Posts.GetPostAsync(postId));
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await DeliveryEventWriter.AppendAsync(connection, transaction, post, post.Status, type, null, null, host.Clock.GetUtcNow().AddMinutes(1), new DeliveryPostFilters([], NullLogger.Instance, new UtcClock(host.Clock)),
            [], CancellationToken.None);
        await transaction.CommitAsync();
    }

    private static SubscriptionDeclaration Channel(PostHost host, BackfillModeType backfill) => new()
    {
        TenantId = host.TenantId, PipelineId = host.PipelineId, Schema = "wod.event.v1", BackfillModeType = backfill,
    };

    private static SubscriptionDeclaration Selector(PostHost host, string name, SubscriptionSelector selector) => new()
    {
        TenantId = host.TenantId, Name = name, Selector = selector,
    };

    private static PostEnvelope Tagged(string title, string text, string[] tags) => PostStoreTests.Envelope(title, text) with
    {
        Tags = [.. tags.Select(tag => new PostTag { Tag = tag, TierLevel = ExtractionTierLevel.SmallModel })],
    };
}
