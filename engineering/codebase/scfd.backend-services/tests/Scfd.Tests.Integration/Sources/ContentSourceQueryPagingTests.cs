using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Integration.Sources;

/// <summary>The two list reads scan every post's fields, then read only the shown page in full.</summary>
public sealed class ContentSourceQueryPagingTests
{
    private const string Handle = "events.example";
    private static readonly DateTimeOffset DayOne = new(2026, 11, 9, 8, 0, 0, TimeSpan.Zero);

    /// <summary>Holds the SQL twin of the passes' content hash: SHA-256 of title, unit separator, text.</summary>
    private const string Hash = "sha256(convert_to(COALESCE(p.base->>'title','') || chr(31) || COALESCE(p.base->>'text',''),'UTF8'))";

    [Fact]
    public async Task QueryContentSourceProcessed_ShouldPageEveryProcessedPost_WithTheCountsFacetsAndFieldsOfOneRead()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host, Handle);
        var other = await RegisterAsync(host, "other.example");
        var a = await SaveAsync(host, source, "a-event", "2026-11-05");
        var b = await SaveAsync(host, source, "b-listing", "2026-11-07", envelope => envelope with
        {
            Type = PostType.Listing, Language = new PostLanguage { Code = "uz" },
        });
        var c = await SaveAsync(host, source, "c-news", null, envelope => envelope with { Type = PostType.News, Language = new PostLanguage { Code = "und" } });
        var d = await SaveAsync(host, source, "d-unsure", "2026-11-01", envelope => envelope with { Text = "A coat in green velvet" });
        var e = await SaveAsync(host, source, "e-gone", "2026-11-06");
        var f = await SaveAsync(host, source, "f-retagged", "2026-11-03");
        var g = await SaveAsync(host, source, "g-kept", "2026-11-08");
        var h = await SaveAsync(host, source, "h-merged", "2026-11-08");
        var untagged = await SaveAsync(host, source, "i-untagged", "2026-11-02");
        var failed = await SaveAsync(host, source, "j-failed", "2026-11-02");
        var foreign = await SaveAsync(host, other, "k-foreign", "2026-11-02", handle: "other.example");
        (await host.Posts.MergeAsync(g, h)).ValueOrThrow();
        for (var check = 0; check < 2; check++)
        {
            (await host.Posts.ObserveLinkAsync(source, new LinkObservation
            {
                ExternalKey = "e-gone", SignalType = LinkSignalType.StrongNegative, Reason = "direct_404", HttpStatus = 404,
            })).ValueOrThrow();
            host.Clock.Advance(TimeSpan.FromHours(6));
        }

        var at = host.Clock.GetUtcNow();
        // No answer about a's text: the newest of the earlier ones stands. A newer failure on b is no answer.
        await TagAsync(host, a, "listing", at.AddMinutes(-5), current: false);
        await TagAsync(host, a, "event", at, current: false,
            domains: """[{"node":"style-fashion/womens-fashion","primary":true},{"node":"zz-unknown"}]""");
        await TagAsync(host, b, "listing", at);
        await TagAsync(host, b, null, at.AddMinutes(5), status: "failed", current: false);
        await TagAsync(host, c, "none", at);
        await TagAsync(host, d, "unsure", at);
        await TagAsync(host, e, "event", at);
        // The answer about the current text wins over a newer one about earlier text.
        await TagAsync(host, f, "listing", at.AddMinutes(-5));
        await TagAsync(host, f, "event", at, current: false);
        await TagAsync(host, g, "event", at);
        await TagAsync(host, h, "event", at);
        await TagAsync(host, failed, null, at, status: "failed");
        await TagAsync(host, foreign, "event", at);
        await host.ExecuteAsync("UPDATE scfd.post_links SET locale=CASE external_key WHEN 'c-news' THEN 'en' ELSE 'ru' END");

        var first = (await host.Overview.QueryContentSourceProcessedAsync(source, new() { Limit = 3 })).ValueOrThrow();
        var second = (await host.Overview.QueryContentSourceProcessedAsync(source, new() { Limit = 3, Cursor = first.NextCursor })).ValueOrThrow();
        var third = (await host.Overview.QueryContentSourceProcessedAsync(source, new() { Limit = 3, Cursor = second.NextCursor })).ValueOrThrow();
        ContentSourceProcessedPage[] pages = [first, second, third];
        var shown = pages.SelectMany(page => page.Items).ToList();

        shown.Select(post => post.PostId).Should().Equal(c, g, b, e, a, f, d);
        pages.Select(page => page.Items.Count).Should().Equal(3, 3, 1);
        first.NextCursor.Should().NotBeNull();
        second.NextCursor.Should().NotBeNull();
        third.NextCursor.Should().BeNull();
        foreach (var page in pages)
        {
            page.Total.Should().Be(7);
            page.Matched.Should().Be(7);
            page.Facets.Should().BeEquivalentTo(first.Facets, options => options.WithStrictOrdering());
        }
        Counts(first.Facets, ContentSourcePostFilterKeys.Type).Should().Contain(("event", 3)).And.Contain(("listing", 2))
            .And.Contain(("none", 1)).And.Contain(("unsure", 1));
        Counts(first.Facets, ContentSourcePostFilterKeys.Language).Should().BeEquivalentTo([("ru", 5), ("en", 1), ("uz", 1)], "the text's language comes before the page's");
        Counts(first.Facets, ContentSourcePostFilterKeys.Availability).Should().Equal(("live", 6), ("gone", 1));

        foreach (var post in shown)
            post.Should().BeEquivalentTo((await host.Overview.GetContentSourceProcessedPostAsync(source, post.PostId)).ValueOrThrow().Post,
                "a list item is the post the one-post read returns");
        shown.Single(post => post.PostId == f).Tags.Should().Match<ProcessedTagsModel>(tags => tags.SubjectType == PostSubjectType.Listing && tags.IsCurrent);
        shown.Single(post => post.PostId == g).Url.Should().Be($"https://{Handle}/g-kept", "a merged post shows its first link");
        shown.Single(post => post.PostId == e).Should().Match<ContentSourceProcessedPostModel>(post => post.Status == PostStatus.Gone && post.GoneAt != null);
        shown.Single(post => post.PostId == a).Tags.Domains.Should().Equal(
            new ProcessedDomainModel("style-fashion/womens-fashion",
                ScfdLocalizedText.Of("Women's Fashion", ru: "Женская мода", uz: "Ayollar modasi"), true),
            new ProcessedDomainModel("zz-unknown", "zz-unknown", false));
        shown.Select(post => post.PostId).Should().NotContain([h, untagged, failed, foreign]);
        var uzbek = (await host.Overview.QueryContentSourcePostsAsync(source, new()
        {
            Filters = new Dictionary<string, IReadOnlyList<string>> { [ContentSourcePostFilterKeys.Language] = ["uz"] },
        })).ValueOrThrow();
        uzbek.Items.Select(post => (post.PostId, post.Language)).Should().Equal((b, "uz"));

        var listings = (await host.Overview.QueryContentSourceProcessedAsync(source, new()
        {
            Filters = new Dictionary<string, IReadOnlyList<string>> { [ContentSourcePostFilterKeys.Type] = ["listing"] },
        })).ValueOrThrow();
        listings.Items.Select(post => post.PostId).Should().Equal(b, f);
        listings.Matched.Should().Be(2);
        listings.Total.Should().Be(7);
        var velvet = (await host.Overview.QueryContentSourceProcessedAsync(source, new() { Search = "VELVET" })).ValueOrThrow();
        velvet.Items.Select(post => post.PostId).Should().Equal(d);
        velvet.Matched.Should().Be(1);

        var posts = new List<ContentSourcePostModel>();
        string? cursor = null;
        do
        {
            var page = (await host.Overview.QueryContentSourcePostsAsync(source, new ContentSourcePostQuery { Limit = 4, Cursor = cursor })).ValueOrThrow();
            page.Total.Should().Be(9, "every surviving post of the source counts once, the merged one with two links too");
            posts.AddRange(page.Items);
            cursor = page.NextCursor;
        }
        while (cursor is not null);

        posts.Select(post => post.PostId).Should().OnlyHaveUniqueItems().And.HaveCount(9).And.NotContain([h, foreign]);
        posts.Single(post => post.PostId == g).Url.Should().Be($"https://{Handle}/g-kept");
    }

    [Fact]
    public async Task QueryContentSourcePosts_ShouldTimeEveryEventOnEachPage()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host, Handle);
        (string Name, PostType Kind, string? Start, string? End, bool IsInline, EventTimingType? Timing)[] posts =
        [
            ("finished", PostType.Event, "2026-11-01", "2026-11-02", false, EventTimingType.Finished),
            ("ongoing", PostType.Event, "2026-11-08", "2026-11-12", false, EventTimingType.Ongoing),
            ("range", PostType.Event, "2026-11-08", "2026-11-11", true, EventTimingType.Ongoing),
            ("range-over", PostType.Event, "2026-11-01", "2026-11-03", true, EventTimingType.Finished),
            ("open", PostType.Event, "2026-11-05", null, false, EventTimingType.EndUnknown),
            ("upcoming", PostType.Event, "2026-12-01", null, false, EventTimingType.Upcoming),
            ("undated", PostType.Event, null, null, false, EventTimingType.Undated),
            ("news", PostType.News, "2026-11-08", null, false, null),
        ];
        foreach (var (name, kind, start, end, isInline, _) in posts)
        {
            var dates = new List<PostDate>();
            if (start is not null)
                dates.Add(new() { RoleType = DateRoleType.Start, Value = start, End = isInline ? end : null, PrecisionLevel = DatePrecisionLevel.Day });
            if (end is not null && !isInline)
                dates.Add(new() { RoleType = DateRoleType.End, Value = end, PrecisionLevel = DatePrecisionLevel.Day });
            await SaveAsync(host, source, name, null, envelope => envelope with { Type = kind, Dates = dates });
        }

        var shown = new List<ContentSourcePostModel>();
        string? cursor = null;
        do
        {
            var page = (await host.Overview.QueryContentSourcePostsAsync(source,
                new ContentSourcePostQuery { SortType = ContentSourcePostSortType.Collected, Limit = 3, Cursor = cursor })).ValueOrThrow();
            shown.AddRange(page.Items);
            cursor = page.NextCursor;
        }
        while (cursor is not null);

        shown.Select(post => (post.Title, post.EventTimingType)).Should().BeEquivalentTo(posts.Select(post => (post.Name, post.Timing)));
        shown.Single(post => post.Title == "range").Should().Match<ContentSourcePostModel>(post => post.StartsAt == "2026-11-08" && post.EndsAt == "2026-11-11");
        shown.Single(post => post.Title == "ongoing").EndsAt.Should().Be("2026-11-12");
        var exact = (await host.Overview.QueryContentSourcePostsAsync(source,
            new ContentSourcePostQuery { PostId = shown.Single(post => post.Title == "open").PostId, Limit = 1 })).ValueOrThrow();
        exact.Items.Should().ContainSingle().Which.EventTimingType.Should().Be(EventTimingType.EndUnknown);
    }

    private static async Task<Guid> RegisterAsync(ContentSourceHost host, string handle)
    {
        var source = (await host.Registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await host.Registry.Declarer().PublisherKeyAsync(handle) },
        })).ValueOrThrow().Id;
        (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source,
            Schedules = [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) }],
        })).ValueOrThrow();

        return source;
    }

    /// <summary>Saves a post a minute after the previous one, so each is first seen at its own time.</summary>
    private static async Task<Guid> SaveAsync(
        ContentSourceHost host,
        Guid source,
        string name,
        string? posted,
        Func<PostEnvelope, PostEnvelope>? shape = null,
        string handle = Handle)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var envelope = ContentSourceHost.Envelope(name, name) with
        {
            PostedAt = posted is null ? null : new PostTimestamp { Value = posted, PrecisionLevel = DatePrecisionLevel.Day },
        };
        return (await host.Posts.SaveCaptureAsync(source, null, host.Capture(handle, name, name),
            shape is null ? envelope : shape(envelope))).ValueOrThrow().Post.Id;
    }

    /// <summary>Writes a tags answer as the pass leaves it, about the post's current text or earlier text.</summary>
    private static Task<int> TagAsync(
        ContentSourceHost host,
        Guid post,
        string? type,
        DateTimeOffset at,
        string status = "done",
        bool current = true,
        string domains = "[]") =>
        host.ExecuteAsync($"""
            INSERT INTO scfd.post_tags(post_id,content_hash,revision,prompt_version,model,subject_type,domains,timeframe_type,
                status,error,created_at)
            SELECT p.id,CASE WHEN @current THEN {Hash} ELSE sha256(convert_to('earlier ' || p.id::text || CAST(@at AS timestamptz)::text,'UTF8')) END,p.revision,
                1,'anthropic/claude-haiku-5-5',NULLIF(@type,''),CAST(@domains AS jsonb),CASE WHEN @status='done' THEN 'upcoming' END,
                @status,CASE WHEN @status='done' THEN NULL ELSE 'rateLimited' END,@at
            FROM scfd.posts p WHERE p.id=@post
            """, ("post", post), ("current", current), ("type", type ?? ""), ("domains", domains), ("status", status), ("at", at));

    private static IEnumerable<(string, int)> Counts(IReadOnlyList<ContentSourcePostFacet> facets, string key) =>
        facets.Single(facet => facet.Key == key).Options.Select(option => (option.Value, option.Count));
}
