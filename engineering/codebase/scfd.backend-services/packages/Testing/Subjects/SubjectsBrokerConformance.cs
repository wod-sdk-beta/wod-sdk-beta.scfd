using System.Text;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using Xunit;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Subjects;

/// <summary>Specifies the subject reads shared by the in-process module, the HTTP form and the fake: an event searched
/// with its years, its occurrences by year, a year's posts across sources page by page, the calendar with the predicted
/// run, and the change feed's opaque, replaying cursor — each over the instance's one shared pool.</summary>
/// <remarks>Each case makes its own sources, saves posts through <see cref="Posts"/>, and seeds two
/// subjects through <see cref="SeedAsync"/>: Visa Fashion Week (2023 and 2024 held, 2025 scheduled, 2026 predicted;
/// five posts from two sources, one of 2022 about no occurrence) and Samarkand Craft Fair (2025, one post). The change
/// feed case seeds a bare marker subject before them, to find the feed's head.</remarks>
public abstract class SubjectsBrokerConformance
{
    private readonly string run = Guid.NewGuid().ToString("N")[..8];
    private string Visa => $"Visa Fashion Week Tashkent {run}";
    private string Fair => $"Samarkand Craft Fair {run}";
    private const string FashionDomain = "style-fashion/womens-fashion";
    private const string CraftDomain = "hobbies-interests/arts-and-crafts";

    /// <summary>Gets the registry that creates each case's sources.</summary>
    protected abstract IRegistrationBroker Registry { get; }

    /// <summary>Gets the declarations the suite seeds its sources through: no contract call registers one.</summary>
    protected abstract IPostSourceDeclarer Declarer { get; }

    /// <summary>Gets the post store each case saves its posts through.</summary>
    protected abstract IPostBroker Posts { get; }

    /// <summary>Gets the subject reads under test.</summary>
    protected abstract ISubjectsBroker Subjects { get; }

    /// <summary>Gets the implementation's clock.</summary>
    protected abstract TimeProvider Clock { get; }

    /// <summary>Writes a subject into the implementation's store as resolution would, with its creation events.</summary>
    /// <param name="seed">The subject, its occurrences and its bound posts.</param>
    protected abstract Task SeedAsync(SubjectSeed seed);

    /// <summary>A search finds the event by name with the years it has something for, the predicted one marked.</summary>
    [Fact]
    public async Task Search_ShouldReturnTheEventWithItsYearsAndCounts()
    {
        var context = await ContextAsync();

        var hits = Value(await Subjects.SearchAsync("Visa Fashion Week")).Where(found => found.Id == context.Visa).ToList();

        var hit = hits.Should().ContainSingle().Which;
        hit.Id.Should().Be(context.Visa);
        hit.SubjectType.Should().Be(SubjectType.Event);
        hit.Name.Should().Be(Visa);
        hit.PrimaryDomain.Should().Be(FashionDomain);
        hit.CadenceType.Should().Be(CadenceType.Annual);
        hit.Score.Should().BeInRange(0.35m, 1m);
        hit.Years.Select(year => (year.Year, year.Occurrences, year.IsPredicted, year.Posts)).Should().Equal(
            (2022, 0L, false, 1L), (2023, 1L, false, 1L), (2024, 1L, false, 2L), (2025, 1L, false, 1L), (2026, 0L, true, 0L));
        hit.Predicted.Should().Be(new DateOnly(2026, 10, 19));
        (hit.Occurrences, hit.Posts, hit.PostSources).Should().Be((3L, 5L, 2L));

        Value(await Subjects.SearchAsync("visa fashion week", domain: "style-fashion")).Where(found => found.Id == context.Visa).Select(found => found.Id)
            .Should().Equal(context.Visa);
        Value(await Subjects.SearchAsync("Visa Fashion Week", domain: "hobbies-interests")).Should().BeEmpty();
        Value(await Subjects.SearchAsync("Visa Fashion Week", SubjectType.Listing)).Should().BeEmpty();

        var listed = Value(await Subjects.SearchAsync(null, domain: "hobbies-interests")).Where(found => found.Id == context.Fair).ToList().Should().ContainSingle().Which;

        listed.Id.Should().Be(context.Fair);
        listed.Score.Should().BeNull();
        listed.Years.Select(year => year.Year).Should().Equal(2025);
    }

