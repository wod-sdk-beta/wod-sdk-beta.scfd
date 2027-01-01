using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>The cutover operations over PostgreSQL: diff against a filter, explanation and adoption.</summary>
[Collection("Post delivery transactions")]
public sealed class SubscriptionOperationsTests
{
    private const string FilterKey = "test-fashion-v1";

    private static readonly string[] FashionTags = ["type:event", "domain:style-fashion/high-fashion", "domain:style-fashion", "topic:fashion-week"];
    private static readonly string[] SportsTags = ["type:event", "domain:sports", "topic:marathon"];

    private static readonly SubscriptionSelector Fashion = new() { SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "style-fashion" }] };
    private static readonly SubscriptionSelector Sports = new() { SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "sports" }] };

    /// <summary>Ocharo's selector in miniature: style-fashion, the apparel industry and clothing topics.</summary>
    private static SubscriptionSelector OcharoLike(Guid contentSourceId)
    {
        return new()
        {
            SubjectTypes = [SubjectType.Event],
            Domains =
            [
                new SelectorDomain { Key = "style-fashion", Except = ["style-fashion/beauty"] },
                new SelectorDomain { Key = "business-and-finance/industries/apparel-industry" },
            ],
            Topics = ["fashion-show", "textile"],
            ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { ContentSourceId = contentSourceId }] },
        };
    }

    [Fact]
    public async Task GetAllSubscriptions_ShouldReturnTheStoredRules_OfATagSubscription()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = Open(host);
        var id = await host.ScalarAsync<Guid>("""
            INSERT INTO scfd.subscriptions(id, tenant_id, type, mode_type, rules, created_at)
            VALUES (gen_random_uuid(), @tenant, 'tag', 'pull', '["music", "theatre"]', now()) RETURNING id
            """, ("tenant", host.TenantId));

        (await scope.Delivery.GetSubscriptionAsync(id)).ValueOrThrow().Rules.Should().Equal("music", "theatre");
        (await scope.Delivery.GetAllSubscriptionsAsync(host.TenantId)).ValueOrThrow().Should().ContainSingle().Which.Rules.Should().Equal("music", "theatre");
    }

    [Fact]
    public async Task Diff_ShouldCountBothSides_AndListEachDisagreement()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = Open(host);
        var second = await host.ContentSourceAsync("second.uz");
        var subscription = (await scope.Delivery.SubscribeAsync(Declaration(host, OcharoLike(host.ContentSourceId)))).ValueOrThrow();

        var week = await SaveAsync(host, scope, "week", "Tashkent Fashion Week", "A fashion week.", FashionTags);
        var build = await SaveAsync(host, scope, "build", "Build & Co", "Стройматериалы, аксессуары для дома: аксессуар к каждому заказу.",
            ["type:event", "domain:business-and-finance", "topic:building-materials"]);
        var beauty = await SaveAsync(host, scope, "beauty", "Beauty and fashion expo", "Cosmetics and skin care.",
            ["type:event", "domain:style-fashion", "domain:style-fashion/beauty", "topic:cosmetics", "topic:skin-care", "timeframe:upcoming"]);
        var runway = await SaveAsync(host, scope, "runway", "Beauty expo with a runway", "Cosmetics and a show.",
            ["type:event", "domain:style-fashion", "domain:style-fashion/beauty", "topic:cosmetics", "topic:fashion-show"]);
        var textile = await SaveAsync(host, scope, "textile", "Texworld", "A textile trade fair.",
            ["type:event", "domain:business-and-finance/industries/apparel-industry", "domain:business-and-finance/industries", "domain:business-and-finance", "topic:textile"]);
        var marathon = await SaveAsync(host, scope, "marathon", "City marathon", "A marathon.", SportsTags);
        var waiting = await SaveAsync(host, scope, "waiting", "Fashion news", "Not tagged yet.");
        await SaveAsync(host, scope, "outside", "Fashion fair elsewhere", "A fashion fair.", FashionTags, second, "second.uz");
        var failing = await SaveAsync(host, scope, "failing", "Fashion explode", "The filter throws on this one.", FashionTags);

        var diff = (await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = subscription.Id, FilterKey = FilterKey })).ValueOrThrow();

        diff.Subscription.Should().Be("ocharo-events");
        diff.SelectorVersion.Should().Be(1);
        diff.FilterKey.Should().Be(FilterKey);
        diff.SinceUtc.Should().Be(host.Clock.GetUtcNow().AddDays(-7));
        (diff.Posts, diff.OutOfScope, diff.Both, diff.FilterOnly, diff.SelectorOnly, diff.Neither, diff.Pending, diff.FilterUndecided)
            .Should().Be((9, 1, 1, 2, 2, 1, 1, 1));
        var expected = InPostOrder(build, beauty).Concat(InPostOrder(runway, textile)).ToArray();
        diff.Items.Select(item => item.PostId).Should().Equal(expected, "the filter-only posts come first, then the selector-only ones, each by post id");

        var caex = diff.Items.Single(item => item.PostId == build.Post.Id);
        caex.Filter.Should().Be("yes");
        caex.SelectorVerdictType.Should().Be(SelectorVerdictType.NoMatch);
        caex.Clauses.Should().Equal("no-subject");
        caex.Title.Should().Be("Build & Co");
        caex.ContentSource.Should().Be("mstar_uz_source");
        caex.SubjectType.Should().Be("event");
        caex.Domains.Should().Equal("business-and-finance");
        caex.Topics.Should().Equal("building-materials");
        caex.Timeframe.Should().BeNull();
        var held = diff.Items.Single(item => item.PostId == beauty.Post.Id);
        (held.Filter, held.SelectorVerdictType).Should().Be(("yes", SelectorVerdictType.NoMatch));
        held.Clauses.Should().Equal("except:style-fashion/beauty");
        held.Domains.Should().Equal("style-fashion/beauty");
        held.Topics.Should().Equal("cosmetics", "skin-care");
        held.Timeframe.Should().Be("upcoming");
        var passed = diff.Items.Single(item => item.PostId == runway.Post.Id);
        (passed.Filter, passed.SelectorVerdictType).Should().Be(("no", SelectorVerdictType.Match));
        passed.Clauses.Should().Equal("type:event", "topic:fashion-show");
        var trade = diff.Items.Single(item => item.PostId == textile.Post.Id);
        (trade.Filter, trade.SelectorVerdictType).Should().Be(("no", SelectorVerdictType.Match));
        trade.Clauses.Should().Equal("type:event", "domain:business-and-finance/industries/apparel-industry", "topic:textile");
        diff.Items.Select(item => item.PostId).Should().NotContain(new[] { week.Post.Id, marathon.Post.Id, waiting.Post.Id, failing.Post.Id });

        var counts = (await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = subscription.Id, FilterKey = FilterKey, ShouldIncludeItems = false })).ValueOrThrow();

        counts.Items.Should().BeEmpty();
        (counts.Posts, counts.FilterOnly, counts.SelectorOnly).Should().Be((9, 2, 2));

        var withPending = (await scope.Operations.DiffAsync(new SelectorDiffRequest
        {
            SubscriptionId = subscription.Id, FilterKey = FilterKey, ShouldIncludePending = true, Limit = 100,
        })).ValueOrThrow();

        withPending.Items.Should().HaveCount(5);
        var pending = withPending.Items[^1];
        pending.PostId.Should().Be(waiting.Post.Id);
        (pending.Filter, pending.SelectorVerdictType).Should().Be(("yes", SelectorVerdictType.Pending));
        pending.Clauses.Should().Equal("untagged");

        (await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = subscription.Id, FilterKey = FilterKey, Limit = 3 })).ValueOrThrow()
            .Items.Select(item => item.PostId).Should().Equal(expected.Take(3));

        host.Clock.Advance(TimeSpan.FromDays(8));
        (await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = subscription.Id, FilterKey = FilterKey })).ValueOrThrow().Posts
            .Should().Be(0, "the default window reaches back seven days");
        (await scope.Operations.DiffAsync(new SelectorDiffRequest
        {
            SubscriptionId = subscription.Id, FilterKey = FilterKey, SinceUtc = host.Clock.GetUtcNow().AddDays(-9),
        })).ValueOrThrow().Posts.Should().Be(9);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id", ("id", subscription.Id)))
            .Should().Be(4, "the diff wrote nothing: one post.new per post the selector passes");
    }

    [Fact]
    public async Task Diff_ShouldScrubTitles_AndKeepTheLimit()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = Open(host);
        var subscription = (await scope.Delivery.SubscribeAsync(Declaration(host, Sports))).ValueOrThrow();
        var contact = await SaveAsync(host, scope, "contact", "Fashion fair, write info@example.com or call +998 90 123 45 67 today", "A fair.", FashionTags);
        var longTitle = await SaveAsync(host, scope, "long", "Fashion " + new string('x', 300), "A fair.", FashionTags);
        var plain = await SaveAsync(host, scope, "plain", "Fashion", "A fair.", FashionTags);

        var diff = (await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = subscription.Id, FilterKey = FilterKey, Limit = 2 })).ValueOrThrow();

        diff.FilterOnly.Should().Be(3);
        diff.Items.Should().HaveCount(2, "the limit caps the list, never the counts");

        var all = (await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = subscription.Id, FilterKey = FilterKey })).ValueOrThrow();
        var byId = all.Items.ToDictionary(item => item.PostId);
        byId[contact.Post.Id].Title.Should().Be("Fashion fair, write … or call … today");
        byId[longTitle.Post.Id].Title.Should().HaveLength(140).And.StartWith("Fashion xxx");
        byId[plain.Post.Id].Title.Should().Be("Fashion");
        diff.Items.Select(item => item.PostId).Should().Equal(all.Items.Take(2).Select(item => item.PostId));
    }

    [Fact]
    public async Task Diff_ShouldRefuseAnUnregisteredFilter_AndWhatIsNotADiff()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = Open(host);
        var subscription = (await scope.Delivery.SubscribeAsync(Declaration(host, Fashion))).ValueOrThrow();
        var channel = (await scope.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId,
        })).ValueOrThrow();
        var now = host.Clock.GetUtcNow();

        ExpectFailure(await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = subscription.Id, FilterKey = "no-such-filter-v1" }), AppErrorType.Validation);
        ExpectFailure(await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = subscription.Id, FilterKey = " " }), AppErrorType.Validation);
        ExpectFailure(await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = subscription.Id, FilterKey = FilterKey, Limit = 0 }), AppErrorType.Validation);
        ExpectFailure(await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = subscription.Id, FilterKey = FilterKey, Limit = 1001 }), AppErrorType.Validation);
        ExpectFailure(await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = subscription.Id, FilterKey = FilterKey, SinceUtc = now.AddMinutes(1) }), AppErrorType.Validation);
        ExpectFailure(await scope.Operations.DiffAsync(new SelectorDiffRequest
        {
            SubscriptionId = subscription.Id, FilterKey = FilterKey, SinceUtc = now.AddDays(-SelectorRules.MaxWindowDays - 1),
        }), AppErrorType.Validation);
        ExpectFailure(await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = channel.Id, FilterKey = FilterKey }), AppErrorType.Validation);
        ExpectFailure(await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = Guid.NewGuid(), FilterKey = FilterKey }), AppErrorType.NotFound);

        (await scope.Operations.DiffAsync(new SelectorDiffRequest { SubscriptionId = subscription.Id, FilterKey = "tag:concert" })).ValueOrThrow()
            .FilterKey.Should().Be("tag:concert", "a tag filter key is a filter too");
    }

    [Fact]
    public async Task Explain_ShouldNameTheVerdictClausesContextAndHeldState()
    {
        await using var host = await PostHost.StartAsync(publisher: "afisha");
        await using var scope = Open(host);
        var publisherId = await host.Registry.Declarer().PublisherIdAsync("afisha");
        var selector = Fashion with
        {
            ContentSources = new SelectorContentSources
            {
                Include = [new SelectorContentSourceRef { ContentPublisherId = publisherId, Context = new Dictionary<string, string> { ["defaultKind"] = "exhibition" } }],
            },
        };
        var subscription = (await scope.Delivery.SubscribeAsync(Declaration(host, selector))).ValueOrThrow();
        var week = await SaveAsync(host, scope, "week", "Tashkent Fashion Week", "A fashion week.", FashionTags);

        var held = (await scope.Operations.ExplainAsync(subscription.Id, week.Post.Id)).ValueOrThrow();

        held.PostId.Should().Be(week.Post.Id);
        held.Revision.Should().Be(1);
        held.HeldStatus.Should().Be(PostHoldStatus.Held);
        held.VerdictType.Should().Be(SelectorVerdictType.Match);
        held.Clauses.Should().Equal("type:event", "domain:style-fashion");
        held.Context.Should().Equal(new Dictionary<string, string> { ["catalog"] = "ocharo-fashion", ["defaultKind"] = "exhibition" });
        held.SubjectType.Should().Be("event");
        held.Domains.Should().Equal("style-fashion/high-fashion");
        held.Topics.Should().Equal("fashion-week");

        await ReviseAsync(host, scope, "week", "Tashkent Fashion Week", "Now a marathon.", SportsTags);
        var unmatched = (await scope.Operations.ExplainAsync(subscription.Id, week.Post.Id)).ValueOrThrow();

        (unmatched.Revision, unmatched.HeldStatus, unmatched.VerdictType).Should().Be((2, PostHoldStatus.Unmatched, SelectorVerdictType.NoMatch));
        unmatched.Clauses.Should().Equal("no-subject");
        unmatched.Domains.Should().Equal("sports");

        (await scope.Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Suspended)).ValueOrThrow();
        var late = await SaveAsync(host, scope, "late", "Late Fashion Week", "A fashion week.", FashionTags);
        (await scope.Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Active)).ValueOrThrow();
        var none = (await scope.Operations.ExplainAsync(subscription.Id, late.Post.Id)).ValueOrThrow();

        (none.HeldStatus, none.VerdictType).Should().Be((PostHoldStatus.None, SelectorVerdictType.Match), "the log never saw the post, but its current revision passes");

        var untagged = await SaveAsync(host, scope, "untagged", "Fashion news", "Not tagged yet.");
        var pending = (await scope.Operations.ExplainAsync(subscription.Id, untagged.Post.Id)).ValueOrThrow();

        (pending.HeldStatus, pending.VerdictType).Should().Be((PostHoldStatus.None, SelectorVerdictType.Pending));
        pending.Clauses.Should().Equal("untagged");
        pending.SubjectType.Should().BeNull();
        pending.Domains.Should().BeEmpty();

        var channel = (await scope.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId,
        })).ValueOrThrow();
        ExpectFailure(await scope.Operations.ExplainAsync(subscription.Id, Guid.NewGuid()), AppErrorType.NotFound);
        ExpectFailure(await scope.Operations.ExplainAsync(Guid.NewGuid(), week.Post.Id), AppErrorType.NotFound);
        ExpectFailure(await scope.Operations.ExplainAsync(channel.Id, week.Post.Id), AppErrorType.Validation);
    }

    [Fact]
    public async Task Adopt_ShouldUnmatchRejectedPosts_AndSkipHeldOnes()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = Open(host);
        var seed = await SeedAdoptionAsync(host, scope);

        var adopted = (await scope.Operations.AdoptAsync(new SelectorAdoptRequest { IntoSubscriptionId = seed.Into.Id, FromSubscriptionIds = [seed.Old.Id] })).ValueOrThrow();

        (adopted.Considered, adopted.AlreadyHeld, adopted.Unmatched, adopted.New, adopted.Pending, adopted.IsDryRun).Should().Be((5, 1, 2, 1, 1, false));

        var page = await scope.Delivery.PullUntilAsync(seed.Into.Id, page => page.Data.Count >= 4, null, 100);

        page.Data.Select(item => item.PostId).Should().Equal(seed.D, seed.A, seed.B, seed.E);
        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostNew, DeliveryEventType.PostUnmatched, DeliveryEventType.PostUnmatched);
        page.Data.Select(item => item.Reason).Should().Equal("ingest", "backfill", "resync", "resync");
        page.Data.Should().OnlyContain(item => item.Match!.SelectorVersion == 1);
        page.Data.Select(item => item.Match!.VerdictType).Should().Equal(SelectorVerdictType.Match, SelectorVerdictType.Match, SelectorVerdictType.NoMatch, SelectorVerdictType.NoMatch);
        page.Data[1].Match!.Clauses.Should().Equal("type:event", "domain:style-fashion");
        page.Data[2].Match!.Clauses.Should().Equal("no-subject");
        page.Data[1].ItemId.Should().Be(Item(seed.A, 1, DeliveryEventType.PostNew, ":s1"));
        page.Data[2].ItemId.Should().Be(Item(seed.B, 1, DeliveryEventType.PostUnmatched, ":s1"));
        page.Data[3].ItemId.Should().Be(Item(seed.E, 2, DeliveryEventType.PostUnmatched, ":s1"));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id AND post_id=@post", ("id", seed.Into.Id), ("post", seed.C)))
            .Should().Be(0, "a post the selector cannot judge yet gets nothing");
    }

    [Fact]
    public async Task Adopt_ShouldLeaveAlonePostsAFromSubscriptionAlreadyDropped()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = Open(host);
        var seed = await SeedAdoptionAsync(host, scope);

        var adopted = (await scope.Operations.AdoptAsync(new SelectorAdoptRequest { IntoSubscriptionId = seed.Into.Id, FromSubscriptionIds = [seed.Filtered.Id] })).ValueOrThrow();

        (adopted.Considered, adopted.AlreadyHeld, adopted.Unmatched, adopted.New, adopted.Pending).Should().Be((3, 1, 0, 1, 1),
            "the filter never delivered the marathon and unmatched the revised expo, so only the fashion week, the news and the gala are considered");

        var page = await scope.Delivery.PullUntilAsync(seed.Into.Id, page => page.Data.Count >= 2, null, 100);

        page.Data.Select(item => item.PostId).Should().Equal(seed.D, seed.A);
    }

    [Fact]
    public async Task Adopt_ShouldWriteNothing_OnADryRun_OrASecondRun()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = Open(host);
        var seed = await SeedAdoptionAsync(host, scope);
        var request = new SelectorAdoptRequest { IntoSubscriptionId = seed.Into.Id, FromSubscriptionIds = [seed.Old.Id, seed.Filtered.Id] };

        var dry = (await scope.Operations.AdoptAsync(request with { IsDryRun = true })).ValueOrThrow();

        (dry.Considered, dry.AlreadyHeld, dry.Unmatched, dry.New, dry.Pending, dry.IsDryRun).Should().Be((5, 1, 2, 1, 1, true));
        (await EventCountAsync(host, seed.Into.Id)).Should().Be(1, "a dry run rolls back");

        var real = (await scope.Operations.AdoptAsync(request)).ValueOrThrow();

        (real.Considered, real.AlreadyHeld, real.Unmatched, real.New, real.Pending, real.IsDryRun).Should().Be((5, 1, 2, 1, 1, false));
        (await EventCountAsync(host, seed.Into.Id)).Should().Be(4);

        var again = (await scope.Operations.AdoptAsync(request)).ValueOrThrow();

        (again.Considered, again.AlreadyHeld, again.Unmatched, again.New, again.Pending).Should().Be((5, 4, 0, 0, 1));
        (await EventCountAsync(host, seed.Into.Id)).Should().Be(4, "a second run writes nothing");
    }

    [Fact]
    public async Task Adopt_ShouldSkipPostsThatAreNoLongerLive()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = Open(host);
        var seed = await SeedAdoptionAsync(host, scope);
        (await scope.Posts.ObserveLinkAsync(host.ContentSourceId,
            new LinkObservation { ExternalKey = "b", SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410 })).ValueOrThrow();

        (await host.ScalarAsync<string>("SELECT status FROM scfd.posts WHERE id=@id", ("id", seed.B))).Should().Be("gone", "the old subscription's post was deleted");

        var adopted = (await scope.Operations.AdoptAsync(new SelectorAdoptRequest { IntoSubscriptionId = seed.Into.Id, FromSubscriptionIds = [seed.Old.Id] })).ValueOrThrow();

        (adopted.Considered, adopted.AlreadyHeld, adopted.Unmatched, adopted.New, adopted.Pending).Should().Be((4, 1, 1, 1, 1),
            "the deleted marathon is not considered: the old subscription already told Events it is gone");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id AND post_id=@post", ("id", seed.Into.Id), ("post", seed.B)))
            .Should().Be(0, "the selector never learns a deleted post");

        var page = await scope.Delivery.PullUntilAsync(seed.Into.Id, page => page.Data.Count >= 3, null, 100);

        page.Data.Select(item => item.PostId).Should().Equal(seed.D, seed.A, seed.E);
        (await EventCountAsync(host, seed.Into.Id)).Should().Be(3);
    }

    [Fact]
    public async Task Adopt_ShouldNotReadPostByPost()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = Open(host);
        var seed = await SaveAsync(host, scope, "seed", "Fashion week", "A fashion week.", FashionTags);
        var old = (await scope.Delivery.SubscribeAsync(Declaration(host, Fashion) with { Name = "old-events" })).ValueOrThrow();
        await StoredPostCloner.CloneAsync(host, seed.Post.Id, 399, old.Id);
        var into = (await scope.Delivery.SubscribeAsync(Declaration(host, Fashion) with { BackfillModeType = BackfillModeType.None })).ValueOrThrow();

        using var trips = new RoundTripCounter();
        var adopted = (await Adopt(scope, into.Id, old.Id)).ValueOrThrow();

        (adopted.Considered, adopted.New).Should().Be((400, 400));
        trips.Count.Should().BeInRange(1, 40, "400 posts are read and written in chunks of {0}", DeliveryEventWriter.BackfillChunkSize);
    }

    [Fact]
    public async Task Adopt_ShouldConflict_WhenTheSelectorChangesWhileItJudges()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = Open(host);
        var seed = await SeedAdoptionAsync(host, scope);
        await using var writer = new NpgsqlConnection(host.ConnectionString);
        await writer.OpenAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        await writer.LockPostsAsync(transaction, CancellationToken.None);

        var adoption = Task.Run(() => Adopt(scope, seed.Into.Id, seed.Old.Id));
        await PostsLock.WaitForWaiterAsync(host);
        await using (var change = new NpgsqlCommand("UPDATE scfd.subscriptions SET selector_version=selector_version+1 WHERE id=@id", writer, transaction))
        {
            change.Parameters.AddWithValue("id", seed.Into.Id);
            await change.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();

        (await adoption).Should().BeOfType<Result<SelectorAdoptModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Conflict);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id AND reason='resync'", ("id", seed.Into.Id))).Should().Be(0);
    }

    [Fact]
    public async Task Adopt_ShouldTakeASuspectPost()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = Open(host);
        var seed = await SeedAdoptionAsync(host, scope);
        (await scope.Posts.ObserveLinkAsync(host.ContentSourceId,
            new LinkObservation { ExternalKey = "a", SignalType = LinkSignalType.StrongNegative, Reason = "direct_404", HttpStatus = 404 })).ValueOrThrow().Status.Should().Be(PostStatus.Suspect);

        (await Adopt(scope, seed.Into.Id, seed.Old.Id)).ValueOrThrow().New.Should().Be(1);

        var page = await scope.Delivery.PullUntilAsync(seed.Into.Id, page => page.Data.Count >= 4, null, 100);
        page.Data.Single(item => item.PostId == seed.A).Data!.Value.GetProperty("status").GetString().Should().Be("suspect");
    }

    [Fact]
    public async Task Adopt_ShouldRefuseWhatIsNotAnAdoption_AndWriteNothing()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = Open(host);
        var seed = await SeedAdoptionAsync(host, scope);
        var other = (await host.Registry.RegisterTenantAsync(new TenantRegistration { Slug = "other", Name = "Other" })).ValueOrThrow();
        var foreignSelector = (await scope.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = other.Id, Name = "foreign-events", Selector = Fashion,
        })).ValueOrThrow();
        var suspended = (await scope.Delivery.SubscribeAsync(Declaration(host, Sports) with { Name = "suspended-events", BackfillModeType = BackfillModeType.None })).ValueOrThrow();
        (await scope.Delivery.SetStateAsync(suspended.Id, SubscriptionStatus.Suspended)).ValueOrThrow();

        ExpectFailure(await Adopt(scope, seed.Old.Id, seed.Old.Id), AppErrorType.Validation);
        ExpectFailure(await Adopt(scope, seed.Into.Id, seed.Into.Id, seed.Old.Id), AppErrorType.Validation);
        ExpectFailure(await Adopt(scope, seed.Into.Id), AppErrorType.Validation);
        ExpectFailure(await Adopt(scope, seed.Old.Id, seed.Filtered.Id), AppErrorType.Validation);
        ExpectFailure(await Adopt(scope, suspended.Id, seed.Old.Id), AppErrorType.Conflict);
        ExpectFailure(await Adopt(scope, seed.Into.Id, foreignSelector.Id), AppErrorType.Validation);
        ExpectFailure(await Adopt(scope, seed.Into.Id, Guid.NewGuid()), AppErrorType.NotFound);
        ExpectFailure(await Adopt(scope, Guid.NewGuid(), seed.Old.Id), AppErrorType.NotFound);

        (await EventCountAsync(host, seed.Into.Id)).Should().Be(1);
    }

    /// <summary>Saves posts <c>A</c> to <c>E</c> for an adoption; the selector subscribes before <c>D</c>.</summary>
    private static async Task<Adoption> SeedAdoptionAsync(PostHost host, OperationsScope scope)
    {
        var old = (await scope.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId,
        })).ValueOrThrow();
        var filtered = (await scope.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId, FilterKey = FilterKey,
        })).ValueOrThrow();
        var a = await SaveAsync(host, scope, "a", "Fashion week", "A fashion week.", FashionTags);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var b = await SaveAsync(host, scope, "b", "A marathon", "A marathon.", SportsTags);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var c = await SaveAsync(host, scope, "c", "Fashion news", "Not tagged yet.");
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var e = await SaveAsync(host, scope, "e", "Fashion expo", "A fashion expo.", FashionTags);
        await ReviseAsync(host, scope, "e", "A marathon of the expo", "Now a marathon.", SportsTags);
        var into = (await scope.Delivery.SubscribeAsync(Declaration(host, Fashion) with { BackfillModeType = BackfillModeType.None })).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var d = await SaveAsync(host, scope, "d", "Fashion gala", "A fashion gala.", FashionTags);

        return new Adoption(old, filtered, into, a.Post.Id, b.Post.Id, c.Post.Id, d.Post.Id, e.Post.Id);
    }

    private sealed record Adoption(
        SubscriptionModel Old,
        SubscriptionModel Filtered,
        SubscriptionModel Into,
        Guid A,
        Guid B,
        Guid C,
        Guid D,
        Guid E);

    private static Task<Result<SelectorAdoptModel>> Adopt(
        OperationsScope scope,
        Guid into,
        params Guid[] from)
    {
        return scope.Operations.AdoptAsync(
            new SelectorAdoptRequest { IntoSubscriptionId = into, FromSubscriptionIds = from });
    }

    private static Task<long> EventCountAsync(PostHost host, Guid subscriptionId)
    {
        return host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id", ("id", subscriptionId));
    }

    private static SubscriptionDeclaration Declaration(PostHost host, SubscriptionSelector selector)
    {
        return new()
        {
            TenantId = host.TenantId, Name = "ocharo-events", Selector = selector,
            Context = new Dictionary<string, string> { ["catalog"] = "ocharo-fashion" },
        };
    }

    private static PostEnvelope Tagged(
        string title,
        string text,
        string[] tags)
    {
        return PostStoreTests.Envelope(title, text) with
        {
            Tags = [.. tags.Select(tag => new PostTag { Tag = tag, TierLevel = ExtractionTierLevel.SmallModel })],
        };
    }

    /// <summary>Saves a capture carrying <paramref name="tags"/> as its Layer 1 answer; none means untagged.</summary>
    private static async Task<CaptureSaveResult> SaveAsync(
        PostHost host,
        OperationsScope scope,
        string key,
        string title,
        string text,
        string[]? tags = null,
        Guid? contentSourceId = null,
        string domain = "mstar.uz")
    {
        return (await scope.Posts.SaveCaptureAsync(contentSourceId ?? host.ContentSourceId, null, PostStoreTests.Capture(host, key, text, domain),
            Tagged(title, text, tags ?? []))).ValueOrThrow();
    }

    private static async Task<CaptureSaveResult> ReviseAsync(
        PostHost host,
        OperationsScope scope,
        string key,
        string title,
        string text,
        string[] tags)
    {
        host.Clock.Advance(TimeSpan.FromHours(1));

        return await SaveAsync(host, scope, key, title, text, tags);
    }

    private static Guid[] InPostOrder(CaptureSaveResult first, CaptureSaveResult second)
    {
        return [.. new[] { first.Post.Id, second.Post.Id }.OrderBy(id => id.ToString("N"), StringComparer.Ordinal)];
    }

    private static string Item(
        Guid postId,
        int revision,
        DeliveryEventType type,
        string suffix = "")
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{postId:N}:{revision}:{JsonSerializer.SerializeToElement(type).GetString()}{suffix}"))).ToLowerInvariant();
    }

    private static void ExpectFailure<T>(Result<T> result, AppErrorType type) where T : notnull
    {
        result.Should().BeOfType<Result<T>.Failure>().Which.Error.Type.Should().Be(type);
    }

    /// <summary>Opens the module again over the host's database with the operations broker and test filter.</summary>
    private static OperationsScope Open(PostHost host)
    {
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(host.Clock).AddSingleton<IDeliveryPostFilter>(new FashionFilter());
        services.AddScfd().Configure(options => options.ConnectionString = host.ConnectionString);
        services.AddFakeFiles();
        services.AddScfdPosts().AddScfdDelivery().AddScfdSubscriptionOperations();
        var provider = services.BuildServiceProvider(validateScopes: true);
        return new OperationsScope(provider, provider.CreateAsyncScope());
    }

    private sealed class OperationsScope(ServiceProvider provider, AsyncServiceScope scope) : IAsyncDisposable
    {
        internal IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
        internal IDeliveryBroker Delivery => scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        internal ISubscriptionOperationsBroker Operations => scope.ServiceProvider.GetRequiredService<ISubscriptionOperationsBroker>();
        public async ValueTask DisposeAsync() { await scope.DisposeAsync(); await provider.DisposeAsync(); }
    }

    /// <summary>Stands in for Ocharo's relevance filter: passes fashion or accessory text, fails explode.</summary>
    private sealed class FashionFilter : IDeliveryPostFilter
    {
        public string Key => FilterKey;

        public bool IsMatch(PostEnvelope envelope)
        {
            if (envelope.Title?.Contains("explode", StringComparison.OrdinalIgnoreCase) is true)
                throw new InvalidOperationException("The filter failed.");

            return new[] { envelope.Title, envelope.Text }.Any(text => text is not null
                && (text.Contains("fashion", StringComparison.OrdinalIgnoreCase) || text.Contains("аксессуар", StringComparison.OrdinalIgnoreCase)));
        }
    }
}
