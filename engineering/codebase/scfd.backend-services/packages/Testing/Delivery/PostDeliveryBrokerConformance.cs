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
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using Xunit;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;

/// <summary>Specifies post and pull behavior shared by the in-process module, HTTP form and consumer fakes.</summary>
public abstract class PostDeliveryBrokerConformance
{
    /// <summary>Gets the registry that creates each case's isolated tenant and sources.</summary>
    protected abstract IRegistrationBroker Registry { get; }

    /// <summary>Gets the declarations the suite seeds its sources through: no contract call registers one.</summary>
    protected abstract IContentSourceDeclarer Declarer { get; }
    /// <summary>Gets the post implementation under test.</summary>
    protected abstract IPostBroker Posts { get; }
    /// <summary>Gets the delivery implementation under test.</summary>
    protected abstract IDeliveryBroker Delivery { get; }
    /// <summary>Gets the implementation's clock.</summary>
    protected abstract TimeProvider Clock { get; }

    /// <summary>Gets what a role that is no member is refused as; a client that cannot write one never sends it.</summary>
    protected virtual AppErrorType UnknownRoleRefusal => AppErrorType.Validation;

    /// <summary>Gets a filter that passes every post and ignores tag-only updates; each host registers it.</summary>
    public static IDeliveryPostFilter TagQuietFilter { get; } = new QuietFilter();
    /// <summary>Stores a finished run of a pipeline, as a worker leaves it, and returns its id.</summary>
    /// <param name="contentSourceId">The pipeline's source.</param>
    /// <param name="pipelineId">The pipeline.</param>
    /// <param name="type">What the run did.</param>
    protected abstract Task<Guid> AddRunAsync(Guid contentSourceId, Guid pipelineId, WorkType type);
    /// <summary>Stores a tag answer for a post, as the tag pass does.</summary>
    /// <param name="postId">The post.</param>
    protected abstract Task AnswerTagsAsync(Guid postId);

