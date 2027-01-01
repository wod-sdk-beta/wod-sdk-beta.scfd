using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using Xunit;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;

/// <summary>Specifies selector subscriptions shared by the in-process module, HTTP form and consumer fakes.</summary>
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

    private readonly List<Guid> _ownContentSources = [];

    /// <summary>The fashion selector over this case's own sources; the pool holds other cases' posts too.</summary>
    private SubscriptionSelector Fashion => Own(EveryFashion);

    /// <summary>The sports selector over this case's own sources.</summary>
    private SubscriptionSelector Sports => Own(EverySports);

    private readonly Dictionary<(SubscriptionSelector, int), SubscriptionSelector> _scoped = [];

    private SubscriptionSelector Own(SubscriptionSelector selector)
    {
        if (!_scoped.TryGetValue((selector, _ownContentSources.Count), out var own))
            _scoped[(selector, _ownContentSources.Count)] = own = selector with { ContentSources = new SelectorContentSources { Include = [.. _ownContentSources.Select(id => new SelectorContentSourceRef { ContentSourceId = id })] } };

        return own;
    }

    /// <summary>Gets the registry that creates each case's isolated tenant and sources.</summary>
    protected abstract IRegistrationBroker Registry { get; }

    /// <summary>Gets the declarations the suite seeds its sources through: no contract call registers one.</summary>
    protected abstract IContentSourceDeclarer Declarer { get; }
    /// <summary>Gets the post implementation under test.</summary>
    protected abstract IPostBroker Posts { get; }
    /// <summary>Gets the delivery implementation under test.</summary>
    protected abstract IDeliveryBroker Delivery { get; }
    /// <summary>Gets the implementation's clock.</summary>
    protected abstract IUtcClock Clock { get; }
    /// <summary>Gets whether the implementation keeps the caller's <see cref="SelectorUpdate.UpdatedBy"/>.</summary>
    protected virtual bool IsKeepingTheGivenUpdatedBy => true;

    /// <summary>A selector backfills the posts it matches; later such posts arrive as <c>post.new</c>.</summary>
    [Fact]
    public async Task Subscribe_ShouldDeliverTaggedMatches_WhenTypeAndDomainAgree()
    {
        var context = await ContextAsync();
        var before = await SaveAsync(context, "before", FashionTags);
        await SaveAsync(context, "sports", SportsTags);
        await SaveAsync(context, "listing", ListingTags);
        await SaveAsync(context, "untagged");

        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion))).ValueOrThrow();
        var after = await SaveAsync(context, "after", FashionTags);

        subscription.Type.Should().Be(SubscriptionType.Selector);
        subscription.PipelineId.Should().BeNull();
        subscription.Name.Should().Be(SubscriptionName);
        subscription.SelectorVersion.Should().Be(1);
        subscription.Selector.Should().BeEquivalentTo(Fashion);
        subscription.Status.Should().Be(SubscriptionStatus.Active);
        (await Delivery.GetSubscriptionAsync(subscription.Id)).ValueOrThrow().Selector.Should().BeEquivalentTo(Fashion);
        (await Delivery.GetAllSubscriptionsAsync(context.Tenant)).ValueOrThrow().Should().ContainSingle(item => item.Id == subscription.Id);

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

    /// <summary>An untagged post sends nothing; the revision that tags it arrives as <c>post.new</c>.</summary>
    [Fact]
    public async Task Subscribe_ShouldHoldUntaggedPosts_UntilTaggedRevisionArrivesAsPostNew()
    {
        var context = await ContextAsync();
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion))).ValueOrThrow();
        var waiting = await SaveAsync(context, "waiting");

        (await Delivery.PullAsync(subscription.Id)).ValueOrThrow().Data.Should().BeEmpty("a post without tags is pending, and pending sends nothing");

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

    /// <summary>The beauty rule: an <c>except</c> holds a post whose most specific node sits under it.</summary>
    [Fact]
    public async Task Selector_ShouldExceptBeauty_UnlessAClothingTopicMatches()
    {
        var context = await ContextAsync();
        var selector = Fashion with { Domains = [new SelectorDomain { Key = "style-fashion", Except = [Beauty] }], Topics = ["fashion-show"] };
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, selector))).ValueOrThrow();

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

    /// <summary>A source ref names a publisher, a source or a section; an exclude wins over an include.</summary>
    [Fact]
    public async Task Selector_ShouldLetContentSourceExcludeWin_AndRenderRefContext()
    {
        var context = await ContextAsync();
        // The first source's site publisher takes the second too, so one publisher ref names both.
        var publisherId = (await Registry.GetContentSourceAsync(context.ContentSource)).ValueOrThrow().ContentPublisherId;
        var publisherKey = (await Registry.GetAllContentPublishersAsync()).ValueOrThrow().Single(publisher => publisher.Id == publisherId).Key;
        var second = await ContentSourceAsync(context, "second", new OrganizationKey(publisherKey));
        var third = await ContentSourceAsync(context, "third");
        var selector = Fashion with
        {
            ContentSources = new SelectorContentSources
            {
                Include =
                [
                    new SelectorContentSourceRef { ContentPublisherId = publisherId, Context = new Dictionary<string, string> { ["defaultKind"] = "exhibition", ["region"] = "tashkent" } },
                    new SelectorContentSourceRef { ContentSourceId = context.ContentSource, Context = new Dictionary<string, string> { ["defaultKind"] = "trade-fair" } },
                    new SelectorContentSourceRef { PipelineId = context.Pipeline, Context = new Dictionary<string, string> { ["section"] = "main" } },
                ],
                Exclude = [new SelectorContentSourceRef { ContentSourceId = second }],
            },
        };
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, selector))).ValueOrThrow();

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

    /// <summary>Changing the selector re-judges the window on the subscription's own cursor.</summary>
    [Fact]
    public async Task SetSelector_ShouldBackfillAndUnmatchOnTheSameCursor()
    {
        var context = await ContextAsync();
        var leaving = await SaveAsync(context, "leaving", FashionTags);
        var joining = await SaveAsync(context, "joining", SportsTags);
        await SaveAsync(context, "waiting");
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion))).ValueOrThrow();
        var first = await PollAsync(subscription.Id, page => page.Data.Count >= 1);

        first.Data.Should().ContainSingle().Which.PostId.Should().Be(leaving.Post.Id);

        var change = (await Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports, UpdatedBy = "conformance" })).ValueOrThrow();

        change.IsUpdated.Should().BeTrue();
        change.Subscription.SelectorVersion.Should().Be(2);
        change.Subscription.Selector.Should().BeEquivalentTo(Sports);
        change.WindowSinceUtc.Should().BeCloseTo(Clock.UtcNow.AddDays(-SelectorRules.DefaultWindowDays), TimeSpan.FromMinutes(5));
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

    /// <summary>Leaving a selector and returning at one revision writes three events with three item ids.</summary>
    [Fact]
    public async Task SetSelector_ShouldRematchAnUnmatchedPost_WithADistinctItemId()
    {
        var context = await ContextAsync();
        var saved = await SaveAsync(context, "week", FashionTags);
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion))).ValueOrThrow();

        (await Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports })).ValueOrThrow();
        var back = (await Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Fashion })).ValueOrThrow();

        (back.Subscription.SelectorVersion, back.Rematched, back.NewMatches, back.Unmatched).Should().Be((3, 1, 0, 0));

        var page = await PollAsync(subscription.Id, page => page.Data.Count >= 3);

        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostUnmatched, DeliveryEventType.PostChanged);
        page.Data.Select(item => item.Revision).Should().Equal(1, 1, 1);
        page.Data.Select(item => item.Reason).Should().Equal("backfill", "resync", "resync");
        page.Data.Select(item => item.Match!.SelectorVersion).Should().Equal(1, 2, 3);
        page.Data.Select(item => item.ItemId).Should().Equal(Item(saved.Post.Id, 1, DeliveryEventType.PostNew),
            Item(saved.Post.Id, 1, DeliveryEventType.PostUnmatched, ":s2"), Item(saved.Post.Id, 1, DeliveryEventType.PostChanged, ":s3"));
    }

    /// <summary>A selector equal to the stored one, once normalized, writes nothing and keeps its version.</summary>
    [Fact]
    public async Task SetSelector_ShouldKeepTheVersion_WhenUnchanged()
    {
        var context = await ContextAsync();
        await SaveAsync(context, "week", FashionTags);
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion))).ValueOrThrow();
        var first = await PollAsync(subscription.Id, page => page.Data.Count >= 1);

        var same = (await Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate
        {
            Selector = new SubscriptionSelector { SubjectTypes = [SubjectType.Event, SubjectType.Event], Domains = [new SelectorDomain { Key = "STYLE-FASHION" }], ContentSources = Fashion.ContentSources },
        })).ValueOrThrow();

        same.IsUpdated.Should().BeFalse();
        same.WindowSinceUtc.Should().BeNull();
        (same.Considered, same.NewMatches, same.Unmatched, same.Rematched, same.Pending).Should().Be((0, 0, 0, 0, 0));
        same.Subscription.SelectorVersion.Should().Be(1);
        (await Delivery.GetSubscriptionAsync(subscription.Id)).ValueOrThrow().SelectorVersion.Should().Be(1);
        (await Delivery.PullAsync(subscription.Id, first.Next)).ValueOrThrow().Data.Should().BeEmpty();
        (await Delivery.PullAsync(subscription.Id)).ValueOrThrow().Data.Should().ContainSingle();
    }

    /// <summary>A selector subscription refuses what it cannot be and writes nothing.</summary>
    [Fact]
    public async Task Subscribe_ShouldRefuseInvalidSelectors()
    {
        var context = await ContextAsync();
        var valid = (await Delivery.SubscribeAsync(Declaration(context, Fashion))).ValueOrThrow();

        await RefusedAsync(Declaration(context, Fashion), AppErrorType.Conflict);
        await RefusedAsync(Declaration(context, Fashion, name: null), AppErrorType.Validation, "Name subscriptions.name_malformed");
        await RefusedAsync(Declaration(context, Fashion, name: "Not A Slug"), AppErrorType.Validation, "Name subscriptions.name_malformed");
        await RefusedAsync(Declaration(context, Fashion, name: "with-pipeline") with { PipelineId = context.Pipeline }, AppErrorType.Validation, "PipelineId subscriptions.selector_with_pipeline");
        await RefusedAsync(Declaration(context, Fashion, name: "with-filter") with { FilterKey = "tag:concert" }, AppErrorType.Validation, "FilterKey subscriptions.selector_with_filter");
        await RefusedAsync(Declaration(context, Fashion, name: "bad-since") with { BackfillModeType = BackfillModeType.Since }, AppErrorType.Validation,
            "BackfillSinceUtc subscriptions.backfill_bound_mismatch");
        await RefusedAsync(Declaration(context, Fashion with { SubjectTypes = [(SubjectType)99] }, name: "bad-type"), AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion with { Domains = [new SelectorDomain { Key = "Not A Key" }] }, name: "bad-key"), AppErrorType.Validation, "Selector.Domains[0].Key selectors.domain_key_malformed");
        await RefusedAsync(Declaration(context, Fashion with { Domains = [new SelectorDomain { Key = "style-fashion", Except = ["sports"] }] }, name: "bad-except"), AppErrorType.Validation,
            "Selector.Domains[0].Except[0] selectors.exception_outside_domain");
        await RefusedAsync(Declaration(context, Fashion with { Topics = ["Not A Topic"] }, name: "bad-topic"), AppErrorType.Validation, "Selector.Topics[0] selectors.topic_malformed");
        await RefusedAsync(Declaration(context, Fashion with
        {
            ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { ContentSourceId = context.ContentSource, ContentPublisherId = Guid.NewGuid() }] },
        }, name: "two-ids"), AppErrorType.Validation, "Selector.ContentSources.Include[0] selectors.ref_target_count");
        await RefusedAsync(Declaration(context, Fashion with
        {
            ContentSources = new SelectorContentSources { Exclude = [new SelectorContentSourceRef { ContentSourceId = context.ContentSource, Context = new Dictionary<string, string> { ["a"] = "b" } }] },
        }, name: "exclude-context"), AppErrorType.Validation,
            "Selector.ContentSources.Exclude[0].Context selectors.excluded_ref_context");
        await RefusedAsync(Declaration(context, Fashion with
        {
            ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { ContentSourceId = Guid.NewGuid() }] },
        }, name: "foreign-source"), AppErrorType.Validation);
        await RefusedAsync(Declaration(context, Fashion, name: "foreign-tenant") with { TenantId = Guid.NewGuid() }, AppErrorType.NotFound);
        await RefusedAsync(new SubscriptionDeclaration { TenantId = context.Tenant, PipelineId = context.Pipeline, Name = "channel-with-a-name" },
            AppErrorType.Validation, "Name subscriptions.name_without_selector");
        await RefusedAsync(new SubscriptionDeclaration { TenantId = context.Tenant}, AppErrorType.Validation, "PipelineId subscriptions.pipeline_required");

        (await Delivery.GetAllSubscriptionsAsync(context.Tenant)).ValueOrThrow().Should().ContainSingle().Which.Id.Should().Be(valid.Id);
    }

    /// <summary>A selector change refuses a bad window, rule, reference or subscription and writes nothing.</summary>
    [Fact]
    public async Task SetSelector_ShouldRefuseInvalidUpdates()
    {
        var context = await ContextAsync();
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion))).ValueOrThrow();
        var channel = (await Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = context.Tenant, PipelineId = context.Pipeline })).ValueOrThrow();
        var now = Clock.UtcNow;

        await UpdateRefusedAsync(subscription.Id, new SelectorUpdate { Selector = Sports, WindowSinceUtc = now.AddDays(-SelectorRules.MaxWindowDays - 1) }, AppErrorType.Validation,
            "WindowSinceUtc subscriptions.window_too_old");
        await UpdateRefusedAsync(subscription.Id, new SelectorUpdate { Selector = Sports, WindowSinceUtc = now.AddHours(1) }, AppErrorType.Validation, "WindowSinceUtc subscriptions.window_in_future");
        await UpdateRefusedAsync(subscription.Id, new SelectorUpdate { Selector = Sports with { SubjectTypes = [(SubjectType)99] } }, AppErrorType.Validation);
        await UpdateRefusedAsync(Guid.NewGuid(), new SelectorUpdate { Selector = Sports }, AppErrorType.NotFound);
        await UpdateRefusedAsync(channel.Id, new SelectorUpdate { Selector = Sports }, AppErrorType.Validation);

        (await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Archived)).ValueOrThrow();

        await UpdateRefusedAsync(subscription.Id, new SelectorUpdate { Selector = Sports }, AppErrorType.Conflict);

        var stored = (await Delivery.GetSubscriptionAsync(subscription.Id)).ValueOrThrow();

        stored.SelectorVersion.Should().Be(1);
        stored.Selector.Should().BeEquivalentTo(Fashion);
    }

    /// <summary>A selector change refuses a changer's name over 200 characters and keeps one of 200.</summary>
    [Fact]
    public async Task SetSelector_ShouldRefuseAnOverlongUpdatedBy()
    {
        if (!IsKeepingTheGivenUpdatedBy) return;

        var context = await ContextAsync();
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion))).ValueOrThrow();

        await UpdateRefusedAsync(subscription.Id, new SelectorUpdate { Selector = Sports, UpdatedBy = new string('x', 201) }, AppErrorType.Validation,
            "UpdatedBy subscriptions.updated_by_too_long");

        (await Delivery.GetSubscriptionAsync(subscription.Id)).ValueOrThrow().SelectorVersion.Should().Be(1);
        (await Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports, UpdatedBy = new string('x', 200) })).ValueOrThrow()
            .Subscription.SelectorVersion.Should().Be(2);
    }

    /// <summary>A subscription moves between active and suspended and delivers only while active.</summary>
    [Fact]
    public async Task SetState_ShouldStopDelivery_WhenArchived_AndRefuseReactivation()
    {
        var context = await ContextAsync();
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion))).ValueOrThrow();
        var first = await SaveAsync(context, "first", FashionTags);

        (await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Suspended)).ValueOrThrow().Status.Should().Be(SubscriptionStatus.Suspended);

        await SaveAsync(context, "while-suspended", FashionTags);

        (await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Suspended)).ValueOrThrow().Status.Should().Be(SubscriptionStatus.Suspended);
        (await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Active)).ValueOrThrow().Status.Should().Be(SubscriptionStatus.Active);

        var resumed = await SaveAsync(context, "resumed", FashionTags);

        (await PollAsync(subscription.Id, page => page.Data.Count >= 2)).Data.Select(item => item.PostId).Should().Equal(first.Post.Id, resumed.Post.Id);

        (await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Archived)).ValueOrThrow().Status.Should().Be(SubscriptionStatus.Archived);

        await SaveAsync(context, "after-archive", FashionTags);

        (await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Archived)).ValueOrThrow().Status.Should().Be(SubscriptionStatus.Archived);
        (await Delivery.PullAsync(subscription.Id)).ValueOrThrow().Data.Should().HaveCount(2);
        Error(await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Active)).Type.Should().Be(AppErrorType.Conflict);
        Error(await Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Suspended)).Type.Should().Be(AppErrorType.Conflict);
        Error(await Delivery.SetStateAsync(Guid.NewGuid(), SubscriptionStatus.Active)).Type.Should().Be(AppErrorType.NotFound);
        Error(await Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports })).Type.Should().Be(AppErrorType.Conflict);
        Error(await Delivery.SetSelectorAsync(Guid.NewGuid(), new SelectorUpdate { Selector = Sports })).Type.Should().Be(AppErrorType.NotFound);
        (await Delivery.GetSubscriptionAsync(subscription.Id)).ValueOrThrow().SelectorVersion.Should().Be(1);

        var channel = (await Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = context.Tenant, PipelineId = context.Pipeline })).ValueOrThrow();

        Error(await Delivery.SetSelectorAsync(channel.Id, new SelectorUpdate { Selector = Sports })).Type.Should().Be(AppErrorType.Validation);

        var again = (await Delivery.SubscribeAsync(Declaration(context, Sports))).ValueOrThrow();

        again.Name.Should().Be(SubscriptionName, "an archived subscription frees its name");
    }

    /// <summary>A post that may be gone is still backfilled, with its status, and its return is delivered.</summary>
    [Fact]
    public async Task Backfill_ShouldIncludeASuspectPost()
    {
        var context = await ContextAsync();
        var saved = await SaveAsync(context, "suspect", FashionTags);
        await ObserveAsync(context, "suspect", LinkSignalType.StrongNegative, "direct_404", PostStatus.Suspect);

        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion))).ValueOrThrow();
        await ObserveAsync(context, "suspect", LinkSignalType.Present, "seen_again", PostStatus.Live);

        var page = await PollAsync(subscription.Id, page => page.Data.Count >= 2);

        page.Data.Select(item => (item.PostId, item.Type, item.Reason)).Should()
            .Equal((saved.Post.Id, DeliveryEventType.PostNew, "backfill"), (saved.Post.Id, DeliveryEventType.LinkState, "ingest"));
        page.Data.Select(item => item.Data!.Value.GetProperty("status").GetString()).Should().Equal("suspect", "live");
    }

    /// <summary>A selector change also reaches a post that may be gone, but not one that is.</summary>
    [Fact]
    public async Task SetSelector_ShouldIncludeASuspectPost_AndLeaveAGoneOne()
    {
        var context = await ContextAsync();
        var suspect = await SaveAsync(context, "suspect", SportsTags);
        await SaveAsync(context, "gone", SportsTags);
        await ObserveAsync(context, "suspect", LinkSignalType.StrongNegative, "direct_404", PostStatus.Suspect);
        await ObserveAsync(context, "gone", LinkSignalType.StrongNegative, "direct_410", PostStatus.Gone);
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion))).ValueOrThrow();

        (await Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports })).ValueOrThrow().NewMatches.Should().Be(1);

        (await PollAsync(subscription.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Which.PostId.Should().Be(suspect.Post.Id);
    }

    /// <summary>A post that was gone at subscribe time arrives as <c>post.new</c> when it comes back.</summary>
    [Fact]
    public async Task ObserveLink_ShouldSendPostNew_WhenAMatchingPostTheLogNeverHeldComesBack()
    {
        var context = await ContextAsync();
        var saved = await SaveAsync(context, "returning", FashionTags);
        await SaveAsync(context, "other", SportsTags);
        foreach (string key in new[] { "returning", "other" })
            await ObserveAsync(context, key, LinkSignalType.StrongNegative, "direct_410", PostStatus.Gone);
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion))).ValueOrThrow();

        (await Delivery.PullAsync(subscription.Id)).ValueOrThrow().Data.Should().BeEmpty("a gone post is not backfilled");

        foreach (string key in new[] { "other", "returning" })
            await ObserveAsync(context, key, LinkSignalType.Present, "seen_again", PostStatus.Live);

        var item = (await PollAsync(subscription.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Subject;

        (item.PostId, item.Type, item.Reason).Should().Be((saved.Post.Id, DeliveryEventType.PostNew, "ingest"));
        item.Match!.Clauses.Should().Equal("type:event", "domain:style-fashion");
        item.Data!.Value.GetProperty("status").GetString().Should().Be("live");
    }

    /// <summary>A check of one link tells a selector nothing new of a post that another link keeps live.</summary>
    [Fact]
    public async Task ObserveLink_ShouldSendNoPostNew_WhileAnotherLinkKeepsThePostLive()
    {
        var context = await ContextAsync();
        string origin = "urn:ad:" + context.Unique;
        var saved = await SaveAsync(context, "checked", FashionTags, origin: origin);
        (await SaveAsync(context, "standing", FashionTags, origin: origin)).Post.Id.Should().Be(saved.Post.Id);
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion) with { BackfillModeType = BackfillModeType.None })).ValueOrThrow();

        foreach (var (signal, reason) in new[]
        {
            (LinkSignalType.StrongNegative, "direct_410"), (LinkSignalType.Present, "seen_again"),
            (LinkSignalType.StrongNegative, "direct_404"), (LinkSignalType.Present, "seen_again"),
        })
            await ObserveAsync(context, "checked", signal, reason, PostStatus.Live);
        var mark = await SaveAsync(context, "mark", FashionTags);

        (await PollAsync(subscription.Id, page => page.Data.Count >= 1)).Data.Select(item => (item.PostId, item.Type)).Should().Equal((mark.Post.Id, DeliveryEventType.PostNew));
    }

    /// <summary>An undone merge of two live posts announces the merged one alone; the survivor never left.</summary>
    [Fact]
    public async Task Unmerge_ShouldSendPostNew_OnlyOfThePostThatComesBack()
    {
        var context = await ContextAsync();
        var survivor = await SaveAsync(context, "survivor", FashionTags);
        var loser = await SaveAsync(context, "loser", FashionTags);
        var merge = (await Posts.MergeAsync(survivor.Post.Id, loser.Post.Id)).ValueOrThrow();
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion) with { BackfillModeType = BackfillModeType.None })).ValueOrThrow();

        (await Posts.UnmergeAsync(merge.Id)).ValueOrThrow();
        var mark = await SaveAsync(context, "mark", FashionTags);

        (await PollAsync(subscription.Id, page => page.Data.Count >= 2)).Data.Select(item => (item.PostId, item.Type))
            .Should().Equal((loser.Post.Id, DeliveryEventType.PostNew), (mark.Post.Id, DeliveryEventType.PostNew));
    }

    /// <summary>A write to a gone post reaches no selector that never held it; the post's return does.</summary>
    [Fact]
    public async Task SaveCapture_ShouldSendNothing_WhenAMatchingPostTheLogNeverHeldIsGone()
    {
        var context = await ContextAsync();
        var saved = await SaveAsync(context, "gone-text", SportsTags);
        var subscription = (await Delivery.SubscribeAsync(Declaration(context, Fashion))).ValueOrThrow();
        (await Posts.ObserveLinkAsync(context.ContentSource, new LinkObservation
        {
            ExternalKey = "gone-text", SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", ObservedAtUtc = Clock.UtcNow.AddMinutes(1),
        })).ValueOrThrow().Status.Should().Be(PostStatus.Gone);

        (await SaveAsync(context, "gone-text", FashionTags, revision: 1)).Post.Status.Should().Be(PostStatus.Gone, "its last text was read before the absence");
        await ObserveAsync(context, "gone-text", LinkSignalType.Present, "seen_again", PostStatus.Live);

        var item = (await PollAsync(subscription.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Subject;

        (item.PostId, item.Type).Should().Be((saved.Post.Id, DeliveryEventType.PostNew));
        item.Data!.Value.GetProperty("status").GetString().Should().Be("live");
    }

    private async Task ObserveAsync(
        Context context,
        string key,
        LinkSignalType signal,
        string reason,
        PostStatus expected)
    {
        (await Posts.ObserveLinkAsync(context.ContentSource, new LinkObservation { ExternalKey = key, SignalType = signal, Reason = reason })).ValueOrThrow().Status.Should().Be(expected);
    }

    private async Task<Context> ContextAsync()
    {
        var unique = Guid.NewGuid().ToString("N");
        var tenant = (await Registry.RegisterTenantAsync(new TenantRegistration { Slug = "selector-" + unique, Name = "Selector conformance" })).ValueOrThrow();
        var source = (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(unique + ".example", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(unique + ".example") },
        })).ValueOrThrow();
        var pipeline = (await Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source.Id,
            Schedules = [new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }, new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) }],
        })).ValueOrThrow();

        _ownContentSources.Add(source.Id);

        return new Context(unique, tenant.Id, source.Id, pipeline.Id);
    }

    private async Task<Guid> ContentSourceAsync(
        Context context,
        string name,
        OrganizationKey? publisherKey = null)
    {
        var id = (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web($"{name}.{context.Unique}.example", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = publisherKey ?? await Declarer.PublisherKeyAsync($"{name}.{context.Unique}.example") },
        })).ValueOrThrow().Id;
        _ownContentSources.Add(id);

        return id;
    }

    /// <summary>Saves a capture whose envelope carries <paramref name="tags"/> as its Layer 1 answer.</summary>
    private async Task<CaptureSaveResult> SaveAsync(
        Context context,
        string key,
        string[]? tags = null,
        int revision = 0,
        Guid? source = null,
        string? origin = null)
    {
        var projection = revision == 0 ? $"{key} {context.Unique}" : $"{key} {context.Unique} revision {revision}";
        var capture = new Capture
        {
            ExternalKey = key, Url = $"https://fixture.example/{context.Unique}/{key}", RequestUrl = $"https://fixture.example/{context.Unique}/{key}", FinalUrl = $"https://fixture.example/{context.Unique}/{key}",
            CapturedAtUtc = Clock.UtcNow.AddSeconds(revision), Body = Encoding.UTF8.GetBytes(projection), ContentProjection = projection,
            ContentType = "text/html", HttpStatus = 200, OriginKey = origin,
        };

        return (await Posts.SaveCaptureAsync(source ?? context.ContentSource, null, capture, new PostEnvelope
        {
            Type = PostType.Event, Title = $"Title of {key} {context.Unique}", Text = projection,
            Tags = [.. (tags ?? []).Select(tag => new PostTag { Tag = tag, TierLevel = ExtractionTierLevel.SmallModel })],
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        })).ValueOrThrow();
    }

    private async Task<CursorPage<DeliveryEvent>> PollAsync(
        Guid subscriptionId,
        Func<CursorPage<DeliveryEvent>, bool> ready,
        string? cursor = null,
        int limit = 100)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var page = (await Delivery.PullAsync(subscriptionId, cursor, limit)).ValueOrThrow();

            if (ready(page)) return page;
            if (elapsed.Elapsed > TimeSpan.FromSeconds(60)) throw new TimeoutException($"No awaited page within a minute; the last one held {page.Data.Count} events.");

            await Task.Delay(50);
        }
    }

    private async Task RefusedAsync(
        SubscriptionDeclaration declaration,
        AppErrorType type,
        params string[] fields)
    {
        var error = Error(await Delivery.SubscribeAsync(declaration));
        error.Type.Should().Be(type, $"a declaration named '{declaration.Name}' is refused");
        if (fields.Length > 0)
            error.ShouldName(fields);
    }

    private async Task UpdateRefusedAsync(
        Guid subscriptionId,
        SelectorUpdate update,
        AppErrorType type,
        params string[] fields)
    {
        var error = Error(await Delivery.SetSelectorAsync(subscriptionId, update));
        error.Type.Should().Be(type);
        if (fields.Length > 0)
            error.ShouldName(fields);
    }

    private static SubscriptionDeclaration Declaration(
        Context context,
        SubscriptionSelector selector,
        string? name = SubscriptionName)
    {
        return new()
        {
            TenantId = context.Tenant, Name = name, Selector = selector,
            Context = new Dictionary<string, string> { ["catalog"] = "events-fashion" },
        };
    }

    private static string Item(
        Guid postId,
        int revision,
        DeliveryEventType type,
        string suffix = "")
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{postId:N}:{revision}:{JsonSerializer.SerializeToElement(type).GetString()}{suffix}"))).ToLowerInvariant();
    }

    private static AppError Error<T>(Result<T> result) where T : notnull
    {
        return result is Result<T>.Failure failure ? failure.Error : throw new Xunit.Sdk.XunitException("Expected failure.");
    }

    private sealed record Context(
        string Unique,
        Guid Tenant,
        Guid ContentSource,
        Guid Pipeline);
}
