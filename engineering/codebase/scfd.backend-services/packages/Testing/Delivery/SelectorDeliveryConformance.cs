using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using Xunit;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Delivery;

/// <summary>Specifies selector subscriptions shared by the in-process module, HTTP form and consumer fakes: what a selector
/// delivers, the verdict each event carries, the change window on the same cursor, and the state machine. Posts carry their
/// Layer 1 tags in the capture's envelope, as a stored answer writes them.</summary>
/// <remarks>Taxonomy existence is the module's alone to check, so no case here refuses an unknown domain key; the keys the
/// cases use are active nodes of the module's taxonomy.</remarks>
public abstract class SelectorDeliveryConformance
{
    private const string Beauty = "style-fashion/beauty";
    private const string SubscriptionName = "conformance-events";

    private static readonly string[] FashionTags = ["type:event", "domain:style-fashion/high-fashion", "domain:style-fashion", "topic:fashion-week"];
    private static readonly string[] SportsTags = ["type:event", "domain:sports", "topic:marathon"];
    private static readonly string[] ListingTags = ["type:listing", "domain:style-fashion/high-fashion", "domain:style-fashion"];
    private static readonly string[] BeautyTags = ["type:event", "domain:" + Beauty, "domain:style-fashion", "topic:cosmetics"];
    private static readonly string[] BeautyShowTags = [.. BeautyTags, "topic:fashion-show"];

