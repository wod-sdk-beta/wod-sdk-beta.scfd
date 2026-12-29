using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>Selector subscriptions over PostgreSQL: backfill, verdicts, the change window and the payload.</summary>
[Collection("Post delivery transactions")]
public sealed class SelectorDeliveryTests
{
    private static readonly string[] FashionTags = ["type:event", "domain:style-fashion/high-fashion", "domain:style-fashion", "topic:fashion-week"];
    private static readonly string[] SportsTags = ["type:event", "domain:sports", "topic:marathon"];

    private static readonly SubscriptionSelector Fashion = new() { SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "style-fashion" }] };
    private static readonly SubscriptionSelector Sports = new() { SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "sports" }] };

    [Fact]
    public async Task Subscribe_ShouldBackfillTaggedMatches_AndSkipPendingPosts()
    {
        await using var host = await PostHost.StartAsync();
        var fashion = await SaveAsync(host, "fashion", "A fashion week.", FashionTags);
        await SaveAsync(host, "sports", "A marathon.", SportsTags);
        await SaveAsync(host, "untagged", "Not tagged yet.");

        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();

        subscription.Type.Should().Be(SubscriptionType.Selector);
        subscription.PipelineId.Should().BeNull();
        subscription.Name.Should().Be("ocharo-events");
        subscription.SelectorVersion.Should().Be(1);
        subscription.Selector.Should().BeEquivalentTo(Fashion);
        subscription.Status.Should().Be(SubscriptionStatus.Active);

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 1);
        var item = page.Data.Should().ContainSingle().Subject;
        item.Type.Should().Be(DeliveryEventType.PostNew);
        item.Reason.Should().Be("backfill");
        item.PostId.Should().Be(fashion.Post.Id);
        item.PipelineId.Should().BeNull();
        item.Context["catalog"].Should().Be("ocharo-fashion");
        item.Match.Should().NotBeNull();
        item.Match!.SelectorVersion.Should().Be(1);
        item.Match.VerdictType.Should().Be(SelectorVerdictType.Match);
        item.Match.Clauses.Should().Equal("type:event", "domain:style-fashion");
        item.ItemId.Should().Be(Item(fashion.Post.Id, 1, DeliveryEventType.PostNew));
        (await host.ScalarAsync<string>("""
            SELECT (counts->>'considered') || ',' || (counts->>'newMatches') || ',' || (counts->>'pending') FROM scfd.subscription_selectors
            WHERE subscription_id=@id AND version=1
            """, ("id", subscription.Id))).Should().Be("3,1,1");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_selectors WHERE subscription_id=@id", ("id", subscription.Id))).Should().Be(1);
        (await host.Delivery.GetSubscriptionAsync(subscription.Id)).ValueOrThrow().Selector.Should().BeEquivalentTo(Fashion);
        (await host.Delivery.ListSubscriptionsAsync(host.TenantId)).ValueOrThrow().Should().ContainSingle(item => item.Id == subscription.Id);
    }

    [Fact]
    public async Task Subscribe_ShouldBackfillEveryPostInOrder_WhenThePostsSpanMoreThanOneChunk()
    {
        await using var host = await PostHost.StartAsync();
        int count = DeliveryEventWriter.BackfillChunkSize * 2 + 1;
        for (int index = 0; index < count; index++)
            await SaveAsync(host, $"chunked-{index}", $"A fashion week, number {index}.", FashionTags);

        var selector = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();
        var channel = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = host.TenantId, PipelineId = host.PipelineId })).ValueOrThrow();

        var selectorPage = await host.PullUntilAsync(selector.Id, page => page.Data.Count >= count, limit: 500);
        var channelPage = await host.PullUntilAsync(channel.Id, page => page.Data.Count >= count, limit: 500);

        string selectorOrder = await host.ScalarAsync<string>("SELECT string_agg(id::text, ',' ORDER BY first_seen_at,id) FROM scfd.posts");
        string channelOrder = await host.ScalarAsync<string>("SELECT string_agg(id::text, ',' ORDER BY id) FROM scfd.posts");
        selectorPage.Data.Should().HaveCount(count).And.OnlyContain(item => item.Type == DeliveryEventType.PostNew && item.Reason == "backfill");
        channelPage.Data.Should().HaveCount(count).And.OnlyContain(item => item.Type == DeliveryEventType.PostNew && item.Reason == "backfill");
        string.Join(",", selectorPage.Data.Select(item => item.PostId)).Should().Be(selectorOrder);
        string.Join(",", channelPage.Data.Select(item => item.PostId)).Should().Be(channelOrder);
        (await host.ScalarAsync<string>("""
            SELECT (counts->>'considered') || ',' || (counts->>'newMatches') FROM scfd.subscription_selectors WHERE subscription_id=@id AND version=1
            """, ("id", selector.Id))).Should().Be($"{count},{count}");
    }

    [Fact]
    public async Task Subscribe_ShouldBackfillOnlyPostsFirstSeenSinceTheBound_WhenTheBackfillIsSince()
    {
        await using var host = await PostHost.StartAsync();
        await SaveAsync(host, "before", "A fashion week before the bound.", FashionTags);
        host.Clock.Advance(TimeSpan.FromDays(2));
        var bound = host.Clock.GetUtcNow();
        var after = await SaveAsync(host, "after", "A fashion week after the bound.", FashionTags);

        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion) with
        {
            BackfillModeType = BackfillModeType.Since, BackfillSinceUtc = bound,
        })).ValueOrThrow();

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 1);

        page.Data.Should().ContainSingle().Which.PostId.Should().Be(after.Post.Id);
        (await host.ScalarAsync<DateTime>("SELECT window_since FROM scfd.subscription_selectors WHERE subscription_id=@id", ("id", subscription.Id)))
            .Should().Be(bound.UtcDateTime);
    }

    [Fact]
    public async Task Subscribe_ShouldRefuseWhatASelectorSubscriptionCannotBe_AndWriteNothing()
    {
        await using var host = await PostHost.StartAsync();
        (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();
        var other = (await host.Registry.RegisterTenantAsync(new TenantRegistration { Slug = "other", Name = "Other" })).ValueOrThrow();

        await ExpectFailureAsync(host, Declaration(host, Fashion), AppErrorType.Conflict);
        await ExpectFailureAsync(host, Declaration(host, Fashion) with { Name = null }, AppErrorType.Validation);
        await ExpectFailureAsync(host, Declaration(host, Fashion) with { Name = "Not A Slug" }, AppErrorType.Validation);
        await ExpectFailureAsync(host, Declaration(host, Fashion) with { Name = "with-pipeline", PipelineId = host.PipelineId }, AppErrorType.Validation);
        await ExpectFailureAsync(host, Declaration(host, Fashion) with { Name = "with-filter", FilterKey = "tag:concert" }, AppErrorType.Validation);
        await ExpectFailureAsync(host, Declaration(host, Fashion) with { Name = "bad-since", BackfillModeType = BackfillModeType.Since }, AppErrorType.Validation);
        await ExpectFailureAsync(host, Declaration(host, Fashion with { SubjectTypes = [(SubjectType)99] }) with { Name = "bad-type" }, AppErrorType.Validation);
        await ExpectFailureAsync(host, Declaration(host, Fashion) with { Name = "foreign-tenant", TenantId = Guid.NewGuid() }, AppErrorType.NotFound);
        await ExpectFailureAsync(host, new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId, Name = "channel-with-a-name",
        }, AppErrorType.Validation);
        await ExpectFailureAsync(host, new SubscriptionDeclaration { TenantId = host.TenantId}, AppErrorType.Validation);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscriptions")).Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_selectors")).Should().Be(1);
    }

    [Fact]
    public async Task Write_ShouldSendPostNew_WhenTheTagsAnswerArrives()
    {
        await using var host = await TagsHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = "ocharo-events", Selector = Fashion,
        })).ValueOrThrow();

        var saved = await host.SaveAsync("fw", "Tashkent Fashion Week", "Moda haftaligi dekabrda bo'ladi.");

        (await host.Delivery.PullAsync(subscription.Id)).ValueOrThrow().Data.Should().BeEmpty("the post waits for its tags: pending sends nothing");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(domains: [new { node = "style-fashion/high-fashion", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        var page = await host.Delivery.PullUntilAsync(subscription.Id, page => page.Data.Count >= 1, null, 100);
        var item = page.Data.Should().ContainSingle().Subject;
        item.Type.Should().Be(DeliveryEventType.PostNew);
        item.PostId.Should().Be(saved.Post.Id);
        item.Revision.Should().Be(2);
        item.Reason.Should().Be("ingest");
        item.Match!.VerdictType.Should().Be(SelectorVerdictType.Match);
        item.Match.Clauses.Should().Equal("type:event", "domain:style-fashion");
        item.ItemId.Should().Be(Item(saved.Post.Id, 2, DeliveryEventType.PostNew));
    }

    [Fact]
    public async Task Write_ShouldUnmatchOnce_WhenANewRevisionLeavesTheSelector()
    {
        await using var host = await PostHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();
        var saved = await SaveAsync(host, "week", "A fashion week.", FashionTags);
        await ReviseAsync(host, "week", "Now a marathon.", SportsTags);
        await ReviseAsync(host, "week", "A longer marathon.", SportsTags);
        await ReviseAsync(host, "week", "A fashion week again.", FashionTags);

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 3);

        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostUnmatched, DeliveryEventType.PostChanged);
        page.Data.Select(item => item.Revision).Should().Equal(1, 2, 4);
        page.Data.Select(item => item.Match!.VerdictType).Should().Equal(SelectorVerdictType.Match, SelectorVerdictType.NoMatch, SelectorVerdictType.Match);
        page.Data[1].Match!.Clauses.Should().Equal("no-subject");
        page.Data.Should().OnlyContain(item => item.PostId == saved.Post.Id && item.Reason == "ingest" && item.Match!.SelectorVersion == 1);
        page.Data.Select(item => item.ItemId).Distinct().Should().HaveCount(3);
    }

    [Fact]
    public async Task Write_ShouldWithholdLifecycleEvents_OfAPostTheSelectorNeverHeld()
    {
        await using var host = await PostHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();
        var held = await SaveAsync(host, "held", "A fashion week.", FashionTags);
        await SaveAsync(host, "never", "A marathon.", SportsTags);

        foreach (var key in new[] { "held", "never" })
            (await host.Posts.ObserveLinkAsync(host.ContentSourceId,
                new LinkObservation { ExternalKey = key, SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410 })).ValueOrThrow();

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 2);

        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.LinkState);
        page.Data.Should().OnlyContain(item => item.PostId == held.Post.Id);
        page.Data[1].Match!.VerdictType.Should().Be(SelectorVerdictType.Match);
    }

    [Fact]
    public async Task Write_ShouldJudgeContentSourcesPerLink_AndLetExcludeWin()
    {
        await using var host = await PostHost.StartAsync(publisher: "publishers");
        var second = await host.ContentSourceAsync("second.uz", "publishers");
        var third = await host.ContentSourceAsync("third.uz");
        var publisherId = await host.Registry.Declarer().PublisherIdAsync("publishers");
        var selector = Fashion with
        {
            ContentSources = new SelectorContentSources
            {
                Include = [new SelectorContentSourceRef { ContentPublisherId = publisherId }],
                Exclude = [new SelectorContentSourceRef { ContentSourceId = second }],
            },
        };
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, selector))).ValueOrThrow();

        var included = await SaveAsync(host, "included", "A fashion week.", FashionTags);
        await SaveAsync(host, "excluded", "A fashion week in an excluded source.", FashionTags, second, "second.uz");
        await SaveAsync(host, "outside", "A fashion week outside the publisher.", FashionTags, third, "third.uz");

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 1);

        page.Data.Should().ContainSingle().Which.PostId.Should().Be(included.Post.Id);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id", ("id", subscription.Id))).Should().Be(1);
    }

    [Fact]
    public async Task SetSelector_ShouldBackfillAndResync_OnTheSameCursor()
    {
        await using var host = await PostHost.StartAsync();
        var leaving = await SaveAsync(host, "leaving", "A fashion week.", FashionTags);
        host.Clock.Advance(TimeSpan.FromMinutes(5));
        var joining = await SaveAsync(host, "joining", "A marathon.", SportsTags);
        host.Clock.Advance(TimeSpan.FromMinutes(5));
        await SaveAsync(host, "waiting", "Not tagged yet.");
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();
        var first = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 1);

        first.Data.Should().ContainSingle().Which.PostId.Should().Be(leaving.Post.Id);

        var change = (await host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports, UpdatedBy = "operator" })).ValueOrThrow();

        change.IsUpdated.Should().BeTrue();
        change.Subscription.SelectorVersion.Should().Be(2);
        change.Subscription.Selector.Should().BeEquivalentTo(Sports);
        change.WindowSinceUtc.Should().Be(host.Clock.GetUtcNow().AddDays(-SelectorRules.DefaultWindowDays));
        (change.Considered, change.NewMatches, change.Unmatched, change.Rematched, change.Pending).Should().Be((3, 1, 1, 0, 1));

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 2, first.Next);

        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostUnmatched, DeliveryEventType.PostNew);
        page.Data.Select(item => item.Reason).Should().Equal("resync", "backfill");
        page.Data.Select(item => item.PostId).Should().Equal(leaving.Post.Id, joining.Post.Id);
        page.Data.Should().OnlyContain(item => item.Match!.SelectorVersion == 2);
        page.Data[0].Match!.VerdictType.Should().Be(SelectorVerdictType.NoMatch);
        page.Data[0].Match!.Clauses.Should().Equal("no-subject");
        page.Data[1].Match!.Clauses.Should().Equal("type:event", "domain:sports");
        page.Data[0].ItemId.Should().Be(Item(leaving.Post.Id, 1, DeliveryEventType.PostUnmatched, ":s2"));
        page.Data[1].ItemId.Should().Be(Item(joining.Post.Id, 1, DeliveryEventType.PostNew, ":s2"));
        (await host.ScalarAsync<string>("""
            SELECT updated_by || '|' || (counts->>'considered') || ',' || (counts->>'newMatches') || ',' || (counts->>'unmatched') || ',' || (counts->>'rematched')
                || ',' || (counts->>'pending') FROM scfd.subscription_selectors WHERE subscription_id=@id AND version=2
            """, ("id", subscription.Id))).Should().Be("operator|3,1,1,0,1");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_selectors WHERE subscription_id=@id", ("id", subscription.Id))).Should().Be(2);
    }

    [Fact]
    public async Task SetSelector_ShouldRematchAtTheSameRevision_WithADistinctItemId()
    {
        await using var host = await PostHost.StartAsync();
        var saved = await SaveAsync(host, "week", "A fashion week.", FashionTags);
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();

        (await host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports })).ValueOrThrow();
        var back = (await host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Fashion })).ValueOrThrow();

        (back.Subscription.SelectorVersion, back.Rematched, back.NewMatches, back.Unmatched).Should().Be((3, 1, 0, 0));

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 3);

        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostUnmatched, DeliveryEventType.PostChanged);
        page.Data.Select(item => item.Revision).Should().Equal(1, 1, 1);
        page.Data.Select(item => item.Reason).Should().Equal("backfill", "resync", "resync");
        page.Data.Select(item => item.Match!.SelectorVersion).Should().Equal(1, 2, 3);
        page.Data.Select(item => item.ItemId).Should().Equal(Item(saved.Post.Id, 1, DeliveryEventType.PostNew),
            Item(saved.Post.Id, 1, DeliveryEventType.PostUnmatched, ":s2"), Item(saved.Post.Id, 1, DeliveryEventType.PostChanged, ":s3"));
    }

    [Fact]
    public async Task SetSelector_ShouldReachBackOnlyAsFarAsTheWindow_ForPostsTheLogNeverHeld()
    {
        await using var host = await PostHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();
        await SaveAsync(host, "old", "An old marathon.", SportsTags);
        host.Clock.Advance(TimeSpan.FromDays(10));
        var recent = await SaveAsync(host, "recent", "A recent marathon.", SportsTags);
        var window = host.Clock.GetUtcNow().AddDays(-1);

        var change = (await host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports, WindowSinceUtc = window })).ValueOrThrow();

        change.WindowSinceUtc.Should().Be(window);
        (change.Considered, change.NewMatches).Should().Be((1, 1));

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 1);

        page.Data.Should().ContainSingle().Which.PostId.Should().Be(recent.Post.Id);
    }

    [Fact]
    public async Task SetSelector_ShouldWriteNothing_WhenUnchanged()
    {
        await using var host = await PostHost.StartAsync();
        await SaveAsync(host, "week", "A fashion week.", FashionTags);
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();

        var same = (await host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate
        {
            Selector = new SubscriptionSelector { SubjectTypes = [SubjectType.Event, SubjectType.Event], Domains = [new SelectorDomain { Key = "STYLE-FASHION" }] },
        })).ValueOrThrow();

        same.IsUpdated.Should().BeFalse();
        same.WindowSinceUtc.Should().BeNull();
        (same.Considered, same.NewMatches, same.Unmatched, same.Rematched, same.Pending).Should().Be((0, 0, 0, 0, 0));
        same.Subscription.SelectorVersion.Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_selectors WHERE subscription_id=@id", ("id", subscription.Id))).Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id", ("id", subscription.Id))).Should().Be(1);
    }

    [Fact]
    public async Task SetSelector_ShouldNotReadPostByPost()
    {
        await using var host = await PostHost.StartAsync();
        var seed = await SaveAsync(host, "seed", "A fashion week.", FashionTags);
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();
        await StoredPostCloner.CloneAsync(host, seed.Post.Id, 399, subscription.Id);

        using var trips = new RoundTripCounter();
        var change = (await host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports })).ValueOrThrow();

        (change.Considered, change.Unmatched).Should().Be((400, 400));
        trips.Count.Should().BeInRange(1, 40, "400 posts are read and written in chunks of {0}", DeliveryEventWriter.BackfillChunkSize);
        (await host.ScalarAsync<long>("SELECT count(DISTINCT item_id) FROM scfd.subscription_event WHERE subscription_id=@id AND type='post.unmatched'", ("id", subscription.Id))).Should().Be(400);
    }

    [Fact]
    public async Task SetSelector_ShouldAccept_WhenHeldPostsExceedTheWindowLimit()
    {
        await using var host = await PostHost.StartAsync();
        var seed = await SaveAsync(host, "seed", "A fashion week.", FashionTags);
        var holder = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();
        var newcomer = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion) with { Name = "newcomer", BackfillModeType = BackfillModeType.None })).ValueOrThrow();
        await StoredPostCloner.CloneAsync(host, seed.Post.Id, SelectorRules.MaxWindowPosts, holder.Id);
        var update = new SelectorUpdate { Selector = Fashion with { Topics = ["fashion-week"] }, WindowSinceUtc = host.Clock.GetUtcNow().AddDays(-1) };

        var change = (await host.Delivery.SetSelectorAsync(holder.Id, update)).ValueOrThrow();

        (change.Considered, change.NewMatches, change.Unmatched).Should().Be((SelectorRules.MaxWindowPosts + 1, 0, 0));
        await ExpectUpdateFailureAsync(host, newcomer.Id, update, AppErrorType.Validation);
        (await host.Delivery.GetSubscriptionAsync(newcomer.Id)).ValueOrThrow().SelectorVersion.Should().Be(1, "the limit still holds for posts the log does not hold");
    }

    [Fact]
    public async Task SetSelector_ShouldJudgeBeforeItTakesThePostsLock()
    {
        await using var host = await PostHost.StartAsync();
        var seed = await SaveAsync(host, "seed", "A fashion week.", FashionTags);
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();
        await StoredPostCloner.CloneAsync(host, seed.Post.Id, 1_999, subscription.Id);
        await using var writer = new NpgsqlConnection(host.ConnectionString);
        await writer.OpenAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        await writer.LockPostsAsync(transaction, CancellationToken.None);

        using var trips = new RoundTripCounter();
        var change = Task.Run(() => host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Fashion with { Topics = ["fashion-week"] } }));
        await PostsLock.WaitForWaiterAsync(host);
        int before = trips.Count;
        await transaction.CommitAsync();

        (await change).ValueOrThrow().Considered.Should().Be(2_000);
        before.Should().BeGreaterThan(10, "the ten chunks are read while captures may still write");
        (trips.Count - before).Should().BeLessThan(10, "a post that did not change is not read again under the lock");
    }

    [Fact]
    public async Task SetSelector_ShouldJudgeAgain_WhenAPostChangesWhileItWaits()
    {
        await using var host = await PostHost.StartAsync();
        var kept = await SaveAsync(host, "kept", "A fashion week.", FashionTags);
        var leaving = await SaveAsync(host, "leaving", "Another fashion week.", FashionTags);
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();

        // The writer revises one post after the change judged it and before the change may write.
        await using var writer = new NpgsqlConnection(host.ConnectionString);
        await writer.OpenAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        await writer.LockPostsAsync(transaction, CancellationToken.None);
        var change = Task.Run(() => host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Fashion with { Topics = ["fashion-week"] } }));
        await PostsLock.WaitForWaiterAsync(host);
        await using (var revise = new NpgsqlCommand("""
            UPDATE scfd.posts SET revision=revision+1,base=jsonb_set(base,'{tags}',(SELECT base->'tags' FROM scfd.posts WHERE id=@kept)
                - 0 - 0 - 0 - 0 || jsonb_build_array(jsonb_build_object('tag','type:event','tierLevel','smallModel'),jsonb_build_object('tag','domain:sports','tierLevel','smallModel')))
            WHERE id=@leaving
            """, writer, transaction))
        {
            revise.Parameters.AddWithValue("kept", kept.Post.Id);
            revise.Parameters.AddWithValue("leaving", leaving.Post.Id);
            (await revise.ExecuteNonQueryAsync()).Should().Be(1);
        }
        await transaction.CommitAsync();

        var changed = (await change).ValueOrThrow();

        (changed.Considered, changed.Unmatched).Should().Be((2, 1));
        var item = (await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 3)).Data[^1];
        (item.PostId, item.Type, item.Revision).Should().Be((leaving.Post.Id, DeliveryEventType.PostUnmatched, 2));
        item.Match!.Clauses.Should().Equal("no-subject");
    }

    [Fact]
    public async Task SetSelector_ShouldJudgeAgain_WhenAPipelineFindsAPostWhileItWaits()
    {
        await using var host = await PostHost.StartAsync();
        var saved = await SaveAsync(host, "stored", "A stored post.");
        var second = (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = host.ContentSourceId, Scope = new PipelineScope { Url = "https://mstar.uz/second" },
        })).ValueOrThrow().Id;
        await host.ScalarAsync<long>("WITH lost AS (DELETE FROM scfd.post_link_pipelines WHERE pipeline_id=@id RETURNING 1) SELECT count(*) FROM lost", ("id", second));
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();
        await using var writer = new NpgsqlConnection(host.ConnectionString);
        await writer.OpenAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        await writer.LockPostsAsync(transaction, CancellationToken.None);

        var change = Task.Run(() => host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate
        {
            Selector = new SubscriptionSelector { ContentSources = new SelectorContentSources { Include = [new() { PipelineId = second }] } },
        }));
        await PostsLock.WaitForWaiterAsync(host);
        await PostgresLinkPipelineRepository.AddRangeAsync(writer, transaction, [new(saved.LinkId, second)], host.Clock.GetUtcNow(), CancellationToken.None);
        await transaction.CommitAsync();

        (await change).ValueOrThrow().NewMatches.Should().Be(1, "a find raises no revision, and still turns the verdict");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Subscribe_ShouldJudgeBeforeItTakesThePostsLock(bool isSelector)
    {
        await using var host = await PostHost.StartAsync();
        var seed = await SaveAsync(host, "seed", "A fashion week.", SportsTags);
        await StoredPostCloner.CloneAsync(host, seed.Post.Id, 1_999, null);
        await host.ScalarAsync<long>("""
            WITH found AS (INSERT INTO scfd.post_link_pipelines(link_id,pipeline_id,first_seen_at,is_imported)
                SELECT id,@pipeline,now(),true FROM scfd.post_links ON CONFLICT DO NOTHING RETURNING 1) SELECT count(*) FROM found
            """, ("pipeline", host.PipelineId));
        await using var writer = new NpgsqlConnection(host.ConnectionString);
        await writer.OpenAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        await writer.LockPostsAsync(transaction, CancellationToken.None);

        using var trips = new RoundTripCounter();
        var subscribing = Task.Run(() => host.Delivery.SubscribeAsync(isSelector ? Declaration(host, Fashion) : Channel(host, "tag:topic:fashion-week")));
        await PostsLock.WaitForWaiterAsync(host);
        int before = trips.Count;
        await transaction.CommitAsync();

        (await subscribing).ValueOrThrow().Status.Should().Be(SubscriptionStatus.Active);
        before.Should().BeGreaterThan(20, "the ten chunks are read while captures may still write");
        (trips.Count - before).Should().BeLessThan(20, "a post that did not change is not read again under the lock");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Subscribe_ShouldJudgeAgain_WhenPostsChangeWhileItWaits(bool isSelector)
    {
        await using var host = await PostHost.StartAsync();
        var kept = await SaveAsync(host, "kept", "A fashion week.", FashionTags);
        var leaving = await SaveAsync(host, "leaving", "Another fashion week.", FashionTags);
        var joining = await SaveAsync(host, "joining", "A marathon.", SportsTags);
        await using var writer = new NpgsqlConnection(host.ConnectionString);
        await writer.OpenAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        await writer.LockPostsAsync(transaction, CancellationToken.None);

        var subscribing = Task.Run(() => host.Delivery.SubscribeAsync(isSelector ? Declaration(host, Fashion) : Channel(host, "tag:topic:fashion-week")));
        await PostsLock.WaitForWaiterAsync(host);
        await using (var swap = new NpgsqlCommand("""
            UPDATE scfd.posts p SET revision=p.revision+1,base=jsonb_set(p.base,'{tags}',other.base->'tags') FROM scfd.posts other
            WHERE (p.id,other.id) IN ((@leaving,@joining),(@joining,@leaving))
            """, writer, transaction))
        {
            swap.Parameters.AddWithValue("leaving", leaving.Post.Id);
            swap.Parameters.AddWithValue("joining", joining.Post.Id);
            (await swap.ExecuteNonQueryAsync()).Should().Be(2);
        }
        await transaction.CommitAsync();

        var subscription = (await subscribing).ValueOrThrow();
        (await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 2)).Data.Select(item => (item.PostId, item.Revision))
            .Should().BeEquivalentTo([(kept.Post.Id, 1), (joining.Post.Id, 2)]);
    }

    [Fact]
    public async Task SaveCapture_ShouldReadTheFindersOnce_HoweverManySelectorsNameAPipeline()
    {
        await using var host = await PostHost.StartAsync();
        async Task<int> CountTripsAsync(string key)
        {
            using var trips = new RoundTripCounter();
            await SaveAsync(host, key, $"The text of {key}.");

            return trips.Count;
        }
        async Task SubscribeAsync(string name)
        {
            var other = await host.ContentSourceAsync($"{name}.uz");
            var pipeline = (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration { ContentSourceId = other })).ValueOrThrow().Id;
            (await host.Delivery.SubscribeAsync(Declaration(host, new SubscriptionSelector
            {
                ContentSources = new SelectorContentSources { Include = [new() { PipelineId = pipeline }] },
            }) with { Name = name })).ValueOrThrow();
        }
        await SubscribeAsync("first");
        await CountTripsAsync("warm");
        int one = await CountTripsAsync("one");

        foreach (string name in new[] { "second", "third", "fourth" }) await SubscribeAsync(name);

        (await CountTripsAsync("four")).Should().Be(one, "one read serves every selector");
    }

    // Other refusals run in SelectorDeliveryConformance; taxonomy existence is the module's alone, so it stays here.
    [Fact]
    public async Task SetSelector_ShouldRefuseUnknownTaxonomyKeys()
    {
        await using var host = await PostHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();

        await ExpectUpdateFailureAsync(host, subscription.Id, new SelectorUpdate { Selector = Sports with { Domains = [new SelectorDomain { Key = "no-such-domain" }] } }, AppErrorType.Validation);
        await ExpectUpdateFailureAsync(host, subscription.Id, new SelectorUpdate
        {
            Selector = Sports with { Domains = [new SelectorDomain { Key = "sports", Except = ["sports/no-such-sport"] }] },
        }, AppErrorType.Validation);
        await ExpectUpdateFailureAsync(host, subscription.Id, new SelectorUpdate { Selector = Sports with { ExcludeDomains = ["no-such-domain"] } }, AppErrorType.Validation);

        var stored = (await host.Delivery.GetSubscriptionAsync(subscription.Id)).ValueOrThrow();

        stored.SelectorVersion.Should().Be(1);
        stored.Selector.Should().BeEquivalentTo(Fashion);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_selectors WHERE subscription_id=@id", ("id", subscription.Id))).Should().Be(1);
    }

    [Fact]
    public async Task Subscribe_ShouldRefuseUnknownTaxonomyKeys_AndForeignRefs()
    {
        await using var host = await PostHost.StartAsync();

        await ExpectFailureAsync(host, Declaration(host, Fashion with { Domains = [new SelectorDomain { Key = "no-such-domain" }] }), AppErrorType.Validation);
        await ExpectFailureAsync(host, Declaration(host, Fashion with
        {
            Domains = [new SelectorDomain { Key = "style-fashion", Except = ["style-fashion/no-such-style"] }],
        }), AppErrorType.Validation);
        await ExpectFailureAsync(host, Declaration(host, Fashion with { ExcludeDomains = ["no-such-domain"] }), AppErrorType.Validation);
        await ExpectFailureAsync(host, Declaration(host, Fashion with
        {
            ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { ContentSourceId = Guid.NewGuid() }] },
        }), AppErrorType.Validation);
        // An active node passes in each of the three places a domain key can sit.
        (await host.Delivery.SubscribeAsync(Declaration(host, Fashion with
        {
            Domains = [new SelectorDomain { Key = "style-fashion", Except = ["style-fashion/beauty"] }], ExcludeDomains = ["sports"],
        }))).ValueOrThrow();

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscriptions")).Should().Be(1, "only the valid declaration was written");
    }

    [Fact]
    public async Task SetState_ShouldStopEvents_AndKeepArchivedForGood()
    {
        await using var host = await PostHost.StartAsync();
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();
        var first = await SaveAsync(host, "first", "A fashion week.", FashionTags);

        (await host.Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Suspended)).ValueOrThrow().Status.Should().Be(SubscriptionStatus.Suspended);

        await SaveAsync(host, "while-suspended", "A fashion week while suspended.", FashionTags);

        (await host.Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Suspended)).ValueOrThrow().Status.Should().Be(SubscriptionStatus.Suspended);
        (await host.Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Active)).ValueOrThrow().Status.Should().Be(SubscriptionStatus.Active);

        var resumed = await SaveAsync(host, "resumed", "A fashion week after resuming.", FashionTags);

        (await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 2)).Data.Select(item => item.PostId)
            .Should().Equal(first.Post.Id, resumed.Post.Id);

        (await host.Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Archived)).ValueOrThrow().Status.Should().Be(SubscriptionStatus.Archived);

        await SaveAsync(host, "after-archive", "A fashion week after archiving.", FashionTags);

        (await host.Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Archived)).ValueOrThrow().Status.Should().Be(SubscriptionStatus.Archived);
        (await host.Delivery.PullAsync(subscription.Id)).ValueOrThrow().Data.Should().HaveCount(2);
        (await host.Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Active)).Should().BeOfType<Result<SubscriptionModel>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.Conflict);
        (await host.Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Suspended)).Should().BeOfType<Result<SubscriptionModel>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.Conflict);
        (await host.Delivery.SetStateAsync(Guid.NewGuid(), SubscriptionStatus.Active)).Should().BeOfType<Result<SubscriptionModel>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.NotFound);
        (await host.Delivery.SetStateAsync(subscription.Id, (SubscriptionStatus)99)).Should().BeOfType<Result<SubscriptionModel>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.Validation);

        var again = (await host.Delivery.SubscribeAsync(Declaration(host, Sports))).ValueOrThrow();

        again.Name.Should().Be("ocharo-events", "an archived subscription frees its name");
    }

    [Fact]
    public async Task Pull_ShouldRenderMatchAndPayloadContext_ForSelectorEvents()
    {
        await using var host = await PostHost.StartAsync(publisher: "afisha");
        var publisherId = await host.Registry.Declarer().PublisherIdAsync("afisha");
        var selector = Fashion with
        {
            ContentSources = new SelectorContentSources
            {
                Include =
                [
                    new SelectorContentSourceRef { ContentPublisherId = publisherId, Context = new Dictionary<string, string> { ["defaultKind"] = "exhibition", ["region"] = "tashkent" } },
                    new SelectorContentSourceRef { ContentSourceId = host.ContentSourceId, Context = new Dictionary<string, string> { ["defaultKind"] = "trade-fair" } },
                    new SelectorContentSourceRef { PipelineId = host.PipelineId, Context = new Dictionary<string, string> { ["section"] = "main" } },
                ],
            },
        };
        var subscription = (await host.Delivery.SubscribeAsync(Declaration(host, selector) with { Schema = PostEnvelopeConstants.EventSchema })).ValueOrThrow();
        var channel = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId, Schema = PostEnvelopeConstants.EventSchema,
        })).ValueOrThrow();
        var saved = await SaveAsync(host, "week", "A fashion week.", FashionTags);

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 1);

        var item = page.Data.Should().ContainSingle().Subject;
        item.Match!.VerdictType.Should().Be(SelectorVerdictType.Match);
        item.Match.SelectorVersion.Should().Be(1);
        item.Context.Should().Equal(new Dictionary<string, string> { ["catalog"] = "ocharo-fashion" }, "the event's own context stays the subscription's");
        var context = item.Data!.Value.GetProperty("context");
        context.GetProperty("catalog").GetString().Should().Be("ocharo-fashion");
        context.GetProperty("defaultKind").GetString().Should().Be("trade-fair", "a source ref wins over its publisher's");
        context.GetProperty("region").GetString().Should().Be("tashkent");
        context.GetProperty("section").GetString().Should().Be("main");
        item.PostId.Should().Be(saved.Post.Id);

        var channelEvent = (await host.PullUntilAsync(channel.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Subject;

        channelEvent.Match.Should().BeNull();
        channelEvent.Data!.Value.TryGetProperty("context", out _).Should().BeFalse("a channel event renders as it always did");

        await ReviseAsync(host, "week", "A marathon.", SportsTags);
        var unmatched = (await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 1, page.Next)).Data.Should().ContainSingle().Subject;

        unmatched.Type.Should().Be(DeliveryEventType.PostUnmatched);
        unmatched.Match!.VerdictType.Should().Be(SelectorVerdictType.NoMatch);
        unmatched.Data!.Value.GetProperty("context").GetProperty("defaultKind").GetString().Should().Be("trade-fair");
    }

    [Fact]
    public async Task Hooks_ShouldRunAfterCommit_WithTheWindow()
    {
        await using var host = await PostHost.StartAsync();
        var failing = new RecordingHook(host.ConnectionString, fail: true);
        var recording = new RecordingHook(host.ConnectionString);
        await using var scope = Open(host, failing, recording);

        var created = (await scope.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();
        var bound = host.Clock.GetUtcNow().AddDays(-3);
        var since = (await scope.Delivery.SubscribeAsync(Declaration(host, Sports) with
        {
            Name = "since-sports", BackfillModeType = BackfillModeType.Since, BackfillSinceUtc = bound,
        })).ValueOrThrow();
        var window = host.Clock.GetUtcNow().AddDays(-7);
        (await scope.Delivery.SetSelectorAsync(created.Id, new SelectorUpdate { Selector = Sports, WindowSinceUtc = window })).ValueOrThrow();
        (await scope.Delivery.SetSelectorAsync(created.Id, new SelectorUpdate { Selector = Sports, WindowSinceUtc = window })).ValueOrThrow();

        (await scope.Delivery.SetSelectorAsync(created.Id, new SelectorUpdate { Selector = Fashion, WindowSinceUtc = host.Clock.GetUtcNow().AddDays(-400) }))
            .Should().BeOfType<Result<SelectorUpdateModel>.Failure>();

        failing.Calls.Select(call => call.SubscriptionId).Should().Equal(created.Id, since.Id, created.Id);
        recording.Calls.Should().Equal(
            new HookCall(created.Id, null, 1),
            new HookCall(since.Id, bound, 1),
            new HookCall(created.Id, window, 2));
    }

    private static SubscriptionDeclaration Declaration(PostHost host, SubscriptionSelector selector) => new()
    {
        TenantId = host.TenantId, Name = "ocharo-events", Selector = selector,
        Context = new Dictionary<string, string> { ["catalog"] = "ocharo-fashion" },
    };

    private static SubscriptionDeclaration Channel(PostHost host, string filter) =>
        new() { TenantId = host.TenantId, PipelineId = host.PipelineId, FilterKey = filter };

    private static PostEnvelope Tagged(string title, string text, string[] tags) => PostStoreTests.Envelope(title, text) with
    {
        Tags = [.. tags.Select(tag => new PostTag { Tag = tag, TierLevel = ExtractionTierLevel.SmallModel })],
    };

    /// <summary>Saves a capture carrying <paramref name="tags"/> as its Layer 1 answer; none means untagged.</summary>
    private static async Task<CaptureSaveResult> SaveAsync(PostHost host, string key, string text, string[]? tags = null, Guid? contentSourceId = null, string domain = "mstar.uz") =>
        (await host.Posts.SaveCaptureAsync(contentSourceId ?? host.ContentSourceId, null, PostStoreTests.Capture(host, key, text, domain),
            Tagged($"Title of {key}", text, tags ?? []))).ValueOrThrow();

    /// <summary>Saves a later, different capture of the same link, which raises the post's revision.</summary>
    private static async Task<CaptureSaveResult> ReviseAsync(PostHost host, string key, string text, string[] tags)
    {
        host.Clock.Advance(TimeSpan.FromHours(1));

        return await SaveAsync(host, key, text, tags);
    }

    private static string Item(Guid postId, int revision, DeliveryEventType type, string suffix = "") =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{postId:N}:{revision}:{JsonSerializer.SerializeToElement(type).GetString()}{suffix}"))).ToLowerInvariant();

    private static async Task ExpectFailureAsync(PostHost host, SubscriptionDeclaration declaration, AppErrorType type) =>
        (await host.Delivery.SubscribeAsync(declaration)).Should().BeOfType<Result<SubscriptionModel>.Failure>().Which.Error.Type.Should().Be(type);

    private static async Task ExpectUpdateFailureAsync(PostHost host, Guid subscriptionId, SelectorUpdate update, AppErrorType type) =>
        (await host.Delivery.SetSelectorAsync(subscriptionId, update)).Should().BeOfType<Result<SelectorUpdateModel>.Failure>().Which.Error.Type.Should().Be(type);

    private static HookScope Open(PostHost host, params ISelectorUpdateHook[] hooks)
    {
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(host.Clock);
        foreach (var hook in hooks)
            services.AddSingleton(hook);
        services.AddScfd().Configure(options => options.ConnectionString = host.ConnectionString);
        services.AddFakeFiles();
        services.AddScfdPosts().AddScfdDelivery();
        var provider = services.BuildServiceProvider(validateScopes: true);
        return new HookScope(provider, provider.CreateAsyncScope());
    }

    private sealed class HookScope(ServiceProvider provider, AsyncServiceScope scope) : IAsyncDisposable
    {
        internal IDeliveryBroker Delivery => scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        public async ValueTask DisposeAsync() { await scope.DisposeAsync(); await provider.DisposeAsync(); }
    }

    /// <summary>One call a hook saw: the subscription, the window, and the selector version the store held.</summary>
    private sealed record HookCall(Guid SubscriptionId, DateTimeOffset? Window, int? StoredVersion);

    /// <summary>Records each call with the selector version a separate connection reads: committed first.</summary>
    private sealed class RecordingHook(string connectionString, bool fail = false) : ISelectorUpdateHook
    {
        internal List<HookCall> Calls { get; } = [];

        public Task<SelectorUpdateWrite> OnPreparingAsync(NpgsqlConnection connection, Guid? subscriptionId, SubscriptionSelector selector, DateTimeOffset? windowSinceUtc,
            CancellationToken cancellationToken) => Task.FromResult<SelectorUpdateWrite>((_, _) => Task.CompletedTask);

        public async Task OnUpdatedAsync(Guid subscriptionId, DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken)
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("SELECT selector_version FROM scfd.subscriptions WHERE id=@id", connection);
            command.Parameters.AddWithValue("id", subscriptionId);
            var version = await command.ExecuteScalarAsync(cancellationToken);
            Calls.Add(new HookCall(subscriptionId, windowSinceUtc, version as int?));

            if (fail) throw new InvalidOperationException("The hook failed.");
        }
    }
}
