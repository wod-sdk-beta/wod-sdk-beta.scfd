using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using static Scfd.Tests.Integration.Subjects.SubjectsHost;

namespace Scfd.Tests.Integration.Subjects;

/// <summary>An event after random orders of posts, corrections, merges, unmerges and replays, from fixed seeds.</summary>
public sealed class SubjectOrderTests
{
    private const string Fair = "Navoi Book Fair";

    /// <summary>Holds the orders to run: each kind of broken rule the resolver had, a few times.</summary>
    private static readonly int[] Seeds = [33, 70, 96, 106, 137, 209, 304, 368, 545, 557];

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
        var broken = new ConcurrentBag<string>();
        var queue = new ConcurrentQueue<int>(Seeds);

        await Task.WhenAll(Enumerable.Range(0, 3).Select(async _ =>
        {
            await using var host = await StartAsync(options => options.Enabled = true);
            while (queue.TryDequeue(out int seed))
                if (await PlayAsync(host, seed) is { } failure)
                    broken.Add(failure);
        }));

        broken.Should().BeEmpty();
    }

    /// <summary>Plays one order of changes; returns the first broken rule with the order so far, or null.</summary>
    private static async Task<string?> PlayAsync(TagsHost host, int seed)
    {
        await host.ExecuteAsync("""
            TRUNCATE scfd.subject_events,scfd.subject_flags,scfd.subject_keep_apart,scfd.subject_relations,scfd.subject_occurrences,scfd.subjects CASCADE;
            DELETE FROM scfd.post_extractions; DELETE FROM scfd.post_work
            """);
        var random = new Random(seed);
        var today = DateOnly.FromDateTime(host.Clock.GetUtcNow().UtcDateTime);
        var posts = new List<Post>();
        var log = new StringBuilder($"seed {seed}\n");
        for (int step = 0, steps = 3 + random.Next(4); step < steps; step++)
        {
            var before = await RunsAsync(host);
            var (live, away) = (posts.Where(post => post.MergeId is null).ToList(), posts.Where(post => post.MergeId is not null).ToList());
            int change = random.Next(10);
            Said? told = null;
            bool isNew = false;
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            if (away.Count > 0 && change < 3)
            {
                var post = away[random.Next(away.Count)];
                PostHost.Value(await host.Posts.UnmergeAsync(post.MergeId!.Value));
                (post.MergeId, told) = (null, post.Said);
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
                post.Say(told = Draw(random));
                log.AppendLine($"  {post.Key} now says {told}");
                await host.ReviseAsync(post.Id, post.Key, "extract-event", told.Answer);
            }
            else
            {
                told = Draw(random);
                string key = $"p{posts.Count + 1}-{seed}";
                log.AppendLine($"  {key} says {told}");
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
            string? broken = Broken(live, runs, before, told, isNew, today) ?? await BrokenFeedAsync(host, runs);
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

    /// <summary>Returns the first rule the runs break against what the live posts state, or null.</summary>
    private static string? Broken(List<Post> live, List<Run> runs, List<Run> before, Said? told, bool isNew, DateOnly today)
    {
        var touched = before.Where(run => run.Last < today && told?.Dates.Any(run.IsOn) != true && runs.All(now => now.ToString() != run.ToString())).ToList();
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

        static string Text(JsonElement json, string name) =>
            json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "-";
    }

    private static Task<int> RollAsync(TagsHost host) => SubjectBroker.RollPredictionsAsync(
        host.Scoped.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey),
        host.Scoped.GetRequiredService<IOptionsMonitor<SubjectOptions>>().CurrentValue, host.Clock.GetUtcNow(), CancellationToken.None);

    private static async Task<List<Run>> RunsAsync(TagsHost host)
    {
        var runs = new List<Run>();
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT o.id,o.starts,o.ends,o.status,o.place->>'venue',
                COALESCE((SELECT string_agg(h->>'field',',' ORDER BY n) FROM jsonb_array_elements(o.history) WITH ORDINALITY AS t(h,n)),'')
            FROM scfd.subject_occurrences o WHERE NOT o.is_predicted ORDER BY o.starts,o.ends,o.id
            """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            runs.Add(new(reader.GetGuid(0), reader.GetFieldValue<DateOnly>(1), reader.IsDBNull(2) ? null : reader.GetFieldValue<DateOnly>(2),
                reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetString(5)));

        return runs;
    }

    /// <summary>Draws what a post says: mostly an announcement or an update, on none, one or two dates.</summary>
    private static Said Draw(Random random)
    {
        int count = random.Next(10) switch { < 2 => 0, < 8 => 1, _ => 2 };
        string? venue = random.Next(3) switch { 0 => null, 1 => "Old Hall", _ => "New Hall" };
        var dates = Enumerable.Range(0, count).Select(_ => Dates[random.Next(Dates.Length)]).DistinctBy(date => date.Starts).OrderBy(date => date.Starts).ToArray();
        switch (random.Next(10))
        {
            case < 5:
                return new("announcement", dates, venue, random.Next(6) switch { 0 => "cancelled", 1 => "postponed", 2 => null, _ => "scheduled" }, []);
            case < 9:
                string[] changes = [.. new[] { "dates", "place", "status" }.Where(_ => random.Next(2) == 0)];
                return new("update", dates, venue, !changes.Contains("status") ? null : random.Next(2) == 0 ? "cancelled" : "postponed", changes);
            default:
                return random.Next(2) == 0 ? new("mention", dates, venue, null, []) : new("report", [dates.FirstOrDefault(date => date.IsStated) ?? Dates[0]], venue, "held", []);
        }
    }

    /// <summary>Represents dates a post states.</summary>
    private sealed record Span(string Starts, string? Ends)
    {
        internal string Certainty { get; init; } = "stated";

        internal bool IsStated => Certainty == "stated";

        internal DateOnly First => DateOnly.Parse(Starts);

        internal DateOnly Last => DateOnly.Parse(Ends ?? Starts);

        public override string ToString() => Starts + (Ends is null ? "" : "/" + Ends) + (IsStated ? "" : "~");
    }

    /// <summary>Represents what one text of a post says; <c>Status</c> is what its role tells of its runs.</summary>
    private sealed record Said(string Role, Span[] Dates, string? Venue, string? Status, string[] Changes)
    {
        internal bool IsTelling => Role != "mention";

        internal bool IsMoving => Role == "update" && (Changes.Contains("dates") || Status == "postponed");

        internal bool IsOverruling => Status is not null && (Role != "announcement" || Status != "scheduled");

        internal string Answer => Event(Fair, null, [.. Dates.Select(date => SubjectsHost.Run(date.Starts, date.Ends, date.Certainty))], role: Role, venue: Venue,
            changes: Changes, status: Role == "announcement" ? Status ?? "unsure" : "unsure", relationStatus: Role == "update" ? Status : null);

        public override string ToString() => $"{Role} [{string.Join(", ", (object[])Dates)}] {Venue ?? "-"} {Status ?? "-"} {string.Join('+', Changes)}".TrimEnd();
    }

    /// <summary>Represents a post, every venue and status it ever told, and the merge it is away in, if any.</summary>
    private sealed class Post(Guid id, string key, Said said)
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
    private sealed record Run(Guid Id, DateOnly Starts, DateOnly? Ends, string Status, string? Venue, string History)
    {
        internal DateOnly Last => Ends ?? Starts;

        internal string Days => $"{Starts:yyyy-MM-dd}{(Ends is { } ends ? $"/{ends:yyyy-MM-dd}" : "")}";

        internal string Told => $"{Starts:yyyy-MM-dd} {(Ends is { } ends ? $"{ends:yyyy-MM-dd}" : "-")} {Status} {Venue ?? "-"}";

        internal bool IsOn(Span date) => date.First <= Last && Starts <= date.Last;

        internal bool Is(Span date) => date.First == Starts && date.Last == Last;

        public override string ToString() => $"{Days} {Status} {Venue ?? "-"} [{History}]";
    }
}
