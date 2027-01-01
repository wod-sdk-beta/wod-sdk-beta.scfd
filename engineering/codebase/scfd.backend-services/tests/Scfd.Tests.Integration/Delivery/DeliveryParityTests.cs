using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>A channel on a source's pipeline and a selector over that source follow one history alike.</summary>
[Collection("Post delivery transactions")]
public sealed class DeliveryParityTests
{
    [Fact]
    public async Task ChannelSelectorAndBackfill_ShouldDeliverTheSameEvents_WhenTheyFollowOneSource()
    {
        await using var host = await PostHost.StartAsync();
        var unrelated = await host.ContentSourceAsync("other.example");
        var a = await SaveAsync(host, "a", "First fair.");
        var b = await SaveAsync(host, "b", "Second fair.");
        await SaveAsync(host, "u", "Another source's fair.", unrelated, "other.example");
        var channel = await SubscribeChannelAsync(host, BackfillModeType.Live);
        var selector = await SubscribeSelectorAsync(host, "followed", BackfillModeType.Live);
        host.Clock.Advance(TimeSpan.FromHours(1));
        var mark = host.Clock.GetUtcNow();

        host.Clock.Advance(TimeSpan.FromHours(1));
        var c = await SaveAsync(host, "c", "Third fair.");
        await SaveAsync(host, "a", "First fair, moved to May.");
        await SaveAsync(host, "b", "Second fair.");
        await SaveAsync(host, "v", "Another source's new fair.", unrelated, "other.example");
        await SaveAsync(host, "u", "Another source's fair, moved.", unrelated, "other.example");
        (await host.Posts.ObserveLinkAsync(host.ContentSourceId,
            new LinkObservation { ExternalKey = "b", SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410 })).ValueOrThrow();

        var followed = await ReadAsync(host, channel);
        var selected = await ReadAsync(host, selector);
        var late = await ReadAsync(host, await SubscribeChannelAsync(host, BackfillModeType.Live));
        var lateSelected = await ReadAsync(host, await SubscribeSelectorAsync(host, "late", BackfillModeType.Live));
        var since = await ReadAsync(host, await SubscribeChannelAsync(host, BackfillModeType.Since, mark));
        var sinceSelected = await ReadAsync(host, await SubscribeSelectorAsync(host, "since", BackfillModeType.Since, mark));

        followed.Should().BeEquivalentTo([
            (a, 1, DeliveryEventType.PostNew), (b, 1, DeliveryEventType.PostNew), (c, 1, DeliveryEventType.PostNew),
            (a, 2, DeliveryEventType.PostChanged), (b, 2, DeliveryEventType.LinkState),
        ]);
        selected.Should().BeEquivalentTo(followed);
        late.Should().BeEquivalentTo([(a, 2, DeliveryEventType.PostNew), (c, 1, DeliveryEventType.PostNew)], "a gone post is announced to nobody new");
        lateSelected.Should().BeEquivalentTo(late);
        since.Should().BeEquivalentTo([(c, 1, DeliveryEventType.PostNew)]);
        sinceSelected.Should().BeEquivalentTo(since);
    }

    private static async Task<Guid> SaveAsync(
        PostHost host,
        string key,
        string text,
        Guid? contentSourceId = null,
        string domain = "mstar.uz")
    {
        var envelope = PostStoreTests.Envelope($"Fair {key}", text) with
        {
            Tags = [new PostTag { Tag = "type:event", TierLevel = ExtractionTierLevel.SmallModel }],
        };
        var capture = PostStoreTests.Capture(host, key, text, domain);

        return (await host.Posts.SaveCaptureAsync(contentSourceId ?? host.ContentSourceId, null, capture, envelope)).ValueOrThrow().Post.Id;
    }

    private static async Task<Guid> SubscribeChannelAsync(
        PostHost host,
        BackfillModeType backfill,
        DateTimeOffset? since = null)
    {
        return (await host.Delivery.SubscribeAsync(new()
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId, BackfillModeType = backfill, BackfillSinceUtc = since,
            Context = new Dictionary<string, string> { ["reader"] = Guid.NewGuid().ToString("N") },
        })).ValueOrThrow().Id;
    }

    private static async Task<Guid> SubscribeSelectorAsync(
        PostHost host,
        string name,
        BackfillModeType backfill,
        DateTimeOffset? since = null)
    {
        return (await host.Delivery.SubscribeAsync(new()
        {
            TenantId = host.TenantId, Name = name, BackfillModeType = backfill, BackfillSinceUtc = since,
            Selector = new()
            {
                SubjectTypes = [SubjectType.Event],
                ContentSources = new() { Include = [new SelectorContentSourceRef { ContentSourceId = host.ContentSourceId }] },
            },
        })).ValueOrThrow().Id;
    }

    private static async Task<(Guid, int, DeliveryEventType)[]> ReadAsync(PostHost host, Guid subscriptionId)
    {
        int stored = (int)await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id", ("id", subscriptionId));
        var page = await host.PullUntilAsync(subscriptionId, page => page.Data.Count == stored);

        return [.. page.Data.Select(item => (item.PostId!.Value, item.Revision!.Value, item.Type))];
    }
}
