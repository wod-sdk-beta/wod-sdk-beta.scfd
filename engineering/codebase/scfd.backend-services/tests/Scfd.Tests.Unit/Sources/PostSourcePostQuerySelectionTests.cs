using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Unit.Sources;

/// <summary>The general filter set both source tabs share: any-of values per key, AND across keys, facets that count
/// every selection but their own in a fixed order, ignored keys, the three orders and the request-bound cursor.</summary>
public sealed class PostSourcePostQuerySelectionTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    private static readonly PostSourceModel PostSource = new()
    {
        PostPublisherId = Guid.CreateVersion7(),
        Id = Guid.NewGuid(), Family = PostSourceFamily.Site, Handle = "example.uz",
        Posture = default, Permission = default,
        IsAiAllowed = true, RobotsPolicy = RobotsPolicy.Obey,
        Authority = 50, RetentionClass = "default", CapabilityPolicy = new(), State = default,
        StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };

    // Collected oldest first: a, b, c, d. Posted order: d (falls back to its Post FollowUp Capture), c, a, b. Gone: c, then b before it.
    private static readonly PostSourcePostModel[] Posts =
    [
        Post("a", PostKind.Event, "ru", hours: 1, posted: "2026-11-20"),
        Post("b", PostKind.News, "uz", hours: 2, posted: "2026-11-10", goneAt: Now.AddHours(-3)),
        Post("c", PostKind.Event, "uz", hours: 3, posted: "2026-11-25", goneAt: Now.AddHours(-1)),
        Post("d", PostKind.Listing, null, hours: 4),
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
    [InlineData(PostSourcePostSort.Posted, new[] { "d", "c", "a", "b" })]
    [InlineData(PostSourcePostSort.Collected, new[] { "d", "c", "b", "a" })]
    [InlineData(PostSourcePostSort.Deleted, new[] { "c", "b", "d", "a" })]
    public void Query_ShouldOrderNewestFirst(PostSourcePostSort? sort, string[] titles)
    {
        var first = Run(new() { Sort = sort, Limit = 3 });
        var next = Run(new() { Sort = sort, Limit = 3, Cursor = first.NextCursor });

        Titles(first).Concat(Titles(next)).Should().Equal(titles);
        next.NextCursor.Should().BeNull();
    }

    [Fact]
    public void Cursor_ShouldHoldForTheSameSelectionsInAnyOrder_AndRefuseAnotherQuery()
    {
        var first = Run(new() { Limit = 1, Filters = Filters(("type", ["event", "news"])) });

        Titles(Run(new() { Limit = 1, Cursor = first.NextCursor, Filters = Filters(("type", ["news", "event", "news"])) })).Should().Equal("a");
        Start(new() { Limit = 1, Cursor = first.NextCursor, Filters = Filters(("type", ["event"])) }).Should().BeOfType<Result<PostSourcePostQuerySelection>.Failure>();
        Start(new() { Limit = 1, Cursor = first.NextCursor, Sort = PostSourcePostSort.Collected, Filters = Filters(("type", ["event", "news"])) })
            .Should().BeOfType<Result<PostSourcePostQuerySelection>.Failure>();
        Start(new() { Sort = (PostSourcePostSort)99 }).Should().BeOfType<Result<PostSourcePostQuerySelection>.Failure>();
    }

    [Fact]
    public void Processed_ShouldFilterBySubjectType_AndListTheUnclassifiedTypesAfterTheKinds()
    {
        var started = PostSourceProcessedQuerySelection.Start(PostSource, new() { Filters = Filters(("type", ["none"])) }, Now, []);
        var selection = ((Result<PostSourceProcessedQuerySelection>.Success)started).Value;
        foreach (var (post, type) in Posts.Zip(new[] { "event", "none", "unsure", "none" }))
            selection.Add(Processed(post, type));

        var page = selection.Complete();

        page.Items.Select(post => post.Title).Should().Equal("d", "b");
        page.Total.Should().Be(4);
        Counts(page.Facets, "type").Select(option => option.Item1).Should().EndWith(["other", "none", "unsure"]);
        Counts(page.Facets, "type").Should().Contain(("unsure", 1)).And.Contain(("event", 1));
    }

    private static Result<PostSourcePostQuerySelection> Start(PostSourcePostQuery query) => PostSourcePostQuerySelection.Start(PostSource, query, Now, []);

    private static PostSourcePostPage Run(PostSourcePostQuery query)
    {
        var selection = ((Result<PostSourcePostQuerySelection>.Success)Start(query)).Value;
        foreach (var post in Posts)
            selection.Add(post);

        return selection.Complete();
    }

    private static Dictionary<string, IReadOnlyList<string>> Filters(params (string Key, string[] Values)[] filters) =>
        filters.ToDictionary(filter => filter.Key, filter => (IReadOnlyList<string>)filter.Values);

    private static IEnumerable<string> Titles(PostSourcePostPage page) => page.Items.Select(post => post.Title);

    private static IEnumerable<(string, int)> Counts(PostSourcePostPage page, string key) => Counts(page.Facets, key);

    private static IEnumerable<(string, int)> Counts(IReadOnlyList<PostSourcePostFacet> facets, string key) =>
        facets.Single(facet => facet.Key == key).Options.Select(option => (option.Value, option.Count));

    private static PostSourcePostModel Post(string title, PostKind kind, string? language, int hours, string? posted = null, DateTimeOffset? goneAt = null) => new()
    {
        PostId = Guid.NewGuid(), Title = title, Kind = kind, Language = language, Revision = 1, PostedAt = posted,
        State = goneAt is null ? PostState.Live : PostState.Gone, GoneAt = goneAt,
        FirstSeenAt = new DateTimeOffset(2026, 11, 15, 0, 0, 0, TimeSpan.Zero).AddHours(hours * 24 * 3),
        LastUpdatedAt = Now.AddDays(-1),
    };

    private static PostSourceProcessedPostModel Processed(PostSourcePostModel post, string type) => new()
    {
        PostId = post.PostId, Title = post.Title, Revision = 1, FirstSeenAt = post.FirstSeenAt, State = post.State,
        Kind = post.Kind, PostedAt = post.PostedAt, Language = post.Language, GoneAt = post.GoneAt,
        Tags = new() { Status = ExtractionStatus.Done, SubjectType = Enum.Parse<PostSubjectType>(type, ignoreCase: true), Answer = new() { AnsweredAt = Now } },
    };
}
