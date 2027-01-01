using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Weighs what an event's live posts state now, so its runs show that and nothing else.</summary>
/// <param name="runs">The event's runs as of the day the statements are weighed on.</param>
/// <remarks>Described in <c>engineering/development/subjects.md</c>.</remarks>
internal sealed class EventSettlement(EventRuns runs)
{
    private static readonly string[] PlaceParts = ["venue", "city", "country"];

    /// <summary>Brings the runs to what live posts state now: none ahead is missing, none is unsupported.</summary>
    /// <param name="subject">The event.</param>
    /// <param name="rows">Its occurrences.</param>
    /// <param name="said">What its live posts state.</param>
    /// <param name="about">The runs whose place and status the resolving post states.</param>
    /// <param name="postId">The resolving post, if any.</param>
    internal void Settle(
        SubjectEntity subject,
        List<OccurrenceEntity> rows,
        EventStatements said,
        IReadOnlyCollection<OccurrenceEntity> about,
        Guid? postId)
    {
        var told = about.ToList();
        // Known before the dates move: a run that goes back to a date that passed gets its place and status back too.
        var ahead = runs.Changes.Live(rows).Where(runs.IsAhead).ToList();
        foreach (var row in ahead.Where(row => !row.IsPredicted))
            if (!TrySettleDates(row, rows, said, told, postId))
                runs.Changes.Remove(row);
        // A run that has passed, which the resolving post states, takes the days of an announcement that still go on.
        foreach (var row in told.Where(row => !row.IsPredicted && !said.IsRepeat && !ahead.Contains(row) && runs.CanChange(row, said.Current)).ToList())
            if (EventRuns.Lengthened(EventSpans.Of(row), [.. runs.Changes.Live(rows).Where(other => other.Id != row.Id)], said) is var days
                && runs.IsAhead(days.Last) && !EventSpans.IsSame(row, days))
                runs.MoveDates(row, days, postId);
        // A date that another post moved a run off gets its run back once that post is gone, on the days it would have by now.
        // A date the resolving post announces gets one too, when its run took longer days that leave it behind.
        foreach (var by in said.All.Where(by => by.PostId != said.Current.PostId || by.Role == "announcement").OrderBy(by => by.Rank))
            foreach (var span in Unmet(by, rows, said))
                rows.Add(runs.NewOccurrence(subject, EventRuns.Lengthened(span, [.. runs.Changes.Live(rows)], said), by));

        // An announcement tells about the runs on its dates; the one it is bound to may have moved off them.
        var voices = said.All.Select(by => (By: by,
            Runs: runs.RunsOf(by is { Role: "announcement", Spans.Count: > 0 } ? by with { OccurrenceId = null } : by, rows, said))).ToList();
        // A post that tells nothing new adds nothing to a run that has passed.
        if (said.IsRepeat)
            told.RemoveAll(row => !ahead.Contains(row));
        // A correction may have moved another run onto the announced dates; the post then tells about that one alone.
        if (said.Current is { Role: "announcement", Spans.Count: > 0 })
            told.RemoveAll(row => !voices[0].Runs.Contains(row.Id));
        var earlier = said.Current.Previous is { } previous ? runs.RunsOf(previous, rows, said) : [];
        foreach (var row in runs.Changes.Live(rows))
        {
            var run = new StatedRun(row, told.Contains(row) ? said.Current : null, earlier.Contains(row.Id) ? said.Current.Previous : null,
                [.. voices.Where(voice => voice.Runs.Contains(row.Id)).Select(voice => voice.By).OrderBy(by => by.Rank)],
                runs.IsAhead(row) || ahead.Contains(row));
            SettleStatus(run, said, postId);
            // A prediction repeats the place of the last run; no post states it.
            if (!row.IsPredicted)
                SettlePlace(subject, run, said, postId);
        }
    }

