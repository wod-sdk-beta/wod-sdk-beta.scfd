using System.Text;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using static Scfd.Tests.Integration.Subjects.SubjectsHost;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Integration.Subjects;

/// <summary>The subject reads (step D) over PostgreSQL on subjects resolved from scripted extraction rows.</summary>
public sealed class SubjectReadTests
{
    private const string Tfw = "Tashkent Fashion Week";

    [Fact]
    public async Task Search_ShouldReturnTheYears_AndAYearsPostsShouldSpanTwoContentSources()
    {
        await using var host = await StartAsync();
        var moda = await host.ContentSourceAsync("moda.uz");
        var (first, created) = await host.EventAsync("tfw-2025", Event(Tfw, "Toshkent moda haftaligi", [Run("2025-10-20", "2025-10-25")]));
        var (second, _) = await host.EventAsync("nedelya", Event(Tfw, "Неделя моды в Ташкенте", [Run("2026-10-19", "2026-10-24")], city: "Ташкент"),
            moda, "moda.uz");
        var (third, _) = await host.EventAsync("tfw-2026", Event(Tfw, "Tashkent Fashion Week 2026", [Run("2026-10-19", "2026-10-24")]));
        var subjectId = created.SubjectId!.Value;

        var hit = (await host.Reads().SearchAsync("Неделя моды Ташкент", null, SubjectType.Event, "style-fashion")).ValueOrThrow().Data
            .Should().ContainSingle().Which;

        hit.Id.Should().Be(subjectId);
        hit.Aliases.Should().Contain("Неделя моды в Ташкенте");
        hit.Years.Select(year => (year.Year, year.Occurrences, year.IsPredicted, year.Posts))
            .Should().Equal((2025, 1L, false, 1L), (2026, 1L, false, 2L), (2027, 0L, true, 0L));
        (hit.Posts, hit.ContentSources, hit.Occurrences, hit.Predicted).Should().Be((3L, 2L, 2L, new DateOnly(2027, 10, 19)));

        var year = (await host.Reads().GetAllPostsAsync(subjectId, 2026)).ValueOrThrow();

        year.Data.Select(post => post.PostId).Should().BeEquivalentTo([second, third]);
        year.Data.Select(post => post.ContentSource).Should().BeEquivalentTo(["moda.uz", "mstar.uz"], "the year's posts come from both sources");
        year.Data.Should().OnlyContain(post => post.Year == 2026 && post.RoleType == SubjectRoleType.Announcement && post.OccurrenceId != null);
        year.Data.Select(post => post.Link).Should().BeEquivalentTo(["https://moda.uz/nedelya", "https://mstar.uz/tfw-2026"]);
        year.Data.Select(post => post.Title).Should().BeEquivalentTo(["nedelya", "tfw-2026"], "titles only, never the text");
        (await host.Reads().GetAllPostsAsync(subjectId, 2025)).ValueOrThrow().Data.Select(post => post.PostId).Should().Equal(first);

        var timeline = (await host.Reads().GetAsync(subjectId)).ValueOrThrow();

        timeline.Years.Select(item => (item.Year, item.Posts, item.Occurrences.Count)).Should().Equal((2025, 1L, 1), (2026, 2L, 1), (2027, 0L, 1));
        timeline.Years[2].Occurrences[0].Should().BeEquivalentTo(new { IsPredicted = true, CertaintyType = DateCertaintyType.Estimated, Starts = new DateOnly(2027, 10, 19) });
        timeline.Years[0].Occurrences[0].Place!.City.Should().Be("Tashkent");
    }

