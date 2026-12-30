using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Integration.Delivery;
using Scfd.Tests.Integration.PostExtraction;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using static Scfd.Tests.Integration.Subjects.SubjectsHost;

namespace Scfd.Tests.Integration.Subjects;

/// <summary>The subject layer over PostgreSQL on scripted extraction rows, with the operator's actions.</summary>
public sealed class SubjectResolutionTests
{
    private const string Tfw = "Tashkent Fashion Week";

    [Fact]
    public async Task TwoYearsFromTwoContentSources_ShouldMakeOneEvent_WithAnAnnualCadenceAndAPredictedThird()
    {
        await using var host = await StartAsync();
        var other = await host.ContentSourceAsync("moda.uz");

        var (first, created) = await host.EventAsync("tfw-2025", Event(Tfw, "Toshkent moda haftaligi", [Run("2025-10-20", "2025-10-25")]));
        var (second, bound) = await host.EventAsync("nedelya", Event(Tfw, "Неделя моды в Ташкенте", [Run("2026-10-19", "2026-10-24")], city: "Ташкент"),
            other, "moda.uz");
        var (third, again) = await host.EventAsync("tfw-2026", Event(Tfw, "Tashkent Fashion Week 2026", [Run("2026-10-19", "2026-10-24")]));

        created.Outcome.Should().Be("created");
        bound.Outcome.Should().Be("bound");
        bound.SubjectId.Should().Be(created.SubjectId!.Value);
        bound.Confidence.Should().Be(1m);
        again.OccurrenceId.Should().Be(bound.OccurrenceId!.Value, "the same edition from another post");
        var subjectId = created.SubjectId.Value;
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subjects")).Should().Be(1);
        (await host.ScalarAsync<string>("""
            SELECT string_agg(label || ':' || starts || ':' || COALESCE(ends::text,'') || ':' || certainty_type || ':' || is_predicted || ':' || status, ','
                ORDER BY starts) FROM scfd.subject_occurrences
            """)).Should().Be("2025:2025-10-20:2025-10-25:stated:false:scheduled,2026:2026-10-19:2026-10-24:stated:false:scheduled,"
            + "2027:2027-10-19:2027-10-24:estimated:true:scheduled");
        (await host.ScalarAsync<string>("SELECT cadence_type || ':' || cadence_confidence FROM scfd.subjects")).Should().Be("annual:0.652");

        var detail = (await host.Subjects().GetAsync(subjectId)).ValueOrThrow();

        detail.Subject.Name.Should().Be(Tfw);
        detail.Subject.NameKey.Should().Be("fashion tashkent week");
        detail.Subject.Aliases.Should().Contain(["Toshkent moda haftaligi", "Неделя моды в Ташкенте", "Tashkent Fashion Week 2026"]);
        detail.Subject.PrimaryDomain.Should().Be("style-fashion/womens-fashion");
        detail.Subject.Facts.GetRawText().Should().NotContain("evidence").And.NotContain("Kirish");
        detail.Years.Select(year => year.Year).Should().Equal(2025, 2026, 2027);
        detail.Relations.Select(relation => (relation.PostId, relation.Role, relation.ContentSource)).Should().Equal(
            (first, "announcement", "mstar.uz"), (second, "announcement", "moda.uz"), (third, "announcement", "mstar.uz"));

        var hits = (await host.Subjects().SearchAsync(new SubjectSearchRequest { Query = "Неделя моды Ташкент", Domain = "style-fashion" }))
            .ValueOrThrow();

        hits.Should().ContainSingle();
        hits[0].Years.Should().Equal(2025, 2026);
        hits[0].Predicted.Should().Be(new DateOnly(2027, 10, 19));
        hits[0].Posts.Should().Be(3);
        (await host.Subjects().SearchAsync(new SubjectSearchRequest { Query = "Tashkent Fashion Week", Domain = "real-estate" }))
            .ValueOrThrow().Should().BeEmpty();

        var (_, confirmed) = await host.EventAsync("tfw-2027", Event(Tfw, null, [Run("2027-10-18", "2027-10-23")]));

        confirmed.Outcome.Should().Be("bound");
        (await host.ScalarAsync<string>("""
            SELECT string_agg(starts || ':' || is_predicted, ',' ORDER BY starts) FROM scfd.subject_occurrences WHERE starts>='2027-01-01'
            """)).Should().Be("2027-10-18:false,2028-10-18:true", "the real run replaces the prediction, and the next one is predicted");
        (await host.ScalarAsync<string>("""
            SELECT h->>'field' FROM scfd.subject_occurrences o, jsonb_array_elements(o.history) h WHERE o.starts='2027-10-18'
            """)).Should().Be("predicted");

        var report = (await host.Subjects().ReportAsync()).ValueOrThrow();

        report.Types.Should().Equal(new Dictionary<string, long> { ["event"] = 1 });
        report.Cadences.Should().Equal(new Dictionary<string, long> { ["annual"] = 1 });
        report.Occurrences.Should().Equal(new Dictionary<string, long> { ["predicted"] = 1, ["scheduled"] = 3 });
        report.Roles.Should().Equal(new Dictionary<string, long> { ["announcement"] = 4 });
    }

    [Fact]
    public async Task DatedAnnouncementsAndReports_ShouldKeepDistinctEditionsInTheSameYear()
    {
        await using var host = await StartAsync();
        const string name = "Teplo Fest";
        var (_, winter) = await host.EventAsync("teplo-winter", Event(name, null,
            [Run("2025-12-26", "2025-12-28")], editionLabel: "2025"));
        var (_, autumn) = await host.EventAsync("teplo-autumn", Event(name, null,
            [Run("2025-09-19", "2025-09-21")], editionLabel: "2025"));
        var (_, report) = await host.EventAsync("teplo-other-dated-report", Event(name, null,
            [Run("2025-09-28")], editionLabel: "2025", role: "report", status: "held"));

        autumn.SubjectId.Should().Be(winter.SubjectId);
        Assert.NotEqual(winter.OccurrenceId, autumn.OccurrenceId);
        (await OccurrenceAsync(host, autumn.OccurrenceId!.Value))
            .Should().Be("2025-09-19:2025-09-21:stated:scheduled:0");
        report.SubjectId.Should().Be(winter.SubjectId);
        Assert.NotEqual(autumn.OccurrenceId, report.OccurrenceId);
        Assert.NotEqual(winter.OccurrenceId, report.OccurrenceId);
        (await OccurrenceAsync(host, report.OccurrenceId!.Value)).Should().StartWith("2025-09-28:");
    }