    /// <summary>Returns the days ahead that a post states, that no run is on and that make a run of their own.</summary>
    private IEnumerable<EventSpan> Unmet(
        EventStatement by,
        IReadOnlyCollection<OccurrenceEntity> rows,
        EventStatements said)
    {
        // An update that moves no date makes a run only when none of its dates has one, as when it is resolved itself.
        bool hasNone = by.Spans.All(span => runs.Find(rows, span, by, said) is null);

        return by.Spans.Where(span => runs.IsAhead(span.Last) && runs.Find(rows, span, by, said) is null
            && (by.Role == "announcement" || by.Role == "update" && span.IsStated && (by.IsMoving || hasNone && span == runs.Main(by))));
    }

    /// <summary>Keeps a run on dates a live post states, moving it if needed; false when none does.</summary>
    /// <remarks>A run moved to a date of the resolving post joins the runs that post tells about.</remarks>
    private bool TrySettleDates(
        OccurrenceEntity row,
        List<OccurrenceEntity> rows,
        EventStatements said,
        List<OccurrenceEntity> told,
        Guid? postId)
    {
        var others = runs.Changes.Live(rows).Where(other => other.Id != row.Id).ToList();

        // Dates that another run is on are taken: two runs never share them.
        bool IsFree(EventSpan span)
        {
            return !others.Any(other => !other.IsPredicted && EventSpans.IsSame(other, span));
        }

        // An estimate gives way to a date that an announcement or a move states for the same run.
        var surer = row.Certainty == "stated" ? null : said.All.Where(by => by.Role == "announcement" || by.IsMoving)
            .SelectMany(by => by.Spans.Where(span => span.IsStated && runs.HasOverlap(row, span) && IsFree(span) && runs.Find(others, span, by, said) is null))
            .FirstOrDefault();

        var kept = surer is null && said.All.Any(by => by.Spans.Any(span => EventSpans.IsSame(row, span) && IsFree(span))) ? EventSpans.Of(row) : null;
        var telling = said.All.Where(by => by.Role is "announcement" or "update" or "report").OrderBy(by => by.Rank).ToList();
        // Else the days of a post whose own run this must be, because no other run is on them.
        var stated = kept ?? surer ?? telling.SelectMany(by => by.Spans).FirstOrDefault(span => EventSpans.IsStating(span, row) && IsFree(span))
            ?? telling.Where(by => by.Role != "report").Select(by => by.Spans
                    .Where(span => runs.Find(others, span, by, said) is null && (runs.IsAhead(span.Last) || runs.WasOn(row, span)))
                    .MinBy(span => (!span.IsStated, Math.Abs(span.Starts.DayNumber - row.Starts.DayNumber))))
                .OfType<EventSpan>().OrderBy(span => !span.IsStated).FirstOrDefault();

        if (stated is null)
            return said.All.Any(by => EventRuns.IsUpholding(by, row, IsFree));

        stated = EventRuns.Lengthened(stated, others, said);
        if (EventSpans.IsSame(row, stated))
            return true;

        runs.MoveDates(row, stated, postId);
        if (said.Current.Spans.Contains(stated))
            told.Add(row);

        return true;
    }

    private void SettleStatus(
        StatedRun run,
        EventStatements said,
        Guid? postId)
    {
        var (shown, stated) = (run.Row.Status, run.Current?.Status);

        if (stated == shown)
            return;

        bool isLoose = run.IsAhead && !run.Voices.Any(by => by.Answer is null || by.Status == shown);
        if (stated is { } status)
        {
            if (isLoose || IsNews(said, run.Previous?.Status?.ToString(), status.ToString(), IsOverrulingStatus(said.Current)))
                SetStatus(run.Row, status, postId);
        }
        else if (isLoose)
        {
            var told = run.Voices.Select(by => by.Status).FirstOrDefault(known => known is not null)
                ?? (shown == OccurrenceStatus.Unknown ? shown : OccurrenceStatus.Scheduled);
            if (told != shown)
                SetStatus(run.Row, told, postId);
        }
    }

