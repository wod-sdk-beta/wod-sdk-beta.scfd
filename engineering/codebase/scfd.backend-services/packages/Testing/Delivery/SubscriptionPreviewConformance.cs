using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using Xunit;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Delivery;

/// <summary>Specifies the selector preview shared by the in-process module, HTTP form and consumer fakes: what a selector
/// would match over a window of the pool's posts, counted per verdict, source and clause, before a subscription holds it.</summary>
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
    protected abstract IPostSourceDeclarer Declarer { get; }
    /// <summary>Gets the post implementation under test.</summary>
    protected abstract IPostBroker Posts { get; }
    /// <summary>Gets the preview implementation under test.</summary>
    protected abstract ISubscriptionPreviewBroker Preview { get; }
    /// <summary>Gets the implementation's clock.</summary>
    protected abstract TimeProvider Clock { get; }

    /// <summary>A preview counts the window's posts by verdict, by source and by clause, and names the matches and the
    /// refused posts one relaxation would admit.</summary>
    [Fact]
    public async Task Preview_ShouldCountMatchesPendingAndClauses()
    {
        var context = await ContextAsync();
        var otherPostSource = await PostSourceAsync(context, "other");
        var sitePublisherId = Value(await Registry.GetPostSourceAsync(otherPostSource)).PostPublisherId;
        var publisherId = Value(await Registry.UpdatePostSourceAsync(context.PostSource, new PostSourceUpdate { Name = "Source A" })).PostPublisherId;
        publisherId.Should().NotBe(sitePublisherId, "each site files under its own publisher");
        var fashion = await SaveAsync(context, context.PostSource, "high-fashion", "High fashion event", ["type:event", "domain:style-fashion/high-fashion", "domain:style-fashion"], "Tashkent Fashion Week");
        await SaveAsync(context, context.PostSource, "beauty-expo", "Beauty expo", ["type:event", "domain:" + Beauty, "domain:style-fashion", "topic:cosmetics"]);
        var show = await SaveAsync(context, context.PostSource, "beauty-show", "Beauty show", ["type:event", "domain:" + Beauty, "domain:style-fashion", "topic:cosmetics", "topic:fashion-show"]);
        await SaveAsync(context, context.PostSource, "listing", "A listing", ["type:listing", "domain:style-fashion/high-fashion", "domain:style-fashion"]);
        await SaveAsync(context, otherPostSource, "marathon", "A marathon", ["type:event", "domain:sports", "topic:marathon"]);
        await SaveAsync(context, otherPostSource, "untagged", "A fresh post with no answer yet", []);

        var preview = Value(await Preview.PreviewAsync(Request(context, Fashion)));

        preview.SinceUtc.Should().BeCloseTo(Clock.GetUtcNow().AddDays(-SelectorRules.DefaultWindowDays), TimeSpan.FromMinutes(5));
        (preview.Considered, preview.Tagged, preview.Matched, preview.NoMatch, preview.Pending).Should().Be((6, 5, 2, 3, 1));
        preview.IsTruncated.Should().BeFalse();
        preview.PostSources.Should().Equal(
            new PreviewPostSourceCount { PostSourceId = context.PostSource, Name = "Source A", PostPublisherId = publisherId, Considered = 4, Matched = 2, Pending = 0 },
            new PreviewPostSourceCount { PostSourceId = otherPostSource, Name = $"other.{context.Unique}.example", PostPublisherId = sitePublisherId, Considered = 2, Matched = 0, Pending = 1 });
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

        Value(await Preview.PreviewAsync(Request(context, Fashion) with { Samples = 0 })).Samples.Should().BeEmpty();

        var limited = Value(await Preview.PreviewAsync(Request(context, Fashion) with { Samples = 1 }));

        limited.Samples.Should().ContainSingle();
        limited.Matched.Should().Be(2);

        var publisherOnly = Value(await Preview.PreviewAsync(Request(context, Fashion with
        {
            PostSources = new SelectorPostSources { Include = [new SelectorPostSourceRef { PostPublisherId = publisherId }] },
        })));

        (publisherOnly.Considered, publisherOnly.Matched, publisherOnly.NoMatch, publisherOnly.Pending).Should().Be((6, 2, 4, 0));
        publisherOnly.PostSources.Should().ContainSingle().Which.PostSourceId.Should().Be(context.PostSource);
    }

    /// <summary>A preview refuses an unknown tenant, a window over a year or in the future, a sample count out of
    /// range and a malformed selector, and answers an empty window with zeros.</summary>
    [Fact]
    public async Task Preview_ShouldRefuseUnknownTenantsAndBadWindows()
    {
        var context = await ContextAsync();
        var now = Clock.GetUtcNow();

        Error(await Preview.PreviewAsync(Request(context, Fashion) with { TenantId = Guid.NewGuid() })).Type.Should().Be(AppErrorType.NotFound);
        Error(await Preview.PreviewAsync(Request(context, Fashion) with { SinceUtc = now.AddDays(-SelectorRules.MaxWindowDays).AddMinutes(-10) })).Type.Should().Be(AppErrorType.Validation);
        Error(await Preview.PreviewAsync(Request(context, Fashion) with { SinceUtc = now.AddMinutes(10) })).Type.Should().Be(AppErrorType.Validation);
        Error(await Preview.PreviewAsync(Request(context, Fashion) with { Samples = 51 })).Type.Should().Be(AppErrorType.Validation);
        Error(await Preview.PreviewAsync(Request(context, Fashion) with { Samples = -1 })).Type.Should().Be(AppErrorType.Validation);
        Error(await Preview.PreviewAsync(Request(context, new SubscriptionSelector { SubjectTypes = [(SubjectType)99] }))).Type.Should().Be(AppErrorType.Validation);
        Error(await Preview.PreviewAsync(Request(context, Fashion with
        {
            PostSources = new SelectorPostSources { Include = [new SelectorPostSourceRef { PostSourceId = Guid.NewGuid() }] },
        }))).Type.Should().Be(AppErrorType.Validation);

        var empty = Value(await Preview.PreviewAsync(Request(context, Fashion with
        {
            PostSources = new SelectorPostSources { Include = [new SelectorPostSourceRef { PostSourceId = context.PostSource }] },
        })));

        // The window holds every case's posts in the one pool, so only what the case's own, empty source could match is asserted.
        (empty.Matched, empty.Pending).Should().Be((0, 0));
        empty.Samples.Should().BeEmpty();
    }

    private async Task<Context> ContextAsync()
    {
        var unique = Guid.NewGuid().ToString("N");
        var tenant = Value(await Registry.RegisterTenantAsync(new TenantRegistration { Slug = "preview-" + unique, Name = "Preview conformance" }));
        var source = Value(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web(unique + ".example", PostSourceReadMethod.Sitemap),
            PostPublisherId = await Declarer.PublisherIdAsync(unique + ".example"),
        }));

        return new Context(unique, tenant.Id, source.Id);
    }

    private async Task<Guid> PostSourceAsync(Context context, string name) =>
        Value(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web($"{name}.{context.Unique}.example", PostSourceReadMethod.Sitemap),
            PostPublisherId = await Declarer.PublisherIdAsync($"{name}.{context.Unique}.example"),
        })).Id;

    /// <summary>Saves one capture whose envelope carries the Layer 1 tags, as a resolved answer would, and returns its post.</summary>
    private async Task<Guid> SaveAsync(Context context, Guid source, string key, string title, string[] tags, string? titleEn = null)
    {
        var capture = new Capture
        {
            ExternalKey = key, Url = $"https://fixture.example/{key}", RequestUrl = $"https://fixture.example/{key}", FinalUrl = $"https://fixture.example/{key}",
            CapturedAtUtc = Clock.GetUtcNow().ToUniversalTime(), Body = Encoding.UTF8.GetBytes($"{title} {key}"), ContentProjection = $"{title} {key}",
            ContentType = "text/html", HttpStatus = 200,
        };
        var saved = Value(await Posts.SaveCaptureAsync(source, null, capture, new PostEnvelope
        {
            Type = PostType.Event, Title = title, Text = capture.ContentProjection,
            Tags = [.. tags.Select(tag => new PostTag { Tag = tag, TierLevel = ExtractionTierLevel.SmallModel })],
            Extras = titleEn is null ? new Dictionary<string, JsonElement>()
                : new Dictionary<string, JsonElement> { ["postTags"] = JsonSerializer.SerializeToElement(new { titleEn }) },
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        }));

        return saved.Post.Id;
    }

    private static SubscriptionPreviewRequest Request(Context context, SubscriptionSelector selector) =>
        new() { TenantId = context.Tenant, Selector = selector };

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
    private static AppError Error<T>(Result<T> result) where T : notnull => result is Result<T>.Failure failure ? failure.Error : throw new Xunit.Sdk.XunitException("Expected failure.");
    private sealed record Context(string Unique, Guid Tenant, Guid PostSource);
}