    [Fact]
    public async Task LookupAdvice_ShouldResolveDifferentLanguageNamesWithTheSameVenueAndDate()
    {
        var advisor = new SelectOnlyCandidate();
        await using var host = await TagsHost.StartAsync(enabled: false, ai: false, configure: services =>
        {
            services.AddScfdSubjects();
            services.AddSingleton<IEventMatchAdvisor>(advisor);
        });
        var (_, first) = await host.EventAsync("poetry-invite",
            Event("She'riyat Kechasi", null, [Run("2026-11-13")], venue: "Teplo Store"));
        var (_, report) = await host.EventAsync("poetry-recap",
            Event("Poetry Evening at Teplo Store", null, [Run("2026-11-13")], role: "report", status: "held", venue: "Teplo Store"));

        advisor.Calls.Should().Be(1);
        report.SubjectId.Should().Be(first.SubjectId);
        report.OccurrenceId.Should().Be(first.OccurrenceId);
    }

    [Fact]
    public async Task LookupAdvice_ShouldLeaveThePostForReview_WhenTheChosenEventChangedMeanwhile()
    {
        TagsHost? store = null;
        var advisor = new SelectOnlyCandidate
        {
            OnChosen = id => store!.ExecuteAsync("UPDATE scfd.subjects SET updated_at=updated_at+interval '1 second' WHERE id=@id", ("id", id)),
        };
        await using var host = store = await StartAdvisedAsync(advisor);
        var (_, first) = await host.EventAsync("poetry-invite",
            Event("She'riyat Kechasi", null, [Run("2026-11-13")], venue: "Teplo Store"));

        var (post, report) = await host.EventAsync("poetry-recap",
            Event("Poetry Evening at Teplo Store", null, [Run("2026-11-13")], role: "report", status: "held", venue: "Teplo Store"));

        advisor.Calls.Should().Be(1);
        (report.Outcome, report.Reason, report.SubjectId).Should().Be(("unsure", "needs-event-review", first.SubjectId));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_relations WHERE post_id=@post", ("post", post))).Should().Be(0);
    }

    [Fact]
    public async Task Advice_ShouldEndWithinTheClaimsLease_WhenTheModelDoesNotAnswer()
    {
        var advisor = new SilentAdvisor();
        await using var host = await StartAdvisedAsync(advisor);
        await host.EventAsync("poetry-invite", Event("She'riyat Kechasi", null, [Run("2026-11-13")], venue: "Teplo Store"));
        var post = await host.PostAsync("recap", "Recap of the evening.");
        await host.ExtractAsync(post, "extract-event", Event("Poetry Evening at Teplo Store", null, [Run("2026-11-13")], role: "report",
            status: "held", venue: "Teplo Store"), "style-fashion/womens-fashion");
        (await host.Subjects().BackfillAsync(new SubjectBackfillRequest())).ValueOrThrow().Should().Be(1);

        var working = host.Subjects().ProcessDueAsync();
        await advisor.Asked.Task.WaitAsync(TimeSpan.FromSeconds(30));
        host.Clock.Advance(new SubjectOptions().LeaseDuration - TimeSpan.FromSeconds(20));

        (await working.WaitAsync(TimeSpan.FromSeconds(30))).Should().Be(1);
        (await RelationsAsync(host, post)).Should().Be("extract-event", "the resolver decides alone, and no second host may claim the row yet");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE kind='subject-resolve'")).Should().Be(0);
    }

    [Fact]
    public async Task Process_ShouldLogWithinTheClaimsIds_WhenTheAdvisorFails()
    {
        var logs = new FakeLogCollector();
        await using var host = await StartAdvisedAsync(new FailingAdvisor(),
            services => services.AddSingleton<ILoggerProvider>(new FakeLoggerProvider(logs)));
        await host.EventAsync("poetry-invite", Event("She'riyat Kechasi", null, [Run("2026-11-13")], venue: "Teplo Store"));
        var post = await host.PostAsync("recap", "Recap of the evening.");
        await host.ExtractAsync(post, "extract-event", Event("Poetry Evening at Teplo Store", null, [Run("2026-11-13")], role: "report",
            status: "held", venue: "Teplo Store"), "style-fashion/womens-fashion");
        (await host.Subjects().BackfillAsync(new SubjectBackfillRequest())).ValueOrThrow().Should().Be(1);

        (await host.Subjects().ProcessDueAsync()).Should().Be(1);

        var failed = logs.GetSnapshot().Should().ContainSingle(record => record.Id.Id == 1608).Which;
        failed.Scopes.OfType<IReadOnlyDictionary<string, object?>>().Should().ContainSingle()
            .Which.Should().Contain("PostId", post).And.ContainKeys("ReprocessingRunId", "LeaseOwner");
    }

    private const string Runs = """
        SELECT string_agg(o.starts || ':' || o.status || ':' || jsonb_array_length(o.history) || ':'
            || (SELECT count(*) FROM scfd.subject_relations r WHERE r.occurrence_id=o.id), ',' ORDER BY o.starts)
        FROM scfd.subject_occurrences o WHERE NOT o.is_predicted
        """;

    [Theory]
    [InlineData(ModelProcessingModeType.Auto, ModelProcessingModeType.Auto, 1)]
    [InlineData(ModelProcessingModeType.Off, ModelProcessingModeType.Auto, 0)]
    [InlineData(ModelProcessingModeType.Auto, ModelProcessingModeType.Off, 0)]
    [InlineData(ModelProcessingModeType.Auto, ModelProcessingModeType.Manual, 0)]
    public async Task Advice_ShouldNeverSeeAPostOrACandidate_WhoseSourceRefusesTheModel(
        ModelProcessingModeType post,
        ModelProcessingModeType candidate,
        int calls)
    {
        var advisor = new RecordingAdvisor();
        await using var host = await StartAdvisedAsync(advisor);
        var other = await host.ContentSourceAsync("moda.uz");
        await host.EventAsync("poetry-invite", Event("She'riyat Kechasi", null, [Run("2026-11-13")], venue: "Teplo Store"), other, "moda.uz");
        await SetModeAsync(host, host.ContentSourceId, post);
        await SetModeAsync(host, other, candidate);

        await host.EventAsync("recap", Event("Poetry Evening at Teplo Store", null, [Run("2026-11-13")], role: "report", status: "held",
            venue: "Teplo Store"));

        advisor.Seen.Should().HaveCount(calls);
        advisor.Offered.Should().HaveCount(calls);
    }

