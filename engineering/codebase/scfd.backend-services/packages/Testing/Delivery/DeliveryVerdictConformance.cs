using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Xunit;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;

/// <summary>Specifies who found a post, and which writes judge it again, for every delivery implementation.</summary>
public abstract class DeliveryVerdictConformance
{
    private const string Fashion = "domain:style-fashion";
    private const string Sports = "domain:sports";

    /// <summary>Gets the registry that creates each case's isolated tenant and source.</summary>
    protected abstract IRegistrationBroker Registry { get; }
    /// <summary>Gets the declarations the suite seeds its sources through: no contract call registers one.</summary>
    protected abstract IContentSourceDeclarer Declarer { get; }
    /// <summary>Gets the post implementation under test.</summary>
    protected abstract IPostBroker Posts { get; }
    /// <summary>Gets the delivery implementation under test; it holds the suites' tag-quiet filter.</summary>
    protected abstract IDeliveryBroker Delivery { get; }
    /// <summary>Gets the implementation's clock.</summary>
    protected abstract IUtcClock Clock { get; }
    /// <summary>Stores a finished run of a pipeline, as a worker leaves it, and returns its id.</summary>
    /// <param name="contentSourceId">The pipeline's source.</param>
    /// <param name="pipelineId">The pipeline.</param>
    /// <param name="type">What the run did.</param>
    protected abstract Task<Guid> AddRunAsync(
        Guid contentSourceId,
        Guid pipelineId,
        WorkType type);

    /// <summary>Gets delivery as the tenant itself calls it; a form without callers answers its one broker.</summary>
    /// <param name="tenantId">The tenant that reads its subscriptions.</param>
    protected virtual Task<IDeliveryBroker> SubscriberAsync(Guid tenantId)
    {
        return Task.FromResult(Delivery);
    }

    /// <summary>A selector's pipeline ref takes what that pipeline found, wherever the addresses lie.</summary>
    [Fact]
    public async Task PipelineRef_ShouldTakeOnlyThePosts_ThatItsPipelineFound()
    {
        var context = await ContextAsync();
        var live = await SelectAsync(context, FoundBy(context.Second), "live");
        await FindAsync(context, context.First, Capture("second/of-the-first"));
        var found = await FindAsync(context, context.Second, Capture("outside"));

        var late = await SelectAsync(context, FoundBy(context.Second), "late");

        foreach (var subscription in new[] { live, late })
            (await PollAsync(subscription, page => page.Data.Count >= 1)).Select(item => (item.PostId, item.Type)).Should().Equal((found.Post.Id, DeliveryEventType.PostNew));
    }

    /// <summary>A post takes the context of the pipeline that found it; of two finders the later ref's wins.</summary>
    [Fact]
    public async Task PipelineRefs_ShouldGiveThePost_TheContextOfItsFinder()
    {
        var context = await ContextAsync();

        static SelectorContentSourceRef Labeled(Guid pipeline, string label)
        {
            return new() { PipelineId = pipeline, Context = new Dictionary<string, string> { ["found"] = label } };
        }

        var subscription = await SelectAsync(context, new SubscriptionSelector
        {
            ContentSources = new SelectorContentSources { Include = [Labeled(context.First, "first"), Labeled(context.Second, "second")] },
        });
        var capture = Capture("shared");
        var shared = await FindAsync(context, context.First, capture);
        var other = await FindAsync(context, context.Second, Capture("other"));
        await FindAsync(context, context.Second, Later(capture, minutes: 1));

        (await PollAsync(subscription, page => page.Data.Count >= 3))
            .Select(item => (item.PostId, item.Type, item.Data!.Value.GetProperty("context").GetProperty("found").GetString()))
            .Should().Equal((shared.Post.Id, DeliveryEventType.PostNew, "first"), (other.Post.Id, DeliveryEventType.PostNew, "second"),
                (shared.Post.Id, DeliveryEventType.PostChanged, "second"));
    }

    /// <summary>An imported post reaches a selector through every pipeline of its source.</summary>
    [Fact]
    public async Task PipelineRef_ShouldTakeAnImportedPost_OfItsSource()
    {
        var context = await ContextAsync();
        var subscription = await SelectAsync(context, FoundBy(context.Second));

        var imported = await ImportAsync(context, Capture("imported"));

        (await PollAsync(subscription, page => page.Data.Count >= 1)).Select(item => (item.PostId, item.Type)).Should().Equal((imported.Post.Id, DeliveryEventType.PostNew));
    }