    [Fact]
    public async Task Search_ShouldKeepTheSubjectsOfAYear_ByTheirOccurrencesAndByTheirPosts()
    {
        await using var host = await StartAsync();
        var (_, spanning) = await host.EventAsync("winter", Event("Winter Market", null, [Run("2024-12-20", "2025-01-10")]));
        var (_, collected) = await host.EventAsync("poetry", Event("Poetry Evening"));
        var (old, posted) = await host.EventAsync("archive", Event("Archive Night", city: "Samarkand"));
        var (guest, moved) = await host.EventAsync("jazz", Event("Jazz Parade", city: "Bukhara"));
        var (gone, purged) = await host.EventAsync("circus", Event("Circus Gala", city: "Navoi"));
        await host.ExecuteAsync("""
            UPDATE scfd.posts SET base=jsonb_set(base,'{postedAt}','{"value":"2019-05-01T10:00:00+05:00"}') WHERE id=@old;
            UPDATE scfd.subject_relations SET occurrence_id=(SELECT id FROM scfd.subject_occurrences WHERE subject_id=@spanning AND NOT is_predicted) WHERE post_id=@guest;
            UPDATE scfd.posts SET purged_at=first_seen_at WHERE id=@gone;
            """, ("old", old), ("spanning", spanning.SubjectId!.Value), ("guest", guest), ("gone", gone));
        Guid[] running = [spanning.SubjectId.Value, moved.SubjectId!.Value];

        async Task<IEnumerable<Guid>> InYearAsync(int year)
        {
            return (await host.Reads().SearchAsync(null, year)).ValueOrThrow().Data.Select(hit => hit.Id);
        }

        (await InYearAsync(2018)).Should().BeEmpty();
        (await InYearAsync(2019)).Should().Equal([posted.SubjectId!.Value], "the post names its year");
        (await InYearAsync(2024)).Should().BeEquivalentTo(running, "a post of an occurrence counts in each of its years");
        (await InYearAsync(2025)).Should().BeEquivalentTo(running);
        (await InYearAsync(2026)).Should().Equal([collected.SubjectId!.Value], "only a post without an occurrence and a stated year counts when it was first seen");
        (await host.Reads().SearchAsync(null, null)).ValueOrThrow().Data.Should().Contain(hit => hit.Id == purged.SubjectId && hit.Years.Count == 0);
    }

