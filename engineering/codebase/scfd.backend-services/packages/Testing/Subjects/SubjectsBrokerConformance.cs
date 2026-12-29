using System.Text;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using Xunit;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Subjects;

/// <summary>Specifies the subject reads shared by the in-process module, the HTTP form and the fake.</summary>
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
    protected abstract IContentSourceDeclarer Declarer { get; }

    /// <summary>Gets the post store each case saves its posts through.</summary>
    protected abstract IPostBroker Posts { get; }

    /// <summary>Gets the subject reads under test.</summary>
    protected abstract ISubjectsBroker Subjects { get; }

    /// <summary>Gets the implementation's clock.</summary>
    protected abstract IUtcClock Clock { get; }

    /// <summary>Writes a subject into the store as resolution would, with its creation events.</summary>
    /// <param name="seed">The subject, its occurrences and its bound posts.</param>
    protected abstract Task SeedAsync(SubjectSeed seed);

    /// <summary>A search finds the event by name with the years it covers, the predicted one marked.</summary>
    [Fact]
    public async Task Search_ShouldReturnTheEventWithItsYearsAndCounts()
    {
        var context = await ContextAsync();

        var hits = (await Subjects.SearchAsync("Visa Fashion Week", year: null)).ValueOrThrow().Where(found => found.Id == context.Visa).ToList();

        var hit = hits.Should().ContainSingle().Which;
        hit.Id.Should().Be(context.Visa);
        hit.SubjectType.Should().Be(SubjectType.Event);
        hit.Name.Should().Be(Visa);
        hit.PrimaryDomain.Should().Be(FashionDomain);
        hit.PrimaryDomainLabel.Should().NotBeNull("a subject's domain is shown by its label");
        hit.CadenceType.Should().Be(CadenceType.Annual);
        hit.Score.Should().BeInRange(0.35m, 1m);
        hit.Years.Select(year => (year.Year, year.Occurrences, year.IsPredicted, year.Posts)).Should().Equal(
            (2022, 0L, false, 1L), (2023, 1L, false, 1L), (2024, 1L, false, 2L), (2025, 1L, false, 1L), (2026, 0L, true, 0L));
        hit.Predicted.Should().Be(new DateOnly(2026, 10, 19));
        (hit.Occurrences, hit.Posts, hit.ContentSources).Should().Be((3L, 5L, 2L));

        (await Subjects.SearchAsync("visa fashion week", year: null, domain: "style-fashion")).ValueOrThrow().Where(found => found.Id == context.Visa).Select(found => found.Id)
            .Should().Equal(context.Visa);
        (await Subjects.SearchAsync("Visa Fashion Week", year: null, domain: "hobbies-interests")).ValueOrThrow().Should().BeEmpty();
        (await Subjects.SearchAsync("Visa Fashion Week", year: null, SubjectType.Listing)).ValueOrThrow().Should().BeEmpty();

        var listed = (await Subjects.SearchAsync(null, year: null, domain: "hobbies-interests")).ValueOrThrow().Where(found => found.Id == context.Fair).ToList().Should().ContainSingle().Which;

        listed.Id.Should().Be(context.Fair);
        listed.Score.Should().BeNull();
        listed.Years.Select(year => year.Year).Should().Equal(2025);
    }

    /// <summary>A year keeps the subjects with an occurrence or a post in it, however few the limit takes.</summary>
    [Fact]
    public async Task Search_ShouldKeepTheSubjectsOfAYear_BeforeTheLimitCuts()
    {
        var context = await ContextAsync();
        // Older than every other subject and the only one of 2019, so a limit cut before the year filter loses it.
        var old = new SubjectSeed
        {
            Name = $"Silk Road Expo {run}", PrimaryDomain = CraftDomain, SeenAtUtc = Clock.UtcNow.AddDays(-30),
            Occurrences = [Occurrence(Guid.NewGuid(), new DateOnly(2019, 6, 1), OccurrenceStatus.Held, null)],
        };
        await SeedAsync(old);

        async Task<IReadOnlyList<Guid>> OfYear(int year, string? domain) =>
            [.. (await Subjects.SearchAsync(null, year, domain: domain, limit: SubjectRouteConstants.MaxSearchLimit)).ValueOrThrow().Select(found => found.Id)];

        // 2022 holds a post and no occurrence, 2026 the predicted run only.
        (await OfYear(2022, "style-fashion")).Should().Contain(context.Visa);
        (await OfYear(2026, "style-fashion")).Should().Contain(context.Visa);
        (await OfYear(2021, "style-fashion")).Should().NotContain(context.Visa);
        (await OfYear(2025, "hobbies-interests")).Should().Contain(context.Fair);
        (await OfYear(2022, "hobbies-interests")).Should().NotContain(context.Fair);
        (await Subjects.SearchAsync(null, 2019, limit: 1)).ValueOrThrow().Select(found => found.Id).Should().Equal(old.Id);
        Error(await Subjects.SearchAsync(null, SubjectQueryRules.MinYear - 1)).Type.Should().Be(AppErrorType.Validation);
        Error(await Subjects.SearchAsync(null, SubjectQueryRules.MaxYear + 1)).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>An occurrence that runs over New Year belongs to both years in every read, and so do its posts.</summary>
    [Fact]
    public async Task Years_ShouldHoldAnOccurrenceInEveryYearItHasADayIn()
    {
        var source = await ContentSourceAsync($"new-year-{Guid.NewGuid():N}.example");
        var opens = await PostAsync(source, "new-year-fair", "New Year fair opens", "2017-12-20");
        var occurrence = Guid.NewGuid();
        var fair = new SubjectSeed
        {
            Name = $"New Year Fair {run}", PrimaryDomain = CraftDomain, SeenAtUtc = Clock.UtcNow,
            Occurrences = [Occurrence(occurrence, new DateOnly(2017, 12, 28), OccurrenceStatus.Held, null) with { Ends = new DateOnly(2018, 1, 5) }],
            Relations = [Relation(opens, occurrence, SubjectRoleType.Announcement, Clock.UtcNow)],
        };
        await SeedAsync(fair);
        // A fair with no post, so only its dates can keep it in a year's search.
        var unposted = new SubjectSeed
        {
            Name = $"Unposted New Year Fair {run}", PrimaryDomain = CraftDomain, SeenAtUtc = Clock.UtcNow,
            Occurrences = [Occurrence(Guid.NewGuid(), new DateOnly(2017, 12, 28), OccurrenceStatus.Held, null) with { Ends = new DateOnly(2018, 1, 5) }],
        };
        await SeedAsync(unposted);

        foreach (int year in new[] { 2017, 2018 })
        {
            (await Subjects.SearchAsync(null, year)).ValueOrThrow().Select(found => found.Id).Should().Contain([fair.Id, unposted.Id], "each has a day in {0}", year);
            (await Subjects.ListPostsAsync(fair.Id, year)).ValueOrThrow().Data.Select(post => (post.PostId, post.Year)).Should().Equal((opens, 2017));
        }

        foreach (int year in new[] { 2016, 2019 })
        {
            (await Subjects.SearchAsync(null, year)).ValueOrThrow().Select(found => found.Id).Should().NotContain([fair.Id, unposted.Id], "neither has a day in {0}", year);
            (await Subjects.ListPostsAsync(fair.Id, year)).ValueOrThrow().Data.Should().BeEmpty();
        }

        var summary = (await Subjects.SearchAsync(null, 2018)).ValueOrThrow().Single(found => found.Id == fair.Id);
        summary.Years.Select(year => (year.Year, year.Occurrences, year.IsPredicted, year.Posts)).Should().Equal((2017, 1L, false, 1L), (2018, 1L, false, 1L));
        (summary.Occurrences, summary.Posts).Should().Be((1L, 1L), "the totals count it once");
        var timeline = (await Subjects.GetAsync(fair.Id)).ValueOrThrow();
        timeline.Years.Select(year => (year.Year, year.Posts, year.Occurrences.Single().Id)).Should().Equal((2017, 1L, occurrence), (2018, 1L, occurrence));
    }

    /// <summary>A subject reads with its occurrences by year: dates, status, place and the predicted run.</summary>
    [Fact]
    public async Task Get_ShouldGroupOccurrencesByYear_AndMarkThePredictedRun()
    {
        var context = await ContextAsync();

        var timeline = (await Subjects.GetAsync(context.Visa)).ValueOrThrow();

        timeline.Id.Should().Be(context.Visa);
        timeline.RequestedId.Should().BeNull();
        timeline.Name.Should().Be(Visa);
        timeline.Aliases.Should().Contain("Toshkent moda haftaligi");
        (timeline.Posts, timeline.ContentSources).Should().Be((5L, 2L));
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

    /// <summary>A year's posts come from every source, newest first, page by page; a role filters them.</summary>
    [Fact]
    public async Task ListPosts_ShouldPageAYearsPostsAcrossContentSources()
    {
        var context = await ContextAsync();

        var first = (await Subjects.ListPostsAsync(context.Visa, year: 2024, limit: 1)).ValueOrThrow();
        var second = (await Subjects.ListPostsAsync(context.Visa, year: 2024, limit: 1, cursor: first.Next)).ValueOrThrow();

        first.HasMore.Should().BeTrue();
        second.HasMore.Should().BeFalse();
        var report = first.Data.Should().ContainSingle().Which;
        var announcement = second.Data.Should().ContainSingle().Which;
        (report.PostId, report.RoleType, report.Year, report.Title, report.PostedAt, report.OccurrenceId)
            .Should().Be((context.ReportB, SubjectRoleType.Report, 2024, $"Visa Fashion Week 2024: the shows {run}", "2024-10-20", context.Occurrences[2024]));
        (announcement.PostId, announcement.RoleType, announcement.Title).Should().Be((context.AnnounceA, SubjectRoleType.Announcement, $"Visa Fashion Week 2024 opens {run}"));
        new[] { report.ContentSource, announcement.ContentSource }.Should().BeEquivalentTo(context.ContentSourceB.Url.IdnHost, context.ContentSourceA.Url.IdnHost);
        new[] { report.ContentSourceId, announcement.ContentSourceId }.Should().BeEquivalentTo([context.ContentSourceB.Id, context.ContentSourceA.Id]);
        report.Link.Should().Be($"https://{context.ContentSourceB.Url.IdnHost}/shows-2024");
        (await Subjects.ListPostsAsync(context.Visa, year: 2024, cursor: second.Next)).ValueOrThrow().Data.Should().BeEmpty();

        var all = (await Subjects.ListPostsAsync(context.Visa)).ValueOrThrow();

        all.Data.Select(post => post.PostId).Should().Equal(context.ReturnA, context.ReportB, context.AnnounceA, context.HistoryB, context.TeaserA);
        all.HasMore.Should().BeFalse();

        var mentions = (await Subjects.ListPostsAsync(context.Visa, role: SubjectRoleType.Mention)).ValueOrThrow().Data;

        mentions.Select(post => (post.PostId, post.Year, post.PostedAt, post.OccurrenceId)).Should().Equal(
            (context.HistoryB, 2023, "2023-10", context.Occurrences[2023]), (context.TeaserA, 2022, "2022-05-01", (Guid?)null));
        (await Subjects.ListPostsAsync(context.Visa, year: 2022)).ValueOrThrow().Data.Select(post => post.PostId).Should().Equal(context.TeaserA);
        (await Subjects.ListPostsAsync(context.Visa, year: 2030)).ValueOrThrow().Data.Should().BeEmpty();

        var fairCursor = (await Subjects.ListPostsAsync(context.Fair, limit: 1)).ValueOrThrow().Next;

        Refused(await Subjects.ListPostsAsync(context.Visa, cursor: fairCursor), "cursor subjects.cursor_invalid");
        Refused(await Subjects.ListPostsAsync(context.Visa, year: 1800), "year subjects.year_out_of_range");
        Refused(await Subjects.ListPostsAsync(context.Visa, role: (SubjectRoleType)99), "role subjects.role_unknown");
        Refused(await Subjects.ListPostsAsync(context.Visa, limit: 0), "limit request.limit_out_of_range");
    }

    /// <summary>The calendar lists a window's occurrences earliest first, the predicted run among them.</summary>
    [Fact]
    public async Task Calendar_ShouldListTheWindow_WithThePredictedRunMarked()
    {
        var context = await ContextAsync();

        var next = (await Subjects.CalendarAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31))).ValueOrThrow().Where(entry => entry.SubjectId == context.Visa).ToList();
        var year = (await Subjects.CalendarAsync(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31))).ValueOrThrow().Where(entry => entry.SubjectId == context.Fair || entry.SubjectId == context.Visa).ToList();

        var predicted = next.Should().ContainSingle().Which;
        (predicted.SubjectId, predicted.Name, predicted.CadenceType, predicted.Occurrence.IsPredicted, predicted.Occurrence.Starts, predicted.Posts)
            .Should().Be((context.Visa, Visa, CadenceType.Annual, true, new DateOnly(2026, 10, 19), 0L));
        year.Select(entry => (entry.SubjectId, entry.Occurrence.Starts, entry.Posts))
            .Should().Equal((context.Fair, new DateOnly(2025, 5, 10), 1L), (context.Visa, new DateOnly(2025, 10, 20), 1L));
        (await Subjects.CalendarAsync(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), domain: "style-fashion")).ValueOrThrow()
            .Where(entry => entry.SubjectId == context.Visa).Select(entry => entry.SubjectId).Should().Equal(context.Visa);
        (await Subjects.CalendarAsync(new DateOnly(2025, 10, 23), new DateOnly(2025, 11, 30))).ValueOrThrow()
            .Where(entry => entry.SubjectId == context.Visa).Select(entry => entry.Occurrence.Id).Should().Equal([context.Occurrences[2025]], "a window that starts mid-run still holds it");
        (await Subjects.CalendarAsync(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), subjectType: SubjectType.Listing)).ValueOrThrow()
            .Should().BeEmpty();

        Error(await Subjects.CalendarAsync(new DateOnly(2025, 2, 1), new DateOnly(2025, 1, 1))).Type.Should().Be(AppErrorType.Validation);
        Error(await Subjects.CalendarAsync(new DateOnly(2025, 1, 1), new DateOnly(2026, 2, 1))).Type.Should().Be(AppErrorType.Validation);
        Error(await Subjects.CalendarAsync(new DateOnly(2025, 1, 1), new DateOnly(2025, 2, 1), subjectType: (SubjectType)99))
            .Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>The change feed pages in log order by an opaque cursor; an old one replays.</summary>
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

        var first = (await Subjects.PullEventsAsync(start, 3)).ValueOrThrow();
        var second = (await Subjects.PullEventsAsync(first.Next, 3)).ValueOrThrow();
        var third = (await Subjects.PullEventsAsync(second.Next, 3)).ValueOrThrow();
        var end = (await Subjects.PullEventsAsync(third.Next, 3)).ValueOrThrow();
        var replay = (await Subjects.PullEventsAsync(first.Next, 3)).ValueOrThrow();

        (first.HasMore, second.HasMore, third.HasMore, end.HasMore).Should().Be((true, true, false, false));
        first.Data.Concat(second.Data).Concat(third.Data).Select(change => change.EventId).Should().Equal(all.Data.Select(change => change.EventId));
        end.Data.Should().BeEmpty();
        end.Next.Should().Be(third.Next, "nothing new arrived");
        replay.Data.Select(change => change.EventId).Should().Equal(second.Data.Select(change => change.EventId));

        (await Subjects.PullEventsAsync(start, subjectType: SubjectType.Listing)).ValueOrThrow().Data.Should().BeEmpty();
        (await Subjects.PullEventsAsync(start, domain: "hobbies-interests")).ValueOrThrow().Data.Select(change => change.SubjectId)
            .Should().Equal(context.Fair, context.Fair);
        Refused(await Subjects.PullEventsAsync("not-a-cursor"), "cursor subjects.cursor_invalid");
        Refused(await Subjects.PullEventsAsync(limit: 0), "limit request.limit_out_of_range");
        Refused(await Subjects.PullEventsAsync(limit: SubjectRouteConstants.MaxEventsLimit + 1), "limit request.limit_out_of_range");
    }

    /// <summary>Malformed searches are refused.</summary>
    [Fact]
    public async Task Reads_ShouldRefuseMalformedFilters()
    {
        _ = await ContextAsync();

        Refused(await Subjects.SearchAsync("Visa", year: null, limit: 0), "limit request.limit_out_of_range");
        Refused(await Subjects.SearchAsync("Visa", year: null, (SubjectType)99), "type subjects.type_unknown");
        Refused(await Subjects.SearchAsync("Visa", year: null, domain: "Style Fashion!"), "domain subjects.domain_malformed");
        Refused(await Subjects.SearchAsync(new string('v', SubjectQueryRules.MaxQueryLength + 1), year: null), "q subjects.query_length");
    }

    private async Task<Context> ContextAsync()
    {
        var unique = Guid.NewGuid().ToString("N")[..12];
        var contentSourceA = await ContentSourceAsync($"a-{unique}.example");
        var contentSourceB = await ContentSourceAsync($"b-{unique}.example");
        var announceA = await PostAsync(contentSourceA, "opens-2024", "Visa Fashion Week 2024 opens", "2024-10-10");
        var reportB = await PostAsync(contentSourceB, "shows-2024", "Visa Fashion Week 2024: the shows", "2024-10-20");
        var returnA = await PostAsync(contentSourceA, "returns-2025", "Visa Fashion Week returns", "2025-09-01");
        var historyB = await PostAsync(contentSourceB, "history", "How Tashkent's fashion week began", "2023-10");
        var teaserA = await PostAsync(contentSourceA, "teaser", "A fashion week for Tashkent?", "2022-05-01");
        var fairA = await PostAsync(contentSourceA, "fair-2025", "Samarkand craft fair in May", "2025-04-01");
        var now = Clock.UtcNow;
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

        return new Context(contentSourceA, contentSourceB, visa.Id, fair.Id, occurrences, announceA, reportB, returnA, historyB, teaserA);
    }

    private async Task<ContentSourceModel> ContentSourceAsync(string handle) =>
        (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(handle) },
        })).ValueOrThrow();

    private async Task<Guid> PostAsync(ContentSourceModel source, string key, string title, string? postedAt)
    {
        title = $"{title} {run}";
        string url = $"https://{source.Url.IdnHost}/{key}";
        var capture = new Capture
        {
            ExternalKey = key, Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = Clock.UtcNow,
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

        return (await Posts.SaveCaptureAsync(source.Id, null, capture, envelope)).ValueOrThrow().Post.Id;
    }

    /// <summary>Seeds a bare marker subject and reads the change feed until its head is found.</summary>
    private async Task<string?> FeedHeadAsync()
    {
        var marker = new SubjectSeed { Name = $"Feed marker {run}", SeenAtUtc = Clock.UtcNow };
        await SeedAsync(marker);

        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        string? cursor = null;
        var marked = false;
        while (true)
        {
            var page = (await Subjects.PullEventsAsync(cursor, SubjectRouteConstants.MaxEventsLimit)).ValueOrThrow();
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
            var page = (await Subjects.PullEventsAsync(start)).ValueOrThrow();

            if (ready(page))
                return page;
            if (elapsed.Elapsed > TimeSpan.FromSeconds(60))
                throw new TimeoutException($"No awaited page within a minute; the last one held {page.Data.Count} changes.");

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

    private static AppError Error<T>(Result<T> result) where T : notnull =>
        result is Result<T>.Failure failure ? failure.Error : throw new Xunit.Sdk.XunitException("Expected failure.");

    // A client reads the path as the wire writes it, in camelCase.
    private static void Refused<T>(Result<T> result, string field) where T : notnull =>
        Error(result).Should().BeOfType<ValidationError>().Which.Failures.Select(failure => $"{failure.Property} {failure.Code}").Should()
            .ContainSingle().Which.Should().BeEquivalentTo(field);

    private sealed record Context(ContentSourceModel ContentSourceA, ContentSourceModel ContentSourceB, Guid Visa, Guid Fair, Dictionary<int, Guid> Occurrences,
        Guid AnnounceA, Guid ReportB, Guid ReturnA, Guid HistoryB, Guid TeaserA);
}
