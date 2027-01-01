using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using static Scfd.Tests.Integration.Subjects.SubjectsHost;

namespace Scfd.Tests.Integration.Subjects;

/// <summary>An event after random orders of posts, corrections, merges, unmerges and replays, from fixed seeds.</summary>
/// <remarks><c>SCFD_SUBJECT_SEEDS=500000:3000</c> plays that range in place of each test's own seeds.</remarks>
public sealed class SubjectOrderTests
{
    private const string Fair = "Navoi Book Fair";

    /// <summary>Holds the orders to run with no day passing.</summary>
    private static readonly int[] Seeds = [33, 70, 96, 106, 137, 209, 304, 368, 545, 557, 3200549];

    /// <summary>Holds the orders to run with days passing, answers that come late and posts that become listings.</summary>
    private static readonly int[] TimedSeeds =
    [
        13, 36, 54, 138, 256, 391, 858, 1055, 1707, 23093, 76307, 500011, 500088, 500219, 500573, 501090, 501193, 501402, 501674, 502652, 800075,
        800469, 800701, 800795, 4000819,
    ];

    /// <summary>Holds the sets of posts to answer in the order they were posted and in another.</summary>
    private static readonly int[] ShuffledSeeds = [0, 2, 6, 9, 11, 12, 13, 14, 16, 19, 600175, 600227, 600804, 601070, 2101448, 3100757];

    /// <summary>Holds the merges to make and undo, with and without a merged page that goes and comes back.</summary>
    private static readonly int[] UndoneSeeds = [1, 2, 3, 4, 6, 11, 23, 29, 38, 58, 1430, 2152, 2302476];

    /// <summary>The day the dates below are counted from.</summary>
    private static readonly DateOnly FirstDay = new(2026, 11, 19);

    /// <summary>The dates posts state: runs ahead that share days, one under way, one that passed and an estimate.</summary>
    private static readonly Span[] Dates =
    [
        new("2026-12-20", null), new("2026-12-20", null), new("2026-12-21", null), new("2026-12-27", null), new("2027-01-10", null),
        new("2026-12-20", "2026-12-21"), new("2026-12-20", "2026-12-22"), new("2026-12-21", "2026-12-24"), new("2026-12-27", "2026-12-29"),
        new("2026-10-10", null), new("2026-11-15", "2026-11-25"), new("2026-12-25", null) { Certainty = "estimated" },
    ];

    [Fact]
    public async Task Event_ShouldShowWhatItsLivePostsState_AfterAnyOrderOfChanges()
    {
        (await BrokenAsync(Seeds, (host, seed) => PlayAsync(host, seed, isTimed: false))).Should().BeEmpty();
    }

    [Fact]
    public async Task Event_ShouldShowWhatItsLivePostsState_WhenDaysPassAndAnswersComeLate()
    {
        (await BrokenAsync(TimedSeeds, (host, seed) => PlayAsync(host, seed, isTimed: true))).Should().BeEmpty();
    }