    private static readonly SubscriptionSelector EveryFashion = new() { SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "style-fashion" }] };
    private static readonly SubscriptionSelector EverySports = new() { SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "sports" }] };

    private readonly List<Guid> ownPostSources = [];

    /// <summary>The fashion selector over this case's own sources: the shared pool holds the other cases' posts too.</summary>
    private SubscriptionSelector Fashion => Own(EveryFashion);

    /// <summary>The sports selector over this case's own sources.</summary>
    private SubscriptionSelector Sports => Own(EverySports);

    private readonly Dictionary<(SubscriptionSelector, int), SubscriptionSelector> scoped = [];

    private SubscriptionSelector Own(SubscriptionSelector selector)
    {
        if (!scoped.TryGetValue((selector, ownPostSources.Count), out var own))
            scoped[(selector, ownPostSources.Count)] = own = selector with { PostSources = new SelectorPostSources { Include = [.. ownPostSources.Select(id => new SelectorPostSourceRef { PostSourceId = id })] } };

        return own;
    }

    /// <summary>Gets the registry that creates each case's isolated tenant and sources.</summary>
    protected abstract IRegistrationBroker Registry { get; }

    /// <summary>Gets the declarations the suite seeds its sources through: no contract call registers one.</summary>
    protected abstract IPostSourceDeclarer Declarer { get; }
    /// <summary>Gets the post implementation under test.</summary>
    protected abstract IPostBroker Posts { get; }
    /// <summary>Gets the delivery implementation under test.</summary>
    protected abstract IDeliveryBroker Delivery { get; }
    /// <summary>Gets the implementation's clock.</summary>
    protected abstract TimeProvider Clock { get; }
    /// <summary>Gets whether the implementation keeps the <see cref="SelectorUpdate.UpdatedBy"/> its caller gives. The HTTP
    /// route names the changer itself from the calling key, so the client's runner turns this off.</summary>
    protected virtual bool IsKeepingTheGivenUpdatedBy => true;

    /// <summary>A selector backfills the posts that carry the type and a domain at or under it, and later writes of such
    /// posts arrive as <c>post.new</c> with the verdict, the selector version and the subscription's context.</summary>
    [Fact]
    public async Task Subscribe_ShouldDeliverTaggedMatches_WhenTypeAndDomainAgree()
    {
        var context = await ContextAsync();
        var before = await SaveAsync(context, "before", FashionTags);
        await SaveAsync(context, "sports", SportsTags);
        await SaveAsync(context, "listing", ListingTags);
        await SaveAsync(context, "untagged");

        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context, Fashion)));
        var after = await SaveAsync(context, "after", FashionTags);

        subscription.Type.Should().Be(SubscriptionType.Selector);
        subscription.PipelineId.Should().BeNull();
        subscription.Name.Should().Be(SubscriptionName);
        subscription.SelectorVersion.Should().Be(1);
        subscription.Selector.Should().BeEquivalentTo(Fashion);
        subscription.Status.Should().Be(SubscriptionStatus.Active);
        Value(await Delivery.GetSubscriptionAsync(subscription.Id)).Selector.Should().BeEquivalentTo(Fashion);
        Value(await Delivery.ListSubscriptionsAsync(context.Tenant)).Should().ContainSingle(item => item.Id == subscription.Id);

        var page = await PollAsync(subscription.Id, page => page.Data.Count >= 2);

        page.Data.Should().HaveCount(2);
        page.Data.Select(item => item.PostId).Should().Equal(before.Post.Id, after.Post.Id);
        page.Data.Select(item => item.Reason).Should().Equal("backfill", "ingest");
        page.Data.Should().OnlyContain(item => item.Type == DeliveryEventType.PostNew && item.Revision == 1 && item.PipelineId == null);
        page.Data.Should().OnlyContain(item => item.Context["catalog"] == "events-fashion");
        page.Data.Should().OnlyContain(item => item.Match != null && item.Match.SelectorVersion == 1 && item.Match.VerdictType == SelectorVerdictType.Match);
        page.Data.Should().OnlyContain(item => item.Match!.Clauses.SequenceEqual(new[] { "type:event", "domain:style-fashion" }));
        page.Data.Select(item => item.ItemId).Should().Equal(Item(before.Post.Id, 1, DeliveryEventType.PostNew), Item(after.Post.Id, 1, DeliveryEventType.PostNew));
    }

    /// <summary>A post the selector cannot judge yet sends nothing; the revision that brings its tags arrives as
    /// <c>post.new</c>, not <c>post.changed</c>.</summary>
    [Fact]
    public async Task Subscribe_ShouldHoldUntaggedPosts_UntilTaggedRevisionArrivesAsPostNew()
    {
        var context = await ContextAsync();
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context, Fashion)));
        var waiting = await SaveAsync(context, "waiting");

        Value(await Delivery.PullAsync(subscription.Id)).Data.Should().BeEmpty("a post without tags is pending, and pending sends nothing");

        var tagged = await SaveAsync(context, "waiting", FashionTags, revision: 1);

        tagged.Post.Id.Should().Be(waiting.Post.Id);
        tagged.Post.Revision.Should().Be(2);

        var page = await PollAsync(subscription.Id, page => page.Data.Count >= 1);
        var item = page.Data.Should().ContainSingle().Subject;
        item.Type.Should().Be(DeliveryEventType.PostNew);
        item.PostId.Should().Be(waiting.Post.Id);
        item.Revision.Should().Be(2);
        item.Reason.Should().Be("ingest");
        item.Match!.VerdictType.Should().Be(SelectorVerdictType.Match);
        item.Match.Clauses.Should().Equal("type:event", "domain:style-fashion");
        item.ItemId.Should().Be(Item(waiting.Post.Id, 2, DeliveryEventType.PostNew));
    }

    /// <summary>The beauty rule: an <c>except</c> on a domain include holds a post whose most specific node sits under it,
    /// unless a topic term of the selector matches; deleting that topic sends the post away once, and restoring it brings it
    /// back as <c>post.changed</c>.</summary>
    [Fact]
    public async Task Selector_ShouldExceptBeauty_UnlessAClothingTopicMatches()
    {
        var context = await ContextAsync();
        var selector = Fashion with { Domains = [new SelectorDomain { Key = "style-fashion", Except = [Beauty] }], Topics = ["fashion-show"] };
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context, selector)));

        await SaveAsync(context, "beauty-expo", BeautyTags);
        var show = await SaveAsync(context, "beauty-show", BeautyShowTags);
        var plain = await SaveAsync(context, "high-fashion", FashionTags);

        var first = await PollAsync(subscription.Id, page => page.Data.Count >= 2);

        first.Data.Select(item => item.PostId).Should().Equal(show.Post.Id, plain.Post.Id);
        first.Data[0].Match!.Clauses.Should().Equal("type:event", "topic:fashion-show");
        first.Data[1].Match!.Clauses.Should().Equal("type:event", "domain:style-fashion");
        first.Data.Should().HaveCount(2, "the beauty expo with no clothing topic is held");

        await SaveAsync(context, "beauty-show", BeautyTags, revision: 1);
        await SaveAsync(context, "beauty-show", BeautyTags, revision: 2);
        await SaveAsync(context, "beauty-show", BeautyShowTags, revision: 3);

        var next = await PollAsync(subscription.Id, page => page.Data.Count >= 2, first.Next);

        next.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostUnmatched, DeliveryEventType.PostChanged);
        next.Data.Should().OnlyContain(item => item.PostId == show.Post.Id);
        next.Data.Select(item => item.Revision).Should().Equal(2, 4);
        next.Data[0].Match!.VerdictType.Should().Be(SelectorVerdictType.NoMatch);
        next.Data[0].Match!.Clauses.Should().Equal("except:" + Beauty);
        next.Data[1].Match!.VerdictType.Should().Be(SelectorVerdictType.Match);
        next.Data[1].Match!.Clauses.Should().Equal("type:event", "topic:fashion-show");
    }

    /// <summary>A source ref names a publisher, a source or a section; an exclude wins over an include, each post is judged per
    /// link, and the contexts of the include refs that matched the post's link render as the payload's top-level
    /// <c>context</c>, later levels winning on a shared key.</summary>
    [Fact]
    public async Task Selector_ShouldLetPostSourceExcludeWin_AndRenderRefContext()
    {
        var context = await ContextAsync();
        var second = await PostSourceAsync(context, "second");
        var third = await PostSourceAsync(context, "third");
        // The first source's site publisher takes the second too, so one publisher ref names both.
        var publisherId = Value(await Registry.GetPostSourceAsync(context.PostSource)).PostPublisherId;
        Value(await Registry.UpdatePostSourceAsync(second, new PostSourceUpdate { PostPublisherId = publisherId }));
        var selector = Fashion with
        {
            PostSources = new SelectorPostSources
            {
                Include =
                [
                    new SelectorPostSourceRef { PostPublisherId = publisherId, Context = new Dictionary<string, string> { ["defaultKind"] = "exhibition", ["region"] = "tashkent" } },
                    new SelectorPostSourceRef { PostSourceId = context.PostSource, Context = new Dictionary<string, string> { ["defaultKind"] = "trade-fair" } },
                    new SelectorPostSourceRef { PipelineId = context.Pipeline, Context = new Dictionary<string, string> { ["section"] = "main" } },
                ],
                Exclude = [new SelectorPostSourceRef { PostSourceId = second }],
            },
        };
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context, selector)));

        var included = await SaveAsync(context, "included", FashionTags);
        await SaveAsync(context, "excluded", FashionTags, source: second);
        await SaveAsync(context, "outside", FashionTags, source: third);
        var origin = "urn:event:" + Guid.NewGuid().ToString("N");
        await SaveAsync(context, "shared-excluded", FashionTags, source: second, origin: origin);
        var shared = await SaveAsync(context, "shared-included", FashionTags, origin: origin);

        var page = await PollAsync(subscription.Id, page => page.Data.Count >= 2);

        page.Data.Should().HaveCount(2, "a post reaches the selector through its included, not excluded, link");
        page.Data.Select(item => item.PostId).Should().Equal(included.Post.Id, shared.Post.Id);
        page.Data.Should().OnlyContain(item => item.Type == DeliveryEventType.PostNew);
        foreach (var item in page.Data)
        {
            item.Context.Should().Equal(new Dictionary<string, string> { ["catalog"] = "events-fashion" }, "the event's own context stays the subscription's");
            var rendered = item.Data!.Value.GetProperty("context");
            rendered.GetProperty("catalog").GetString().Should().Be("events-fashion");
            rendered.GetProperty("defaultKind").GetString().Should().Be("trade-fair", "a source ref wins over its publisher's");
            rendered.GetProperty("region").GetString().Should().Be("tashkent");
            rendered.GetProperty("section").GetString().Should().Be("main");
        }
    }

    /// <summary>Changing the selector re-judges the window on the subscription's own cursor: a held post that no longer
    /// matches leaves as <c>post.unmatched</c>, a post that now matches enters as <c>post.new</c>, and an untagged post is
    /// counted as pending.</summary>
    [Fact]
    public async Task SetSelector_ShouldBackfillAndUnmatchOnTheSameCursor()
    {
        var context = await ContextAsync();
        var leaving = await SaveAsync(context, "leaving", FashionTags);
        var joining = await SaveAsync(context, "joining", SportsTags);
        await SaveAsync(context, "waiting");
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context, Fashion)));
        var first = await PollAsync(subscription.Id, page => page.Data.Count >= 1);

        first.Data.Should().ContainSingle().Which.PostId.Should().Be(leaving.Post.Id);

        var change = Value(await Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports, UpdatedBy = "conformance" }));

        change.IsUpdated.Should().BeTrue();
        change.Subscription.SelectorVersion.Should().Be(2);
        change.Subscription.Selector.Should().BeEquivalentTo(Sports);
        change.WindowSinceUtc.Should().BeCloseTo(Clock.GetUtcNow().AddDays(-SelectorRules.DefaultWindowDays), TimeSpan.FromMinutes(5));
        change.Considered.Should().BeGreaterThanOrEqualTo(3, "the window holds this case's three posts and any post another case left in the shared pool");
        (change.NewMatches, change.Unmatched, change.Rematched, change.Pending).Should().Be((1, 1, 0, 1));

        var page = await PollAsync(subscription.Id, page => page.Data.Count >= 2, first.Next);

        page.Data.Should().HaveCount(2);
        var unmatched = page.Data.Single(item => item.PostId == leaving.Post.Id);
        var added = page.Data.Single(item => item.PostId == joining.Post.Id);
        unmatched.Type.Should().Be(DeliveryEventType.PostUnmatched);
        unmatched.Reason.Should().Be("resync");
        unmatched.Match!.VerdictType.Should().Be(SelectorVerdictType.NoMatch);
        unmatched.Match.Clauses.Should().Equal("no-subject");
        unmatched.ItemId.Should().Be(Item(leaving.Post.Id, 1, DeliveryEventType.PostUnmatched, ":s2"));
        added.Type.Should().Be(DeliveryEventType.PostNew);
        added.Reason.Should().Be("backfill");
        added.Match!.VerdictType.Should().Be(SelectorVerdictType.Match);
        added.Match.Clauses.Should().Equal("type:event", "domain:sports");
        added.ItemId.Should().Be(Item(joining.Post.Id, 1, DeliveryEventType.PostNew, ":s2"));
        page.Data.Should().OnlyContain(item => item.Match!.SelectorVersion == 2);
    }

    /// <summary>Leaving a selector and coming back to it at the same revision writes three events with three item ids, the
    /// change's version keeping each distinct.</summary>
    [Fact]
    public async Task SetSelector_ShouldRematchAnUnmatchedPost_WithADistinctItemId()
    {
        var context = await ContextAsync();
        var saved = await SaveAsync(context, "week", FashionTags);
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context, Fashion)));

        Value(await Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports }));
        var back = Value(await Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Fashion }));

        (back.Subscription.SelectorVersion, back.Rematched, back.NewMatches, back.Unmatched).Should().Be((3, 1, 0, 0));

        var page = await PollAsync(subscription.Id, page => page.Data.Count >= 3);

        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostUnmatched, DeliveryEventType.PostChanged);
        page.Data.Select(item => item.Revision).Should().Equal(1, 1, 1);
        page.Data.Select(item => item.Reason).Should().Equal("backfill", "resync", "resync");
        page.Data.Select(item => item.Match!.SelectorVersion).Should().Equal(1, 2, 3);
        page.Data.Select(item => item.ItemId).Should().Equal(Item(saved.Post.Id, 1, DeliveryEventType.PostNew),
            Item(saved.Post.Id, 1, DeliveryEventType.PostUnmatched, ":s2"), Item(saved.Post.Id, 1, DeliveryEventType.PostChanged, ":s3"));
    }

    /// <summary>A selector equal to the stored one, once normalized, writes nothing: the version stays and no event follows.</summary>
    [Fact]
    public async Task SetSelector_ShouldKeepTheVersion_WhenUnchanged()
    {
        var context = await ContextAsync();
        await SaveAsync(context, "week", FashionTags);
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context, Fashion)));
        var first = await PollAsync(subscription.Id, page => page.Data.Count >= 1);

        var same = Value(await Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate
        {
            Selector = new SubscriptionSelector { SubjectTypes = [SubjectType.Event, SubjectType.Event], Domains = [new SelectorDomain { Key = "STYLE-FASHION" }], PostSources = Fashion.PostSources },
        }));

        same.IsUpdated.Should().BeFalse();
        same.WindowSinceUtc.Should().BeNull();
        (same.Considered, same.NewMatches, same.Unmatched, same.Rematched, same.Pending).Should().Be((0, 0, 0, 0, 0));
        same.Subscription.SelectorVersion.Should().Be(1);
        Value(await Delivery.GetSubscriptionAsync(subscription.Id)).SelectorVersion.Should().Be(1);
        Value(await Delivery.PullAsync(subscription.Id, first.Next)).Data.Should().BeEmpty();
        Value(await Delivery.PullAsync(subscription.Id)).Data.Should().ContainSingle();
    }

    /// <summary>A selector subscription refuses what it cannot be: a pipeline or a filter beside the selector, a missing,
    /// malformed or taken name, a bad rule or source ref, and an unknown tenant; nothing is written.</summary>
    [Fact]
    public async Task Subscribe_ShouldRefuseInvalidSelectors()
    {
        var context = await ContextAsync();
        var valid = Value(await Delivery.SubscribeAsync(Declaration(context, Fashion)));

        await RefusedAsync(Declaration(context, Fashion), AppErrorType.Conflict);
        await RefusedAsync(Declaration(context, Fashion, name: null), AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion, name: "Not A Slug"), AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion, name: "with-pipeline") with { PipelineId = context.Pipeline }, AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion, name: "with-filter") with { FilterKey = "tag:concert" }, AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion, name: "bad-since") with { BackfillModeType = BackfillModeType.Since }, AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion with { SubjectTypes = [(SubjectType)99] }, name: "bad-type"), AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion with { Domains = [new SelectorDomain { Key = "Not A Key" }] }, name: "bad-key"), AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion with { Domains = [new SelectorDomain { Key = "style-fashion", Except = ["sports"] }] }, name: "bad-except"), AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion with { Topics = ["Not A Topic"] }, name: "bad-topic"), AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion with
        {
            PostSources = new SelectorPostSources { Include = [new SelectorPostSourceRef { PostSourceId = context.PostSource, PostPublisherId = Guid.NewGuid() }] },
        }, name: "two-ids"), AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion with
        {
            PostSources = new SelectorPostSources { Exclude = [new SelectorPostSourceRef { PostSourceId = context.PostSource, Context = new Dictionary<string, string> { ["a"] = "b" } }] },
        }, name: "exclude-context"), AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion with
        {
            PostSources = new SelectorPostSources { Include = [new SelectorPostSourceRef { PostSourceId = Guid.NewGuid() }] },
        }, name: "foreign-source"), AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion, name: "foreign-tenant") with { TenantId = Guid.NewGuid() }, AppErrorType.NotFound);
        await RefusedAsync(new SubscriptionDeclaration { TenantId = context.Tenant, PipelineId = context.Pipeline, Name = "channel-with-a-name" },
            AppErrorType.Validation);
        await RefusedAsync(new SubscriptionDeclaration { TenantId = context.Tenant}, AppErrorType.Validation);

        Value(await Delivery.ListSubscriptionsAsync(context.Tenant)).Should().ContainSingle().Which.Id.Should().Be(valid.Id);
    }

    /// <summary>A selector change refuses a window reaching back more than <see cref="SelectorRules.MaxWindowDays"/> days or
    /// starting in the future, a bad rule, a publisher, source or pipeline that does not exist, and a channel
    /// subscription; an unknown subscription is not found, and an archived one refuses any change. Nothing is written: the
    /// selector and its version stay.</summary>
    [Fact]
    public async Task SetSelector_ShouldRefuseInvalidUpdates()
    {
        var context = await ContextAsync();
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context, Fashion)));
        var channel = Value(await Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = context.Tenant, PipelineId = context.Pipeline }));
        var now = Clock.GetUtcNow();

        await UpdateRefusedAsync(subscription.Id, new SelectorUpdate { Selector = Sports, WindowSinceUtc = now.AddDays(-SelectorRules.MaxWindowDays - 1) }, AppErrorType.Validation);
        await UpdateRefusedAsync(subscription.Id, new SelectorUpdate { Selector = Sports, WindowSinceUtc = now.AddHours(1) }, AppErrorType.Validation);
        await UpdateRefusedAsync(subscription.Id, new SelectorUpdate { Selector = Sports with { SubjectTypes = [(SubjectType)99] } }, AppErrorType.Validation);
        await UpdateRefusedAsync(Guid.NewGuid(), new SelectorUpdate { Selector = Sports }, AppErrorType.NotFound);
        await UpdateRefusedAsync(channel.Id, new SelectorUpdate { Selector = Sports }, AppErrorType.Validation);

        Value(await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Archived));

        await UpdateRefusedAsync(subscription.Id, new SelectorUpdate { Selector = Sports }, AppErrorType.Conflict);

        var stored = Value(await Delivery.GetSubscriptionAsync(subscription.Id));

        stored.SelectorVersion.Should().Be(1);
        stored.Selector.Should().BeEquivalentTo(Fashion);
    }

    /// <summary>A selector change refuses a changer's name over 200 characters and writes nothing, while a name of 200 is
    /// kept. It asserts nothing where <see cref="IsKeepingTheGivenUpdatedBy"/> is off, as xunit v2 has no runtime skip.</summary>
    [Fact]
    public async Task SetSelector_ShouldRefuseAnOverlongUpdatedBy()
    {
        if (!IsKeepingTheGivenUpdatedBy) return;

        var context = await ContextAsync();
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context, Fashion)));

        await UpdateRefusedAsync(subscription.Id, new SelectorUpdate { Selector = Sports, UpdatedBy = new string('x', 201) }, AppErrorType.Validation);

        Value(await Delivery.GetSubscriptionAsync(subscription.Id)).SelectorVersion.Should().Be(1);
        Value(await Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports, UpdatedBy = new string('x', 200) }))
            .Subscription.SelectorVersion.Should().Be(2);
    }

    /// <summary>A subscription moves between active and suspended and stops delivering while it is not active; archived
    /// is final, frees the name, and refuses a selector change.</summary>
    [Fact]
    public async Task SetState_ShouldStopDelivery_WhenArchived_AndRefuseReactivation()
    {
        var context = await ContextAsync();
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context, Fashion)));
        var first = await SaveAsync(context, "first", FashionTags);

        Value(await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Suspended)).Status.Should().Be(SubscriptionStatus.Suspended);

        await SaveAsync(context, "while-suspended", FashionTags);

        Value(await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Suspended)).Status.Should().Be(SubscriptionStatus.Suspended);
        Value(await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Active)).Status.Should().Be(SubscriptionStatus.Active);

        var resumed = await SaveAsync(context, "resumed", FashionTags);

        (await PollAsync(subscription.Id, page => page.Data.Count >= 2)).Data.Select(item => item.PostId).Should().Equal(first.Post.Id, resumed.Post.Id);

        Value(await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Archived)).Status.Should().Be(SubscriptionStatus.Archived);

        await SaveAsync(context, "after-archive", FashionTags);

        Value(await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Archived)).Status.Should().Be(SubscriptionStatus.Archived);
        Value(await Delivery.PullAsync(subscription.Id)).Data.Should().HaveCount(2);
        Error(await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Active)).Type.Should().Be(AppErrorType.Conflict);
        Error(await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Suspended)).Type.Should().Be(AppErrorType.Conflict);
        Error(await Delivery.SetStateAsync(Guid.NewGuid(), SubscriptionStatus.Active)).Type.Should().Be(AppErrorType.NotFound);
        Error(await Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports })).Type.Should().Be(AppErrorType.Conflict);
        Error(await Delivery.SetSelectorAsync(Guid.NewGuid(), new SelectorUpdate { Selector = Sports })).Type.Should().Be(AppErrorType.NotFound);
        Value(await Delivery.GetSubscriptionAsync(subscription.Id)).SelectorVersion.Should().Be(1);

        var channel = Value(await Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = context.Tenant, PipelineId = context.Pipeline }));

        Error(await Delivery.SetSelectorAsync(channel.Id, new SelectorUpdate { Selector = Sports })).Type.Should().Be(AppErrorType.Validation);

        var again = Value(await Delivery.SubscribeAsync(Declaration(context, Sports)));

        again.Name.Should().Be(SubscriptionName, "an archived subscription frees its name");
    }

    private async Task<Context> ContextAsync()
    {
        var unique = Guid.NewGuid().ToString("N");
        var tenant = Value(await Registry.RegisterTenantAsync(new TenantRegistration { Slug = "selector-" + unique, Name = "Selector conformance" }));
        var source = Value(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web(unique + ".example", PostSourceReadMethod.Sitemap),
            PostPublisherId = await Declarer.PublisherIdAsync(unique + ".example"),
        }));
        var pipeline = Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            PostSourceId = source.Id,
            Schedules = [new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }],
        }));

        ownPostSources.Add(source.Id);

        return new Context(unique, tenant.Id, source.Id, pipeline.Id);
    }

    private async Task<Guid> PostSourceAsync(Context context, string name)
    {
        var id = Value(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web($"{name}.{context.Unique}.example", PostSourceReadMethod.Sitemap),
            PostPublisherId = await Declarer.PublisherIdAsync($"{name}.{context.Unique}.example"),
        })).Id;
        ownPostSources.Add(id);

        return id;
    }

    /// <summary>Saves one capture whose envelope carries <paramref name="tags"/> as the Layer 1 answer, none leaving it
    /// untagged; a higher <paramref name="revision"/> is a later, different capture of the same link.</summary>
    private async Task<CaptureSaveResult> SaveAsync(Context context, string key, string[]? tags = null, int revision = 0, Guid? source = null, string? origin = null)
    {
        var projection = revision == 0 ? $"{key} {context.Unique}" : $"{key} {context.Unique} revision {revision}";
        var capture = new Capture
        {
            ExternalKey = key, Url = $"https://fixture.example/{context.Unique}/{key}", RequestUrl = $"https://fixture.example/{context.Unique}/{key}", FinalUrl = $"https://fixture.example/{context.Unique}/{key}",
            CapturedAtUtc = Clock.GetUtcNow().ToUniversalTime().AddSeconds(revision), Body = Encoding.UTF8.GetBytes(projection), ContentProjection = projection,
            ContentType = "text/html", HttpStatus = 200, OriginKey = origin,
        };

        return Value(await Posts.SaveCaptureAsync(source ?? context.PostSource, null, capture, new PostEnvelope
        {
            Type = PostType.Event, Title = $"Title of {key} {context.Unique}", Text = projection,
            Tags = [.. (tags ?? []).Select(tag => new PostTag { Tag = tag, TierLevel = ExtractionTierLevel.SmallModel })],
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        }));
    }

    private async Task<CursorPage<DeliveryEvent>> PollAsync(Guid subscriptionId, Func<CursorPage<DeliveryEvent>, bool> ready, string? cursor = null, int limit = 100)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var page = Value(await Delivery.PullAsync(subscriptionId, cursor, limit));

            if (ready(page) || elapsed.Elapsed > TimeSpan.FromSeconds(5)) return page;

            await Task.Delay(50);
        }
    }

    private async Task RefusedAsync(SubscriptionDeclaration declaration, AppErrorType type) =>
        Error(await Delivery.SubscribeAsync(declaration)).Type.Should().Be(type, $"a declaration named '{declaration.Name}' is refused");

    private async Task UpdateRefusedAsync(Guid subscriptionId, SelectorUpdate update, AppErrorType type) =>
        Error(await Delivery.SetSelectorAsync(subscriptionId, update)).Type.Should().Be(type);

    private static SubscriptionDeclaration Declaration(Context context, SubscriptionSelector selector, string? name = SubscriptionName) => new()
    {
        TenantId = context.Tenant, Name = name, Selector = selector,
        Context = new Dictionary<string, string> { ["catalog"] = "events-fashion" },
    };

    private static string Item(Guid postId, int revision, DeliveryEventType type, string suffix = "") =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{postId:N}:{revision}:{JsonSerializer.SerializeToElement(type).GetString()}{suffix}"))).ToLowerInvariant();

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
    private static AppError Error<T>(Result<T> result) where T : notnull => result is Result<T>.Failure failure ? failure.Error : throw new Xunit.Sdk.XunitException("Expected failure.");
    private sealed record Context(string Unique, Guid Tenant, Guid PostSource, Guid Pipeline);
}
