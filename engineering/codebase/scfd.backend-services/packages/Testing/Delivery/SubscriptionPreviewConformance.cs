using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using Xunit;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;

/// <summary>Specifies the selector preview shared by the module, HTTP form and consumer fakes.</summary>
public abstract class SubscriptionPreviewConformance
{
    private const string Beauty = "style-fashion/beauty";

    private static readonly SubscriptionSelector Fashion = new()
    {
        SubjectTypes = [SubjectType.Event],
        Domains = [new SelectorDomain { Key = "style-fashion", Except = [Beauty] }],
        Topics = ["fashion-show"],
    };

    /// <summary>Gets the registry that creates each case's isolated tenant and sources.</summary>
    protected abstract IRegistrationBroker Registry { get; }

    /// <summary>Gets the declarations the suite seeds its sources through: no contract call registers one.</summary>
    protected abstract IContentSourceDeclarer Declarer { get; }
    /// <summary>Gets the post implementation under test.</summary>
    protected abstract IPostBroker Posts { get; }
    /// <summary>Gets the preview implementation under test.</summary>
    protected abstract ISubscriptionPreviewBroker Preview { get; }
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

    /// <summary>A preview counts posts by verdict, source and clause, and names matches and near misses.</summary>
    [Fact]
    public async Task Preview_ShouldCountMatchesPendingAndClauses()
    {
        var context = await ContextAsync();
        var otherContentSource = await ContentSourceAsync(context, "other");
        var sitePublisherId = (await Registry.GetContentSourceAsync(otherContentSource)).ValueOrThrow().ContentPublisherId;
        var contentSourceA = (await Registry.GetContentSourceAsync(context.ContentSource)).ValueOrThrow();
        var publisherId = contentSourceA.ContentPublisherId;
        publisherId.Should().NotBe(sitePublisherId, "each site files under its own publisher");
        var fashion = await SaveAsync(context, context.ContentSource, "high-fashion", "High fashion event", ["type:event", "domain:style-fashion/high-fashion", "domain:style-fashion"], "Tashkent Fashion Week");
        await SaveAsync(context, context.ContentSource, "beauty-expo", "Beauty expo", ["type:event", "domain:" + Beauty, "domain:style-fashion", "topic:cosmetics"]);
        var show = await SaveAsync(context, context.ContentSource, "beauty-show", "Beauty show", ["type:event", "domain:" + Beauty, "domain:style-fashion", "topic:cosmetics", "topic:fashion-show"]);
        await SaveAsync(context, context.ContentSource, "listing", "A listing", ["type:listing", "domain:style-fashion/high-fashion", "domain:style-fashion"]);
        await SaveAsync(context, otherContentSource, "marathon", "A marathon", ["type:event", "domain:sports", "topic:marathon"]);
        await SaveAsync(context, otherContentSource, "untagged", "A fresh post with no answer yet", []);

        var preview = (await Preview.PreviewAsync(Request(context, Fashion))).ValueOrThrow();

        preview.SinceUtc.Should().BeCloseTo(Clock.UtcNow.AddDays(-SelectorRules.DefaultWindowDays), TimeSpan.FromMinutes(5));
        (preview.Considered, preview.Tagged, preview.Matched, preview.NoMatch, preview.Pending).Should().Be((6, 5, 2, 3, 1));
        preview.Unextracted.Should().Be(2, "no operator of these stores asked for an extraction");
        preview.IsTruncated.Should().BeFalse();
        preview.ContentSources.Should().Equal(
            new PreviewContentSourceCount { ContentSourceId = context.ContentSource, Name = contentSourceA.Name, ContentPublisherId = publisherId, Considered = 4, Matched = 2, Pending = 0 },
            new PreviewContentSourceCount { ContentSourceId = otherContentSource, Name = $"other.{context.Unique}.example", ContentPublisherId = sitePublisherId, Considered = 2, Matched = 0, Pending = 1 });
        preview.Clauses.Should().Equal(
            new PreviewClauseCount { Clause = "type", Removes = 1 },
            new PreviewClauseCount { Clause = "domain:style-fashion", Adds = 1 },
            new PreviewClauseCount { Clause = "topic:fashion-show", Adds = 1 },
            new PreviewClauseCount { Clause = "except:" + Beauty, Removes = 1 });
        preview.Samples.Should().HaveCount(2);
        preview.Samples.Should().OnlyContain(post => post.VerdictType == SelectorVerdictType.Match && post.Revision == 1);
        var sampledFashion = preview.Samples.Single(post => post.PostId == fashion);
        sampledFashion.Title.Should().Be("High fashion event");
        sampledFashion.TitleEn.Should().Be("Tashkent Fashion Week");
        sampledFashion.Clauses.Should().Equal("type:event", "domain:style-fashion");
        preview.Samples.Single(post => post.PostId == show).Clauses.Should().Equal("type:event", "topic:fashion-show");
        preview.NearMisses.Should().HaveCount(2);
        preview.NearMisses.Should().OnlyContain(post => post.VerdictType == SelectorVerdictType.NoMatch);
        preview.NearMisses.Single(post => post.Title == "A listing").Clauses.Should().Equal("type");
        preview.NearMisses.Single(post => post.Title == "Beauty expo").Clauses.Should().Equal("except:" + Beauty);

        (await Preview.PreviewAsync(Request(context, Fashion) with { Samples = 0 })).ValueOrThrow().Samples.Should().BeEmpty();

        var limited = (await Preview.PreviewAsync(Request(context, Fashion) with { Samples = 1 })).ValueOrThrow();

        limited.Samples.Should().ContainSingle();
        limited.Matched.Should().Be(2);

        var publisherOnly = (await Preview.PreviewAsync(Request(context, Fashion with
        {
            ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { ContentPublisherId = publisherId }] },
        }))).ValueOrThrow();

        (publisherOnly.Considered, publisherOnly.Matched, publisherOnly.NoMatch, publisherOnly.Pending).Should().Be((6, 2, 4, 0));
        publisherOnly.ContentSources.Should().ContainSingle().Which.ContentSourceId.Should().Be(context.ContentSource);
    }

    /// <summary>A preview refuses an unknown tenant and bad input, and answers an empty window with zeros.</summary>
    [Fact]
    public async Task Preview_ShouldRefuseUnknownTenantsAndBadWindows()
    {
        var context = await ContextAsync();
        var now = Clock.UtcNow;

        Error(await Preview.PreviewAsync(Request(context, Fashion) with { TenantId = Guid.NewGuid() })).Type.Should().Be(AppErrorType.NotFound);
        await RefusesAsync(Request(context, Fashion) with { SinceUtc = now.AddDays(-SelectorRules.MaxWindowDays).AddMinutes(-10) }, "SinceUtc subscriptions.preview_window_too_old");
        await RefusesAsync(Request(context, Fashion) with { SinceUtc = now.AddMinutes(10) }, "SinceUtc subscriptions.preview_window_in_future");
        await RefusesAsync(Request(context, Fashion) with { Samples = 51 }, "Samples subscriptions.samples_out_of_range");
        await RefusesAsync(Request(context, Fashion) with { Samples = -1 }, "Samples subscriptions.samples_out_of_range");
        await RefusesAsync(Request(context, Fashion) with { Schema = "wod.event.V1" }, "Schema subscriptions.schema_unknown");
        Error(await Preview.PreviewAsync(Request(context, new SubscriptionSelector { SubjectTypes = [(SubjectType)99] }))).Type.Should().Be(AppErrorType.Validation);
        var foreign = Guid.NewGuid();
        var unknown = Error(await Preview.PreviewAsync(Request(context, Fashion with
        {
            ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { ContentSourceId = foreign }] },
        })));
        unknown.Type.Should().Be(AppErrorType.Validation);
        unknown.Message.Should().Be($"Source {foreign} does not exist.", "a preview answers as a subscribe would");

        var empty = (await Preview.PreviewAsync(Request(context, Fashion with
        {
            ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { ContentSourceId = context.ContentSource }] },
        }))).ValueOrThrow();

        // The window holds every case's posts, so only what the case's own, empty source could match is asserted.
        (empty.Matched, empty.Pending).Should().Be((0, 0));
        empty.Samples.Should().BeEmpty();
    }

    /// <summary>A preview counts a post that may be gone, as a subscribe would deliver it, and no gone one.</summary>
    [Fact]
    public async Task Preview_ShouldCountASuspectPost_AndNoGoneOne()
    {
        var context = await ContextAsync();
        (await Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = context.ContentSource, Schedules = [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) }],
        })).ValueOrThrow();
        await SaveAsync(context, context.ContentSource, "suspect", "Suspect", ["type:event", "domain:style-fashion"]);

        async Task<PostStatus> MissAsync()
        {
            return (await Posts.ObserveLinkAsync(context.ContentSource,
                new LinkObservation { ExternalKey = "suspect", SignalType = LinkSignalType.StrongNegative, Reason = "direct_404", HttpStatus = 404 })).ValueOrThrow().Status;
        }

        async Task<int> MatchedAsync()
        {
            return (await Preview.PreviewAsync(Request(context, Fashion with
            {
                ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { ContentSourceId = context.ContentSource }] },
            }))).ValueOrThrow().Matched;
        }

        (await MissAsync()).Should().Be(PostStatus.Suspect);
        (await MatchedAsync()).Should().Be(1);
        (await MissAsync()).Should().Be(PostStatus.Gone);
        (await MatchedAsync()).Should().Be(0);
    }

    /// <summary>A preview counts, for a pipeline ref, the posts that pipeline found, as a subscribe delivers them.</summary>
    [Fact]
    public async Task Preview_ShouldCountForAPipelineRef_OnlyThePostsThatPipelineFound()
    {
        var context = await ContextAsync();
        var pipelines = new List<Guid>();
        foreach (string name in new[] { "first", "second" })
            pipelines.Add((await Registry.DeclarePipelineAsync(new PipelineDeclaration
            {
                ContentSourceId = context.ContentSource, Name = name, Scope = new PipelineScope { Url = $"https://{context.Unique}.example/{name}", IsRestrictedToPath = true },
                Schedules = [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) }],
            })).ValueOrThrow().Id);
        string[] tags = ["type:event", "domain:style-fashion"];
        await SaveAsync(context, context.ContentSource, "of-the-first", "Of the first", tags, runId: await AddRunAsync(context.ContentSource, pipelines[0], WorkType.Capture));
        var found = await SaveAsync(context, context.ContentSource, "of-the-second", "Of the second", tags, runId: await AddRunAsync(context.ContentSource, pipelines[1], WorkType.Capture));
        var imported = await SaveAsync(context, context.ContentSource, "imported", "Imported", tags);

        var preview = (await Preview.PreviewAsync(Request(context, Fashion with
        {
            ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { PipelineId = pipelines[1] }] },
        }))).ValueOrThrow();

        preview.Matched.Should().Be(2);
        preview.Samples.Select(post => post.PostId).Should().BeEquivalentTo([found, imported]);
        // The window holds every case's posts, so this one takes its own out again.
        foreach (string key in new[] { "of-the-first", "of-the-second", "imported" })
            (await Posts.ObserveLinkAsync(context.ContentSource, new LinkObservation { ExternalKey = key, SignalType = LinkSignalType.StrongNegative, Reason = "direct_410" })).ValueOrThrow()
                .Status.Should().Be(PostStatus.Gone);
    }

    private async Task<Context> ContextAsync()
    {
        var unique = Guid.NewGuid().ToString("N");
        var tenant = (await Registry.RegisterTenantAsync(new TenantRegistration { Slug = "preview-" + unique, Name = "Preview conformance" })).ValueOrThrow();
        var source = (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(unique + ".example", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(unique + ".example") },
        })).ValueOrThrow();

        return new Context(unique, tenant.Id, source.Id);
    }

    private async Task<Guid> ContentSourceAsync(Context context, string name)
    {
        return (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web($"{name}.{context.Unique}.example", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync($"{name}.{context.Unique}.example") },
        })).ValueOrThrow().Id;
    }

    /// <summary>Saves a capture whose envelope carries the Layer 1 tags, as a resolved answer would.</summary>
    private async Task<Guid> SaveAsync(
        Context context,
        Guid source,
        string key,
        string title,
        string[] tags,
        string? titleEn = null,
        Guid? runId = null)
    {
        var capture = new Capture
        {
            ExternalKey = key, Url = $"https://fixture.example/{key}", RequestUrl = $"https://fixture.example/{key}", FinalUrl = $"https://fixture.example/{key}",
            CapturedAtUtc = Clock.UtcNow, Body = Encoding.UTF8.GetBytes($"{title} {key}"), ContentProjection = $"{title} {key}",
            ContentType = "text/html", HttpStatus = 200,
        };
        var saved = (await Posts.SaveCaptureAsync(source, runId, capture, new PostEnvelope
        {
            Type = PostType.Event, Title = title, Text = capture.ContentProjection,
            Tags = [.. tags.Select(tag => new PostTag { Tag = tag, TierLevel = ExtractionTierLevel.SmallModel })],
            Extras = titleEn is null ? new Dictionary<string, JsonElement>()
                : new Dictionary<string, JsonElement> { ["postTags"] = JsonSerializer.SerializeToElement(new { titleEn }) },
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        })).ValueOrThrow();

        return saved.Post.Id;
    }

    private static SubscriptionPreviewRequest Request(Context context, SubscriptionSelector selector)
    {
        return new() { TenantId = context.Tenant, Selector = selector };
    }

    private async Task RefusesAsync(SubscriptionPreviewRequest request, string field)
    {
        var error = Error(await Preview.PreviewAsync(request));
        error.Type.Should().Be(AppErrorType.Validation);
        error.ShouldName(field);
    }

    private static AppError Error<T>(Result<T> result) where T : notnull
    {
        return result is Result<T>.Failure failure ? failure.Error : throw new Xunit.Sdk.XunitException("Expected failure.");
    }

    private sealed record Context(
        string Unique,
        Guid Tenant,
        Guid ContentSource);
}