    /// <summary>A subject reads with its occurrences by year: dates, status, place and the predicted run.</summary>
    [Fact]
    public async Task Get_ShouldGroupOccurrencesByYear_AndMarkThePredictedRun()
    {
        var context = await ContextAsync();

        var timeline = Value(await Subjects.GetAsync(context.Visa));

        timeline.Id.Should().Be(context.Visa);
        timeline.RequestedId.Should().BeNull();
        timeline.Name.Should().Be(Visa);
        timeline.Aliases.Should().Contain("Toshkent moda haftaligi");
        (timeline.Posts, timeline.PostSources).Should().Be((5L, 2L));
        timeline.Years.Select(year => (year.Year, year.Posts)).Should().Equal((2022, 1L), (2023, 1L), (2024, 2L), (2025, 1L), (2026, 0L));
        timeline.Years[0].Occurrences.Should().BeEmpty("a post of 2022 names no occurrence");
        var held = timeline.Years[2].Occurrences.Should().ContainSingle().Which;
        held.Id.Should().Be(context.Occurrences[2024]);
        (held.Starts, held.Ends, held.PrecisionLevel, held.CertaintyType, held.Status, held.IsPredicted)
            .Should().Be((new DateOnly(2024, 10, 14), new DateOnly(2024, 10, 19), DatePrecisionLevel.Day, DateCertaintyType.Stated, OccurrenceStatus.Held, false));
        held.Place.Should().Be(new OccurrencePlaceModel { Venue = "Uzexpocentre", City = "Tashkent", Country = "Uzbekistan" });
        var predicted = timeline.Years[4].Occurrences.Should().ContainSingle().Which;
        (predicted.IsPredicted, predicted.CertaintyType, predicted.Status, predicted.Starts).Should().Be((true, DateCertaintyType.Estimated, OccurrenceStatus.Scheduled, new DateOnly(2026, 10, 19)));

        Error(await Subjects.GetAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>A year's posts come from every source, newest posted first, page by page; a role keeps its posts only.</summary>
    [Fact]
    public async Task ListPosts_ShouldPageAYearsPostsAcrossPostSources()
    {
        var context = await ContextAsync();

        var first = Value(await Subjects.ListPostsAsync(context.Visa, year: 2024, limit: 1));
        var second = Value(await Subjects.ListPostsAsync(context.Visa, year: 2024, limit: 1, cursor: first.Next));

        first.HasMore.Should().BeTrue();
        second.HasMore.Should().BeFalse();
        var report = first.Data.Should().ContainSingle().Which;
        var announcement = second.Data.Should().ContainSingle().Which;
        (report.PostId, report.RoleType, report.Year, report.Title, report.PostedAt, report.OccurrenceId)
            .Should().Be((context.ReportB, SubjectRoleType.Report, 2024, $"Visa Fashion Week 2024: the shows {run}", "2024-10-20", context.Occurrences[2024]));
        (announcement.PostId, announcement.RoleType, announcement.Title).Should().Be((context.AnnounceA, SubjectRoleType.Announcement, $"Visa Fashion Week 2024 opens {run}"));
        new[] { report.PostSource, announcement.PostSource }.Should().BeEquivalentTo(context.PostSourceB.Url.IdnHost, context.PostSourceA.Url.IdnHost);
        new[] { report.PostSourceId, announcement.PostSourceId }.Should().BeEquivalentTo([context.PostSourceB.Id, context.PostSourceA.Id]);
        report.Link.Should().Be($"https://{context.PostSourceB.Url.IdnHost}/shows-2024");
        Value(await Subjects.ListPostsAsync(context.Visa, year: 2024, cursor: second.Next)).Data.Should().BeEmpty();

        var all = Value(await Subjects.ListPostsAsync(context.Visa));

        all.Data.Select(post => post.PostId).Should().Equal(context.ReturnA, context.ReportB, context.AnnounceA, context.HistoryB, context.TeaserA);
        all.HasMore.Should().BeFalse();

        var mentions = Value(await Subjects.ListPostsAsync(context.Visa, role: SubjectRoleType.Mention)).Data;

        mentions.Select(post => (post.PostId, post.Year, post.PostedAt, post.OccurrenceId)).Should().Equal(
            (context.HistoryB, 2023, "2023-10", context.Occurrences[2023]), (context.TeaserA, 2022, "2022-05-01", (Guid?)null));
        Value(await Subjects.ListPostsAsync(context.Visa, year: 2022)).Data.Select(post => post.PostId).Should().Equal(context.TeaserA);
        Value(await Subjects.ListPostsAsync(context.Visa, year: 2030)).Data.Should().BeEmpty();

        var fairCursor = Value(await Subjects.ListPostsAsync(context.Fair, limit: 1)).Next;

        Error(await Subjects.ListPostsAsync(context.Visa, cursor: fairCursor)).Type.Should().Be(AppErrorType.Validation);
        Error(await Subjects.ListPostsAsync(context.Visa, year: 1800)).Type.Should().Be(AppErrorType.Validation);
        Error(await Subjects.ListPostsAsync(context.Visa, role: (SubjectRoleType)99)).Type.Should().Be(AppErrorType.Validation);
        Error(await Subjects.ListPostsAsync(context.Visa, limit: 0)).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>The calendar lists a window's occurrences earliest first, the predicted run among them.</summary>
    [Fact]
    public async Task Calendar_ShouldListTheWindow_WithThePredictedRunMarked()
    {
        var context = await ContextAsync();

        var next = Value(await Subjects.CalendarAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31))).Where(entry => entry.SubjectId == context.Visa).ToList();
        var year = Value(await Subjects.CalendarAsync(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31))).Where(entry => entry.SubjectId == context.Fair || entry.SubjectId == context.Visa).ToList();

        var predicted = next.Should().ContainSingle().Which;
        (predicted.SubjectId, predicted.Name, predicted.CadenceType, predicted.Occurrence.IsPredicted, predicted.Occurrence.Starts, predicted.Posts)
            .Should().Be((context.Visa, Visa, CadenceType.Annual, true, new DateOnly(2026, 10, 19), 0L));
        year.Select(entry => (entry.SubjectId, entry.Occurrence.Starts, entry.Posts))
            .Should().Equal((context.Fair, new DateOnly(2025, 5, 10), 1L), (context.Visa, new DateOnly(2025, 10, 20), 1L));
        Value(await Subjects.CalendarAsync(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), domain: "style-fashion"))
            .Where(entry => entry.SubjectId == context.Visa).Select(entry => entry.SubjectId).Should().Equal(context.Visa);
        Value(await Subjects.CalendarAsync(new DateOnly(2025, 10, 23), new DateOnly(2025, 11, 30)))
            .Where(entry => entry.SubjectId == context.Visa).Select(entry => entry.Occurrence.Id).Should().Equal([context.Occurrences[2025]], "a window that starts mid-run still holds it");
        Value(await Subjects.CalendarAsync(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), subjectType: SubjectType.Listing))
            .Should().BeEmpty();

        Error(await Subjects.CalendarAsync(new DateOnly(2025, 2, 1), new DateOnly(2025, 1, 1))).Type.Should().Be(AppErrorType.Validation);
        Error(await Subjects.CalendarAsync(new DateOnly(2025, 1, 1), new DateOnly(2026, 2, 1))).Type.Should().Be(AppErrorType.Validation);
        Error(await Subjects.CalendarAsync(new DateOnly(2025, 1, 1), new DateOnly(2025, 2, 1), subjectType: (SubjectType)99))
            .Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>The change feed pages in log order with an opaque cursor; an old cursor replays, the last one stays put.</summary>
    [Fact]
    public async Task PullEvents_ShouldPageAndReplay_WithAnOpaqueCursor()
    {
        var start = await FeedHeadAsync();
        var context = await ContextAsync();

        var all = await PollEventsAsync(start, page => page.Data.Count >= 7);

        all.Data.Select(change => (change.Type, change.SubjectId)).Should().Equal(
            (SubjectEventType.SubjectCreated, context.Visa), (SubjectEventType.OccurrenceAdded, context.Visa), (SubjectEventType.OccurrenceAdded, context.Visa),
            (SubjectEventType.OccurrenceAdded, context.Visa), (SubjectEventType.OccurrencePredicted, context.Visa),
            (SubjectEventType.SubjectCreated, context.Fair), (SubjectEventType.OccurrenceAdded, context.Fair));
        all.HasMore.Should().BeFalse();
        all.Data.Select(change => change.EventId).Should().OnlyHaveUniqueItems();
        var created = all.Data[0];
        (created.Name, created.SubjectType, created.PrimaryDomain, created.CadenceType, created.Status).Should().Be((Visa, SubjectType.Event, FashionDomain, CadenceType.Annual, SubjectStatus.Active));
        all.Data[4].OccurrenceId.Should().Be(context.Occurrences[2026]);
        all.Data[4].Occurrence!.IsPredicted.Should().BeTrue();
        all.Data[1].Occurrence!.Place!.City.Should().Be("Tashkent");

        var first = Value(await Subjects.PullEventsAsync(start, 3));
        var second = Value(await Subjects.PullEventsAsync(first.Next, 3));
        var third = Value(await Subjects.PullEventsAsync(second.Next, 3));
        var end = Value(await Subjects.PullEventsAsync(third.Next, 3));
        var replay = Value(await Subjects.PullEventsAsync(first.Next, 3));

        (first.HasMore, second.HasMore, third.HasMore, end.HasMore).Should().Be((true, true, false, false));
        first.Data.Concat(second.Data).Concat(third.Data).Select(change => change.EventId).Should().Equal(all.Data.Select(change => change.EventId));
        end.Data.Should().BeEmpty();
        end.Next.Should().Be(third.Next, "nothing new arrived");
        replay.Data.Select(change => change.EventId).Should().Equal(second.Data.Select(change => change.EventId));

        Value(await Subjects.PullEventsAsync(start, subjectType: SubjectType.Listing)).Data.Should().BeEmpty();
        Value(await Subjects.PullEventsAsync(start, domain: "hobbies-interests")).Data.Select(change => change.SubjectId)
            .Should().Equal(context.Fair, context.Fair);
        Error(await Subjects.PullEventsAsync("not-a-cursor")).Type.Should().Be(AppErrorType.Validation);
        Error(await Subjects.PullEventsAsync(limit: 0)).Type.Should().Be(AppErrorType.Validation);
        Error(await Subjects.PullEventsAsync(limit: SubjectRouteConstants.MaxEventsLimit + 1)).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>Malformed searches are refused.</summary>
    [Fact]
    public async Task Reads_ShouldRefuseMalformedFilters()
    {
        _ = await ContextAsync();

        Error(await Subjects.SearchAsync("Visa", limit: 0)).Type.Should().Be(AppErrorType.Validation);
        Error(await Subjects.SearchAsync("Visa", (SubjectType)99)).Type.Should().Be(AppErrorType.Validation);
        Error(await Subjects.SearchAsync("Visa", domain: "Style Fashion!")).Type.Should().Be(AppErrorType.Validation);
        Error(await Subjects.SearchAsync(new string('v', SubjectQueryRules.MaxQueryLength + 1))).Type.Should().Be(AppErrorType.Validation);
    }

    private async Task<Context> ContextAsync()
    {
        var unique = Guid.NewGuid().ToString("N")[..12];
        var postSourceA = await PostSourceAsync($"a-{unique}.example");
        var postSourceB = await PostSourceAsync($"b-{unique}.example");
        var announceA = await PostAsync(postSourceA, "opens-2024", "Visa Fashion Week 2024 opens", "2024-10-10");
        var reportB = await PostAsync(postSourceB, "shows-2024", "Visa Fashion Week 2024: the shows", "2024-10-20");
        var returnA = await PostAsync(postSourceA, "returns-2025", "Visa Fashion Week returns", "2025-09-01");
        var historyB = await PostAsync(postSourceB, "history", "How Tashkent's fashion week began", "2023-10");
        var teaserA = await PostAsync(postSourceA, "teaser", "A fashion week for Tashkent?", "2022-05-01");
        var fairA = await PostAsync(postSourceA, "fair-2025", "Samarkand craft fair in May", "2025-04-01");
        var now = Clock.GetUtcNow();
        var occurrences = new Dictionary<int, Guid> { [2023] = Guid.NewGuid(), [2024] = Guid.NewGuid(), [2025] = Guid.NewGuid(), [2026] = Guid.NewGuid() };
        var place = new OccurrencePlaceModel { Venue = "Uzexpocentre", City = "Tashkent", Country = "Uzbekistan" };
        var visa = new SubjectSeed
        {
            Name = Visa, Aliases = ["Toshkent moda haftaligi"], PrimaryDomain = FashionDomain, CadenceType = CadenceType.Annual, SeenAtUtc = now,
            Occurrences =
            [
                Occurrence(occurrences[2023], new DateOnly(2023, 10, 16), OccurrenceStatus.Held, place),
                Occurrence(occurrences[2024], new DateOnly(2024, 10, 14), OccurrenceStatus.Held, place),
                Occurrence(occurrences[2025], new DateOnly(2025, 10, 20), OccurrenceStatus.Scheduled, place),
                Occurrence(occurrences[2026], new DateOnly(2026, 10, 19), OccurrenceStatus.Scheduled, place) with { CertaintyType = DateCertaintyType.Estimated, IsPredicted = true },
            ],
            Relations =
            [
                Relation(announceA, occurrences[2024], SubjectRoleType.Announcement, now),
                Relation(reportB, occurrences[2024], SubjectRoleType.Report, now),
                Relation(returnA, occurrences[2025], SubjectRoleType.Announcement, now),
                Relation(historyB, occurrences[2023], SubjectRoleType.Mention, now),
                new SubjectRelationSeed { PostId = teaserA, RoleType = SubjectRoleType.Mention, BoundAtUtc = now },
            ],
        };
        var fairOccurrence = Guid.NewGuid();
        var fair = new SubjectSeed
        {
            Name = Fair, PrimaryDomain = CraftDomain, SeenAtUtc = now.AddMinutes(-1),
            Occurrences = [Occurrence(fairOccurrence, new DateOnly(2025, 5, 10), OccurrenceStatus.Scheduled, null) with { Ends = new DateOnly(2025, 5, 12) }],
            Relations = [Relation(fairA, fairOccurrence, SubjectRoleType.Announcement, now)],
        };
        await SeedAsync(visa);
        await SeedAsync(fair);

        return new Context(postSourceA, postSourceB, visa.Id, fair.Id, occurrences, announceA, reportB, returnA, historyB, teaserA);
    }

    private async Task<PostSourceModel> PostSourceAsync(string handle) =>
        Value(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web(handle, PostSourceReadMethod.Sitemap),
            PostPublisherId = await Declarer.PublisherIdAsync(handle),
        }));

    private async Task<Guid> PostAsync(PostSourceModel source, string key, string title, string? postedAt)
    {
        title = $"{title} {run}";
        string url = $"https://{source.Url.IdnHost}/{key}";
        var capture = new Capture
        {
            ExternalKey = key, Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = Clock.GetUtcNow().ToUniversalTime(),
            Body = Encoding.UTF8.GetBytes(title), ContentProjection = title, ContentType = "text/html", HttpStatus = 200,
        };
        var envelope = new PostEnvelope
        {
            Title = title, Text = title, Type = PostType.Event, Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
            PostedAt = postedAt is null ? null : new PostTimestamp
            {
                Value = postedAt, PrecisionLevel = postedAt.Length switch { 4 => DatePrecisionLevel.Year, 7 => DatePrecisionLevel.Month, _ => DatePrecisionLevel.Day },
            },
        };

        return Value(await Posts.SaveCaptureAsync(source.Id, null, capture, envelope)).Post.Id;
    }

    /// <summary>Seeds a bare marker subject and reads the change feed until it shows and the feed ends, so a case that reads
    /// from the returned cursor sees only its own changes. The feed's end alone is not its head: the module holds a
    /// committed change back while an older write is open in any database of its PostgreSQL server, such as a parallel
    /// suite's, so an earlier case's changes would show after the cursor.</summary>
    private async Task<string?> FeedHeadAsync()
    {
        var marker = new SubjectSeed { Name = $"Feed marker {run}", SeenAtUtc = Clock.GetUtcNow() };
        await SeedAsync(marker);

        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        string? cursor = null;
        var marked = false;
        while (true)
        {
            var page = Value(await Subjects.PullEventsAsync(cursor, SubjectRouteConstants.MaxEventsLimit));
            cursor = page.Next ?? cursor;
            marked = marked || page.Data.Any(change => change.SubjectId == marker.Id);

            if (page.HasMore) continue;
            if (marked) return cursor;
            if (elapsed.Elapsed > TimeSpan.FromSeconds(30))
                throw new Xunit.Sdk.XunitException("The change feed never showed the marker subject.");

            await Task.Delay(50);
        }
    }

    private async Task<CursorPage<SubjectEvent>> PollEventsAsync(string? start, Func<CursorPage<SubjectEvent>, bool> ready)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var page = Value(await Subjects.PullEventsAsync(start));

            if (ready(page) || elapsed.Elapsed > TimeSpan.FromSeconds(5))
                return page;

            await Task.Delay(50);
        }
    }

    private static OccurrenceModel Occurrence(Guid id, DateOnly starts, OccurrenceStatus status, OccurrencePlaceModel? place) => new()
    {
        Id = id, Label = starts.Year.ToString(System.Globalization.CultureInfo.InvariantCulture), Starts = starts, Ends = starts.AddDays(5), PrecisionLevel = DatePrecisionLevel.Day,
        CertaintyType = DateCertaintyType.Stated, Status = status, Place = place,
    };

    private static SubjectRelationSeed Relation(Guid postId, Guid occurrenceId, SubjectRoleType role, DateTimeOffset at) =>
        new() { PostId = postId, OccurrenceId = occurrenceId, RoleType = role, BoundAtUtc = at };

    private static T Value<T>(Result<T> result) where T : notnull =>
        result is Result<T>.Success success ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    private static AppError Error<T>(Result<T> result) where T : notnull =>
        result is Result<T>.Failure failure ? failure.Error : throw new Xunit.Sdk.XunitException("Expected failure.");

    private sealed record Context(PostSourceModel PostSourceA, PostSourceModel PostSourceB, Guid Visa, Guid Fair, Dictionary<int, Guid> Occurrences,
        Guid AnnounceA, Guid ReportB, Guid ReturnA, Guid HistoryB, Guid TeaserA);
}