    /// <summary>A repeated capture neither increments the post nor appends another delivery.</summary>
    [Fact]
    public async Task SaveCapture_ShouldRemainIdempotent_WhenRepeated()
    {
        var context = await ContextAsync();
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context)));
        var capture = Capture("one");
        var first = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Original")));
        var repeated = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Original")));

        repeated.Post.Id.Should().Be(first.Post.Id); repeated.Post.Revision.Should().Be(first.Post.Revision);
        repeated.IsUpdated.Should().BeFalse(); repeated.CaptureId.Should().BeNull();

        var events = await PollAsync(subscription.Id, page => page.Data.Count == 1);

        events.Data.Should().ContainSingle(); events.Data[0].Type.Should().Be(DeliveryEventType.PostNew);
    }

    /// <summary>A pull cursor replays stable events while payloads retain their event revisions.</summary>
    [Fact]
    public async Task Pull_ShouldResumeStablePayloads_WhenThePostAdvances()
    {
        var context = await ContextAsync();
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context)));
        var capture = Capture("one");
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Original")));
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null,
            capture with { ContentProjection = "Changed content", CapturedAtUtc = capture.CapturedAtUtc.AddSeconds(1) }, Envelope("Changed")));
        var first = await PollAsync(subscription.Id, page => page.HasMore, limit: 1);

        first.Data.Should().ContainSingle(); first.HasMore.Should().BeTrue(); first.Data[0].Revision.Should().Be(1);
        first.Data[0].Data!.Value.GetProperty("base").GetProperty("title").GetString().Should().Be("Original");

        var second = await PollAsync(subscription.Id, page => page.Data.Count == 1, first.Next, 1);

        second.Data[0].Revision.Should().Be(2);
        second.Data[0].Data!.Value.GetProperty("base").GetProperty("title").GetString().Should().Be("Changed");

        var replay = Value(await Delivery.PullAsync(subscription.Id, limit: 1));

        replay.Data[0].EventId.Should().Be(first.Data[0].EventId);

        var empty = Value(await Delivery.PullAsync(subscription.Id, second.Next));

        empty.Data.Should().BeEmpty(); empty.Next.Should().Be(second.Next);
    }

    /// <summary>A held post re-extracted into an article its filter rejects sends one <c>post.unmatched</c>.</summary>
    [Fact]
    public async Task Pull_ShouldSendUnmatchedOnce_WhenAHeldPostStopsMatching()
    {
        var context = await ContextAsync();
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context) with { FilterKey = "tag:fashion" }));
        var capture = Capture("unmatched");
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture,
            Envelope("Fashion fair") with { SourceTags = ["fashion"] }));
        foreach (var (second, title, tagged) in new[] { (1, "Fair report", false), (2, "Fair report, corrected", false), (3, "Fashion fair, new dates", true) })
            Value(await Posts.SaveCaptureAsync(context.ContentSource, null,
                capture with { ContentProjection = title, CapturedAtUtc = capture.CapturedAtUtc.AddSeconds(second) },
                Envelope(title) with { Type = tagged ? PostType.Event : PostType.News, SourceTags = tagged ? ["fashion"] : [] }));

        var page = await PollAsync(subscription.Id, page => page.Data.Count >= 3);

        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostUnmatched, DeliveryEventType.PostChanged);
        page.Data.Should().OnlyContain(item => item.PostId == saved.Post.Id);
        page.Data.Select(item => item.Revision).Should().Equal(1, 2, 4);
        page.Data[1].Data!.Value.GetProperty("base").GetProperty("title").GetString().Should().Be("Fair report");
    }

    /// <summary>Source-local links with the same declared origin resolve to one post with field provenance.</summary>
    [Fact]
    public async Task SaveCapture_ShouldShareOnePost_WhenOriginsAgree()
    {
        var context = await ContextAsync();
        var origin = "urn:event:" + Guid.NewGuid().ToString("N");
        var first = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Capture("one") with { OriginKey = origin }, Envelope("One")));
        var second = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Capture("two") with { OriginKey = origin }, Envelope("Two")));

        second.Post.Id.Should().Be(first.Post.Id); second.Post.Links.Should().HaveCount(2);
        second.Post.FieldSources.Should().ContainKey("title");
        second.Post.Links.Select(link => link.Id).Should().Contain(second.Post.FieldSources["title"]);
    }

    /// <summary>Links whose URLs differ only by their fragment are one page, so they share a post.</summary>
    [Fact]
    public async Task SaveCapture_ShouldShareOnePost_WhenUrlsDifferOnlyByTheirFragment()
    {
        var context = await ContextAsync();
        var page = Capture("page");
        var first = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, page, Envelope("Page")));
        var second = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Capture("anchored") with { Url = page.Url + "#comments" }, Envelope("Anchored")));

        second.Post.Id.Should().Be(first.Post.Id); second.Post.Links.Should().HaveCount(2);
    }

    /// <summary>One text under two post types is two posts; under the same type it stays one.</summary>
    [Fact]
    public async Task SaveCapture_ShouldKeepEqualTextsApart_WhenTheirPostTypesDiffer()
    {
        var context = await ContextAsync();
        string text = $"The autumn market returns to the old square with forty stalls, music and a workshop for children. {run}";
        async Task<Guid> SaveAsync(string key, PostType type) => Value(await Posts.SaveCaptureAsync(context.ContentSource, null,
            Capture(key) with { ContentProjection = text }, Envelope(text) with { Type = type })).Post.Id;

        var announcement = await SaveAsync("announcement", PostType.Event);
        var report = await SaveAsync("report", PostType.News);
        var repost = await SaveAsync("repost", PostType.Event);

        report.Should().NotBe(announcement);
        repost.Should().Be(announcement);
    }

    /// <summary>One text that states another date, price or contact is another post; an equal repost is not.</summary>
    [Fact]
    public async Task SaveCapture_ShouldKeepEqualTextsApart_WhenTheirDatesPricesOrContactsDiffer()
    {
        var context = await ContextAsync();
        string text = $"The community choir rehearses in the old library hall and welcomes new voices of any age. {run}";
        async Task<Guid> SaveAsync(string key, string day = "2026-11-05", decimal price = 500, string phone = "+998901112233") =>
            Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Capture(key) with { ContentProjection = text }, Envelope(text) with
            {
                Dates = [new() { RoleType = DateRoleType.Start, Value = day, PrecisionLevel = DatePrecisionLevel.Day }],
                Prices = [new() { Amount = price, Currency = "UZS" }],
                Contacts = [new() { Type = ContactType.Phone, Value = phone }],
            })).Post.Id;

        var first = await SaveAsync("first");
        var otherDate = await SaveAsync("other-date", day: "2026-11-12");
        var otherPrice = await SaveAsync("other-price", price: 600);
        var otherPhone = await SaveAsync("other-phone", phone: "+998909998877");
        var repost = await SaveAsync("repost");

        new[] { first, otherDate, otherPrice, otherPhone }.Should().OnlyHaveUniqueItems("each states something the others do not");
        repost.Should().Be(first);
    }

    /// <summary>A part or a reply has a post of its own, and no later link with its text joins it.</summary>
    /// <param name="role">The role of the link that shares the text.</param>
    [Theory]
    [InlineData(LinkRoleType.Part)]
    [InlineData(LinkRoleType.Reply)]
    public async Task SaveCapture_ShouldKeepAPartOrAReplyApart_WhenItsTextIsEqual(LinkRoleType role)
    {
        var context = await ContextAsync();
        string text = $"The autumn market returns to the old square with forty stalls, music and a workshop for children. {run}";
        async Task<Guid> SaveAsync(string key, LinkRoleType roleType) => Value(await Posts.SaveCaptureAsync(context.ContentSource, null,
            Capture(key) with { ContentProjection = text, RoleType = roleType }, Envelope(text))).Post.Id;

        var post = await SaveAsync("post", LinkRoleType.Primary);
        var other = await SaveAsync("other", role);
        var repost = await SaveAsync("repost", LinkRoleType.Copy);

        other.Should().NotBe(post);
        repost.Should().Be(post);
    }

    /// <summary>A post's own text joins another page of it; a short text does not.</summary>
    [Fact]
    public async Task SaveCapture_ShouldShareOnePost_WhenTheTextIsEqualAndThePagesWrapItDifferently()
    {
        var context = await ContextAsync();
        string full = $"The community garden opens its gates on Sunday with seed swaps, soup and a tour of the beds. {run}";
        string brief = $"Seed swap {run[..8]}";
        async Task<Guid> SaveAsync(string key, string text) => Value(await Posts.SaveCaptureAsync(context.ContentSource, null,
            Capture(key) with { ContentProjection = $"{key}: {text}" }, Envelope(text))).Post.Id;

        (await SaveAsync("garden-board", full)).Should().Be(await SaveAsync("garden-feed", full));
        (await SaveAsync("swap-board", brief)).Should().NotBe(await SaveAsync("swap-feed", brief));
    }

    /// <summary>A post keeps the text of each language a link of it still reads, and joins by any of them.</summary>
    [Fact]
    public async Task SaveCapture_ShouldShareOnePost_WhenThePostHoldsTheTextInAnotherLanguage()
    {
        var context = await ContextAsync();
        var english = $"Two-room flat for rent near the central park, furnished, long term only, call after six. {run}";
        var uzbek = $"Markaziy bog' yonida ikki xonali kvartira ijaraga beriladi, mebeli bilan, uzoq muddatga. {run}";
        var origin = "urn:ad:" + Guid.NewGuid().ToString("N");
        PostEnvelope In(string code, string text) => Envelope(text) with { Language = new PostLanguage { Code = code } };
        var first = Value(await Posts.SaveCaptureAsync(context.ContentSource, null,
            Capture("in-english") with { OriginKey = origin, ContentProjection = english }, In("en", english)));
        var second = Value(await Posts.SaveCaptureAsync(context.ContentSource, null,
            Later(Capture("in-uzbek") with { OriginKey = origin }, uzbek), In("uz", uzbek)));
        (second.Post.Id, second.Post.Base.Language!.Code).Should().Be((first.Post.Id, "uz"), "the newer reading is the post's text");

        var copy = Value(await Posts.SaveCaptureAsync(context.ContentSource, null,
            Capture("english-copy") with { ContentProjection = "copy: " + english }, In("en", english)));

        copy.Post.Id.Should().Be(first.Post.Id);
    }

    /// <summary>An unchanged capture brings its media and source warnings to the post, with no new revision.</summary>
    [Fact]
    public async Task SaveCapture_ShouldRefreshItsEvidence_WhenTheContentIsUnchanged()
    {
        var context = await ContextAsync();
        var capture = Capture("evidence");
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Evidence")));

        foreach (var (minute, image) in new[] { (1, "first"), (2, "second") })
        {
            var repeated = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(minute) },
                Envelope("Evidence") with { Media = [new() { Type = MediaType.Image, Url = $"https://fixture.example/{run}/{image}.jpg" }], Flags = [$"source_warning:{image}"] }));

            repeated.IsUpdated.Should().BeFalse(); repeated.Post.Revision.Should().Be(saved.Post.Revision);
            repeated.Post.Base.Media.Should().ContainSingle().Which.Url.Should().EndWith($"/{image}.jpg");
            repeated.Post.FieldSources["media"].Should().Be(saved.LinkId);
        }

        await AnswerTagsAsync(saved.Post.Id);

        Value(await Posts.GetPostAsync(saved.Post.Id)).Base.Flags.Should().Equal("source_warning:second");
    }

    /// <summary>A new link does not join posts that were unmerged, though it matches one of them.</summary>
    [Fact]
    public async Task SaveCapture_ShouldStartAPost_WhenItsOnlyMatchWasUnmerged()
    {
        var context = await ContextAsync();
        var kept = Capture("kept");
        var first = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, kept, Envelope("Kept")));
        var second = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Capture("parted"), Envelope("Parted")));
        var merge = Value(await Posts.MergeAsync(first.Post.Id, second.Post.Id));
        Value(await Posts.UnmergeAsync(merge.Id));

        var third = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Capture("third") with { Url = kept.Url }, Envelope("Third")));

        third.Post.Id.Should().NotBe(first.Post.Id).And.NotBe(second.Post.Id);
    }

    /// <summary>Merging an unmerged pair once more lifts what kept the two apart.</summary>
    [Fact]
    public async Task SaveCapture_ShouldJoinThePost_WhenItsUnmergedPairWasMergedAgain()
    {
        var context = await ContextAsync();
        var kept = Capture("kept-twice");
        var first = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, kept, Envelope("Kept twice")));
        var second = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Capture("parted-twice"), Envelope("Parted twice")));
        Value(await Posts.UnmergeAsync(Value(await Posts.MergeAsync(first.Post.Id, second.Post.Id)).Id));
        Value(await Posts.MergeAsync(first.Post.Id, second.Post.Id));

        var third = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Capture("third-twice") with { Url = kept.Url }, Envelope("Third twice")));

        third.Post.Id.Should().Be(first.Post.Id);
    }

    /// <summary>A link's latest check names the run that made it and what that run did.</summary>
    [Fact]
    public async Task ObserveLink_ShouldNameTheRunAndItsType_WhenARunCheckedTheLink()
    {
        var context = await ContextAsync();
        var capture = Capture("checked-by-run");
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Checked by run")));
        var check = await AddRunAsync(context.ContentSource, context.Pipeline, WorkType.Check);

        var link = Value(await Posts.ObserveLinkAsync(context.ContentSource, SeenAgain(capture), check)).Links.Should().ContainSingle().Subject;

        (link.LastCheckRunId, link.LastCheckRunType).Should().Be(((Guid?)check, (WorkType?)WorkType.Check));
    }

    /// <summary>An observation with a blank key is refused as invalid, not looked up.</summary>
    [Fact]
    public async Task ObserveLink_ShouldFailValidation_WhenTheKeyIsBlank()
    {
        var context = await ContextAsync();
        var blank = new LinkObservation { ExternalKey = " ", SignalType = LinkSignalType.Present, Reason = "seen_again" };

        Error(await Posts.ObserveLinkAsync(context.ContentSource, blank)).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A capture whose role is no member is refused, not stored.</summary>
    [Fact]
    public async Task SaveCapture_ShouldBeRefused_WhenTheRoleIsNoMember()
    {
        var context = await ContextAsync();
        var capture = Capture("no-role") with { RoleType = (LinkRoleType)99 };

        Error(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("No role"))).Type.Should().Be(UnknownRoleRefusal);
    }

    /// <summary>A capture cannot name a run of another source.</summary>
    [Fact]
    public async Task SaveCapture_ShouldRefuseARun_WhenItBelongsToAnotherSource()
    {
        var context = await ContextAsync();
        var other = await ContextAsync();
        var foreign = await AddRunAsync(other.ContentSource, other.Pipeline, WorkType.Capture);

        Error(await Posts.SaveCaptureAsync(context.ContentSource, foreign, Capture("foreign"), Envelope("Foreign"))).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>An observation cannot name a run of another source, and moves nothing.</summary>
    [Fact]
    public async Task ObserveLink_ShouldRefuseARun_WhenItBelongsToAnotherSource()
    {
        var context = await ContextAsync();
        var other = await ContextAsync();
        var capture = Capture("observed");
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Observed")));
        var foreign = await AddRunAsync(other.ContentSource, other.Pipeline, WorkType.Check);

        Error(await Posts.ObserveLinkAsync(context.ContentSource, Missing(capture), foreign)).Type.Should().Be(AppErrorType.Validation);
        Value(await Posts.GetPostAsync(saved.Post.Id)).Status.Should().Be(PostStatus.Live);
    }

    /// <summary>A merge can restore its original links without destroying either post identity.</summary>
    [Fact]
    public async Task Unmerge_ShouldRestoreLinkMembership_WhenTheMergeWasWrong()
    {
        var context = await ContextAsync();
        var first = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Capture("first"), Envelope("First")));
        var second = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Capture("second"), Envelope("Second")));
        var merge = Value(await Posts.MergeAsync(first.Post.Id, second.Post.Id));

        Value(await Posts.GetPostAsync(first.Post.Id)).Links.Should().HaveCount(2);
        Value(await Posts.UnmergeAsync(merge.Id)).IsUndone.Should().BeTrue();
        Value(await Posts.GetPostAsync(first.Post.Id)).Links.Should().ContainSingle();
        Value(await Posts.GetPostAsync(second.Post.Id)).Links.Should().ContainSingle();
        Value(await Posts.UnmergeAsync(merge.Id)).IsUndone.Should().BeTrue();
    }

    /// <summary>Direct absence needs another check, while old captured evidence cannot revive a missing post.</summary>
    [Fact]
    public async Task ObserveLink_ShouldRequireAnother404_WhenThePageDisappears()
    {
        var context = await ContextAsync();
        var capture = Capture("removed");
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Removed")));
        var missing = new LinkObservation { ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_404", HttpStatus = 404 };
        Value(await Posts.ObserveLinkAsync(context.ContentSource, missing)).Status.Should().Be(PostStatus.Suspect);
        Value(await Posts.ObserveLinkAsync(context.ContentSource, missing)).Status.Should().Be(PostStatus.Gone);
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Removed"))).Post.Status.Should().Be(PostStatus.Gone);
    }

    /// <summary>A gone post returns on a capture newer than its gone state; an older one keeps it gone.</summary>
    [Fact]
    public async Task SaveCapture_ShouldRelistAGonePost_WhenANewerCaptureArrives()
    {
        var context = await ContextAsync();
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context)));
        var capture = Capture("relisted");
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Relisted")));
        var missing = new LinkObservation { ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_404", HttpStatus = 404 };

        Value(await Posts.ObserveLinkAsync(context.ContentSource, missing)).Status.Should().Be(PostStatus.Suspect);
        Value(await Posts.ObserveLinkAsync(context.ContentSource, missing)).Status.Should().Be(PostStatus.Gone);

        var stale = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture with { ContentProjection = "Stale copy" }, Envelope("Stale copy")));

        stale.IsUpdated.Should().BeFalse(); stale.Post.Status.Should().Be(PostStatus.Gone);

        var newer = capture with { CapturedAtUtc = Clock.GetUtcNow().ToUniversalTime().AddMinutes(1) };
        var relisted = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, newer, Envelope("Relisted")));

        relisted.Post.Id.Should().Be(saved.Post.Id); relisted.IsUpdated.Should().BeFalse();
        relisted.Post.Status.Should().Be(PostStatus.Live);
        relisted.Post.Links.Should().ContainSingle().Which.Status.Should().Be(LinkStatus.Relisted);
        Value(await Posts.GetPostAsync(saved.Post.Id)).Status.Should().Be(PostStatus.Live);

        var page = await PollAsync(subscription.Id, page => page.Data.Count >= 4);

        page.Data.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.LinkState, DeliveryEventType.LinkState, DeliveryEventType.PostChanged);
        page.Data.Select(item => item.Data!.Value.GetProperty("status").GetString()).Should().Equal("live", "suspect", "gone", "live");
        page.Data.Should().OnlyContain(item => item.PostId == saved.Post.Id);
    }

    /// <summary>A page read before the link was found gone does not bring it back, whenever it is stored.</summary>
    [Fact]
    public async Task ObserveLink_ShouldNotReviveAGoneLink_WhenItsPageWasReadBefore()
    {
        var context = await ContextAsync();
        var capture = Capture("late-present");
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Late present")));
        Value(await Posts.ObserveLinkAsync(context.ContentSource, Gone(capture, minutes: 10))).Status.Should().Be(PostStatus.Gone);

        var late = capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(5) };
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, late, Envelope("Late present")));
        var observed = Value(await Posts.ObserveLinkAsync(context.ContentSource, Present(late)));

        observed.Status.Should().Be(PostStatus.Gone);
        observed.Links.Should().ContainSingle().Which.Status.Should().Be(LinkStatus.Gone);
        observed.Revision.Should().Be(saved.Post.Revision);
        observed.Links[0].LastCheckOutcomeType.Should().Be(LinkSignalType.StrongNegative);
        observed.Links[0].LastCheckHttpStatus.Should().Be(410);
        observed.Links[0].CheckCount.Should().Be(1);
    }

    /// <summary>An absence read before the newest capture leaves the link live, whenever it is stored.</summary>
    [Fact]
    public async Task ObserveLink_ShouldNotMarkGone_WhenANewerCaptureExists()
    {
        var context = await ContextAsync();
        var capture = Capture("late-gone");
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(10) }, Envelope("Late gone")));

        var observed = Value(await Posts.ObserveLinkAsync(context.ContentSource, Gone(capture, minutes: 5)));

        observed.Status.Should().Be(PostStatus.Live);
        observed.Revision.Should().Be(saved.Post.Revision);
        var link = observed.Links.Should().ContainSingle().Subject;
        link.Status.Should().Be(LinkStatus.Live);
        link.CheckCount.Should().Be(0);
        link.LastCheckedAtUtc.Should().BeNull();
        link.LastCheckHttpStatus.Should().BeNull("evidence the link did not take is not its latest check");
        link.NextCheckEligibleAtUtc.Should().Be(saved.Post.Links[0].NextCheckEligibleAtUtc);
    }

    /// <summary>A page read after the link was found gone brings it back, by the time of both reads.</summary>
    [Fact]
    public async Task SaveCapture_ShouldRestoreAGoneLink_WhenItsPageWasReadAfterTheAbsence()
    {
        var context = await ContextAsync();
        var capture = Capture("read-after");
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(-20) }, Envelope("Read after")));
        Value(await Posts.ObserveLinkAsync(context.ContentSource, Gone(capture, minutes: -10))).Status.Should().Be(PostStatus.Gone);

        var restored = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(-5) }, Envelope("Read after")));

        restored.Post.Status.Should().Be(PostStatus.Live);
        restored.Post.Links.Should().ContainSingle().Which.Status.Should().Be(LinkStatus.Relisted);
    }

    /// <summary>A capture and the observation of its own read restore a gone link in one revision.</summary>
    [Fact]
    public async Task ObserveLink_ShouldKeepTheRestoredState_WhenItCarriesTheTimeOfTheSavedRead()
    {
        var context = await ContextAsync();
        var capture = Capture("one-restore");
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("One restore")));
        var gone = Value(await Posts.ObserveLinkAsync(context.ContentSource, Gone(capture, minutes: 5)));

        // Ticks below a microsecond, which PostgreSQL does not keep.
        var read = capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(10).AddTicks(7) };
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, read, Envelope("One restore"))).Post.Revision.Should().Be(gone.Revision + 1);
        var observed = Value(await Posts.ObserveLinkAsync(context.ContentSource, Present(read)));

        observed.Revision.Should().Be(gone.Revision + 1);
        var link = observed.Links.Should().ContainSingle().Subject;
        link.Status.Should().Be(LinkStatus.Relisted);
        link.CheckCount.Should().Be(2, "the read is recorded as a check of the link");
        link.LastCheckOutcomeType.Should().Be(LinkSignalType.Present);

        Value(await Posts.ObserveLinkAsync(context.ContentSource, Present(read) with { ObservedAtUtc = read.CapturedAtUtc.AddMinutes(1) }))
            .Links[0].Status.Should().Be(LinkStatus.Live, "a later sighting settles the return");
    }

    /// <summary>One absence sent twice counts as one check, so the link stays suspect.</summary>
    [Fact]
    public async Task ObserveLink_ShouldCountOneAbsence_WhenTheSameReadIsSentTwice()
    {
        var context = await ContextAsync();
        var capture = Capture("sent-twice");
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Sent twice")));
        var missing = Gone(capture, minutes: 5) with { Reason = "direct_404", HttpStatus = 404 };

        Value(await Posts.ObserveLinkAsync(context.ContentSource, missing)).Status.Should().Be(PostStatus.Suspect);
        Value(await Posts.ObserveLinkAsync(context.ContentSource, missing)).Status.Should().Be(PostStatus.Suspect);
        Value(await Posts.ObserveLinkAsync(context.ContentSource, missing with { ObservedAtUtc = missing.ObservedAtUtc!.Value.AddMinutes(5) }))
            .Status.Should().Be(PostStatus.Gone);
    }

    /// <summary>An observation time outside UTC is refused.</summary>
    [Fact]
    public async Task ObserveLink_ShouldRefuseALocalTime()
    {
        var context = await ContextAsync();
        var capture = Capture("local-time");
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Local time")));

        Error(await Posts.ObserveLinkAsync(context.ContentSource,
            Present(capture) with { ObservedAtUtc = capture.CapturedAtUtc.ToOffset(TimeSpan.FromHours(5)) })).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>An observation dated far ahead of the store's clock is refused; a clock a little ahead is fine.</summary>
    [Fact]
    public async Task ObserveLink_ShouldRefuseATimeFarAheadOfTheStoresClock()
    {
        var context = await ContextAsync();
        var capture = Capture("ahead");
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Ahead")));
        LinkObservation Ahead(double minutes) => Gone(capture, minutes: 0) with { ObservedAtUtc = Clock.GetUtcNow().ToUniversalTime().AddMinutes(minutes) };

        var refused = Error(await Posts.ObserveLinkAsync(context.ContentSource, Ahead(minutes: 6)));

        refused.Type.Should().Be(AppErrorType.Validation);
        refused.Message.Should().Be("ObservedAtUtc is more than 5 minutes ahead of the store's clock.");
        Value(await Posts.ObserveLinkAsync(context.ContentSource, Ahead(minutes: 4))).Status.Should().Be(PostStatus.Gone, "the refused one left nothing behind");
    }

    /// <summary>An older read never replaces a newer one, though the newer one found nothing changed.</summary>
    [Fact]
    public async Task SaveCapture_ShouldIgnoreAnOlderCapture_WhenANewerUnchangedOneWasSaved()
    {
        var context = await ContextAsync();
        var capture = Capture("unchanged");
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Price 500")));
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(10) }, Envelope("Price 500")));

        var late = Value(await Posts.SaveCaptureAsync(context.ContentSource, null,
            capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(5), ContentProjection = "interim" }, Envelope("Price 700")));

        late.IsUpdated.Should().BeFalse(); late.CaptureId.Should().BeNull();
        late.Post.Revision.Should().Be(saved.Post.Revision);
        late.Post.Base.Title.Should().Be("Price 500");
    }

    /// <summary>A check that only saw the page does not outrank a changed text read before it.</summary>
    [Fact]
    public async Task SaveCapture_ShouldTakeTheNewestText_WhenOnlyACheckSawThePageLater()
    {
        var context = await ContextAsync();
        var capture = Capture("checked-later");
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Price 500")));
        Value(await Posts.ObserveLinkAsync(context.ContentSource, Present(capture) with { ObservedAtUtc = capture.CapturedAtUtc.AddMinutes(10) }));

        var late = Value(await Posts.SaveCaptureAsync(context.ContentSource, null,
            capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(5), ContentProjection = "changed" }, Envelope("Price 450")));

        late.IsUpdated.Should().BeTrue();
        late.Post.Base.Title.Should().Be("Price 450");
        late.Post.Links[0].LastSeenAtUtc.Should().Be(Stored(capture.CapturedAtUtc.AddMinutes(10)));
    }

    /// <summary>A gone post takes the last text read before its page disappeared and stays gone.</summary>
    [Fact]
    public async Task SaveCapture_ShouldKeepThePostGone_WhenItsLastTextIsStoredAfterTheAbsence()
    {
        var context = await ContextAsync();
        var capture = Capture("last-text");
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Price 500")));
        var missing = Gone(capture, minutes: 10) with { Reason = "direct_404", HttpStatus = 404 };
        Value(await Posts.ObserveLinkAsync(context.ContentSource, missing)).Status.Should().Be(PostStatus.Suspect);

        var last = capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(5), ContentProjection = "changed" };
        var late = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, last, Envelope("Price 450")));
        var replayed = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, last, Envelope("Price 450")));

        late.Post.Base.Title.Should().Be("Price 450");
        late.Post.Status.Should().Be(PostStatus.Suspect);
        late.Post.Links[0].LastSeenAtUtc.Should().Be(Stored(last.CapturedAtUtc));
        replayed.IsUpdated.Should().BeFalse(); replayed.Post.Revision.Should().Be(late.Post.Revision);
        Value(await Posts.ObserveLinkAsync(context.ContentSource, missing with { ObservedAtUtc = missing.ObservedAtUtc!.Value.AddMinutes(5) }))
            .Status.Should().Be(PostStatus.Gone, "the earlier read does not restart the count of absences");
    }

    /// <summary>A suspect link seen again is live; only a gone one counts as relisted.</summary>
    [Fact]
    public async Task SaveCapture_ShouldReturnASuspectLinkToLive()
    {
        var context = await ContextAsync();
        var capture = Capture("suspect");
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Suspect")));
        Value(await Posts.ObserveLinkAsync(context.ContentSource, Gone(capture, minutes: 5) with { Reason = "direct_404", HttpStatus = 404 }))
            .Status.Should().Be(PostStatus.Suspect);

        var seen = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(10) }, Envelope("Suspect")));

        seen.Post.Status.Should().Be(PostStatus.Live);
        seen.Post.Links.Should().ContainSingle().Which.Status.Should().Be(LinkStatus.Live);
    }

    /// <summary>A new post does not join one that only once held its text, in a language it has left.</summary>
    [Fact]
    public async Task SaveCapture_ShouldNotJoinAPost_ThatOnlyOnceHeldItsText()
    {
        var context = await ContextAsync();
        var former = $"Two-room flat for rent near the park, furnished, long term only, call after six in the evening. {run}";
        var current = $"Парк ёнида икки хонали квартира ижарага берилади, мебели билан, фақат узоқ муддатга. {run}";
        var capture = Capture("left-language") with { ContentProjection = former };
        var first = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope(former) with { Language = new PostLanguage { Code = "en" } }));
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(5), ContentProjection = current },
            Envelope(current) with { Language = new PostLanguage { Code = "uz" } })).Post.Id.Should().Be(first.Post.Id);

        var second = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Capture("new-ad") with { ContentProjection = former },
            Envelope(former) with { Language = new PostLanguage { Code = "en" } }));

        second.Post.Id.Should().NotBe(first.Post.Id);
    }

    /// <summary>A subscription can replay existing live posts when its consumer joins.</summary>
    [Fact]
    public async Task Subscribe_ShouldBackfillLivePosts_WhenConsumerJoins()
    {
        var context = await ContextAsync();
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Capture("existing"), Envelope("Existing")));
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context)));
        var page = await PollAsync(subscription.Id, page => page.Data.Count == 1);

        page.Data.Should().ContainSingle();
        page.Data[0].PostId.Should().Be(saved.Post.Id); page.Data[0].Reason.Should().Be("backfill");
        page.Data[0].Context["catalog"].Should().Be("fixture");
    }

    /// <summary>A second equal subscription is refused, so a request sent again after a lost answer adds none.</summary>
    [Fact]
    public async Task Subscribe_ShouldRefuseAnEqualSubscription_UntilTheFirstIsArchived()
    {
        var context = await ContextAsync();
        var declaration = Declaration(context) with { FilterKey = "tag:fashion", Context = new Dictionary<string, string> { ["catalog"] = "one", ["search"] = "flats" } };
        var held = Value(await Delivery.SubscribeAsync(declaration));

        Error(await Delivery.SubscribeAsync(declaration)).Type.Should().Be(AppErrorType.Conflict);
        Error(await Delivery.SubscribeAsync(declaration with { BackfillModeType = BackfillModeType.None })).Type
            .Should().Be(AppErrorType.Conflict, "the backfill only sets where a log starts");
        var neighbour = Value(await Registry.RegisterTenantAsync(new TenantRegistration { Slug = "posts-next-" + Guid.NewGuid().ToString("N"), Name = "Posts neighbour" }));
        Value(await Delivery.SubscribeAsync(declaration with { TenantId = neighbour.Id })).TenantId.Should().Be(neighbour.Id, "the first tenant's row is not its own");
        Value(await Delivery.SetStateAsync(held.Id, SubscriptionStatus.Suspended));
        Error(await Delivery.SubscribeAsync(declaration)).Type.Should().Be(AppErrorType.Conflict, "a suspended one can be turned on again");
        // Each of these receives something else, so it is a subscription of its own.
        foreach (var other in new[]
        {
            declaration with { FilterKey = null },
            declaration with { Schema = PostEnvelopeConstants.EventSchema },
            declaration with { Context = new Dictionary<string, string> { ["catalog"] = "one", ["search"] = "houses" } },
        })
            Value(await Delivery.SubscribeAsync(other)).Id.Should().NotBe(held.Id);
        Value(await Delivery.ListSubscriptionsAsync(context.Tenant)).Should().HaveCount(4);

        Value(await Delivery.SetStateAsync(held.Id, SubscriptionStatus.Archived));
        Value(await Delivery.SubscribeAsync(declaration)).Id.Should().NotBe(held.Id);
    }

    /// <summary>Opaque cursor ownership is checked by every form.</summary>
    [Fact]
    public async Task Read_ShouldRejectAnotherSubscriptionsCursor()
    {
        var context = await ContextAsync();
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Capture("private"), Envelope("Private")));

        Error(await Posts.GetPostAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);

        var first = Value(await Delivery.SubscribeAsync(Declaration(context)));
        var second = Value(await Delivery.SubscribeAsync(Declaration(context) with { Context = new Dictionary<string, string> { ["copy"] = "second" } }));
        var cursor = Value(await Delivery.PullAsync(first.Id)).Next;

        Error(await Delivery.PullAsync(second.Id, cursor)).Type.Should().Be(AppErrorType.Validation);
        Error(await Delivery.PullAsync(second.Id, limit: 0)).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>An unknown configured filter cannot silently turn into an unfiltered subscription.</summary>
    [Fact]
    public async Task Subscribe_ShouldRejectUnknownFilter_WhenTheHostHasNotRegisteredIt()
    {
        var context = await ContextAsync();

        Error(await Delivery.SubscribeAsync(Declaration(context) with { FilterKey = "unregistered-" + Guid.NewGuid().ToString("N") }))
            .Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A filter that ignores tag-only updates gets no <c>post.changed</c> for a tag answer.</summary>
    [Fact]
    public async Task Pull_ShouldSendNoUpdate_WhenOnlyTagsChangedAndTheFilterIgnoresThem()
    {
        var context = await ContextAsync();
        var quiet = Value(await Delivery.SubscribeAsync(Declaration(context) with { FilterKey = TagQuietFilter.Key }));
        var every = Value(await Delivery.SubscribeAsync(Declaration(context)));
        var capture = Capture("tagged");
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Tagged")));
        await AnswerTagsAsync(saved.Post.Id);
        Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Later(capture, "Retitled"), Envelope("Retitled")));

        (await PollAsync(every.Id, page => page.Data.Count >= 3)).Data.Select(item => item.Revision).Should().Equal(1, 2, 3);
        (await PollAsync(quiet.Id, page => page.Data.Count >= 2)).Data.Select(item => (item.Type, item.Revision))
            .Should().Equal((DeliveryEventType.PostNew, 1), (DeliveryEventType.PostChanged, 3));
    }

    /// <summary>A write to a post of one pipeline reaches no other pipeline of the source.</summary>
    /// <param name="write">What happens to the post that only the first pipeline found.</param>
    [Theory]
    [InlineData("the sibling's check run finds it gone")]
    [InlineData("the sibling's refresh run reads a new revision")]
    [InlineData("a tag answer")]
    [InlineData("an observation without a run")]
    [InlineData("a capture without a run")]
    [InlineData("a live backfill")]
    public async Task SiblingPipelines_ShouldReceiveOnlyTheirOwnPosts(string write)
    {
        var siblings = await SiblingsAsync();
        var capture = Capture("own");
        var saved = await FindAsync(siblings, siblings.First, capture, "Own");
        var gone = new LinkObservation { ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410 };
        var second = siblings.SecondSubscription;

        switch (write)
        {
            case "the sibling's check run finds it gone":
                Value(await Posts.ObserveLinkAsync(siblings.ContentSource, gone, await AddRunAsync(siblings.ContentSource, siblings.Second, WorkType.Check))).Status.Should().Be(PostStatus.Gone);
                break;
            case "the sibling's refresh run reads a new revision":
                Value(await Posts.SaveCaptureAsync(siblings.ContentSource, await AddRunAsync(siblings.ContentSource, siblings.Second, WorkType.Refresh), Later(capture, "Changed"), Envelope("Changed"))).IsUpdated.Should().BeTrue();
                break;
            case "a tag answer": await AnswerTagsAsync(saved.Post.Id); break;
            case "an observation without a run": Value(await Posts.ObserveLinkAsync(siblings.ContentSource, gone)).Status.Should().Be(PostStatus.Gone); break;
            case "a capture without a run": Value(await Posts.SaveCaptureAsync(siblings.ContentSource, null, Later(capture, "Changed"), Envelope("Changed"))).IsUpdated.Should().BeTrue(); break;
            default: second = await SubscribeAsync(siblings, siblings.Second, BackfillModeType.Live); break;
        }
        var mark = await FindAsync(siblings, siblings.Second, Capture("mark"), "Mark");

        var page = await PollAsync(second, page => page.Data.Count >= 1);

        page.Data.Should().ContainSingle("the second pipeline found only the mark, saved after {0}", write).Which.PostId.Should().Be(mark.Post.Id);
        (await PollAsync(siblings.FirstSubscription, page => page.Data.Count >= (write == "a live backfill" ? 1 : 2))).Data.Should().OnlyContain(item => item.PostId == saved.Post.Id);
    }

    /// <summary>A pipeline whose own run finds a stored post receives it, once, though nothing changed.</summary>
    [Fact]
    public async Task SiblingPipelines_ShouldReceiveAStoredPostOnce_WhenTheirOwnRunFindsItUnchanged()
    {
        var siblings = await SiblingsAsync();
        var capture = Capture("shared");
        var saved = await FindAsync(siblings, siblings.First, capture, "Shared");

        foreach (var second in new[] { 1, 2 })
            (await FindAsync(siblings, siblings.Second, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddSeconds(second) }, "Shared")).IsUpdated.Should().BeFalse();
        await FindAsync(siblings, siblings.Second, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddSeconds(-1) }, "Shared");
        var late = await SubscribeAsync(siblings, siblings.Second, BackfillModeType.Live);
        Value(await Posts.SaveCaptureAsync(siblings.ContentSource, null, Later(capture, "Changed"), Envelope("Changed")));

        foreach (var (subscription, reason) in new[] { (siblings.FirstSubscription, "ingest"), (siblings.SecondSubscription, "ingest"), (late, "backfill") })
        {
            var page = await PollAsync(subscription, page => page.Data.Count >= 2);

            page.Data.Select(item => (item.Type, item.Revision, item.Reason)).Should().Equal((DeliveryEventType.PostNew, 1, reason), (DeliveryEventType.PostChanged, 2, "ingest"));
            page.Data.Should().OnlyContain(item => item.PostId == saved.Post.Id);
        }
    }

    /// <summary>A pipeline whose run finds a stored post in a new revision receives it as <c>post.new</c>.</summary>
    [Fact]
    public async Task SiblingPipelines_ShouldReceivePostNew_WhenTheirOwnRunFindsAChangedPost()
    {
        var siblings = await SiblingsAsync();
        var capture = Capture("changed");
        await FindAsync(siblings, siblings.First, capture, "Original");
        await FindAsync(siblings, siblings.Second, Later(capture, "Changed"), "Changed");

        (await PollAsync(siblings.SecondSubscription, page => page.Data.Count >= 1)).Data.Select(item => (item.Type, item.Revision)).Should().Equal((DeliveryEventType.PostNew, 2));
        (await PollAsync(siblings.FirstSubscription, page => page.Data.Count >= 2)).Data.Select(item => (item.Type, item.Revision))
            .Should().Equal((DeliveryEventType.PostNew, 1), (DeliveryEventType.PostChanged, 2));
    }

    /// <summary>A gone post a capture brings back is new to everyone who never saw it, whoever's run read it.</summary>
    /// <param name="isUpdated">Whether the page came back with another text.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SiblingPipelines_ShouldReceivePostNew_WhenACaptureBringsAGonePostBack(bool isUpdated)
    {
        var siblings = await SiblingsAsync();
        var capture = Capture("back");
        var saved = await FindAsync(siblings, siblings.First, capture, "Back");
        await FindAsync(siblings, siblings.Second, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(1) }, "Back");
        Value(await Posts.ObserveLinkAsync(siblings.ContentSource, Gone(capture, minutes: 10))).Status.Should().Be(PostStatus.Gone);
        var first = await SubscribeAsync(siblings, siblings.First, BackfillModeType.Live);
        var second = await SubscribeAsync(siblings, siblings.Second, BackfillModeType.Live);

        await FindAsync(siblings, siblings.Second, (isUpdated ? Later(capture, "Back again") : capture) with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(20) }, "Back");

        foreach (var late in new[] { first, second })
            (await PollAsync(late, page => page.Data.Count >= 1)).Data.Select(item => (item.PostId, item.Type, item.Reason))
                .Should().Equal((saved.Post.Id, DeliveryEventType.PostNew, "ingest"));
        (await PollAsync(siblings.FirstSubscription, page => page.Data.Count >= 3)).Data.Select(item => item.Type)
            .Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.LinkState, DeliveryEventType.PostChanged);
    }

    /// <summary>A gone post that another link brings back is new to everyone who never saw it.</summary>
    [Fact]
    public async Task SiblingPipelines_ShouldReceivePostNew_WhenAnotherLinkBringsAGonePostBack()
    {
        var siblings = await SiblingsAsync();
        string origin = "urn:ad:" + Guid.NewGuid().ToString("N");
        var capture = Capture("removed") with { OriginKey = origin };
        var saved = await FindAsync(siblings, siblings.First, capture, "One ad");
        Value(await Posts.ObserveLinkAsync(siblings.ContentSource, Gone(capture, minutes: 10))).Status.Should().Be(PostStatus.Gone);
        var late = await SubscribeAsync(siblings, siblings.First, BackfillModeType.Live);

        var reposted = await FindAsync(siblings, siblings.Second, Capture("reposted") with { OriginKey = origin }, "One ad");

        (reposted.Post.Id, reposted.Post.Status).Should().Be((saved.Post.Id, PostStatus.Live));
        foreach (var unseen in new[] { late, siblings.SecondSubscription })
            (await PollAsync(unseen, page => page.Data.Count >= 1)).Data.Select(item => (item.PostId, item.Type)).Should().Equal((saved.Post.Id, DeliveryEventType.PostNew));
        (await PollAsync(siblings.FirstSubscription, page => page.Data.Count >= 3)).Data.Select(item => item.Type)
            .Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.LinkState, DeliveryEventType.PostChanged);
    }

    /// <summary>A link that returns to a post another link kept live makes the post new to nobody.</summary>
    [Fact]
    public async Task Subscription_ShouldNotReceivePostNew_WhenALinkReturnsToAPostThatStayedLive()
    {
        var siblings = await SiblingsAsync();
        string origin = "urn:ad:" + Guid.NewGuid().ToString("N");
        var capture = Capture("returning-link") with { OriginKey = origin };
        var saved = await FindAsync(siblings, siblings.First, capture, "One ad");
        await FindAsync(siblings, siblings.First, Capture("standing-link") with { OriginKey = origin }, "One ad");
        Value(await Posts.ObserveLinkAsync(siblings.ContentSource, Gone(capture, minutes: 10))).Status.Should().Be(PostStatus.Live, "the other link stands");
        var unseen = await SubscribeAsync(siblings, siblings.First, BackfillModeType.None);

        var returned = await FindAsync(siblings, siblings.First, capture with { CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(20) }, "One ad");

        returned.Post.Links.Should().Contain(link => link.Id == saved.LinkId && link.Status == LinkStatus.Relisted);
        (await PollAsync(unseen, page => page.Data.Count >= 1)).Data.Select(item => (item.PostId, item.Type)).Should().Equal((saved.Post.Id, DeliveryEventType.PostChanged));
        (await PollAsync(siblings.FirstSubscription, page => page.Data.Count >= 4)).Data.Select(item => item.Type)
            .Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostChanged, DeliveryEventType.LinkState, DeliveryEventType.PostChanged);
    }

    /// <summary>A check of one link tells nobody new of a post that another link keeps live.</summary>
    [Fact]
    public async Task ObserveLink_ShouldSendNoPostNew_WhileAnotherLinkKeepsThePostLive()
    {
        var siblings = await SiblingsAsync();
        string origin = "urn:ad:" + Guid.NewGuid().ToString("N");
        var capture = Capture("checked-link") with { OriginKey = origin };
        var saved = await FindAsync(siblings, siblings.First, capture, "One ad");
        await FindAsync(siblings, siblings.First, Capture("standing-link") with { OriginKey = origin }, "One ad");
        var unseen = await SubscribeAsync(siblings, siblings.First, BackfillModeType.None);

        foreach (var (check, link) in new[]
        {
            (Gone(capture, minutes: 10), LinkStatus.Gone), (SeenAgain(capture), LinkStatus.Relisted),
            (Missing(capture), LinkStatus.Suspect), (SeenAgain(capture), LinkStatus.Live),
        })
        {
            var post = Value(await Posts.ObserveLinkAsync(siblings.ContentSource, check));
            (post.Status, post.Links.Single(item => item.Id == saved.LinkId).Status).Should().Be((PostStatus.Live, link), "the other link stands");
        }
        var mark = await FindAsync(siblings, siblings.First, Capture("mark"), "Mark");

        (await PollAsync(unseen, page => page.Data.Count >= 1)).Data.Select(item => (item.PostId, item.Type)).Should().Equal((mark.Post.Id, DeliveryEventType.PostNew));
        (await PollAsync(siblings.FirstSubscription, page => page.Data.Count >= 7)).Data.Count(item => item.Type == DeliveryEventType.LinkState)
            .Should().Be(4, "who holds the post learns each state of its link");
    }

    /// <summary>A merge that brings a gone survivor back sends it as new to everyone who never saw it.</summary>
    /// <param name="reason">Why the merged post's own page is in doubt, or null when it is live.</param>
    /// <param name="status">The survivor's status after the merge.</param>
    [Theory]
    [InlineData(null, PostStatus.Live)]
    [InlineData("direct_404", PostStatus.Suspect)]
    public async Task Merge_ShouldSendPostNew_WhenItBringsAGoneSurvivorBack(string? reason, PostStatus status)
    {
        var siblings = await SiblingsAsync();
        var (gone, live) = (Capture("gone"), Capture("live"));
        var survivor = await FindAsync(siblings, siblings.First, gone, "Gone");
        Value(await Posts.ObserveLinkAsync(siblings.ContentSource, Gone(gone, minutes: 10))).Status.Should().Be(PostStatus.Gone);
        var loser = await FindAsync(siblings, siblings.Second, live, "Live");
        if (reason is not null)
            Value(await Posts.ObserveLinkAsync(siblings.ContentSource, Missing(live) with { Reason = reason })).Status.Should().Be(status);
        var late = await SubscribeAsync(siblings, siblings.First, BackfillModeType.Live);

        Value(await Posts.MergeAsync(survivor.Post.Id, loser.Post.Id));

        Value(await Posts.GetPostAsync(survivor.Post.Id)).Status.Should().Be(status);
        (await PollAsync(late, page => page.Data.Count >= 1)).Data.Select(item => (item.PostId, item.Type)).Should().Equal((survivor.Post.Id, DeliveryEventType.PostNew));
        (await PollAsync(siblings.SecondSubscription, page => page.Data.Any(item => item.PostId == survivor.Post.Id))).Data
            .Where(item => item.PostId == survivor.Post.Id).Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew);
        (await PollAsync(siblings.FirstSubscription, page => page.Data.Count >= 3)).Data.Select(item => item.Type)
            .Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.LinkState, DeliveryEventType.PostChanged);
    }

    /// <summary>An undone merge announces the post it brings back, never the survivor: live all along, or gone again.</summary>
    /// <param name="survivorStatus">The survivor's status before the merge and after it is undone.</param>
    [Theory]
    [InlineData(PostStatus.Gone)]
    [InlineData(PostStatus.Live)]
    public async Task Unmerge_ShouldSendPostNew_OnlyOfThePostThatComesBack(PostStatus survivorStatus)
    {
        var siblings = await SiblingsAsync();
        var capture = Capture("survivor");
        var survivor = await FindAsync(siblings, siblings.First, capture, "Survivor");
        if (survivorStatus == PostStatus.Gone)
            Value(await Posts.ObserveLinkAsync(siblings.ContentSource, Gone(capture, minutes: 10))).Status.Should().Be(PostStatus.Gone);
        var loser = await FindAsync(siblings, siblings.Second, Capture("live"), "Live");
        var merge = Value(await Posts.MergeAsync(survivor.Post.Id, loser.Post.Id));
        var first = await SubscribeAsync(siblings, siblings.First, BackfillModeType.None);
        var second = await SubscribeAsync(siblings, siblings.Second, BackfillModeType.None);

        Value(await Posts.UnmergeAsync(merge.Id));
        var mark = await FindAsync(siblings, siblings.First, Capture("mark"), "Mark");

        (await PollAsync(first, page => page.Data.Count >= 1)).Data.Select(item => (item.PostId, item.Type)).Should().Equal((mark.Post.Id, DeliveryEventType.PostNew));
        (await PollAsync(second, page => page.Data.Count >= 1)).Data.Select(item => (item.PostId, item.Type)).Should().Equal((loser.Post.Id, DeliveryEventType.PostNew));
        var held = (await PollAsync(siblings.FirstSubscription, page => page.Data.Any(item => item.PostId == mark.Post.Id))).Data.Single(item => item.Type == DeliveryEventType.PostUnmerged);
        (held.PostId, held.Data!.Value.GetProperty("status").GetString()).Should().Be((survivor.Post.Id, survivorStatus == PostStatus.Gone ? "gone" : "live"), "a holder learns the post's status");
    }

    /// <summary>A write to a gone post reaches nobody who never saw it; the post's return does, once.</summary>
    /// <param name="write">What is written while the post is gone.</param>
    [Theory]
    [InlineData("its last text")]
    [InlineData("a tag answer")]
    public async Task Subscription_ShouldNotLearnOfAPost_WhileItIsGone(string write)
    {
        var context = await ContextAsync();
        var capture = Capture("while-gone");
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("While gone")));
        Value(await Posts.ObserveLinkAsync(context.ContentSource, Gone(capture, minutes: 10))).Status.Should().Be(PostStatus.Gone);
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context)));

        if (write == "a tag answer") await AnswerTagsAsync(saved.Post.Id);
        else
            Value(await Posts.SaveCaptureAsync(context.ContentSource, null, Later(capture, "Last text"), Envelope("Last text"))).Post.Status.Should().Be(PostStatus.Gone);
        Value(await Posts.ObserveLinkAsync(context.ContentSource, SeenAgain(capture))).Status.Should().Be(PostStatus.Live);

        var item = (await PollAsync(subscription.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Subject;

        (item.PostId, item.Type).Should().Be((saved.Post.Id, DeliveryEventType.PostNew));
        item.Data!.Value.GetProperty("status").GetString().Should().Be("live");
    }

    /// <summary>A pipeline declared later owns the links only imports brought, and none a run has found.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldOwnTheLinksOfItsSource_ThatOnlyImportsBrought()
    {
        var siblings = await SiblingsAsync();
        async Task<Guid> DeclareAsync(string name) => Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = siblings.ContentSource, Name = name, Scope = new PipelineScope { Url = $"https://{siblings.Host}/{name}" },
        })).Id;
        var imported = Capture("imported");
        var found = Capture("found");
        var saved = Value(await Posts.SaveCaptureAsync(siblings.ContentSource, null, imported, Envelope("Imported")));
        await FindAsync(siblings, siblings.First, found, "Found");
        Value(await Posts.SaveCaptureAsync(siblings.ContentSource, null, Later(found, "Found, then imported"), Envelope("Found, then imported")));

        var late = await SubscribeAsync(siblings, await DeclareAsync("late"), BackfillModeType.Live);
        Value(await Posts.SaveCaptureAsync(siblings.ContentSource, null, Later(imported, "Imported again"), Envelope("Imported again")));

        (await PollAsync(late, page => page.Data.Count >= 2)).Data.Select(item => (item.PostId, item.Type, item.Reason))
            .Should().Equal((saved.Post.Id, DeliveryEventType.PostNew, "backfill"), (saved.Post.Id, DeliveryEventType.PostChanged, "ingest"));

        await FindAsync(siblings, siblings.First, Later(imported, "Imported again") with { CapturedAtUtc = imported.CapturedAtUtc.AddMinutes(2) }, "Imported again");
        var last = await SubscribeAsync(siblings, await DeclareAsync("last"), BackfillModeType.Live);
        var again = await SubscribeAsync(siblings, siblings.Second, BackfillModeType.Live);

        (await PollAsync(again, page => page.Data.Count >= 1)).Data.Select(item => item.PostId).Should().Equal([saved.Post.Id], "a pipeline keeps the links it owned before a run found them");
        Value(await Delivery.PullAsync(last)).Data.Should().BeEmpty("a run has found both links by now");
    }

    /// <summary>The first pipeline of a source owns the links imported before it.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldOwnTheImportedLinks_WhenItsSourceHadNoPipeline()
    {
        var context = await ContextAsync();
        string host = Guid.NewGuid().ToString("N") + ".example";
        var source = Value(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(host) },
        })).Id;
        var saved = Value(await Posts.SaveCaptureAsync(source, null, Capture("before"), Envelope("Before")));

        var pipeline = Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration { ContentSourceId = source })).Id;
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context with { Pipeline = pipeline })));

        (await PollAsync(subscription.Id, page => page.Data.Count >= 1)).Data.Select(item => item.PostId).Should().Equal(saved.Post.Id);
    }

    /// <summary>A merge takes who found a post along with its links, and undoing it gives them back.</summary>
    [Fact]
    public async Task SiblingPipelines_ShouldFollowTheirLinks_WhenPostsMergeAndPart()
    {
        var siblings = await SiblingsAsync();
        var first = await FindAsync(siblings, siblings.First, Capture("first"), "First");
        var second = await FindAsync(siblings, siblings.Second, Capture("second"), "Second");

        var merge = Value(await Posts.MergeAsync(first.Post.Id, second.Post.Id));
        var merged = await PollAsync(siblings.SecondSubscription, page => page.Data.Count >= 3);

        merged.Data.Select(item => (item.PostId, item.Type)).Should().Equal((second.Post.Id, DeliveryEventType.PostNew), (second.Post.Id, DeliveryEventType.PostMerged), (first.Post.Id, DeliveryEventType.PostChanged));
        (await PollAsync(siblings.FirstSubscription, page => page.Data.Count >= 2)).Data.Should().OnlyContain(item => item.PostId == first.Post.Id, "the first pipeline never found the merged post");

        Value(await Posts.UnmergeAsync(merge.Id));
        Value(await Posts.SaveCaptureAsync(siblings.ContentSource, null, Later(Capture("second"), "Second again"), Envelope("Second again")));

        (await PollAsync(siblings.SecondSubscription, page => page.Data.Count >= 3, merged.Next)).Data[^1].PostId.Should().Be(second.Post.Id);
        (await PollAsync(siblings.FirstSubscription, page => page.Data.Count >= 3)).Data.Should().OnlyContain(item => item.PostId == first.Post.Id);
    }

    /// <summary>A pipeline limited to a section receives nothing outside it.</summary>
    [Fact]
    public async Task SaveCapture_ShouldStayInsideTheSection_WhenThePipelineIsRestrictedToItsPath()
    {
        var siblings = await SiblingsAsync(isRestricted: true);
        await FindAsync(siblings, siblings.First, Capture("outside"), "Outside");
        string url = $"https://{siblings.Host}/first/inside";
        var inside = await FindAsync(siblings, siblings.First, Capture("inside") with { Url = url, RequestUrl = url, FinalUrl = url }, "Inside");

        (await PollAsync(siblings.FirstSubscription, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Which.PostId.Should().Be(inside.Post.Id);
    }

    /// <summary>A channel follows its pipeline's section as it stands, not as it stood at subscribe.</summary>
    [Fact]
    public async Task SaveCapture_ShouldStayInsideTheNewSection_WhenThePipelinesPathWasUpdated()
    {
        var siblings = await SiblingsAsync(isRestricted: true);
        Value(await Registry.UpdatePipelineAsync(siblings.First, new PipelineUpdate
        {
            Scope = new PipelineScope { Url = $"https://{siblings.Host}/moved", IsRestrictedToPath = true }, Schedules = [],
        }));
        async Task<Guid> FindUnderAsync(string section)
        {
            string url = $"https://{siblings.Host}/{section}/inside";

            return (await FindAsync(siblings, siblings.First, Capture(section) with { Url = url, RequestUrl = url, FinalUrl = url }, section)).Post.Id;
        }

        await FindUnderAsync("first");
        var moved = await FindUnderAsync("moved");

        (await PollAsync(siblings.FirstSubscription, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Which.PostId.Should().Be(moved);
    }

    /// <summary>A backfill takes a found post any of whose links lies in the section, as a live write does.</summary>
    [Fact]
    public async Task Subscribe_ShouldTestTheSectionOnEveryLinkOfAFoundPost()
    {
        var siblings = await SiblingsAsync(isRestricted: true);
        string origin = "urn:event:" + Guid.NewGuid().ToString("N");
        string url = $"https://{siblings.Host}/first/other-link";
        await FindAsync(siblings, siblings.First, Capture("only-outside"), "Only outside");
        var outside = await FindAsync(siblings, siblings.First, Capture("outside") with { OriginKey = origin }, "One post");
        (await FindAsync(siblings, siblings.Second, Capture("inside") with { OriginKey = origin, Url = url, RequestUrl = url, FinalUrl = url }, "One post"))
            .Post.Id.Should().Be(outside.Post.Id);

        var late = await SubscribeAsync(siblings, siblings.First, BackfillModeType.Live);

        foreach (var subscription in new[] { siblings.FirstSubscription, late })
            (await PollAsync(subscription, page => page.Data.Count >= 1)).Data.Select(item => item.PostId).Should().Equal(outside.Post.Id);
    }

    /// <summary>A post that may be gone is still backfilled, with its status, and its return is delivered.</summary>
    [Fact]
    public async Task Subscribe_ShouldBackfillASuspectPost_WithItsStatus()
    {
        var context = await ContextAsync();
        var capture = Capture("suspect");
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Suspect")));
        Value(await Posts.ObserveLinkAsync(context.ContentSource, Missing(capture))).Status.Should().Be(PostStatus.Suspect);

        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context)));
        Value(await Posts.ObserveLinkAsync(context.ContentSource, SeenAgain(capture))).Status.Should().Be(PostStatus.Live);

        var page = await PollAsync(subscription.Id, page => page.Data.Count >= 2);

        page.Data.Select(item => (item.PostId, item.Type)).Should().Equal((saved.Post.Id, DeliveryEventType.PostNew), (saved.Post.Id, DeliveryEventType.LinkState));
        page.Data.Select(item => item.Data!.Value.GetProperty("status").GetString()).Should().Equal("suspect", "live");
    }

    /// <summary>A post that was gone at subscribe time arrives as <c>post.new</c> when it comes back.</summary>
    [Fact]
    public async Task ObserveLink_ShouldSendPostNew_WhenAPostNobodyDeliveredComesBack()
    {
        var context = await ContextAsync();
        var capture = Capture("returning");
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Returning")));
        Value(await Posts.ObserveLinkAsync(context.ContentSource, Missing(capture) with { Reason = "direct_410", HttpStatus = 410 })).Status.Should().Be(PostStatus.Gone);

        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context)));

        Value(await Delivery.PullAsync(subscription.Id)).Data.Should().BeEmpty("a gone post is not backfilled");
        Value(await Posts.ObserveLinkAsync(context.ContentSource, SeenAgain(capture))).Status.Should().Be(PostStatus.Live);

        var item = (await PollAsync(subscription.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Subject;

        (item.PostId, item.Type, item.Reason).Should().Be((saved.Post.Id, DeliveryEventType.PostNew, "ingest"));
        item.Data!.Value.GetProperty("status").GetString().Should().Be("live");
    }

    /// <summary>A misspelled schema is refused; it would otherwise deliver the wrong payload.</summary>
    [Fact]
    public async Task Subscribe_ShouldRefuse_WhenTheSchemaIsUnknown()
    {
        var context = await ContextAsync();

        foreach (string schema in new[] { "wod.event.V1", "wod.event.v2", "", "wod.listing.v1" })
            Error(await Delivery.SubscribeAsync(Declaration(context) with { Schema = schema })).Type.Should().Be(AppErrorType.Validation, "'{0}' is no schema", schema);
        foreach (string? schema in new[] { null, PostEnvelopeConstants.Schema, PostEnvelopeConstants.EventSchema })
            Value(await Delivery.SubscribeAsync(Declaration(context) with { Schema = schema })).Schema.Should().Be(schema);
    }

    /// <summary>The event form carries the post's status and names the capture behind the revision.</summary>
    [Fact]
    public async Task Pull_ShouldRenderStatusAndCapture_WhenTheSchemaIsTheEvent()
    {
        var context = await ContextAsync();
        var subscription = Value(await Delivery.SubscribeAsync(Declaration(context) with { Schema = PostEnvelopeConstants.EventSchema }));
        var capture = Capture("event");
        var saved = Value(await Posts.SaveCaptureAsync(context.ContentSource, null, capture, Envelope("Event") with
        {
            Extras = new Dictionary<string, JsonElement> { ["event"] = JsonSerializer.SerializeToElement(new { schema = PostEnvelopeConstants.EventSchema, title = "Event" }) },
        }));

        var data = (await PollAsync(subscription.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Subject.Data!.Value;

        data.EnumerateObject().Select(property => property.Name).Should().BeEquivalentTo("schema", "title", "postId", "revision", "status", "links", "fieldSources", "capture");
        data.GetProperty("status").GetString().Should().Be("live");
        data.GetProperty("capture").GetProperty("captureId").GetGuid().Should().Be(saved.CaptureId!.Value);
        data.GetProperty("capture").GetProperty("url").GetString().Should().Be(capture.Url);
    }

    /// <summary>Declares one source read by two pipelines, with a subscription of its own on each.</summary>
    private async Task<Siblings> SiblingsAsync(bool isRestricted = false)
    {
        var context = await ContextAsync();
        string host = Value(await Registry.GetContentSourceAsync(context.ContentSource)).Url.Host;
        var pipelines = new List<Guid>();
        foreach (string name in new[] { "first", "second" })
            pipelines.Add(Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration
            {
                ContentSourceId = context.ContentSource, Name = name, Scope = new PipelineScope { Url = $"https://{host}/{name}", IsRestrictedToPath = isRestricted },
            })).Id);
        var siblings = new Siblings(context.Tenant, context.ContentSource, host, pipelines[0], pipelines[1], Guid.Empty, Guid.Empty);

        return siblings with
        {
            FirstSubscription = await SubscribeAsync(siblings, siblings.First, BackfillModeType.None),
            SecondSubscription = await SubscribeAsync(siblings, siblings.Second, BackfillModeType.None),
        };
    }

    private async Task<Guid> SubscribeAsync(Siblings siblings, Guid pipeline, BackfillModeType backfill) =>
        Value(await Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = siblings.Tenant, PipelineId = pipeline, BackfillModeType = backfill,
            Context = new Dictionary<string, string> { ["subscriber"] = Guid.NewGuid().ToString("N") },
        })).Id;

    /// <summary>Saves a capture as a capture run of the pipeline does.</summary>
    private async Task<CaptureSaveResult> FindAsync(Siblings siblings, Guid pipeline, Capture capture, string title) =>
        Value(await Posts.SaveCaptureAsync(siblings.ContentSource, await AddRunAsync(siblings.ContentSource, pipeline, WorkType.Capture), capture, Envelope(title)));

    private async Task<Context> ContextAsync()
    {
        var unique = Guid.NewGuid().ToString("N");
        var tenant = Value(await Registry.RegisterTenantAsync(new TenantRegistration { Slug = "posts-" + unique, Name = "Posts conformance" }));
        var source = Value(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(unique + ".example", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(unique + ".example") },
        }));
        var pipeline = Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source.Id,
            Schedules = [new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }, new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) }],
        }));

        return new Context(tenant.Id, source.Id, pipeline.Id);
    }

    // A long transaction anywhere on the server holds new events back, so a busy machine needs longer than the events do.
    private async Task<CursorPage<DeliveryEvent>> PollAsync(Guid subscriptionId, Func<CursorPage<DeliveryEvent>, bool> ready, string? cursor = null, int limit = 100)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var page = Value(await Delivery.PullAsync(subscriptionId, cursor, limit));

            if (ready(page) || elapsed.Elapsed > TimeSpan.FromSeconds(60)) return page;

            await Task.Delay(50);
        }
    }

    private readonly string run = Guid.NewGuid().ToString("N");

    private Capture Capture(string key) => new()
    {
        ExternalKey = key, Url = $"https://fixture.example/{run}/{key}", RequestUrl = $"https://fixture.example/{run}/{key}", FinalUrl = $"https://fixture.example/{run}/{key}",
        CapturedAtUtc = Clock.GetUtcNow().ToUniversalTime().AddMinutes(-30), Body = Encoding.UTF8.GetBytes(key), ContentProjection = key, ContentType = "text/html", HttpStatus = 200,
    };
    private static Capture Later(Capture capture, string content) => capture with { ContentProjection = content, CapturedAtUtc = capture.CapturedAtUtc.AddMinutes(1) };
    private static LinkObservation Missing(Capture capture) => new() { ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_404", HttpStatus = 404 };
    private static LinkObservation SeenAgain(Capture capture) => new() { ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 200 };
    private static LinkObservation Present(Capture read) => new()
    {
        ExternalKey = read.ExternalKey, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 200, ObservedAtUtc = read.CapturedAtUtc,
    };
    private static LinkObservation Gone(Capture capture, int minutes) => new()
    {
        ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410,
        ObservedAtUtc = capture.CapturedAtUtc.AddMinutes(minutes),
    };
    private static DateTimeOffset Stored(DateTimeOffset value) => value.AddTicks(-(value.Ticks % TimeSpan.TicksPerMicrosecond));
    private static PostEnvelope Envelope(string title) => new() { Title = title, Text = title, Type = PostType.Event,
        Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" } };
    private static SubscriptionDeclaration Declaration(Context context) => new()
    {
        TenantId = context.Tenant, PipelineId = context.Pipeline,
        Context = new Dictionary<string, string> { ["catalog"] = "fixture" },
    };
    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
    private static AppError Error<T>(Result<T> result) where T : notnull => result is Result<T>.Failure failure ? failure.Error : throw new Xunit.Sdk.XunitException("Expected failure.");
    private sealed class QuietFilter : IDeliveryPostFilter
    {
        /// <inheritdoc />
        public string Key => "conformance-tag-quiet-v1";

        /// <inheritdoc />
        public bool IsMatch(PostEnvelope envelope) => true;

        /// <inheritdoc />
        public bool ShouldIgnoreTagOnlyUpdate => true;
    }

    private sealed record Context(Guid Tenant, Guid ContentSource, Guid Pipeline);
    private sealed record Siblings(Guid Tenant, Guid ContentSource, string Host, Guid First, Guid Second, Guid FirstSubscription, Guid SecondSubscription);
}