    [Fact]
    public async Task Reads_ShouldDateAListingGoneByItsLastAd_UntilANewAdMatchesIt()
    {
        await using var host = await StartAsync();
        var olx = await host.ContentSourceAsync("www.olx.uz");
        // Only a link a pipeline checks can be found gone.
        var checks = new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) };
        (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration { ContentSourceId = olx, Schedules = [checks] })).ValueOrThrow();
        const string owner = "https://www.olx.uz/list/user/one/", other = "https://www.olx.uz/list/user/two/";
        async Task<Guid> AdAsync(
            string key,
            decimal price,
            string author)
        {
            var post = await host.PostAsync(key, $"Ijaraga 2 xonali kvartira {price}", olx, "www.olx.uz", author);
            await host.ExtractAsync(post, "extract-listing", Listing(price), "real-estate/apartments");
            return (await host.Subjects().ResolveAsync(post)).ValueOrThrow().Outcomes.Single().SubjectId!.Value;
        }

        async Task RemoveAsync(string key)
        {
            (await host.Posts.ObserveLinkAsync(olx,
                new LinkObservation { ExternalKey = key, SignalType = LinkSignalType.StrongNegative, Reason = "direct_410" })).ValueOrThrow()
                .Status.Should().Be(PostStatus.Gone);
        }

        async Task<DateTimeOffset?> GoneAsync(Guid subject)
        {
            var row = (await host.Reads().SearchAsync(null, null)).ValueOrThrow().Data.Single(found => found.Id == subject);
            var read = (await host.Reads().GetAsync(subject)).ValueOrThrow();
            read.GoneAtUtc.Should().Be(row.GoneAtUtc);
            return read.GoneAtUtc;
        }
        var flat = await AdAsync("a1", 500m, owner);
        (await AdAsync("a2", 450m, owner)).Should().Be(flat);
        host.Clock.Advance(TimeSpan.FromHours(1));
        await RemoveAsync("a1");
        (await GoneAsync(flat)).Should().BeNull("the second ad is up");
        host.Clock.Advance(TimeSpan.FromHours(1));
        var last = host.Clock.GetUtcNow();
        await RemoveAsync("a2");

        (await GoneAsync(flat)).Should().Be(last);
        (await AdAsync("b1", 520m, other)).Should().Be(flat, "a flat whose ads are gone still takes its next ad");
        (await GoneAsync(flat)).Should().BeNull();
    }

    [Fact]
    public async Task Calendar_ShouldIncludeThePredictedRun_EarliestFirst()
    {
        await using var host = await StartAsync();
        var (_, created) = await host.EventAsync("tfw-2025", Event(Tfw, null, [Run("2025-10-20", "2025-10-25")]));
        await host.EventAsync("tfw-2026", Event(Tfw, null, [Run("2026-10-19", "2026-10-24")]));
        await host.EventAsync("fair", Event("Samarkand Craft Fair", null, [Run("2026-05-10", "2026-05-12")], city: "Samarkand"));

        var year = (await host.Reads().CalendarAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31))).ValueOrThrow();
        var next = (await host.Reads().CalendarAsync(new DateOnly(2027, 6, 1), new DateOnly(2028, 5, 31))).ValueOrThrow();

        year.Select(entry => (entry.Name, entry.Occurrence.Starts, entry.Occurrence.IsPredicted, entry.Posts))
            .Should().Equal(("Samarkand Craft Fair", new DateOnly(2026, 5, 10), false, 1L), (Tfw, new DateOnly(2026, 10, 19), false, 1L));
        var predicted = next.Should().ContainSingle().Which;
        (predicted.SubjectId, predicted.CadenceType, predicted.Occurrence.IsPredicted, predicted.Occurrence.Starts, predicted.Posts)
            .Should().Be((created.SubjectId!.Value, CadenceType.Annual, true, new DateOnly(2027, 10, 19), 0L));
    }

    [Fact]
    public async Task GetAllPosts_ShouldRefuseACursorWhoseKeyNoTextColumnHolds()
    {
        await using var host = await StartAsync();
        var (post, resolved) = await host.EventAsync("fair", Event("Navoi Book Fair"));

        (await host.Reads().GetAllPostsAsync(resolved.SubjectId!.Value, cursor: SubjectCursors.Posts(resolved.SubjectId!.Value, post, "2026\0")))
            .Should().BeOfType<Result<CursorPage<SubjectPostModel>>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Validation);
    }

    [Fact]
    public async Task Feed_ShouldAppendEveryChangeOfAnEvent_AndPageAndReplayItsCursor()
    {
        await using var host = await StartAsync();
        var (_, created) = await host.EventAsync("tfw-2025", Event(Tfw, null, [Run("2025-10-20", "2025-10-25")]));
        var (second, _) = await host.EventAsync("tfw-2026", Event(Tfw, null, [Run("2026-10-19", "2026-10-24")]));
        await host.EventAsync("tfw-2027", Event(Tfw, null, [Run("2027-10-18", "2027-10-23")]));
        var (postponer, _) = await host.EventAsync("moved", Event(Tfw, null, [Run("2027-11-15", "2027-11-20")], role: "update", changes: ["dates", "status"],
            relationStatus: "postponed", status: "postponed"));
        var subjectId = created.SubjectId!.Value;

        var all = await PollAsync(host, page => page.Data.Count >= 8);

        all.Data.Take(8).Select(change => change.Type).Should().Equal(
            SubjectEventType.SubjectCreated, SubjectEventType.OccurrenceAdded,
            SubjectEventType.OccurrenceAdded, SubjectEventType.OccurrencePredicted, SubjectEventType.SubjectUpdated,
            SubjectEventType.OccurrenceConfirmed, SubjectEventType.OccurrencePredicted,
            SubjectEventType.OccurrenceUpdated);
        all.Data.Should().OnlyContain(change => change.SubjectId == subjectId);
        all.Data.Skip(8).Select(change => change.Type).Should().BeSubsetOf(
            [SubjectEventType.OccurrencePredicted, SubjectEventType.OccurrenceRemoved, SubjectEventType.SubjectUpdated], "the postponement moves the prediction");
        all.Data[2].PostId.Should().Be(second);
        all.Data[3].Occurrence!.Starts.Should().Be(new DateOnly(2027, 10, 19));
        all.Data[4].Updates.Should().Equal(SubjectEventUpdateType.Cadence);
        all.Data[4].CadenceType.Should().Be(CadenceType.Annual);
        var confirmed = all.Data[5];
        (confirmed.OccurrenceId, confirmed.Previous!.IsPredicted, confirmed.Occurrence!.IsPredicted, confirmed.Occurrence.Starts)
            .Should().Be((all.Data[3].OccurrenceId, true, false, new DateOnly(2027, 10, 18)));
        confirmed.Updates.Should().Equal(SubjectEventUpdateType.Dates);
        all.Data[6].Occurrence!.Starts.Should().Be(new DateOnly(2028, 10, 18));
        var postponed = all.Data[7];
        (postponed.PostId, postponed.OccurrenceId, postponed.Occurrence!.Status, postponed.Previous!.Starts, postponed.Occurrence.Starts)
            .Should().Be((postponer, confirmed.OccurrenceId, OccurrenceStatus.Postponed, new DateOnly(2027, 10, 18), new DateOnly(2027, 11, 15)));
        postponed.Updates.Should().Equal(SubjectEventUpdateType.Dates, SubjectEventUpdateType.Status);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_events WHERE payload::text LIKE '%evidence%' OR payload::text LIKE '%Kirish%'"))
            .Should().Be(0, "events carry no post text");

        var pages = new List<CursorPage<SubjectEvent>> { (await host.Reads().PullEventsAsync(limit: 3)).ValueOrThrow() };
        while (pages[^1].HasMore)
            pages.Add((await host.Reads().PullEventsAsync(pages[^1].Next, 3)).ValueOrThrow());
        pages.SelectMany(page => page.Data).Select(change => change.EventId).Should().Equal(all.Data.Select(change => change.EventId));

        var replay = (await host.Reads().PullEventsAsync(pages[0].Next, 3)).ValueOrThrow();

        replay.Data.Select(change => change.EventId).Should().Equal(pages[1].Data.Select(change => change.EventId));

        var end = (await host.Reads().PullEventsAsync(pages[^1].Next)).ValueOrThrow();

        (end.Data.Count, end.Next, end.HasMore).Should().Be((0, pages[^1].Next, false));
        (await host.Reads().PullEventsAsync("AAAA")).Should().BeOfType<Result<CursorPage<SubjectEvent>>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.Validation);
    }

    [Fact]
    public async Task Feed_ShouldRecordMergeSplitAndAListingSold_AndADryRunShouldAppendNothing()
    {
        await using var host = await StartAsync(options => options.CandidateFloor = 0.6);
        var (_, tashkent) = await host.EventAsync("tfw", Event(Tfw, null, [Run("2025-10-20", "2025-10-25")]));
        var (_, samarkand) = await host.EventAsync("sfw", Event(Tfw, null, [Run("2026-04-10")], city: "Samarkand"));
        var (_, uz) = await host.EventAsync("ufw", Event("Uzbekistan Fashion Week", "O'zbekiston moda haftaligi", [Run("2026-10-19", "2026-10-24")]));
        Guid one = tashkent.SubjectId!.Value, two = samarkand.SubjectId!.Value, three = uz.SubjectId!.Value;
        long before = (await PollAsync(host, page => page.Data.Count >= 6)).Data.Count;

        (await host.Subjects().MergeAsync(three, one)).ValueOrThrow();
        (await host.Subjects().SplitAsync(one, two)).ValueOrThrow();

        (await host.Subjects().SplitAsync(two, one)).ValueOrThrow().IsCreated.Should().BeFalse();

        var changes = (await PollAsync(host, page => page.Data.Count >= before + 6)).Data.Skip((int)before).ToList();

        changes.Select(change => (change.Type, change.SubjectId)).Should().Equal(
            (SubjectEventType.SubjectMerged, three), (SubjectEventType.OccurrenceAdded, one), (SubjectEventType.OccurrencePredicted, one),
            (SubjectEventType.SubjectUpdated, one), (SubjectEventType.SubjectSplit, one), (SubjectEventType.SubjectSplit, two));
        (changes[0].RelatedSubjectId, changes[0].PostId).Should().Be((one, (Guid?)null));
        changes[1].Occurrence!.Starts.Should().Be(new DateOnly(2026, 10, 19), "the merged subject's run moves to the one that stays");
        changes[3].Updates.Should().Equal(SubjectEventUpdateType.Cadence);
        (changes[4].RelatedSubjectId, changes[5].RelatedSubjectId).Should().Be((two, one));

        var olx = await host.ContentSourceAsync("www.olx.uz");
        const string owner = "https://www.olx.uz/list/user/one/";
        var ad = await host.PostAsync("a1", "Ijaraga 2 xonali kvartira 500", olx, "www.olx.uz", owner);
        await host.ExtractAsync(ad, "extract-listing", Listing(500m), "real-estate/apartments");
        var listing = (await host.Subjects().ResolveAsync(ad)).ValueOrThrow().Outcomes.Single().SubjectId!.Value;
        var sold = await host.PostAsync("a2", "Kvartira sotildi", olx, "www.olx.uz", owner);
        var answer = JsonNode.Parse(Listing(500m, role: "update"))!;
        answer["relation"]!["status"] = "sold-out";
        await host.ExtractAsync(sold, "extract-listing", answer.ToJsonString(), "real-estate/apartments");
        var dry = await host.PostAsync("a3", "Kvartira 600", olx, "www.olx.uz", owner);
        await host.ExtractAsync(dry, "extract-listing", Listing(600m), "real-estate/apartments");
        (await host.Subjects().ResolveAsync(dry, dryRun: true)).ValueOrThrow();

        (await host.Subjects().ResolveAsync(sold)).ValueOrThrow().Outcomes.Single().Updates.Should().Contain("status");

        var listings = (await PollAsync(host, page => page.Data.Count >= 2, SubjectType.Listing)).Data;

        listings.Select(change => (change.Type, change.SubjectId, change.Status)).Should().Equal(
            (SubjectEventType.SubjectCreated, listing, SubjectStatus.Active), (SubjectEventType.SubjectUpdated, listing, SubjectStatus.Sold));
        listings[1].Updates.Should().Equal(SubjectEventUpdateType.Status);
        (await host.Reads().PullEventsAsync(domain: "real-estate")).ValueOrThrow().Data.Should().HaveCount(2);
        (await host.Reads().PullEventsAsync(domain: "style-fashion/womens-fashion")).ValueOrThrow().Data
            .Should().OnlyContain(change => change.SubjectType == SubjectType.Event);
    }

    [Fact]
    public async Task Feed_ShouldMoveAFilteredCursorPastEventsItSkips_AndStillDeliverALateCommit()
    {
        await using var host = await StartAsync();
        await host.EventAsync("tfw-2026", Event(Tfw, null, [Run("2026-10-19", "2026-10-24")]));
        await PollAsync(host, page => page.Data.Count >= 2);

        var empty = (await host.Reads().PullEventsAsync(domain: "real-estate")).ValueOrThrow();

        (empty.Data.Count, empty.HasMore).Should().Be((0, false));
        (await host.Reads().PullEventsAsync(empty.Next)).ValueOrThrow().Data.Should().BeEmpty("the cursor passed both skipped events");

        // The listing's event takes its position first and commits last, after a later event of another domain.
        await using var connection = new Npgsql.NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var late = await connection.BeginTransactionAsync();
        await using (var command = new Npgsql.NpgsqlCommand("""
            INSERT INTO scfd.subject_events(event_id,type,occurred_at,subject_id,subject_type,domain,payload)
            SELECT gen_random_uuid(),'subject.updated',now(),id,'listing','real-estate/apartments','{}' FROM scfd.subjects LIMIT 1
            """, connection, late))
            await command.ExecuteNonQueryAsync();
        await host.EventAsync("tfw-2027", Event(Tfw, null, [Run("2027-10-18", "2027-10-23")]));

        var waiting = (await host.Reads().PullEventsAsync(empty.Next, domain: "real-estate")).ValueOrThrow();
        await late.CommitAsync();
        var delivered = waiting;
        for (int attempt = 0; attempt < 200 && delivered.Data.Count == 0; attempt++)
        {
            delivered = (await host.Reads().PullEventsAsync(delivered.Next, domain: "real-estate")).ValueOrThrow();
            await Task.Delay(50);
        }

        waiting.Data.Should().BeEmpty();
        waiting.Next.Should().Be(empty.Next, "nothing committed is below the snapshot horizon yet");
        delivered.Data.Should().ContainSingle().Which.PrimaryDomain.Should().Be("real-estate/apartments");
    }

    private static async Task<CursorPage<SubjectEvent>> PollAsync(
        TagsHost host,
        Func<CursorPage<SubjectEvent>, bool> ready,
        SubjectType? subjectType = null)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var page = (await host.Reads().PullEventsAsync(limit: 500, subjectType: subjectType)).ValueOrThrow();

            if (ready(page) || elapsed.Elapsed > TimeSpan.FromSeconds(30))
                return page;

            await Task.Delay(50);
        }
    }
}