    /// <summary>A selector receives a stored post once a pipeline it names finds it, though nothing changed.</summary>
    [Fact]
    public async Task PipelineRef_ShouldReceiveAStoredPostOnce_WhenItsPipelineFindsItUnchanged()
    {
        var context = await ContextAsync();
        var subscription = await SelectAsync(context, FoundBy(context.Second));
        var capture = Capture("stored");
        var saved = await FindAsync(context, context.First, capture);

        foreach (int minutes in new[] { 1, 2 })
            (await FindAsync(context, context.Second, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(minutes) })).IsUpdated.Should().BeFalse();
        var mark = await FindAsync(context, context.Second, Capture("mark"));

        (await PollAsync(subscription, page => page.Data.Count >= 2)).Select(item => (item.PostId, item.Type, item.Revision))
            .Should().Equal((saved.Post.Id, DeliveryEventType.PostNew, 1), (mark.Post.Id, DeliveryEventType.PostNew, 1));
    }

    /// <summary>A find turns a held post's verdict once, at its revision and with an item id of its own.</summary>
    [Fact]
    public async Task PipelineRefs_ShouldTurnTheVerdictOnce_WhenAPipelineFindsAHeldPost()
    {
        var context = await ContextAsync();
        var capture = Capture("held");
        var saved = await FindAsync(context, context.First, capture);
        var first = FoundBy(context.First);
        var losing = await SelectAsync(context, first with { ContentSources = first.ContentSources with { Exclude = [new SelectorContentSourceRef { PipelineId = context.Second }] } }, "losing");
        var regaining = await SelectAsync(context, first, "regaining");
        (await Delivery.SetSelectorAsync(regaining, new SelectorUpdate { Selector = FoundBy(context.Second) })).ValueOrThrow().Unmatched.Should().Be(1);

        foreach (int minutes in new[] { 1, 2 })
            await FindAsync(context, context.Second, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(minutes) });
        await RemoveAsync(context, "held", PostStatus.Gone);

        string suffix = $":f{saved.LinkId:N}:{context.Second:N}";
        (await PollAsync(losing, page => page.Data.Count >= 3)).Select(item => item.ItemId)
            .Should().Equal(Item(saved.Post.Id, 1, "post.new"), Item(saved.Post.Id, 1, "post.unmatched" + suffix), Item(saved.Post.Id, 2, "link.state"));
        (await PollAsync(regaining, page => page.Data.Count >= 4)).Select(item => item.ItemId)
            .Should().Equal(Item(saved.Post.Id, 1, "post.new"), Item(saved.Post.Id, 1, "post.unmatched:s2"), Item(saved.Post.Id, 1, "post.changed" + suffix),
                Item(saved.Post.Id, 2, "link.state"));
    }

    /// <summary>A refresh run that saves a link under a new key found it: its own pipeline receives the post.</summary>
    [Fact]
    public async Task RefreshRun_ShouldBeAFinder_OfTheLinkItsCaptureBrought()
    {
        var context = await ContextAsync();
        var first = await FollowAsync(context, context.First);
        var second = await FollowAsync(context, context.Second);
        var run = await AddRunAsync(context.ContentSource, context.Second, WorkType.Refresh);

        var brought = (await Posts.SaveCaptureAsync(context.ContentSource, run, Capture("second/another-key"), Envelope("Another key", Fashion))).ValueOrThrow();
        var mark = await FindAsync(context, context.First, Capture("mark"));

        (await PollAsync(second, page => page.Data.Count >= 1)).Select(item => (item.PostId, item.Type)).Should().Equal((brought.Post.Id, DeliveryEventType.PostNew));
        (await PollAsync(first, page => page.Data.Count >= 1)).Select(item => item.PostId).Should().Equal(mark.Post.Id);
    }

    /// <summary>A pipeline that owns a post's imported link takes away that link, never one another run found.</summary>
    [Fact]
    public async Task PipelineRef_ShouldExcludeOnlyTheLinks_ThatItsPipelineOwns()
    {
        var context = await ContextAsync();
        string origin = "urn:ad:" + Guid.NewGuid().ToString("N");
        await FindAsync(context, context.First, Capture("found") with { OriginKey = origin });
        var saved = await ImportAsync(context, Capture("imported") with { OriginKey = origin }, Fashion);
        saved.Post.Links.Should().HaveCount(2);
        var late = (await Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = context.ContentSource, Name = "late", Scope = new PipelineScope { Url = Address("late") },
        })).ValueOrThrow().Id;
        var found = FoundBy(context.First);

        var subscription = await SelectAsync(context,
            found with { ContentSources = found.ContentSources with { Exclude = [new SelectorContentSourceRef { PipelineId = late }] } });

        (await PollAsync(subscription, page => page.Data.Count >= 1)).Select(item => (item.PostId, item.Type)).Should().Equal((saved.Post.Id, DeliveryEventType.PostNew));
    }

    /// <summary>A selector that only excludes a pipeline learns of no stored post through its finds.</summary>
    [Fact]
    public async Task PipelineRef_ShouldBringNoStoredPost_WhenTheSelectorOnlyExcludesItsPipeline()
    {
        var context = await ContextAsync();
        string origin = "urn:ad:" + Guid.NewGuid().ToString("N");
        var capture = Capture("excluded") with { OriginKey = origin };
        await FindAsync(context, context.First, Capture("kept") with { OriginKey = origin });
        (await FindAsync(context, context.First, capture)).Post.Links.Should().HaveCount(2);
        var subscription = (await Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = context.Tenant, Name = "excluding", BackfillModeType = BackfillModeType.None,
            Selector = new SubscriptionSelector { ContentSources = new SelectorContentSources { Exclude = [new SelectorContentSourceRef { PipelineId = context.Second }] } },
        })).ValueOrThrow().Id;

        (await FindAsync(context, context.Second, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(1) })).IsUpdated.Should().BeFalse();
        var mark = await FindAsync(context, context.First, Capture("mark"));

        (await PollAsync(subscription, page => page.Data.Any(item => item.PostId == mark.Post.Id))).Select(item => (item.PostId, item.Type))
            .Should().Equal((mark.Post.Id, DeliveryEventType.PostNew));
    }

    /// <summary>A link a refresh run brought was found, so a later import of it gives it to no other pipeline.</summary>
    [Fact]
    public async Task Import_ShouldGiveNoOtherPipeline_ALinkThatARefreshRunBrought()
    {
        var context = await ContextAsync();
        var first = await FollowAsync(context, context.First);
        var capture = Capture("second/brought");
        var run = await AddRunAsync(context.ContentSource, context.Second, WorkType.Refresh);
        (await Posts.SaveCaptureAsync(context.ContentSource, run, capture, Envelope(capture.ContentProjection, Fashion))).ValueOrThrow();

        await ImportAsync(context, capture, Fashion);
        var mark = await FindAsync(context, context.First, Capture("mark"));

        (await PollAsync(first, page => page.Data.Count >= 1)).Select(item => item.PostId).Should().Equal(mark.Post.Id);
    }

    /// <summary>A check that leaves the post other content judges it again; an equal verdict sends nothing more.</summary>
    [Fact]
    public async Task ObserveLink_ShouldJudgeThePostAgain_WhenAGoneLinkLeavesOtherContent()
    {
        var context = await ContextAsync();
        string origin = "urn:ad:" + Guid.NewGuid().ToString("N");
        var older = Capture("older") with { OriginKey = origin };
        await ImportAsync(context, older, Sports);
        var saved = await ImportAsync(context, Later(Capture("newer") with { OriginKey = origin }, minutes: 1), Fashion);
        saved.Post.Links.Should().HaveCount(2);
        var losing = new[] { await FollowAsync(context, context.First, "tag:" + Fashion), await SelectAsync(context, Tagged("style-fashion"), "losing") };
        var every = await FollowAsync(context, context.First);
        var channel = await FollowAsync(context, context.First, "tag:" + Sports);
        var selector = await SelectAsync(context, Tagged("sports"), "gaining");

        await RemoveAsync(context, "newer", PostStatus.Live);
        await ImportAsync(context, Capture("mark"), Fashion, Sports);

        async Task<IEnumerable<(DeliveryEventType, int?)>> OfThePostAsync(Guid subscription)
        {
            return (await PollAsync(subscription, page => page.Data.Any(item => item.PostId != saved.Post.Id))).Where(item => item.PostId == saved.Post.Id).Select(item => (item.Type, item.Revision));
        }

        foreach (var subscription in losing)
            (await OfThePostAsync(subscription)).Should().Equal((DeliveryEventType.PostNew, 2), (DeliveryEventType.LinkState, 3), (DeliveryEventType.PostUnmatched, 3));
        (await OfThePostAsync(every)).Should().Equal((DeliveryEventType.PostNew, 2), (DeliveryEventType.LinkState, 3));
        (await OfThePostAsync(channel)).Should().Equal((DeliveryEventType.PostChanged, 3));
        (await OfThePostAsync(selector)).Should().Equal((DeliveryEventType.PostNew, 3));
    }

    /// <summary>An undone merge judges the survivor again by the content it is left with.</summary>
    [Fact]
    public async Task Unmerge_ShouldJudgeTheSurvivorAgain_WhenItLosesTheContentOfTheOther()
    {
        var context = await ContextAsync();
        var survivor = await ImportAsync(context, Capture("survivor"), Sports);
        var loser = await ImportAsync(context, Later(Capture("loser"), minutes: 1), Fashion);
        var subscription = await FollowAsync(context, context.First, "tag:" + Sports);

        var merge = (await Posts.MergeAsync(survivor.Post.Id, loser.Post.Id)).ValueOrThrow();
        (await Posts.UnmergeAsync(merge.Id)).ValueOrThrow();

        (await PollAsync(subscription, page => page.Data.Count >= 4)).Select(item => (item.PostId, item.Type, item.Revision)).Should().Equal(
            (survivor.Post.Id, DeliveryEventType.PostNew, 1), (survivor.Post.Id, DeliveryEventType.PostUnmatched, 2),
            (survivor.Post.Id, DeliveryEventType.PostUnmerged, 3), (survivor.Post.Id, DeliveryEventType.PostChanged, 3));
    }

    /// <summary>An undone merge gives a post back to the selector that came to match it meanwhile.</summary>
    [Fact]
    public async Task Unmerge_ShouldGiveThePostBack_WhenTheSelectorTakesItAgain()
    {
        var context = await ContextAsync();
        var survivor = await ImportAsync(context, Capture("survivor"), Fashion);
        var loser = await ImportAsync(context, Capture("loser"), Fashion);
        var subscription = await SelectAsync(context, Tagged("style-fashion"));
        (await Delivery.SetSelectorAsync(subscription, new SelectorUpdate { Selector = FoundBy(context.First) with { Topics = ["marathon"] } })).ValueOrThrow().Unmatched.Should().Be(2);
        var merge = (await Posts.MergeAsync(survivor.Post.Id, loser.Post.Id)).ValueOrThrow();
        (await Delivery.SetSelectorAsync(subscription, new SelectorUpdate { Selector = FoundBy(context.First) })).ValueOrThrow().Rematched.Should().Be(1, "a merged post is not judged");

        (await Posts.UnmergeAsync(merge.Id)).ValueOrThrow();

        var events = (await PollAsync(subscription, page => page.Data.Count(item => item.PostId == loser.Post.Id) >= 5)).Where(item => item.PostId == loser.Post.Id).ToList();
        events.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostUnmatched, DeliveryEventType.PostMerged,
            DeliveryEventType.PostUnmerged, DeliveryEventType.PostChanged);
        events[4].Revision.Should().Be(events[3].Revision, "the content follows the lifecycle event of its revision");
    }

    /// <summary>A merge that only adds links is new content: a filter that ignores tag answers gets it, once.</summary>
    [Fact]
    public async Task Merge_ShouldReachATagQuietFilter_WhenTheSurvivorOnlyGainsLinks()
    {
        var context = await ContextAsync();
        var quiet = await FollowAsync(context, context.First, PostDeliveryBrokerConformance.TagQuietFilter.Key);
        var loser = await ImportAsync(context, Capture("loser"), Fashion);
        var survivor = await ImportAsync(context, Later(Capture("survivor"), minutes: 1), Fashion);

        (await Posts.MergeAsync(survivor.Post.Id, loser.Post.Id)).ValueOrThrow();
        var mark = await ImportAsync(context, Capture("mark"));

        var events = (await PollAsync(quiet, page => page.Data.Any(item => item.PostId == mark.Post.Id))).Where(item => item.PostId == survivor.Post.Id).ToList();
        events.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostChanged);
        events.Select(item => item.Data!.Value.GetProperty("links").GetArrayLength()).Should().Equal(1, 2);
        JsonElement.DeepEquals(events[0].Data!.Value.GetProperty("base"), events[1].Data!.Value.GetProperty("base")).Should().BeTrue("the merge changed no field");
    }

    /// <summary>A post whose checked link is gone stays gone when a source without checks lists it too.</summary>
    [Fact]
    public async Task SaveCapture_ShouldKeepAGonePostGone_WhenASourceWithoutChecksListsIt()
    {
        var context = await ContextAsync();
        var lister = await SourceAsync();
        var pipeline = (await Registry.DeclarePipelineAsync(new PipelineDeclaration { ContentSourceId = lister })).ValueOrThrow().Id;
        var subscription = await FollowAsync(context, pipeline);
        string origin = "urn:ad:" + Guid.NewGuid().ToString("N");
        var saved = await ImportAsync(context, Capture("checked") with { OriginKey = origin });
        await RemoveAsync(context, "checked", PostStatus.Gone);

        var listed = await ImportAsync(context with { ContentSource = lister }, Later(Capture("listed") with { OriginKey = origin }, minutes: 20));
        var mark = await ImportAsync(context with { ContentSource = lister }, Capture("mark"));

        (listed.Post.Id, listed.Post.Status).Should().Be((saved.Post.Id, PostStatus.Gone));
        (await PollAsync(subscription, page => page.Data.Count >= 1)).Select(item => item.PostId).Should().Equal(mark.Post.Id);
    }

    /// <summary>A subscription says when its tenant last read and what waits, until the tenant pulls it.</summary>
    [Fact]
    public async Task GetSubscription_ShouldSayWhatWaits_UntilTheSubscriberPullsIt()
    {
        var context = await ContextAsync();
        var subscriber = await SubscriberAsync(context.Tenant);
        var id = await FollowAsync(context, context.First);
        await FindAsync(context, context.First, Capture("one"));

        var unread = await WaitingAsync(subscriber, context.Tenant, id, 1);
        (unread.LastReadAtUtc, unread.HasMorePending).Should().Be((null, false));
        unread.OldestPendingAtUtc.Should().NotBeNull();

        var page = (await subscriber.PullAsync(id)).ValueOrThrow();
        page.Data.Should().ContainSingle().Which.OccurredAtUtc.Should().Be(unread.OldestPendingAtUtc);

        var read = await WaitingAsync(subscriber, context.Tenant, id, 0);
        read.LastReadAtUtc.Should().NotBeNull();
        read.OldestPendingAtUtc.Should().BeNull();

        await FindAsync(context, context.First, Capture("two"));
        await WaitingAsync(subscriber, context.Tenant, id, 1);
        // A second reader that starts over moves the position forward or not at all.
        (await subscriber.PullAsync(id, limit: 1)).ValueOrThrow().Data.Should().ContainSingle();
        (await WaitingAsync(subscriber, context.Tenant, id, 1)).Pending.Should().Be(1);
        (await subscriber.PullAsync(id, page.Next)).ValueOrThrow().Data.Should().ContainSingle();
        await WaitingAsync(subscriber, context.Tenant, id, 0);
    }

    /// <summary>The answer of a write counts nothing; the two reads do.</summary>
    [Fact]
    public async Task Subscribe_ShouldLeaveTheCountOut_WhenItAnswers()
    {
        var context = await ContextAsync();

        var written = (await Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = context.Tenant, PipelineId = context.First })).ValueOrThrow();

        written.Pending.Should().BeNull();
        (await Delivery.SetStateAsync(written.Id, SubscriptionStatus.Suspended)).ValueOrThrow().Pending.Should().BeNull();
        (await Delivery.GetSubscriptionAsync(written.Id)).ValueOrThrow().Pending.Should().Be(0);
    }

    /// <summary>Declares a checked source with two pipelines, the second limited to the <c>second/</c> path.</summary>
    private async Task<Context> ContextAsync()
    {
        var tenant = (await Registry.RegisterTenantAsync(new TenantRegistration { Slug = "verdicts-" + _unique, Name = "Verdict conformance" })).ValueOrThrow().Id;
        var source = await SourceAsync();

        async Task<Guid> DeclareAsync(string name, bool isRestricted)
        {
            return (await Registry.DeclarePipelineAsync(new PipelineDeclaration
            {
                ContentSourceId = source, Name = name, Scope = new PipelineScope { Url = Address(name), IsRestrictedToPath = isRestricted },
                Schedules = [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) }],
            })).ValueOrThrow().Id;
        }

        return new Context(tenant, source, await DeclareAsync("first", isRestricted: false), await DeclareAsync("second", isRestricted: true));
    }

    private async Task<Guid> SourceAsync()
    {
        string host = Guid.NewGuid().ToString("N") + ".example";

        return (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(host) },
        })).ValueOrThrow().Id;
    }

    private async Task<Guid> FollowAsync(
        Context context,
        Guid pipeline,
        string? filter = null)
    {
        return (await Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = context.Tenant, PipelineId = pipeline, FilterKey = filter,
        })).ValueOrThrow().Id;
    }

    private async Task<Guid> SelectAsync(
        Context context,
        SubscriptionSelector selector,
        string name = "selected")
    {
        return (await Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = context.Tenant, Name = name, Selector = selector.ContentSources.Include.Count > 0 ? selector
                : selector with { ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { ContentSourceId = context.ContentSource }] } },
        })).ValueOrThrow().Id;
    }

    private static SubscriptionSelector FoundBy(Guid pipeline)
    {
        return new() { ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { PipelineId = pipeline }] } };
    }

    private static SubscriptionSelector Tagged(string domain)
    {
        return new() { Domains = [new SelectorDomain { Key = domain }] };
    }

    /// <summary>Saves a capture as a capture run of the pipeline does.</summary>
    private async Task<CaptureSaveResult> FindAsync(
        Context context,
        Guid pipeline,
        Capture capture)
    {
        return (await Posts.SaveCaptureAsync(context.ContentSource,
            await AddRunAsync(context.ContentSource, pipeline, WorkType.Capture), capture, Envelope(capture.ContentProjection, Fashion))).ValueOrThrow();
    }

    /// <summary>Saves a capture as an import does: without a run.</summary>
    private async Task<CaptureSaveResult> ImportAsync(
        Context context,
        Capture capture,
        params string[] tags)
    {
        return (await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope(capture.ContentProjection, tags))).ValueOrThrow();
    }

    private async Task RemoveAsync(
        Context context,
        string key,
        PostStatus expected)
    {
        (await Posts.ObserveLinkAsync(context.ContentSource,
            new LinkObservation { ExternalKey = key, SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410 })).ValueOrThrow().Status.Should().Be(expected);
    }

    // A long transaction anywhere on the server holds new events back, so a busy machine needs longer than the events do.
    private async Task<IReadOnlyList<DeliveryEvent>> PollAsync(Guid subscriptionId, Func<CursorPage<DeliveryEvent>, bool> ready)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var page = (await Delivery.PullAsync(subscriptionId)).ValueOrThrow();

            if (ready(page)) return page.Data;
            if (elapsed.Elapsed > TimeSpan.FromSeconds(60)) throw new TimeoutException($"No awaited page within a minute; the last one held {page.Data.Count} events.");

            await Task.Delay(50);
        }
    }

    /// <summary>Reads the subscription, by its id and in its tenant's list, until the count waits.</summary>
    private static async Task<SubscriptionModel> WaitingAsync(
        IDeliveryBroker delivery,
        Guid tenantId,
        Guid id,
        int pending)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var read = (await delivery.GetSubscriptionAsync(id)).ValueOrThrow();

            if (read.Pending == pending)
            {
                (await delivery.GetAllSubscriptionsAsync(tenantId)).ValueOrThrow().Should().ContainSingle().Which.Pending.Should().Be(pending);

                return read;
            }

            if (elapsed.Elapsed > TimeSpan.FromSeconds(60)) throw new TimeoutException($"{read.Pending} events waited, not {pending}, after a minute.");

            await Task.Delay(50);
        }
    }

    private readonly string _unique = Guid.NewGuid().ToString("N");

    private string Address(string path)
    {
        return $"https://fixture.example/{_unique}/{path}";
    }

    private Capture Capture(string key)
    {
        return new()
        {
            ExternalKey = key, Url = Address(key), RequestUrl = Address(key), FinalUrl = Address(key), CapturedAtUtc = Clock.UtcNow.AddMinutes(-30),
            Body = Encoding.UTF8.GetBytes(key), ContentProjection = $"{key} {_unique}", ContentType = "text/html", HttpStatus = 200,
        };
    }

    private static Capture Later(Capture capture, int minutes)
    {
        return capture with { ContentProjection = $"{capture.ContentProjection} later", CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(minutes) };
    }

    private static PostEnvelope Envelope(string text, params string[] tags)
    {
        return new()
        {
            Type = PostType.Event, Title = text, Text = text, Tags = [.. tags.Select(tag => new PostTag { Tag = tag, TierLevel = ExtractionTierLevel.SmallModel })],
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };
    }

    /// <summary>Returns the item id of an event, given its type and suffix as one text.</summary>
    private static string Item(
        Guid postId,
        int revision,
        string typeAndSuffix)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{postId:N}:{revision}:{typeAndSuffix}"))).ToLowerInvariant();
    }

    private sealed record Context(
        Guid Tenant,
        Guid ContentSource,
        Guid First,
        Guid Second);
}
