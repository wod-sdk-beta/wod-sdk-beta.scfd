using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>Checks which events a listing answer brings to a log that lags behind the post it is about.</summary>
[Collection("Post delivery transactions")]
public sealed class AnswerDeliveryTests
{
    private const string TypesSql = """
        SELECT COALESCE(string_agg(type || CASE WHEN payload->'base'->'extras' ? 'listingAi' THEN '+answer' ELSE '' END || '@' || revision, ',' ORDER BY id),'')
        FROM scfd.subscription_event WHERE subscription_id=@id
        """;

    [Fact]
    public async Task Answer_ShouldFollowAPlainPostNew_WhenASelectorFirstSeesThePostByIt()
    {
        await using var host = await PostHost.StartAsync();
        var post = await SaveAsync(host, "wanted");
        var subscription = await SelectAsync(host, BackfillModeType.None);

        await LateFinderDeliveryTests.AnswerAsync(host, post, "first");

        (await host.ScalarAsync<string>(TypesSql, ("id", subscription))).Should().Be("post.new@1,post.extracted+answer@1");
    }

    [Fact]
    public async Task Answer_ShouldFollowAPlainPostChanged_WhenTheLogStillSaysUnmatched()
    {
        await using var host = await PostHost.StartAsync();
        await SaveAsync(host, "wanted");
        var subscription = await SelectAsync(host, BackfillModeType.Live);
        await SaveAsync(host, "other");
        var post = await SaveWhileSuspendedAsync(host, subscription, "wanted");

        await LateFinderDeliveryTests.AnswerAsync(host, post, "first");

        (await host.ScalarAsync<string>(TypesSql, ("id", subscription))).Should().Be("post.new@1,post.unmatched@2,post.changed@3,post.extracted+answer@3");
    }

    [Fact]
    public async Task Answer_ShouldSendOnlyAPlainUnmatched_WhenTheHeldPostLeftTheSelector()
    {
        await using var host = await PostHost.StartAsync();
        await SaveAsync(host, "wanted");
        var subscription = await SelectAsync(host, BackfillModeType.Live);
        var post = await SaveWhileSuspendedAsync(host, subscription, "other");

        await LateFinderDeliveryTests.AnswerAsync(host, post, "first");

        (await host.ScalarAsync<string>(TypesSql, ("id", subscription))).Should().Be("post.new@1,post.unmatched@2");
    }

