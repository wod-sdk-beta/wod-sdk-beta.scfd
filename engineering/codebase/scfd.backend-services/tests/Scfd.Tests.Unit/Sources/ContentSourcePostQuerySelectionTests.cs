using System.Text.Json;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Unit.Sources;

/// <summary>The post filter set: any-of per key, AND across keys, facets, orders, cursor.</summary>
public sealed class ContentSourcePostQuerySelectionTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    private static readonly ContentSourceModel ContentSource = new()
    {
        Key = "test_source", Name = "Test source", ReadMethod = ContentSourceReadMethod.Page, PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri("https://example.com/"),
        ContentPublisherId = Guid.CreateVersion7(),
        Id = Guid.NewGuid(),
        RobotsPolicyType = RobotsPolicyType.Obey,
        RetentionClass = "default", CapabilityPolicy = new(), Status = default,
        StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };

    // Collected a, b, c, d (oldest first). Posted: d (its Post FollowUp Capture), c, a, b. Gone: c, then b before it.
    private static readonly ContentSourcePostModel[] Posts =
    [
        Post("a", PostType.Event, "ru", hours: 1, posted: "2026-11-20"),
        Post("b", PostType.News, "uz", hours: 2, posted: "2026-11-10", goneAt: Now.AddHours(-3)),
        Post("c", PostType.Event, "uz", hours: 3, posted: "2026-11-25", goneAt: Now.AddHours(-1)),
        Post("d", PostType.Listing, null, hours: 4),
    ];

    [Fact]
    public void Query_ShouldMatchAnyValueWithinAKeyAndEveryKey_AndCountEachFacetWithoutItsOwnSelection()
    {
        var page = Run(new() { Filters = Filters(("type", ["event", "news"]), ("language", ["uz"])) });

        Titles(page).Should().Equal("c", "b");
        page.Matched.Should().Be(2);
        page.Total.Should().Be(4);
        Counts(page, "type").Should().Equal(("event", 1), ("listing", 0), ("offer", 0), ("news", 1), ("promo", 0), ("discussion", 0), ("other", 0));
        Counts(page, "language").Should().Equal(("ru", 1), ("uz", 2));
        Counts(page, "availability").Should().Equal(("live", 0), ("gone", 2));
        page.Facets.Select(facet => facet.Key).Should().Equal("type", "section", "language", "availability");
    }

    [Fact]
    public void Query_ShouldIgnoreAndEchoUnknownKeys_AndKeepASelectedValueNoPostHas()
    {
        var page = Run(new() { Filters = Filters(("rooms", ["2"]), ("eventTiming", ["ongoing"]), ("language", ["kk", " "]), ("type", [])) });

        page.Ignored.Should().Equal("eventTiming", "rooms");
        page.Matched.Should().Be(0);
        Counts(page, "language").Should().Equal(("kk", 0), ("ru", 1), ("uz", 2));
    }

    [Theory]
    [InlineData(null, new[] { "d", "c", "a", "b" })]
    [InlineData(ContentSourcePostSortType.Posted, new[] { "d", "c", "a", "b" })]
    [InlineData(ContentSourcePostSortType.Collected, new[] { "d", "c", "b", "a" })]
    [InlineData(ContentSourcePostSortType.Deleted, new[] { "c", "b", "d", "a" })]
    public void Query_ShouldOrderNewestFirst(ContentSourcePostSortType? sort, string[] titles)
    {
        var first = Run(new() { SortType = sort, Limit = 3 });
        var next = Run(new() { SortType = sort, Limit = 3, Cursor = first.NextCursor });

        Titles(first).Concat(Titles(next)).Should().Equal(titles);
        next.NextCursor.Should().BeNull();
    }

    [Fact]
    public void Cursor_ShouldHoldForTheSameSelectionsInAnyOrder_AndRefuseAnotherQuery()
    {
        var first = Run(new() { Limit = 1, Filters = Filters(("type", ["event", "news"])) });

        Titles(Run(new() { Limit = 1, Cursor = first.NextCursor, Filters = Filters(("type", ["news", "event", "news"])) })).Should().Equal("a");
        Start(new() { Limit = 1, Cursor = first.NextCursor, Filters = Filters(("type", ["event"])) }).Should().BeOfType<Result<ContentSourcePostQuerySelection>.Failure>();
        Start(new() { Limit = 1, Cursor = first.NextCursor, SortType = ContentSourcePostSortType.Collected, Filters = Filters(("type", ["event", "news"])) })
            .Should().BeOfType<Result<ContentSourcePostQuerySelection>.Failure>();
    }

    [Fact]
    public void Processed_ShouldFilterBySubjectType_AndListTheUnclassifiedTypesAfterTheKinds()
    {
        var started = ContentSourceProcessedQuerySelection.Start(ContentSource, new() { Filters = Filters(("type", ["none"])) }, Now, []);
        var selection = ((Result<ContentSourceProcessedQuerySelection>.Success)started).Value;
        foreach (var (post, type) in Posts.Zip(new[] { "event", "none", "unsure", "none" }))
            selection.Add(Processed(post, type));

        var page = selection.Complete();

        page.Items.Select(post => post.Title).Should().Equal("d", "b");
        page.Total.Should().Be(4);
        Counts(page.Facets, "type").Select(option => option.Item1).Should().EndWith(["other", "none", "unsure"]);
        Counts(page.Facets, "type").Should().Contain(("unsure", 1)).And.Contain(("event", 1));
    }

    [Fact]
    public void Query_ShouldGiveAPostTheLanguageItsFilterCounted_WhenItsSectionDeclaresOne()
    {
        var pipeline = new PipelineModel
        {
            Id = Guid.NewGuid(), ContentSourceId = ContentSource.Id, ScopeKey = "events", Scope = new() { Url = "https://example.com/events/" },
            Status = default, IsPinned = false, Limits = new(), Steps = new Dictionary<string, StepOverride>(),
            Schedules = [], CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
        var post = Post("e", PostType.Event, null, hours: 1) with { PipelineId = pipeline.Id };
        var query = new ContentSourcePostQuery { Filters = Filters(("language", ["ru"])) };
        var posts = ((Result<ContentSourcePostQuerySelection>.Success)ContentSourcePostQuerySelection
            .Start(ContentSource, query, Now, [pipeline], new RussianSection())).Value;
        var processed = ((Result<ContentSourceProcessedQuerySelection>.Success)ContentSourceProcessedQuerySelection
            .Start(ContentSource, new() { Filters = query.Filters }, Now, [pipeline], new RussianSection())).Value;

        posts.Add(post);
        processed.Add(Processed(post, "event") with { PipelineId = pipeline.Id });

        posts.Complete().Items.Should().ContainSingle().Which.Language.Should().Be("ru");
        processed.Complete().Items.Should().ContainSingle().Which.Language.Should().Be("ru");
    }

    private static Result<ContentSourcePostQuerySelection> Start(ContentSourcePostQuery query)
    {
        return ContentSourcePostQuerySelection.Start(ContentSource, query, Now, []);
    }

    private static ContentSourcePostPage Run(ContentSourcePostQuery query)
    {
        var selection = ((Result<ContentSourcePostQuerySelection>.Success)Start(query)).Value;
        foreach (var post in Posts)
            selection.Add(post);

        return selection.Complete();
    }

    private static Dictionary<string, IReadOnlyList<string>> Filters(params (string Key, string[] Values)[] filters)
    {
        return filters.ToDictionary(filter => filter.Key, filter => (IReadOnlyList<string>)filter.Values);
    }

    private static IEnumerable<string> Titles(ContentSourcePostPage page)
    {
        return page.Items.Select(post => post.Title);
    }

    private static IEnumerable<(string, int)> Counts(ContentSourcePostPage page, string key)
    {
        return Counts(page.Facets, key);
    }

    private static IEnumerable<(string, int)> Counts(IReadOnlyList<ContentSourcePostFacet> facets, string key)
    {
        return facets.Single(facet => facet.Key == key).Options.Select(option => (option.Value, option.Count));
    }

    private static ContentSourcePostModel Post(
        string title,
        PostType kind,
        string? language,
        int hours,
        string? posted = null,
        DateTimeOffset? goneAt = null)
    {
        return new()
        {
            PostId = Guid.NewGuid(), Title = title, Type = kind, Language = language, Revision = 1, PostedAt = posted,
            Status = goneAt is null ? PostStatus.Live : PostStatus.Gone, GoneAt = goneAt,
            FirstSeenAt = new DateTimeOffset(2026, 11, 15, 0, 0, 0, TimeSpan.Zero).AddHours(hours * 24 * 3),
            LastUpdatedAt = Now.AddDays(-1),
        };
    }

    private static ContentSourceProcessedPostModel Processed(ContentSourcePostModel post, string type)
    {
        return new()
        {
            PostId = post.PostId, Title = post.Title, Revision = 1, FirstSeenAt = post.FirstSeenAt,
            Status = post.Status,
            Type = post.Type, PostedAt = post.PostedAt, Language = post.Language, GoneAt = post.GoneAt,
            Tags = new() { Status = ExtractionStatus.Done, SubjectType = Enum.Parse<PostSubjectType>(type, ignoreCase: true), Answer = new() { AnsweredAt = Now } },
        };
    }

    private sealed class RussianSection : IContentSourceConfigurationProvider, IContentSourceSectionCatalog
    {
        public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source)
        {
            return new() { DisplayName = "Test", ScopeSchema = default(JsonElement) };
        }

        public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source)
        {
            return [new("Events", "https://example.com/events/", "ru")];
        }
    }
}