    [Fact]
    public async Task Advice_ShouldServeAManualSource_OnlyWhenAnOperatorNamesThePost()
    {
        var advisor = new RecordingAdvisor();
        await using var host = await StartAdvisedAsync(advisor);
        var other = await host.ContentSourceAsync("moda.uz");
        await host.EventAsync("poetry-invite", Event("She'riyat Kechasi", null, [Run("2026-11-13")], venue: "Teplo Store"), other, "moda.uz");
        var post = await host.PostAsync("recap", "Recap of the evening.");
        await host.ExtractAsync(post, "extract-event", Event("Poetry Evening at Teplo Store", null, [Run("2026-11-13")], role: "report",
            status: "held", venue: "Teplo Store"), "style-fashion/womens-fashion");
        await SetModeAsync(host, host.ContentSourceId, ModelProcessingModeType.Manual);
        (await host.Subjects().BackfillAsync(new SubjectBackfillRequest())).ValueOrThrow().Should().Be(1);

        (await host.Subjects().ProcessDueAsync()).Should().Be(1);

        advisor.Seen.Should().BeEmpty("the worker's row names nobody's choice");

        (await host.Subjects().ResolveAsync(post)).ValueOrThrow();

        advisor.Seen.Should().BeEmpty("the worker already bound the post, so the resolver decides alone");

        await host.ExecuteAsync("DELETE FROM scfd.subject_relations WHERE post_id=@post; DELETE FROM scfd.subjects s WHERE NOT EXISTS("
            + "SELECT 1 FROM scfd.subject_relations r WHERE r.subject_id=s.id)", ("post", post));
        (await host.Subjects().ResolveAsync(post)).ValueOrThrow();

        advisor.Seen.Should().ContainSingle().Which.Text.Should().Be("Recap of the evening.");
        advisor.Offered.Should().ContainSingle();
    }

    [Fact]
    public async Task Advice_ShouldNotBeAsked_WhenTheResolverBindsThePostAlone()
    {
        var advisor = new RecordingAdvisor();
        await using var host = await StartAdvisedAsync(advisor);
        await host.EventAsync("tfw", Event(Tfw, null, [Run("2026-10-19", "2026-10-24")]));
        await host.EventAsync("other", Event("Tashkent Fashion Forum Days", null, [Run("2026-05-02")]));
        advisor.Seen.Clear();

        var (_, again) = await host.EventAsync("again", Event(Tfw, null, [Run("2026-10-19", "2026-10-24")]));

        again.Outcome.Should().Be("bound");
        advisor.Seen.Should().BeEmpty();
    }

    [Theory]
    [InlineData("none")]
    [InlineData("listing")]
    public async Task Advice_ShouldNotBeAsked_WhenTheTagsNameNoEvent(string subjectType)
    {
        var advisor = new RecordingAdvisor();
        await using var host = await StartAdvisedAsync(advisor);
        await host.EventAsync("poetry-invite", Event("She'riyat Kechasi", null, [Run("2026-11-13")], venue: "Teplo Store"));
        var post = await host.PostAsync("recap", "Recap of the evening.");
        await host.ExtractAsync(post, "extract-event", Event("Poetry Evening at Teplo Store", null, [Run("2026-11-13")], role: "report",
            status: "held", venue: "Teplo Store"), "style-fashion/womens-fashion");
        (await host.Subjects().BackfillAsync(new SubjectBackfillRequest())).ValueOrThrow().Should().Be(1);
        await host.ExecuteAsync("UPDATE scfd.post_tags SET subject_type=@type WHERE post_id=@post", ("type", subjectType), ("post", post));

        (await host.Subjects().ProcessDueAsync()).Should().Be(1);

        advisor.Seen.Should().BeEmpty("the post is no event any more, whatever its stored answer says");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_relations WHERE post_id=@post", ("post", post))).Should().Be(0);
        (await host.Subjects().BackfillAsync(new SubjectBackfillRequest())).ValueOrThrow().Should().Be(0, "its tags rule the answer out");
    }

    [Theory]
    [InlineData(BudgetStatus.Open, 1)]
    [InlineData(BudgetStatus.Hard, 0)]
    public async Task Advice_ShouldStopAtTheHardSpendLimit(BudgetStatus status, int calls)
    {
        var advisor = new RecordingAdvisor();
        await using var host = await StartAdvisedAsync(advisor, services => services.AddSingleton<IProcessingBudget>(new FixedBudget(status)));
        await host.EventAsync("poetry-invite", Event("She'riyat Kechasi", null, [Run("2026-11-13")], venue: "Teplo Store"));

        var (_, report) = await host.EventAsync("poetry-recap",
            Event("Poetry Evening at Teplo Store", null, [Run("2026-11-13")], role: "report", status: "held", venue: "Teplo Store"));

        advisor.Seen.Should().HaveCount(calls);
        report.Outcome.Should().Be(calls == 0 ? "created" : "unsure", "without a model the resolver decides alone");
    }

    [Fact]
    public async Task Advice_ShouldShowTheRunNearestTheClocksDay_WhenThePostStatesNoDate()
    {
        var advisor = new RecordingAdvisor();
        await using var host = await StartAdvisedAsync(advisor);
        await host.EventAsync("poetry-invite", Linked(Event("She'riyat Kechasi", null, [Run("2031-03-10"), Run("2034-06-20")], venue: "Teplo Store")));
        host.Clock.SetUtcNow(new DateTimeOffset(2034, 6, 1, 9, 0, 0, TimeSpan.Zero));

        await host.EventAsync("poetry-recap", Linked(Event("Poetry Evening at Teplo Store", null, role: "mention", venue: "Teplo Store")));

        advisor.Offered.Should().ContainSingle().Which.StartsOn.Should().Be("2034-06-20", "the host's clock tells the day, not the database's");

        static string Linked(string answer) => answer.Replace("\"link\":null", "\"link\":\"https://teplo.example/poetry\"", StringComparison.Ordinal);
    }

    [Fact]
    public async Task CorrectedDate_ShouldMoveTheRunOnlyThisPostStated()
    {
        await using var host = await StartAsync();
        var (post, created) = await host.EventAsync("fair", Event("Navoi Book Fair", null, [Run("2026-12-20"), Run("2027-01-10")]));

        var first = await host.ReviseAsync(post, "fair", "extract-event", Event("Navoi Book Fair", null, [Run("2026-12-27"), Run("2027-01-10")]),
            domainNode: "style-fashion/womens-fashion");

        first.SubjectId.Should().Be(created.SubjectId!.Value);
        first.OccurrenceId.Should().Be(created.OccurrenceId!.Value, "the run moved, it is not a new one");
        (await host.ScalarAsync<string>(Runs)).Should().Be("2026-12-27:scheduled:1:1,2027-01-10:scheduled:0:0");

        await host.ReviseAsync(post, "fair", "extract-event", Event("Navoi Book Fair", null, [Run("2026-12-27"), Run("2027-01-17")]),
            domainNode: "style-fashion/womens-fashion");

        (await host.ScalarAsync<string>(Runs)).Should().Be("2026-12-27:scheduled:1:1,2027-01-17:scheduled:1:0", "a later date moves too");
    }

    [Fact]
    public async Task CorrectedDate_ShouldKeepTheRun_WhenAnotherPostStatesItOrItAlreadyPassed()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("fair", Event("Navoi Book Fair", null, [Run("2026-12-20")]));
        // The second post is bound to its first date, and its text still states the 20th.
        await host.EventAsync("programme", Event("Navoi Book Fair", null, [Run("2026-12-06"), Run("2026-12-20")]));

        await host.ReviseAsync(post, "fair", "extract-event", Event("Navoi Book Fair", null, [Run("2026-12-27")]),
            domainNode: "style-fashion/womens-fashion");