    [Fact]
    public async Task Event_ShouldShowTheSameRuns_WhateverOrderTheAnswersComeIn()
    {
        (await BrokenAsync(ShuffledSeeds, ShuffleAsync)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Event_ShouldShowTheRunsItHad_OnceEveryMergeIsUndone(bool isChecked)
    {
        (await BrokenAsync(UndoneSeeds, (host, seed) => UndoAsync(host, seed, isChecked))).Should().BeEmpty();
    }

    /// <summary>Plays each seed on one of three hosts; returns everything that broke, in one text.</summary>
    private static async Task<string> BrokenAsync(int[] seeds, Func<TagsHost, int, Task<string?>> play)
    {
        if (Environment.GetEnvironmentVariable("SCFD_SUBJECT_SEEDS")?.Split(':') is [var first, var count])
            seeds = [.. Enumerable.Range(int.Parse(first, CultureInfo.InvariantCulture), int.Parse(count, CultureInfo.InvariantCulture))];
        var broken = new ConcurrentBag<string>();
        var queue = new ConcurrentQueue<int>(seeds);

        await Task.WhenAll(Enumerable.Range(0, 3).Select(async _ =>
        {
            await using var host = await StartAsync(options => options.Enabled = true);
            while (queue.TryDequeue(out int seed))
            {
                // The hour decides whether a day has passed, so each seed starts at its own: it plays the same whatever ran before.
                var now = host.Clock.GetUtcNow().UtcDateTime;
                host.Clock.Advance(now.Date.AddDays(1).AddMinutes(seed * 7919L % 1440) - now);
                if (await play(host, seed) is { } failure)
                    broken.Add(failure);
            }
        }));

        return string.Join(Environment.NewLine, broken);
    }

    /// <summary>Answers posts as they were posted, then in another order; returns how the runs differ, or null.</summary>
    private static async Task<string?> ShuffleAsync(TagsHost host, int seed)
    {
        var random = new Random(seed);
        var dates = DatesFrom(Today(host), isTimed: false);
        var posts = new List<(Guid Id, string Key, Said Said)>();
        for (int index = 0, count = 2 + random.Next(3); index < count; index++)
        {
            Said said;
            do
                said = Draw(random, dates);
            while (!said.IsTelling);
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            posts.Add((await host.PostAsync($"p{index + 1}-{seed}", $"p{index + 1} {seed}"), $"p{index + 1}", said));
        }

        string posted = await AnswerAsync(posts);
        var shuffled = posts.OrderBy(_ => random.Next()).ToList();
        string late = await AnswerAsync(shuffled);

        return late == posted ? null : $"seed {seed}\n{string.Join("\n", posts.Select(post => $"  {post.Key} says {post.Said}"))}\n    = {posted}\n  answered {
            string.Join(", ", shuffled.Select(post => post.Key))}\n    = {late}\n    ! the order of the answers changes the runs";

        async Task<string> AnswerAsync(List<(Guid Id, string Key, Said Said)> order)
        {
            await ClearAsync(host);
            foreach (var post in order)
            {
                host.Clock.Advance(TimeSpan.FromMinutes(1));
                await host.ExtractAsync(post.Id, "extract-event", post.Said.Answer, "style-fashion");
                await host.Subjects().ResolveAsync(post.Id);
            }

            return string.Join(" | ", (await RunsAsync(host)).Select(run => run.Told));
        }
    }

    /// <summary>Merges posts and undoes every merge; returns how the runs differ from those before, or null.</summary>
    /// <param name="host">The host.</param>
    /// <param name="seed">The order.</param>
    /// <param name="isChecked">Whether a merged page may be found gone, and seen again, before its merge is undone.</param>
    private static async Task<string?> UndoAsync(
        TagsHost host,
        int seed,
        bool isChecked)
    {
        await ClearAsync(host);
        var random = new Random(seed);
        var dates = DatesFrom(Today(host), isTimed: false);
        var posts = new List<(Guid Id, string Key)>();
        var log = new StringBuilder($"seed {seed}\n");
        for (int index = 0, count = 3 + random.Next(2); index < count; index++)
        {
            Said said;
            do
                said = Draw(random, dates);
            while (!said.IsTelling);
            string key = $"u{index + 1}-{seed}";
            posts.Add(((await host.EventAsync(key, said.Answer)).PostId, key));
            log.AppendLine($"  {key} says {said}");
        }

        while (await host.Subjects().ProcessDueAsync() > 0) { }
        string before = await ShownAsync();
        log.AppendLine($"    = {before}");
        await host.ExecuteAsync("UPDATE scfd.post_links SET check_capability='full'");
        var open = new List<(Guid MergeId, int Into, int From)>();
        for (int step = 0, steps = 1 + random.Next(4); step < steps || open.Count > 0; step++)
        {
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            var free = Enumerable.Range(0, posts.Count).Where(at => open.All(one => one.Into != at && one.From != at)).ToList();
            if (step < steps && free.Count > 1 && (open.Count == 0 || random.Next(2) == 0))
            {
                int into = free[random.Next(free.Count)], from = free.Where(at => at != into).ElementAt(random.Next(free.Count - 1));
                open.Add(((await host.Posts.MergeAsync(posts[into].Id, posts[from].Id)).ValueOrThrow().Id, into, from));
                log.AppendLine($"  {posts[from].Key} is merged into {posts[into].Key}");
            }
            else
            {
                var one = open[random.Next(open.Count)];
                string key = posts[one.From].Key;
                if (isChecked && random.Next(2) == 0)
                {
                    foreach (var (signal, reason) in new[] { (LinkSignalType.StrongNegative, "direct_410"), (LinkSignalType.Present, "seen_again") })
                    {
                        (await host.Posts.ObserveLinkAsync(host.ContentSourceId,
                            new() { ExternalKey = key, SignalType = signal, Reason = reason })).ValueOrThrow();
                        await AnswerAsync();
                        host.Clock.Advance(TimeSpan.FromMinutes(1));
                    }

                    log.AppendLine($"  the page of {key} goes and comes back");
                }

                (await host.Posts.UnmergeAsync(one.MergeId)).ValueOrThrow();
                open.Remove(one);
                log.AppendLine($"  {key} is back");
            }

            await AnswerAsync();
            log.AppendLine($"    = {await ShownAsync()}");
        }

        string after = await ShownAsync();

        return after == before ? null : $"{log}    ! was {before}";

        async Task<string> ShownAsync()
        {
            return string.Join(" | ", (await RunsAsync(host)).Select(run => run.Told));
        }

        // Gives each live post's text the answer it already has, then resolves what took a merged post in.
        async Task AnswerAsync()
        {
            string hash = PostTagsContent.SqlHash("p.base");
            await host.ExecuteAsync($"""
                INSERT INTO scfd.post_tags(post_id,content_hash,revision,subject_type,domains,timeframe_type,status,created_at)
                SELECT p.id,{hash},p.revision,'event',jsonb_build_array(jsonb_build_object('node','style-fashion','primary',true)),'upcoming','done',@now
                FROM scfd.posts p WHERE p.merged_into IS NULL
                ON CONFLICT DO NOTHING;
                INSERT INTO scfd.post_extractions(post_id,content_hash,use_case,revision,role,answer,status,created_at,updated_at)
                SELECT p.id,x.content_hash,x.use_case,p.revision,x.role,x.answer,'done',@now,@now FROM scfd.posts p
                CROSS JOIN LATERAL (SELECT * FROM scfd.post_extractions x WHERE x.content_hash={hash} AND x.status='done' LIMIT 1) x
                WHERE p.merged_into IS NULL
                    AND NOT EXISTS(SELECT 1 FROM scfd.post_extractions y WHERE y.post_id=p.id AND y.content_hash=x.content_hash)
                """, ("now", host.Clock.GetUtcNow()));
            foreach (var one in open)
                await host.Subjects().ResolveAsync(posts[one.Into].Id);
            while (await host.Subjects().ProcessDueAsync() > 0) { }
            await RollAsync(host);
        }
    }

    private static Task ClearAsync(TagsHost host)
    {
        return host.ExecuteAsync("""
            TRUNCATE scfd.subject_events,scfd.subject_flags,scfd.subject_keep_apart,scfd.subject_relations,scfd.subject_occurrences,scfd.subjects CASCADE;
            DELETE FROM scfd.post_extractions; DELETE FROM scfd.post_work
            """);
    }

    private static DateOnly Today(TagsHost host)
    {
        return DateOnly.FromDateTime(host.Clock.GetUtcNow().UtcDateTime);
    }

    /// <summary>Plays one order of changes; returns the first broken rule with the order so far, or null.</summary>
    /// <param name="host">The host.</param>
    /// <param name="seed">The order.</param>
    /// <param name="isTimed">Whether days pass between the changes and some answers come after later posts.</param>
    private static async Task<string?> PlayAsync(
        TagsHost host,
        int seed,
        bool isTimed)
    {
        await ClearAsync(host);
        var (random, retags) = (new Random(seed), new Random(~seed));
        var dates = DatesFrom(Today(host), isTimed);
        var posts = new List<Post>();
        var waiting = new Queue<Post>();
        int saved = 0;
        var log = new StringBuilder($"seed {seed}\n");
        for (int step = 0, steps = isTimed ? 5 + random.Next(5) : 3 + random.Next(4); step < steps; step++)
        {
            if (isTimed && step > 0 && random.Next(2) == 0 && await PassDaysAsync(host, random.Next(1, 30), posts, log) is { } changed)
                return changed;

            var today = Today(host);
            var before = await RunsAsync(host);
            var (live, away) = (posts.Where(post => post.MergeId is null).ToList(), posts.Where(post => post.MergeId is not null).ToList());
            int change = random.Next(10);
            Said? told = null;
            bool isNew = false, isRetold = false;
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            if (waiting.Count > 0 && change % 2 == 0)
            {
                var post = waiting.Dequeue();
                told = post.Said;
                log.AppendLine($"  {post.Key} is answered");
                await host.ExtractAsync(post.Id, "extract-event", told.Answer, "style-fashion");
                if ((await host.Subjects().ResolveAsync(post.Id)).ValueOrThrow().Outcomes.Single().Outcome == "unsure")
                    continue;

                posts.Add(post);
                isRetold = true;
            }
            else if (away.Count > 0 && change < 3)
            {
                var post = away[random.Next(away.Count)];
                (await host.Posts.UnmergeAsync(post.MergeId!.Value)).ValueOrThrow();
                (post.MergeId, told, isRetold) = (null, post.Said, true);
                log.AppendLine($"  {post.Key} is back");
            }
            else if (live.Count > 1 && change < 5)
            {
                var post = live[random.Next(live.Count)];
                var into = random.Next(2) == 0 ? live.First(other => other != post).Id : await host.PostAsync($"copy-{seed}-{step}", $"copy {seed} {step}");
                if (await host.Posts.MergeAsync(into, post.Id) is not Result<PostMergeModel>.Success { Value: var merge })
                    continue;

                post.MergeId = merge.Id;
                log.AppendLine($"  {post.Key} is merged away");
            }
            else if (live.Count > 0 && (change < 8 || posts.Count == 4))
            {
                var post = live[random.Next(live.Count)];
                if (isTimed && retags.Next(5) == 0)
                {
                    posts.Remove(post);
                    log.AppendLine($"  {post.Key} is a listing now");
                    await TagListingAsync(host, post);
                }
                else
                {
                    post.Say(told = Draw(random, dates));
                    log.AppendLine($"  {post.Key} now says {told}");
                    await host.ReviseAsync(post.Id, post.Key, "extract-event", told.Answer);
                }
            }
            else
            {
                told = Draw(random, dates);
                string key = $"p{(isTimed ? ++saved : posts.Count + 1)}-{seed}";
                log.AppendLine($"  {key} says {told}");
                if (isTimed && random.Next(3) == 0)
                {
                    waiting.Enqueue(new(await host.PostAsync(key, $"{key} {seed}"), key, told));
                    log.AppendLine("    and waits for its answer");
                    continue;
                }

                var (id, outcome) = await host.EventAsync(key, told.Answer);
                if (outcome.Outcome == "unsure")
                    continue;

                posts.Add(new(id, key, told));
                isNew = true;
            }

            while (await host.Subjects().ProcessDueAsync() > 0) { }
            await RollAsync(host);
            var runs = await RunsAsync(host);
            string shown = string.Join(" | ", runs);
            log.AppendLine($"    = {shown}");
            live = posts.Where(post => post.MergeId is null).ToList();
            string? broken = Broken(live, runs, before, told, isNew, isRetold, today) ?? await BrokenFeedAsync(host, runs) ?? await BrokenGuessAsync(host);
            if (broken is not null)
                return $"{log}    ! {broken}";

            long events = await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_events");
            foreach (var post in live.OrderBy(_ => random.Next()).ToList())
                await host.Subjects().ResolveAsync(post.Id);
            await RollAsync(host);
            string again = string.Join(" | ", await RunsAsync(host));
            long added = await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_events") - events;
            if (again != shown || added != 0)
                return $"{log}    ! a second pass changes the runs, and the feed by {added}: {again}";
        }

        return null;
    }

    /// <summary>Gives a post a text whose tags name a listing, which nobody extracts.</summary>
    private static async Task TagListingAsync(TagsHost host, Post post)
    {
        await host.PostAsync(post.Key, $"{post.Key} {Guid.NewGuid():N}");
        await host.ExecuteAsync($"""
            INSERT INTO scfd.post_tags(post_id,content_hash,revision,subject_type,domains,timeframe_type,status,created_at)
            SELECT p.id,{PostTagsContent.SqlHash("p.base")},p.revision,'listing','[]','upcoming','done',@now FROM scfd.posts p WHERE p.id=@post
            """, ("post", post.Id), ("now", host.Clock.GetUtcNow()));
        await host.Subjects().ResolveAsync(post.Id);
    }

    /// <summary>Lets days pass and resolves every live post again; returns what that changed, or null.</summary>
    private static async Task<string?> PassDaysAsync(
        TagsHost host,
        int days,
        List<Post> posts,
        StringBuilder log)
    {
        string before = await StateAsync();
        host.Clock.Advance(TimeSpan.FromDays(days));
        await RollAsync(host);
        foreach (var post in posts.Where(post => post.MergeId is null))
            await host.Subjects().ResolveAsync(post.Id);
        await RollAsync(host);
        string after = await StateAsync();
        log.AppendLine($"  {days} days pass, it is {Today(host):yyyy-MM-dd}");

        return after == before ? null : $"{log}    ! time alone changes {before} to {after}";

        async Task<string> StateAsync()
        {
            return $"{string.Join(" | ", await RunsAsync(host))} after "
                + $"{await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_events WHERE type<>'occurrence.predicted'")} events";
        }
    }

    /// <summary>Returns the first rule the runs break against what the live posts state, or null.</summary>
    private static string? Broken(
        List<Post> live,
        List<Run> runs,
        List<Run> before,
        Said? told,
        bool isNew,
        bool isRetold,
        DateOnly today)
    {
        var touched = before.Where(run => run.Last < today && told?.Dates.Any(run.IsOn) != true && runs.All(now => now.ToString() != run.ToString())).ToList();
        // A post told again may state the days the run was on before.
        if (isRetold)
            touched.RemoveAll(run => runs.Any(now => now.Id == run.Id && now.Earlier.Concat(run.Earlier).Any(was => told!.Dates.Any(was.IsOn))));
        // Told again, a postponement may have moved it to the date that post names.
        if (isRetold)
            touched.RemoveAll(run => runs.Any(now => now.Earlier.Any(run.Is)
                && live.Any(post => post.Said is { Role: "update", Status: "postponed" } one && one.Dates.Any(now.Is))));
        // A postponement to a new date, with no run ahead, moves the one that passed last.
        if (touched.Count > (told is { Role: "update", Status: "postponed", Dates.Length: > 0 } && before.All(run => run.Last < today) ? 1 : 0))
            return $"a post that does not state {touched[0]} changed it";
        var ahead = runs.Where(run => run.Last >= today).ToList();
        if (runs.GroupBy(run => run.Days).FirstOrDefault(days => days.Count() > 1) is { } twins)
            return $"two runs share {twins.Key}";
        if (isNew && told is { Role: "update", Dates.Length: 0, Status: { } status } && before.Where(run => run.Last >= today).MinBy(run => run.Starts) is { } next
            && runs.Single(run => run.Id == next.Id).Status != status)
            return $"the nearest run ahead, {next}, is not {status}";

        var said = live.Select(post => post.Said).ToList();
        foreach (var run in ahead)
        {
            var exact = said.Where(one => one.IsTelling && one.Dates.Any(run.Is)).ToList();
            if (!said.Any(one => one.Dates.Any(one.IsTelling ? run.Is : run.IsOn) || one is { Role: "update" or "report", Status: not null }))
                return $"no post states {run}";
            if (run.Venue is not null && !said.Any(one => one.IsTelling && one.Venue == run.Venue))
                return $"no post states the venue of {run}";
            if (run.Status is not ("scheduled" or "unknown") && !said.Any(one => one.Status == run.Status))
                return $"no post states the status of {run}";
            if (said.Select(one => one.Venue).OfType<string>().Distinct().ToList() is [var venue] && exact.Any(one => one.Venue is not null) && run.Venue != venue)
                return $"every post names {venue}, not the venue of {run}";
            if (said.Select(one => one.Status).OfType<string>().Distinct().ToList() is [var only] && exact.Any(one => one.Status is not null) && run.Status != only)
                return $"every post says {only}, not the status of {run}";
            // Unless a post took its word back, an update's place and status hold against what announcements repeat.
            var moves = said.Where(one => one is { Role: "update" } && one.Changes.Contains("place") && one.Venue is not null).ToList();
            if (live.All(post => post.Venues.Count == 1) && moves.Select(one => one.Venue).Distinct().Count() == 1 && moves.Any(exact.Contains)
                && run.Venue != moves[0].Venue)
                return $"an update moved {run} to {moves[0].Venue}";
            var calls = said.Where(one => one.IsOverruling).ToList();
            if (live.All(post => post.Statuses.Count == 1) && calls.Select(one => one.Status).Distinct().Count() == 1
                && calls.Any(one => exact.Contains(one) && one.Dates.Length == 1) && run.Status != calls[0].Status)
                return $"a post called {run} {calls[0].Status}";
        }

        bool isMoved = said.Any(one => one.IsMoving);
        // An update that moves no date needs a run on one of its dates only.
        if (!isMoved && said.All(one => one.Dates.All(date => date.IsStated)) && said.FirstOrDefault(one => one is { Role: "update", Dates.Length: > 0 }
                && one.Dates[0].Last >= today && !one.Dates.Any(date => runs.Any(run => run.IsOn(date)))) is { } unmet)
            return $"no run on any date of {unmet}";
        foreach (var one in said.Where(one => one.Role == "announcement" && !isMoved))
            if (one.Dates.FirstOrDefault(date => date.IsStated && date.Last >= today && !ahead.Any(run => run.IsOn(date))) is { } lost)
                return $"no run on {lost}, which a post states";
        // An update that names two dates may name the one it moves a run off.
        if (said.Where(one => one.IsMoving).ToList() is [{ Dates: [{ IsStated: true } moved] }] && moved.Last >= today && !ahead.Any(run => run.IsOn(moved)))
            return $"no run on {moved}, where an update moved it";

        return null;
    }

    /// <summary>Applies the change feed as a consumer does and compares it with the stored runs.</summary>
    private static async Task<string?> BrokenFeedAsync(TagsHost host, List<Run> runs)
    {
        var known = new SortedDictionary<Guid, string>();
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT type,payload::text FROM scfd.subject_events WHERE type LIKE 'occurrence.%' AND type<>'occurrence.predicted' ORDER BY id", connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var run = JsonDocument.Parse(reader.GetString(1)).RootElement.GetProperty("occurrence");
            known[run.GetProperty("id").GetGuid()] = string.Join(' ', Text(run, "starts"), Text(run, "ends"), Text(run, "status"),
                run.TryGetProperty("place", out var place) && place.ValueKind == JsonValueKind.Object ? Text(place, "venue") : "-");
            if (reader.GetString(0) == "occurrence.removed")
                known.Remove(run.GetProperty("id").GetGuid());
        }

        var stored = runs.OrderBy(run => run.Id).Select(run => run.Told).ToList();
        return known.Values.SequenceEqual(stored) ? null : $"the feed tells {string.Join(" | ", known.Values)}, stored are {string.Join(" | ", stored)}";

        static string Text(JsonElement json, string name)
        {
            return json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "-";
        }
    }

    /// <summary>Returns the predicted run that is no plain guess after every run, or null.</summary>
    private static async Task<string?> BrokenGuessAsync(TagsHost host)
    {
        string broken = await host.ScalarAsync<string>("""
            SELECT COALESCE(string_agg(concat(o.starts,' ',o.status,' ',o.history), ', '),'') FROM scfd.subject_occurrences o
            WHERE o.is_predicted AND (o.status<>'scheduled' OR o.history<>'[]'
                OR EXISTS(SELECT 1 FROM scfd.subject_occurrences other
                    WHERE other.subject_id=o.subject_id AND other.id<>o.id AND (other.is_predicted OR other.starts>=o.starts)))
            """);

        return broken.Length == 0 ? null : $"a predicted run was touched, or is not the one after every run: {broken}";
    }

    private static Task<int> RollAsync(TagsHost host)
    {
        return SubjectBroker.RollPredictionsAsync(
            host.Scoped.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey),
            host.Scoped.GetRequiredService<IOptionsMonitor<SubjectOptions>>().CurrentValue, host.Clock.GetUtcNow(), CancellationToken.None);
    }

    private static async Task<List<Run>> RunsAsync(TagsHost host)
    {
        var runs = new List<Run>();
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT o.id,o.starts,o.ends,o.status,o.place->>'venue',
                COALESCE((SELECT string_agg(h->>'field',',' ORDER BY n) FROM jsonb_array_elements(o.history) WITH ORDINALITY AS t(h,n)),''),
                ARRAY(SELECT concat_ws('/',h->'from'->>'starts',h->'from'->>'ends') FROM jsonb_array_elements(o.history) h WHERE h->>'field'='dates')
            FROM scfd.subject_occurrences o WHERE NOT o.is_predicted ORDER BY o.starts,o.ends,o.id
            """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            runs.Add(new(reader.GetGuid(0), reader.GetFieldValue<DateOnly>(1), reader.IsDBNull(2) ? null : reader.GetFieldValue<DateOnly>(2),
                reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetString(5), [.. reader.GetFieldValue<string[]>(6).Select(Span.Read)]));

        return runs;
    }

    /// <summary>Returns the dates counted from a day; with days passing, an estimate matches too much to judge.</summary>
    private static Span[] DatesFrom(DateOnly today, bool isTimed)
    {
        return [.. Dates.Where(date => !isTimed || date.IsStated).Select(date => date.Plus(today.DayNumber - FirstDay.DayNumber))];
    }

    /// <summary>Draws what a post says: mostly an announcement or an update, on none, one or two dates.</summary>
    private static Said Draw(Random random, Span[] days)
    {
        int count = random.Next(10) switch { < 2 => 0, < 8 => 1, _ => 2 };
        string? venue = random.Next(3) switch { 0 => null, 1 => "Old Hall", _ => "New Hall" };
        var dates = Enumerable.Range(0, count).Select(_ => days[random.Next(days.Length)]).DistinctBy(date => date.Starts).OrderBy(date => date.Starts).ToArray();
        switch (random.Next(10))
        {
            case < 5:
                return new("announcement", dates, venue, random.Next(6) switch { 0 => "cancelled", 1 => "postponed", 2 => null, _ => "scheduled" }, []);
            case < 9:
                string[] changes = [.. new[] { "dates", "place", "status" }.Where(_ => random.Next(2) == 0)];
                return new("update", dates, venue, !changes.Contains("status") ? null : random.Next(2) == 0 ? "cancelled" : "postponed", changes);
            default:
                return random.Next(2) == 0 ? new("mention", dates, venue, null, []) : new("report", [dates.FirstOrDefault(date => date.IsStated) ?? days[0]], venue, "held", []);
        }
    }

    /// <summary>Represents dates a post states.</summary>
    private sealed record Span(string Starts, string? Ends)
    {
        internal string Certainty { get; init; } = "stated";

        internal bool IsStated => Certainty == "stated";

        internal DateOnly First => DateOnly.Parse(Starts);

        internal DateOnly Last => DateOnly.Parse(Ends ?? Starts);

        internal static Span Read(string dates)
        {
            return new(dates.Split('/')[0], dates.Split('/').ElementAtOrDefault(1));
        }

        internal bool IsOn(Span other)
        {
            return First <= other.Last && other.First <= Last;
        }

        internal Span Plus(int days)
        {
            return days == 0 ? this : this with
            {
                Starts = $"{First.AddDays(days):yyyy-MM-dd}", Ends = Ends is null ? null : $"{Last.AddDays(days):yyyy-MM-dd}",
            };
        }

        /// <summary>Returns the runs that dates listed by their first day state: stated ones that share a day are one.</summary>
        internal static Span[] Runs(Span[] listed)
        {
            var runs = new List<Span>();
            foreach (var date in listed)
                if (runs.FindIndex(run => run.IsStated && date.IsStated && run.IsOn(date)) is var at and >= 0)
                    runs[at] = date.Last > runs[at].Last ? runs[at] with { Ends = $"{date.Last:yyyy-MM-dd}" } : runs[at];
                else
                    runs.Add(date);

            return [.. runs];
        }

        public override string ToString()
        {
            return Starts + (Ends is null ? "" : "/" + Ends) + (IsStated ? "" : "~");
        }
    }

    /// <summary>Represents what one text of a post says; <c>Status</c> is what its role tells of its runs.</summary>
    private sealed record Said(
        string Role,
        Span[] Listed,
        string? Venue,
        string? Status,
        string[] Changes)
    {
        /// <summary>Gets the runs the listed dates state, which the rules are checked against.</summary>
        internal Span[] Dates { get; } = Span.Runs(Listed);

        internal bool IsTelling => Role != "mention";

        internal bool IsMoving => Role == "update" && (Changes.Contains("dates") || Status == "postponed");

        internal bool IsOverruling => Status is not null && (Role != "announcement" || Status != "scheduled");

        internal string Answer => Event(Fair, null, [.. Listed.Select(date => SubjectsHost.Run(date.Starts, date.Ends, date.Certainty))], role: Role, venue: Venue,
            changes: Changes, status: Role == "announcement" ? Status ?? "unsure" : "unsure", relationStatus: Role == "update" ? Status : null);

        public override string ToString()
        {
            return $"{Role} [{string.Join(", ", (object[])Listed)}] {Venue ?? "-"} {Status ?? "-"} {string.Join('+', Changes)}".TrimEnd();
        }
    }

    /// <summary>Represents a post, every venue and status it ever told, and the merge it is away in, if any.</summary>
    private sealed class Post(
        Guid id,
        string key,
        Said said)
    {
        internal Guid Id { get; } = id;

        internal string Key { get; } = key;

        internal Said Said { get; private set; } = said;

        internal HashSet<string?> Venues { get; } = [said.Venue];

        internal HashSet<string?> Statuses { get; } = [said.Status];

        internal Guid? MergeId { get; set; }

        internal void Say(Said next)
        {
            Said = next;
            Venues.Add(next.Venue);
            Statuses.Add(next.Status);
        }
    }

    /// <summary>Represents a stored run.</summary>
    private sealed record Run(
        Guid Id,
        DateOnly Starts,
        DateOnly? Ends,
        string Status,
        string? Venue,
        string History,
        Span[] Earlier)
    {
        internal DateOnly Last => Ends ?? Starts;

        internal string Days => $"{Starts:yyyy-MM-dd}{(Ends is { } ends ? $"/{ends:yyyy-MM-dd}" : "")}";

        internal string Told => $"{Starts:yyyy-MM-dd} {(Ends is { } ends ? $"{ends:yyyy-MM-dd}" : "-")} {Status} {Venue ?? "-"}";

        internal bool IsOn(Span date)
        {
            return date.First <= Last && Starts <= date.Last;
        }

        internal bool Is(Span date)
        {
            return date.First == Starts && date.Last == Last;
        }

        public override string ToString()
        {
            return $"{Days} {Status} {Venue ?? "-"} [{History}]";
        }
    }
}