    private void SetStatus(
        OccurrenceEntity row,
        OccurrenceStatus status,
        Guid? postId)
    {
        runs.Record(row, "status", SubjectJson.Wire(row.Status), SubjectJson.Wire(status), postId);
        row.Status = status;
    }

    /// <summary>Whether a post's status changes a run it did not state before; an announced "scheduled" does not.</summary>
    private static bool IsOverrulingStatus(EventStatement by)
    {
        return by.Role != "announcement" || by.Status is OccurrenceStatus.Cancelled or OccurrenceStatus.Postponed;
    }

    private void SettlePlace(
        SubjectEntity subject,
        StatedRun run,
        EventStatements said,
        Guid? postId)
    {
        var place = new JsonObject();
        foreach (string part in PlaceParts)
            place[part] = PlacePart(part, run, said);
        var updated = PlaceParts.Where(part => SubjectJson.Text(run.Row.Place, part) != SubjectJson.Text(place, part)).ToList();
        if (updated.Count == 0)
            return;

        // The event's own place came from its runs' posts, so a corrected part is corrected there too.
        if (subject.Facts["place"] is JsonObject known)
            foreach (string part in updated.Where(part => SubjectJson.Text(known, part) == SubjectJson.Text(run.Row.Place, part)))
                known[part] = place[part]?.DeepClone();
        runs.Record(run.Row, "place", run.Row.Place, place, postId);
        run.Row.Place = PlaceParts.All(part => place[part] is null) ? null : place;
    }

    /// <summary>Returns the part of a run's place its live posts state now.</summary>
    private static string? PlacePart(
        string part,
        StatedRun run,
        EventStatements said)
    {
        string? shown = SubjectJson.Text(run.Row.Place, part), stated = SubjectJson.Text(run.Current?.Place, part);
        string? shownKey = PlaceKey(part, shown), statedKey = PlaceKey(part, stated);

        if (stated is not null && (shown is null || statedKey == shownKey))
            return shown ?? stated;

        bool isLoose = run.IsAhead && (shown is null || !run.Voices.Any(by => by.Answer is null || KeyOf(by) == shownKey));

        if (stated is not null)
            return isLoose || IsNews(said, KeyOf(run.Previous), statedKey!, said.Current.HasUpdate(SubjectPostUpdateType.Place)) ? stated : shown;
        if (!isLoose)
            return shown;

        return run.Voices.Select(by => SubjectJson.Text(by.Place, part)).FirstOrDefault(known => known is not null);

        string? KeyOf(EventStatement? by)
        {
            return PlaceKey(part, SubjectJson.Text(by?.Place, part));
        }
    }

    /// <summary>Returns what a place's part compares by: a venue as written, the rest across languages.</summary>
    private static string? PlaceKey(string part, string? value)
    {
        return value is null ? null : part == "venue" || SubjectNames.PlaceKey(value) is not { Length: > 0 } key ? value.ToLowerInvariant() : key;
    }

    /// <summary>Whether the post tells a new value for a run, against the one others still state.</summary>
    /// <param name="said">What the event's live posts state.</param>
    /// <param name="before">The value the post told for the run before, if any.</param>
    /// <param name="stated">The value it tells now.</param>
    /// <param name="isOverruling">Whether the post changes a run it did not state before.</param>
    private static bool IsNews(
        EventStatements said,
        string? before,
        string stated,
        bool isOverruling)
    {
        return !said.IsRepeat && (before is null ? isOverruling : before != stated);
    }

    /// <summary>Represents one run beside the statements about it.</summary>
    /// <param name="Row">The run.</param>
    /// <param name="Current">The resolving post's statement, when it tells the run's place and status.</param>
    /// <param name="Previous">The post's earlier statement, when it was about the run.</param>
    /// <param name="Voices">Every live statement about the run.</param>
    /// <param name="IsAhead">Whether the run ends today or later, or did before its dates were settled.</param>
    private sealed record StatedRun(
        OccurrenceEntity Row,
        EventStatement? Current,
        EventStatement? Previous,
        List<EventStatement> Voices,
        bool IsAhead);
}