        (await host.ScalarAsync<string>(Runs)).Should().Be("2026-12-06:scheduled:0:1,2026-12-20:scheduled:0:0,2026-12-27:scheduled:0:1");

        await using var yearly = await StartAsync();
        var (page, _) = await yearly.EventAsync("tfw", Event(Tfw, null, [Run("2025-10-20")]));
        await yearly.ReviseAsync(page, "tfw", "extract-event", Event(Tfw, null, [Run("2026-12-19")]), domainNode: "style-fashion/womens-fashion");

        (await yearly.ScalarAsync<string>(Runs)).Should().Be("2025-10-20:scheduled:0:0,2026-12-19:scheduled:0:1", "last year's run took place");
    }

    [Fact]
    public async Task Update_ShouldNotChangeAnotherYearsRun_WhenItNamesItsEditionYear()
    {
        await using var host = await StartAsync();
        await host.EventAsync("tfw", Event(Tfw, null, [Run("2026-12-20")]));

        var (_, late) = await host.EventAsync("old", Event(Tfw, null, role: "update", changes: ["status"], relationStatus: "cancelled",
            status: "cancelled", editionLabel: "2025"));

        late.Outcome.Should().Be("bound");
        late.OccurrenceId.Should().BeNull("no run of 2025 is known");
        (await host.ScalarAsync<string>(Runs)).Should().Be("2026-12-20:scheduled:0:1");

        var (_, held) = await host.EventAsync("recap", Event(Tfw, null, role: "report", status: "held", editionLabel: "2025"));

        held.OccurrenceId.Should().BeNull();

        var (_, unlabelled) = await host.EventAsync("off", Event(Tfw, null, role: "update", changes: ["status"], relationStatus: "cancelled",
            status: "cancelled"));

        unlabelled.OccurrenceId.Should().NotBeNull("an update that names no year is about the nearest run");
        (await host.ScalarAsync<string>(Runs)).Should().Be("2026-12-20:cancelled:1:2");
    }

    [Fact]
    public async Task EventThatBecomesAListing_ShouldLeaveItsOldSubject_OnceTheListingResolves()
    {
        await using var host = await StartAsync();
        var (post, _) = await host.EventAsync("space", Event("Navoi Book Fair", null, [Run("2026-12-20")]));
        await host.PostAsync("space", "Now a flat for rent.");

        (await RelationsAsync(host, post)).Should().Be("extract-event", "nothing replaces the old relation yet");

        await host.ExtractAsync(post, "extract-listing", Listing(500m), "real-estate/apartments");
        (await host.Subjects().ResolveAsync(post)).ValueOrThrow();

        (await RelationsAsync(host, post)).Should().Be("extract-listing");
    }

    [Fact]
    public async Task PostWithBothAnswers_ShouldKeepBothRelations_WhenItsTextChanges()
    {
        await using var host = await StartAsync();
        var post = await host.PostAsync("both", "A fair and a flat.");
        foreach (string text in new[] { "", "A fair and a flat, updated." })
        {
            if (text.Length > 0)
                await host.PostAsync("both", text);
            await host.ExtractAsync(post, "extract-event", Event("Navoi Book Fair", null, [Run("2026-12-20")]), "style-fashion");
            await host.ExtractAsync(post, "extract-listing", Listing(500m), "real-estate/apartments");
            (await host.Subjects().ResolveAsync(post)).ValueOrThrow().Outcomes.Should().HaveCount(2);
        }

        (await RelationsAsync(host, post)).Should().Be("extract-event,extract-listing");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subjects")).Should().Be(2, "the listing kept its subject");
    }

    private static Task<string> RelationsAsync(TagsHost host, Guid post) => host.ScalarAsync<string>(
        "SELECT string_agg(use_case,',' ORDER BY use_case) FROM scfd.subject_relations WHERE post_id=@post", ("post", post));

    private static async Task SetModeAsync(
        TagsHost host,
        Guid contentSourceId,
        ModelProcessingModeType mode) =>
        (await ContentSourceRunControls.SetAsync(host.Scoped, contentSourceId, mode: mode)).ValueOrThrow();

    private static Task<TagsHost> StartAdvisedAsync(IEventMatchAdvisor advisor, Action<IServiceCollection>? configure = null) =>
        TagsHost.StartAsync(enabled: false, ai: false, configure: services =>
        {
            services.AddScfdSubjects().Configure(options => options.Enabled = true);
            services.AddSingleton(advisor);
            configure?.Invoke(services);
        });

    /// <summary>Records what an advisor is shown and asks for a review.</summary>
    private sealed class RecordingAdvisor : IEventMatchAdvisor
    {
        internal List<EventMatchEvidence> Seen { get; } = [];
        internal List<EventMatchCandidate> Offered { get; } = [];

        public async Task<EventMatchDecision?> AdviseAsync(
            EventMatchEvidence evidence,
            Func<string?, CancellationToken, Task<IReadOnlyList<EventMatchCandidate>>> lookup,
            CancellationToken cancellationToken)
        {
            Seen.Add(evidence);
            Offered.AddRange(await lookup(null, cancellationToken));
            return new("review", null);
        }
    }

    /// <summary>Never answers; ends only with its token.</summary>
    private sealed class SilentAdvisor : IEventMatchAdvisor
    {
        internal TaskCompletionSource Asked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<EventMatchDecision?> AdviseAsync(
            EventMatchEvidence evidence,
            Func<string?, CancellationToken, Task<IReadOnlyList<EventMatchCandidate>>> lookup,
            CancellationToken cancellationToken)
        {
            Asked.SetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return null;
        }
    }

    private sealed class FailingAdvisor : IEventMatchAdvisor
    {
        public Task<EventMatchDecision?> AdviseAsync(
            EventMatchEvidence evidence,
            Func<string?, CancellationToken, Task<IReadOnlyList<EventMatchCandidate>>> lookup,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The advisor is down.");
    }

    private sealed class FixedBudget(BudgetStatus status) : IProcessingBudget
    {
        public Task<BudgetReading> ReadAsync(CancellationToken cancellationToken = default) => Task.FromResult(new BudgetReading
        {
            Status = status, WindowStartUtc = DateTimeOffset.UnixEpoch, SpentMicroUsd = 0, ReadAtUtc = DateTimeOffset.UnixEpoch,
        });
    }

    private sealed class SelectOnlyCandidate : IEventMatchAdvisor
    {
        internal int Calls { get; private set; }

        /// <summary>Gets what happens to the chosen event before the advice returns.</summary>
        internal Func<Guid, Task> OnChosen { get; init; } = _ => Task.CompletedTask;

        public async Task<EventMatchDecision?> AdviseAsync(
            EventMatchEvidence evidence,
            Func<string?, CancellationToken, Task<IReadOnlyList<EventMatchCandidate>>> lookup,
            CancellationToken cancellationToken)
        {
            Calls++;
            var candidates = await lookup(null, cancellationToken);

            candidates.Should().ContainSingle();
            candidates[0].Venue.Should().Be("Teplo Store");
            candidates[0].StartsOn.Should().Be(evidence.StartsOn);
            await OnChosen(candidates[0].SubjectId);
            return new("link", candidates[0].SubjectId);
        }
    }

    [Fact]
    public async Task Updates_ShouldMoveStatusAndDatesWithHistory_AndNeverLetAnEstimateOverrideAStatedDate()
    {
        await using var host = await StartAsync();
        var (_, created) = await host.EventAsync("tfw", Event(Tfw, null, [Run("2026-10-19", "2026-10-24")]));
        var occurrenceId = created.OccurrenceId!.Value;

        var (_, estimate) = await host.EventAsync("rumour", Event(Tfw, null, [Run("2026-11-02", certainty: "estimated")], role: "update",
            changes: ["dates"]));

        estimate.Updates.Should().Equal("dates");
        estimate.OccurrenceId.Should().Be(occurrenceId);
        (await OccurrenceAsync(host, occurrenceId)).Should().Be("2026-10-19:2026-10-24:stated:scheduled:0", "an estimate never moves a stated date");

        var (postponer, postponed) = await host.EventAsync("moved", Event(Tfw, null, [Run("2026-11-16", "2026-11-20")], role: "update",
            changes: ["dates", "status"], relationStatus: "postponed", status: "postponed"));

        postponed.OccurrenceId.Should().Be(occurrenceId);
        (await OccurrenceAsync(host, occurrenceId)).Should().Be("2026-11-16:2026-11-20:stated:postponed:2");
        (await host.ScalarAsync<string>("""
            SELECT string_agg(h->>'field' || ':' || COALESCE(h->'from'->>'starts',h->>'from') || '>' || COALESCE(h->'to'->>'starts',h->>'to'), '|')
            FROM scfd.subject_occurrences o, jsonb_array_elements(o.history) h WHERE o.id=@id
            """, ("id", occurrenceId))).Should().Be("dates:2026-10-19>2026-11-16|status:scheduled>postponed");
        (await host.ScalarAsync<long>("""
            SELECT count(*) FROM scfd.subject_occurrences o, jsonb_array_elements(o.history) h WHERE o.id=@id AND h->>'postId'=@post
            """, ("id", occurrenceId), ("post", postponer.ToString("D")))).Should().Be(2);

        var (canceller, cancelled) = await host.EventAsync("off", Event(Tfw, null, role: "update", changes: ["status"], relationStatus: "cancelled",
            status: "cancelled", editionLabel: "2026"));

        cancelled.OccurrenceId.Should().Be(occurrenceId, "the edition label names the year");
        (await OccurrenceAsync(host, occurrenceId)).Should().Be("2026-11-16:2026-11-20:stated:cancelled:3");
        (await host.ScalarAsync<string>("SELECT role_type || ':' || array_to_string(updates, ',') FROM scfd.subject_relations WHERE post_id=@post",
            ("post", canceller))).Should().Be("update:status");
    }

    [Fact]
    public async Task Report_ShouldMarkTheEditionHeld_AndAMentionShouldOnlyAttach()
    {
        await using var host = await StartAsync();
        var (_, created) = await host.EventAsync("tfw", Event(Tfw, null, [Run("2025-10-20", "2025-10-25")]));
        string before = await SnapshotAsync(host);

        var (mentioner, mention) = await host.EventAsync("mention", Event(Tfw, null, role: "mention"));

        mention.Outcome.Should().Be("bound");
        mention.Role.Should().Be("mention");
        mention.OccurrenceId.Should().BeNull();
        (await SnapshotAsync(host)).Should().Be(before, "a mention attaches without changing the subject");
        (await host.ScalarAsync<string>("SELECT role_type || ':' || (occurrence_id IS NULL) FROM scfd.subject_relations WHERE post_id=@post",
            ("post", mentioner))).Should().Be("mention:true");

        var (_, report) = await host.EventAsync("review", Event(Tfw, null, [Run("2025-10-20", "2025-10-25")], role: "report", status: "held"));

        report.OccurrenceId.Should().Be(created.OccurrenceId!.Value);
        (await OccurrenceAsync(host, created.OccurrenceId.Value)).Should().Be("2025-10-20:2025-10-25:stated:held:1");
    }

    [Fact]
    public async Task Listings_ShouldTakeTheSameAuthorsRepostAsAnUpdate_AndAnotherAuthorsAdAsASecondOffer()
    {
        await using var host = await StartAsync();
        var olx = await host.ContentSourceAsync("www.olx.uz");
        const string ownerOne = "https://www.olx.uz/list/user/one/", ownerTwo = "https://www.olx.uz/list/user/two/";

        var first = await host.PostAsync("a1", "Ijaraga 2 xonali kvartira 500", olx, "www.olx.uz", ownerOne);
        await host.ExtractAsync(first, "extract-listing", Listing(500m), "real-estate/apartments");
        var created = (await host.Subjects().ResolveAsync(first)).ValueOrThrow().Outcomes.Single();

        var repost = await host.PostAsync("a2", "Ijaraga 2 xonali kvartira 450, shoshilinch", olx, "www.olx.uz", ownerOne);
        await host.ExtractAsync(repost, "extract-listing", Listing(450m), "real-estate/apartments");
        var update = (await host.Subjects().ResolveAsync(repost)).ValueOrThrow().Outcomes.Single();

        var rival = await host.PostAsync("b1", "Сдается 2-комнатная квартира 520", olx, "www.olx.uz", ownerTwo);
        await host.ExtractAsync(rival, "extract-listing", Listing(520m, district: "Юнусабадский район", city: "Ташкент", area: 63m),
            "real-estate/apartments");
        var offer = (await host.Subjects().ResolveAsync(rival)).ValueOrThrow().Outcomes.Single();

        created.Outcome.Should().Be("created");
        created.Role.Should().Be("announcement");
        update.Outcome.Should().Be("bound");
        update.SubjectId.Should().Be(created.SubjectId!.Value);
        update.Role.Should().Be("update", "the same author's later ad");
        update.Updates.Should().Equal("price");
        offer.SubjectId.Should().Be(created.SubjectId.Value);
        offer.Role.Should().Be("announcement", "another author's ad for the same flat");
        offer.Updates.Should().BeEmpty();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subjects")).Should().Be(1);
        (await SpreadAsync(host)).Should().Be("USD/month:450-520:2", "each author's latest offer");

        var relisted = await host.ReviseAsync(first, "a1", "extract-listing", Listing(480m), olx, "www.olx.uz", ownerOne, "real-estate/apartments");

        relisted.Role.Should().Be("update", "the same source and external key");
        relisted.Updates.Should().Equal("price");
        (await SpreadAsync(host)).Should().Be("USD/month:480-520:2");

        var detail = (await host.Subjects().GetAsync(created.SubjectId.Value)).ValueOrThrow();

        detail.Relations.Should().HaveCount(3);
        detail.Relations.Select(relation => relation.Offer!.Value.GetProperty("price").GetProperty("amount").GetDecimal())
            .Should().BeEquivalentTo([480m, 450m, 520m]);
        var offerJson = detail.Relations.Single(relation => relation.PostId == rival).Offer!.Value;
        offerJson.GetProperty("authorKind").GetString().Should().Be("owner");
        offerJson.GetProperty("link").GetString().Should().Be("https://www.olx.uz/b1");
        offerJson.GetProperty("externalKey").GetString().Should().Be("b1");
        offerJson.GetRawText().Should().NotContain("Seller").And.NotContain("user/two");
    }

    [Fact]
    public async Task Listing_ShouldBindItsMatch_WhenFiveHundredOtherFlatsWereSeenLater()
    {
        await using var host = await StartAsync();
        var first = await host.PostAsync("a1", "Ijaraga 2 xonali kvartira 500");
        await host.ExtractAsync(first, "extract-listing", Listing(500m), "real-estate/apartments");
        var flat = (await host.Subjects().ResolveAsync(first)).ValueOrThrow().Outcomes.Single().SubjectId!.Value;
        await host.ExecuteAsync("""
            INSERT INTO scfd.subjects(id,subject_type,name,name_key,primary_domain,facts,first_seen_at,last_seen_at,created_at,updated_at)
            SELECT gen_random_uuid(),subject_type,name,name_key,primary_domain,jsonb_set(facts,'{item,rooms}','3'),first_seen_at,
                last_seen_at+interval '1 hour',created_at,updated_at
            FROM scfd.subjects,generate_series(1,500) WHERE id=@flat
            """, ("flat", flat));

        var rival = await host.PostAsync("b1", "Сдается 2-комнатная квартира 520");
        await host.ExtractAsync(rival, "extract-listing", Listing(520m, area: 63m), "real-estate/apartments");
        var offer = (await host.Subjects().ResolveAsync(rival)).ValueOrThrow().Outcomes.Single();

        offer.Outcome.Should().Be("bound");
        offer.SubjectId.Should().Be(flat);
    }

    [Fact]
    public async Task Merge_ShouldKeepEachAuthorsLatestOffer_ByItsLastUpdate()
    {
        await using var host = await StartAsync();
        var olx = await host.ContentSourceAsync("www.olx.uz");
        const string ownerOne = "https://www.olx.uz/list/user/one/", ownerThree = "https://www.olx.uz/list/user/three/";

        var first = await host.PostAsync("c1", "Ijaraga 2 xonali kvartira 500", olx, "www.olx.uz", ownerOne);
        await host.ExtractAsync(first, "extract-listing", Listing(500m), "real-estate/apartments");
        var listing = (await host.Subjects().ResolveAsync(first)).ValueOrThrow().Outcomes.Single().SubjectId!.Value;
        var repost = await host.PostAsync("c2", "Ijaraga 2 xonali kvartira 450", olx, "www.olx.uz", ownerOne);
        await host.ExtractAsync(repost, "extract-listing", Listing(450m), "real-estate/apartments");
        (await host.Subjects().ResolveAsync(repost)).ValueOrThrow().Outcomes.Single().SubjectId.Should().Be(listing);
        (await host.ReviseAsync(first, "c1", "extract-listing", Listing(400m), olx, "www.olx.uz", ownerOne, "real-estate/apartments"))
            .SubjectId.Should().Be(listing);

        (await SpreadOfAsync(host, listing)).Should().Be("USD/month:400-400:1", "the author's ad edited last");

        var other = await host.PostAsync("d1", "Сдается 4-комнатная квартира 900", olx, "www.olx.uz", ownerThree);
        await host.ExtractAsync(other, "extract-listing", Listing(900m, district: "Chilonzor tumani", area: 120m, rooms: 4),
            "real-estate/apartments");
        var second = (await host.Subjects().ResolveAsync(other)).ValueOrThrow().Outcomes.Single();
        second.Outcome.Should().Be("created");

        (await host.Subjects().MergeAsync(second.SubjectId!.Value, listing)).ValueOrThrow();

        (await SpreadOfAsync(host, listing)).Should().Be("USD/month:400-900:2", "a merge recomputes each author's offer updated last");
    }

    [Fact]
    public async Task WeakMatch_ShouldBindNothing_AndRecordAFlagForReview()
    {
        await using var host = await StartAsync(options => options.MinMatchConfidence = 0.95);
        var (_, created) = await host.EventAsync("tfw", Event(Tfw, null, [Run("2026-10-19", "2026-10-24")]));

        var (visa, weak) = await host.EventAsync("visa", Event("Visa Fashion Week Tashkent", null, [Run("2027-04-10")]));

        weak.Outcome.Should().Be("unsure");
        weak.Reason.Should().Be("weak-match");
        weak.SubjectId.Should().Be(created.SubjectId!.Value);
        weak.Confidence.Should().BeInRange(0.5m, 0.95m);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_relations WHERE post_id=@post", ("post", visa))).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subjects")).Should().Be(1, "a weak match never creates a duplicate either");

        (await host.Subjects().ResolveAsync(visa)).ValueOrThrow();
        var report = (await host.Subjects().ReportAsync()).ValueOrThrow();

        report.Flags.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Field = "match", Reason = "weak-match", Count = 1L });
    }

    [Fact]
    public async Task KeepApart_ShouldHoldABindingAcrossResolution_AndMergeAndSplitShouldWork()
    {
        await using var host = await StartAsync(options => options.CandidateFloor = 0.6);
        var (_, tashkent) = await host.EventAsync("tfw", Event(Tfw, null, [Run("2025-10-20", "2025-10-25")]));
        var (post, samarkand) = await host.EventAsync("sfw", Event(Tfw, null, [Run("2026-04-10")], city: "Samarkand"));
        Guid one = tashkent.SubjectId!.Value, two = samarkand.SubjectId!.Value;
        samarkand.Outcome.Should().Be("created", "another city is another event");

        var drift = await host.ReviseAsync(post, "sfw", "extract-event", Event(Tfw, null, [Run("2025-10-21")], city: null));

        drift.SubjectId.Should().Be(one, "with no split, the post's new content matches the Tashkent edition best");

        var back = await host.ReviseAsync(post, "sfw", "extract-event", Event(Tfw, null, [Run("2026-04-10")], city: "Samarkand"));

        back.SubjectId.Should().Be(two);

        var split = (await host.Subjects().SplitAsync(one, two)).ValueOrThrow();

        split.IsCreated.Should().BeTrue();
        new[] { split.LeftId, split.RightId }.Should().BeEquivalentTo([one, two]);
        (await host.Subjects().SplitAsync(two, one)).ValueOrThrow().IsCreated.Should().BeFalse();

        var held = await host.ReviseAsync(post, "sfw", "extract-event", Event(Tfw, null, [Run("2025-10-21")], city: null));

        held.SubjectId.Should().Be(two, "a subject kept apart from the post's own is no candidate");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_relations WHERE post_id=@post", ("post", post))).Should().Be(1);
        (await host.Subjects().MergeAsync(two, one)).Should().BeOfType<Result<SubjectMergeModel>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.Conflict);

        var (uzPost, uz) = await host.EventAsync("ufw", Event("Uzbekistan Fashion Week", "O'zbekiston moda haftaligi", [Run("2026-10-19", "2026-10-24")]));

        uz.Outcome.Should().Be("created");

        var merge = (await host.Subjects().MergeAsync(uz.SubjectId!.Value, one)).ValueOrThrow();

        merge.Relations.Should().Be(1);
        merge.Occurrences.Should().Be(1);

        var merged = (await host.Subjects().GetAsync(uz.SubjectId.Value)).ValueOrThrow();

        merged.RequestedId.Should().Be(uz.SubjectId.Value);
        merged.Subject.Id.Should().Be(one);
        merged.Subject.Aliases.Should().Contain(["Uzbekistan Fashion Week", "O'zbekiston moda haftaligi"]);
        merged.Subject.Cadence.Should().Be("annual");
        merged.Years.Select(year => year.Year).Should().Equal(2025, 2026, 2027);
        merged.Relations.Select(relation => relation.PostId).Should().Contain(uzPost);
        (await host.Subjects().SearchAsync(new SubjectSearchRequest { Query = "Uzbekistan Fashion Week" })).ValueOrThrow()
            .Select(hit => hit.Id).Should().Contain(one).And.NotContain(uz.SubjectId.Value);
        (await host.Subjects().MergeAsync(uz.SubjectId.Value, one)).Should().BeOfType<Result<SubjectMergeModel>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.Conflict);
        (await host.Subjects().SplitAsync(uz.SubjectId.Value, two)).Should().BeOfType<Result<SubjectKeepApartModel>.Failure>();
        (await host.Subjects().ReportAsync()).ValueOrThrow().Should().BeEquivalentTo(new { Merged = 1L, KeptApart = 1L });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MergeAndSplit_ShouldLetOnlyTheFirstWin_WhenBothWaitForTheSubjectsLock(bool isMergeFirst)
    {
        await using var host = await StartAsync(options => options.CandidateFloor = 0.6);
        var (_, tashkent) = await host.EventAsync("tfw", Event(Tfw, null, [Run("2025-10-20", "2025-10-25")]));
        var (_, samarkand) = await host.EventAsync("sfw", Event(Tfw, null, [Run("2026-04-10")], city: "Samarkand"));
        Guid from = samarkand.SubjectId!.Value, into = tashkent.SubjectId!.Value;
        Task<Result<SubjectMergeModel>>? merge = null;
        Task<Result<SubjectKeepApartModel>>? split = null;
        await using (var holder = new Npgsql.NpgsqlConnection(host.ConnectionString))
        {
            await holder.OpenAsync();
            await using var held = await holder.BeginTransactionAsync();
            await PostgresSubjectRepository.LockAsync(holder, held, CancellationToken.None);
            // Each asks on a connection of its own and waits; the lock goes to them in the order they asked.
            foreach (bool isMerge in new[] { isMergeFirst, !isMergeFirst })
            {
                if (isMerge)
                    merge = host.Subjects().MergeAsync(from, into);
                else
                    split = host.Subjects().SplitAsync(from, into);
                await PostsLock.WaitForWaitersAsync(host.ConnectionString, isMerge == isMergeFirst ? 1 : 2);
            }

            await held.CommitAsync();
        }

        var (merged, kept) = (await merge!, await split!);

        if (isMergeFirst)
        {
            merged.ValueOrThrow().Relations.Should().Be(1);
            kept.Should().BeOfType<Result<SubjectKeepApartModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Conflict);
        }
        else
        {
            kept.ValueOrThrow().IsCreated.Should().BeTrue();
            merged.Should().BeOfType<Result<SubjectMergeModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Conflict);
        }
        (await host.Subjects().ReportAsync()).ValueOrThrow().Should().BeEquivalentTo(isMergeFirst ? new { Merged = 1L, KeptApart = 0L }
            : new { Merged = 0L, KeptApart = 1L });
        (await host.ScalarAsync<string>("SELECT string_agg(type,',' ORDER BY id) FROM scfd.subject_events WHERE type IN ('subject.merged','subject.split')"))
            .Should().Be(isMergeFirst ? "subject.merged" : "subject.split,subject.split");
        (await host.ScalarAsync<long>("SELECT count(DISTINCT subject_id) FROM scfd.subject_relations")).Should().Be(isMergeFirst ? 1 : 2);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Resolve_ShouldKeepNoBinding_WhenTheTagsTurnToNoEventBeforeEitherCommits(bool isResolveFirst, bool isTextChanged)
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        var post = await host.PostAsync("tfw", "The week is in October.");
        await host.ExtractAsync(post, "extract-event", Event(Tfw, null, [Run("2026-12-20")]), "style-fashion");
        Task<Result<SubjectResolveModel>> resolving;
        Task tagging;
        await using (var holder = new Npgsql.NpgsqlConnection(host.ConnectionString))
        {
            await holder.OpenAsync();
            await using var held = await holder.BeginTransactionAsync();
            // The first one stops at its first write after it read what the other changes; the other one then runs to its end.
            await using (var hold = new Npgsql.NpgsqlCommand($"LOCK TABLE scfd.{(isResolveFirst ? "subjects" : "post_work")} IN SHARE MODE", holder, held))
                await hold.ExecuteNonQueryAsync();
            if (isResolveFirst)
            {
                resolving = host.Subjects().ResolveAsync(post);
                await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
                if (isTextChanged)
                    await host.PostAsync("tfw", "The hall is closed.");
                tagging = TagAsNoneAsync(host, post);
                await tagging.WaitAsync(TimeSpan.FromSeconds(30));
            }
            else
            {
                tagging = TagAsNoneAsync(host, post);
                await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
                resolving = host.Subjects().ResolveAsync(post);
                await resolving.WaitAsync(TimeSpan.FromSeconds(30));
            }

            await held.CommitAsync();
        }

        (await resolving).ValueOrThrow().Outcomes.Single().Outcome.Should().Be("created", "it read the tags of an event");
        await tagging;
        await host.Subjects().ProcessDueAsync();

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_relations")).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work")).Should().Be(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Tags_ShouldBringAPostBackToItsSubject_WhenTheyNameAnEventAgain(bool hasLeft)
    {
        await using var host = await StartAsync(options => options.Enabled = true);
        var (post, resolved) = await host.EventAsync("tfw", Event(Tfw, null, [Run("2026-12-20")]));
        await TagAsync(host, post, "none");
        if (hasLeft)
        {
            await host.Subjects().ProcessDueAsync();
            (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_relations")).Should().Be(0);
        }

        await TagAsync(host, post, "event");
        await host.Subjects().ProcessDueAsync();

        (await host.ScalarAsync<Guid>("SELECT subject_id FROM scfd.subject_relations")).Should().Be(resolved.SubjectId!.Value, "its answer stands and is not asked for again");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work")).Should().Be(0);
    }

    [Fact]
    public async Task Resolve_ShouldRefuseAPostWithoutAnswers_AndWriteNothingOnADryRun_AndBackfillOnlyWhenEnabled()
    {
        await using var host = await StartAsync();
        var bare = await host.PostAsync("bare", "No answer yet.");

        (await host.Subjects().ResolveAsync(bare)).Should().BeOfType<Result<SubjectResolveModel>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.Conflict);
        (await host.Subjects().ResolveAsync(Guid.NewGuid())).Should().BeOfType<Result<SubjectResolveModel>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.NotFound);

        await host.ExtractAsync(bare, "extract-event", Event(Tfw, null, [Run("2026-10-19")]), "style-fashion");
        var dry = (await host.Subjects().ResolveAsync(bare, dryRun: true)).ValueOrThrow();

        dry.IsDryRun.Should().BeTrue();
        dry.Outcomes.Single().Outcome.Should().Be("created");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subjects")).Should().Be(0);
        (await host.Subjects().BackfillAsync(new SubjectBackfillRequest())).Should().BeOfType<Result<int>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.Conflict);

        await using var enabled = await StartAsync(options => options.Enabled = true);
        var waiting = await enabled.PostAsync("waiting", "Answered before subjects were enabled.");
        await enabled.ExtractAsync(waiting, "extract-event", Event(Tfw, null, [Run("2026-10-19")]), "style-fashion");

        (await enabled.Subjects().BackfillAsync(new SubjectBackfillRequest())).ValueOrThrow().Should().Be(1);
        (await enabled.Subjects().ProcessDueAsync()).Should().Be(1);
        (await enabled.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_relations WHERE post_id=@post", ("post", waiting))).Should().Be(1);
        (await enabled.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE kind='subject-resolve'")).Should().Be(0);
        (await enabled.Subjects().BackfillAsync(new SubjectBackfillRequest())).ValueOrThrow().Should().Be(0, "the answer has its relation");
    }

    [Fact]
    public async Task DoneExtraction_ShouldQueueResolution_AndTheWorkerShouldBindThePost()
    {
        await using var host = await TagsHost.StartAsync(configure: services =>
        {
            services.AddScfdPostExtraction().Configure(options => options.Wanted = [new PostExtractionWant { SubjectType = "event", Domain = "style-fashion" }]);
            services.AddScfdSubjects().Configure(options => options.Enabled = true);
        });
        var prompts = host.Scoped.GetRequiredService<IPromptsBroker>();
        (await prompts.PutUseCaseAsync(new UseCaseModel
        {
            Key = PostExtractionConstants.EventUseCase, PromptMode = PromptMode.Versioned, KeepOutputs = true,
            OutputSchema = PostExtractionDefinitions.OutputSchema(PostExtractionConstants.EventUseCase),
        })).ValueOrThrow();
        (await prompts.SavePromptAsync(new PromptDraft
        {
            UseCase = PostExtractionConstants.EventUseCase, SystemTemplate = "Extract.", UserTemplate = "{{title}}\n{{text}}", By = "test",
        })).ValueOrThrow();
        var saved = await host.SaveAsync("fw", "Tashkent Fashion Week",
            "Moda haftaligi 12-14 dekabr kunlari Uzexpocentre'da bo'ladi. Kirish 50 000 so'm. Dizaynerlar uchun ro'yxatdan o'tish 1 dekabrgacha davom etadi.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()), ScriptedAiModelCaller.Answer(PostExtractionTests.EventAnswer()));
        await host.Tags.ProcessDueAsync();

        (await host.Scoped.GetRequiredService<IPostExtractionBroker>().ProcessDueAsync()).Should().Be(1);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE kind='subject-resolve'")).Should().Be(1);
        (await host.Subjects().ProcessDueAsync()).Should().Be(1);
        (await host.ScalarAsync<string>("""
            SELECT e.name || ':' || r.role_type || ':' || o.starts FROM scfd.subject_relations r JOIN scfd.subjects e ON e.id=r.subject_id
            JOIN scfd.subject_occurrences o ON o.id=r.occurrence_id WHERE r.post_id=@post
            """, ("post", saved.Post.Id))).Should().Be("Tashkent Fashion Week:announcement:2026-12-12");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE kind='subject-resolve'")).Should().Be(0);
    }

    private static Task TagAsNoneAsync(TagsHost host, Guid postId) => TagAsync(host, postId, "none");

    /// <summary>Stores done tags of a subject type for the post's present text, as an operator's direct call does.</summary>
    private static async Task TagAsync(
        TagsHost host,
        Guid postId,
        string subjectType)
    {
        var post = (await host.Posts.GetPostAsync(postId)).ValueOrThrow();
        await ((ModulePostBroker)host.Posts).WriteTagsAsync(new PostTagsRecord(postId, PostTagsContent.Hash(post.Base), post.Revision, ExtractionStatus.Done,
            Error: null, PromptVersion: 1, PromptHash: null, InferenceId: null, Model: "test",
            new ValidatedPostTags(subjectType, [], [], null, "past", 1, "en", 1m, null, []), RetryAtUtc: null, Claim: null), CancellationToken.None);
    }

    private static Task<string> OccurrenceAsync(TagsHost host, Guid id) => host.ScalarAsync<string>("""
        SELECT starts || ':' || COALESCE(ends::text,'') || ':' || certainty_type || ':' || status || ':' || jsonb_array_length(history)
        FROM scfd.subject_occurrences WHERE id=@id
        """, ("id", id));

    private static Task<string> SnapshotAsync(TagsHost host) => host.ScalarAsync<string>("""
        SELECT (SELECT string_agg(name || facts::text || cadence_type || status || array_to_string(aliases, '|'), ',') FROM scfd.subjects)
            || (SELECT COALESCE(string_agg(o.id || o.starts::text || o.status || o.history::text || o.is_predicted, ',' ORDER BY o.starts), '')
                FROM scfd.subject_occurrences o)
        """);

    private static Task<string> SpreadAsync(TagsHost host) => host.ScalarAsync<string>("""
        SELECT string_agg((s->>'currency') || '/' || (s->>'period') || ':' || (s->>'min') || '-' || (s->>'max') || ':' || (s->>'offers'), ',')
        FROM scfd.subjects e, jsonb_array_elements(e.facts->'priceSpread') s
        """);

    private static Task<string> SpreadOfAsync(TagsHost host, Guid subjectId) => host.ScalarAsync<string>("""
        SELECT string_agg((s->>'currency') || '/' || (s->>'period') || ':' || (s->>'min') || '-' || (s->>'max') || ':' || (s->>'offers'), ',')
        FROM scfd.subjects e, jsonb_array_elements(e.facts->'priceSpread') s WHERE e.id=@subject
        """, ("subject", subjectId));
}