    [Fact]
    public async Task Answer_ShouldReachNoChannel_WhoseNewestContentEventIsUnmatched()
    {
        await using var host = await PostHost.StartAsync();
        await SaveAsync(host, "wanted");
        var subscription = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId, FilterKey = "tag:type:wanted", BackfillModeType = BackfillModeType.Live,
        })).ValueOrThrow().Id;
        await SaveAsync(host, "other");
        var post = await SaveWhileSuspendedAsync(host, subscription, "wanted");

        await LateFinderDeliveryTests.AnswerAsync(host, post, "first");

        (await host.ScalarAsync<string>(TypesSql, ("id", subscription))).Should().Be("post.new@1,post.unmatched@2", "the reader dropped the post and no event gave it back");
    }

    [Fact]
    public async Task Answer_ShouldSendItsPlainUnmatched_WhenTheLogAlreadyHeldOneAtThatRevision()
    {
        await using var host = await PostHost.StartAsync();

        async Task<Guid> DeclareAsync(string name)
        {
            return (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
            {
                ContentSourceId = host.ContentSourceId, Scope = new PipelineScope { Url = "https://mstar.uz/" + name },
            })).ValueOrThrow().Id;
        }

        var wanted = host.PipelineId;
        var excluded = await DeclareAsync("excluded");
        var other = await DeclareAsync("other");
        var first = PostStoreTests.Capture(host, "first", "first") with { OriginKey = "urn:ad:two" };
        var second = PostStoreTests.Capture(host, "second", "second") with { OriginKey = "urn:ad:two" };
        await LateFinderDeliveryTests.FindAsync(host, wanted, first);
        await LateFinderDeliveryTests.FindAsync(host, other, second);
        var subscription = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = "wanted", Selector = new SubscriptionSelector
            {
                ContentSources = new SelectorContentSources
                {
                    Include = [new SelectorContentSourceRef { PipelineId = wanted }], Exclude = [new SelectorContentSourceRef { PipelineId = excluded }],
                },
            },
        })).ValueOrThrow().Id;
        await LateFinderDeliveryTests.FindAsync(host, excluded, first with { ContentProjection = "changed", CapturedAtUtc = first.CapturedAtUtc.AddMinutes(1) });
        await LateFinderDeliveryTests.FindAsync(host, wanted, second);
        (await host.Delivery.SetStateAsync(subscription, SubscriptionStatus.Suspended)).ValueOrThrow();
        var post = await LateFinderDeliveryTests.FindAsync(host, excluded, second);
        (await host.Delivery.SetStateAsync(subscription, SubscriptionStatus.Active)).ValueOrThrow();

        await LateFinderDeliveryTests.AnswerAsync(host, post, "done");

        (await host.ScalarAsync<string>(TypesSql, ("id", subscription))).Should().Be("post.new@2,post.unmatched@3,post.changed@3,post.unmatched@3");
    }

    [Fact]
    public async Task RepeatedAnswer_ShouldSendItsPlainUnmatchedAgain_WhenThePostCameBackInBetween()
    {
        await using var host = await PostHost.StartAsync();

        async Task<Guid> DeclareAsync(string name)
        {
            return (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
            {
                ContentSourceId = host.ContentSourceId, Scope = new PipelineScope { Url = "https://mstar.uz/" + name },
            })).ValueOrThrow().Id;
        }

        var excluded = await DeclareAsync("excluded");
        var other = await DeclareAsync("other");
        var first = PostStoreTests.Capture(host, "first", "first") with { OriginKey = "urn:ad:two" };
        var second = PostStoreTests.Capture(host, "second", "second") with { OriginKey = "urn:ad:two" };
        await LateFinderDeliveryTests.FindAsync(host, host.PipelineId, first);
        var post = await LateFinderDeliveryTests.FindAsync(host, other, second);
        var subscription = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = "wanted", Selector = new SubscriptionSelector
            {
                ContentSources = new SelectorContentSources
                {
                    Include = [new SelectorContentSourceRef { PipelineId = host.PipelineId }], Exclude = [new SelectorContentSourceRef { PipelineId = excluded }],
                },
            },
        })).ValueOrThrow().Id;
        async Task ExcludeUnseenAsync(Capture capture)
        {
            (await host.Delivery.SetStateAsync(subscription, SubscriptionStatus.Suspended)).ValueOrThrow();
            await LateFinderDeliveryTests.FindAsync(host, excluded, capture);
            (await host.Delivery.SetStateAsync(subscription, SubscriptionStatus.Active)).ValueOrThrow();
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            await LateFinderDeliveryTests.AnswerAsync(host, post, "done");
        }

        await ExcludeUnseenAsync(first);
        await LateFinderDeliveryTests.FindAsync(host, host.PipelineId, second);
        await ExcludeUnseenAsync(second);

        (await host.ScalarAsync<string>(TypesSql, ("id", subscription))).Should().Be("post.new@2,post.unmatched@2,post.changed@2,post.unmatched@2");
    }

    /// <summary>Saves the next text of the one post while the subscription is suspended, so its log misses it.</summary>
    private static async Task<PostModel> SaveWhileSuspendedAsync(
        PostHost host,
        Guid subscription,
        string type)
    {
        (await host.Delivery.SetStateAsync(subscription, SubscriptionStatus.Suspended)).ValueOrThrow();
        var post = await SaveAsync(host, type);
        (await host.Delivery.SetStateAsync(subscription, SubscriptionStatus.Active)).ValueOrThrow();

        return post;
    }

    private static async Task<PostModel> SaveAsync(PostHost host, string kind)
    {
        host.Clock.Advance(TimeSpan.FromHours(1));
        string text = $"An advertisement of the {kind} kind, read at {host.Clock.GetUtcNow():HH}.";

        return (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, PostStoreTests.Capture(host, "ad", text),
            PostStoreTests.Envelope("An advertisement", text) with { Tags = [new() { Tag = $"type:{kind}", TierLevel = ExtractionTierLevel.SmallModel }, new() { Tag = $"topic:{kind}", TierLevel = ExtractionTierLevel.SmallModel }] })).ValueOrThrow().Post;
    }

    private static async Task<Guid> SelectAsync(PostHost host, BackfillModeType backfill)
    {
        return (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = "wanted", Selector = new SubscriptionSelector { Topics = ["wanted"] }, BackfillModeType = backfill,
        })).ValueOrThrow().Id;
    }
}
