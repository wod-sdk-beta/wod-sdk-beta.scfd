using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Weighs what an event's live posts state now, so its runs show that and nothing else.</summary>
internal sealed partial class SubjectResolver
{
    private static readonly string[] PlaceParts = ["venue", "city", "country"];

    /// <summary>Brings an event's runs to what its live posts state, without the post that left it.</summary>
    /// <param name="subject">The event.</param>
    /// <param name="rows">Its occurrences.</param>
    /// <param name="leftBy">The post that left the event; none for a check of the stored state.</param>
    /// <param name="ct">The token that cancels the reads.</param>
    internal async Task SettleAsync(SubjectEntity subject, List<OccurrenceEntity> rows, Guid? leftBy, CancellationToken ct)
    {
        var others = await PostgresSubjectRepository.ReadStatementsAsync(connection, transaction, subject.Id, leftBy, ct);
        Settle(subject, rows, new(new(leftBy ?? Guid.Empty, null, "unsure", null), null, IsBound: false, IsRepeat: false, others), [], leftBy);
        Recompute(subject, rows);
    }

    /// <summary>Settles the event a post left, in the feed as that post's change.</summary>
    private async Task LeaveAsync(SubjectPost post, Guid subjectId, CancellationToken ct)
    {
        if (await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, subjectId, ct) is not
            { SubjectType: SubjectConstants.EventType, MergedInto: null } subject)
            return;

        var rows = await PostgresSubjectRepository.ReadOccurrencesAsync(connection, transaction, subjectId, ct);
        var before = SubjectEventLog.Take(subject, rows);
        await SettleAsync(subject, rows, post.PostId, ct);
        var events = SubjectEventLog.Diff(before, subject, rows, post.PostId, now, Changes);
        if (events.Count == 0)
            return;

        await PostgresSubjectRepository.SaveOccurrencesAsync(connection, transaction, rows, Changes, now, ct);
        await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, subject, now, ct);
        await SubjectEventLog.AppendAsync(connection, transaction, events, ct);
    }

    /// <summary>Reads what the post states now and before, and what the event's other live posts state.</summary>
    private async Task<EventStatements> ReadStatementsAsync(SubjectPost post, ExtractEventAnswer answer, SubjectAnswer saved, Guid subjectId,
        SubjectBinding? binding, CancellationToken ct)
    {
        EventStatement? previous = null;
        bool isSameText = binding is not null && binding.ContentHash.AsSpan().SequenceEqual(post.ContentHash);
        if (binding is not null && !isSameText
            && (await PostgresSubjectRepository.ReadAnswersAsync(connection, transaction, post.PostId, binding.ContentHash, ct))
                .FirstOrDefault(row => row.UseCase == EventUseCase) is { } earlier)
            previous = new(post.PostId, binding.OccurrenceId, earlier.Role, PostExtractionDefinitions.Parse<ExtractEventAnswer>(earlier.Json));

        return new(new(post.PostId, binding?.OccurrenceId, saved.Role, answer), previous, binding is not null,
            isSameText && saved.UpdatedAt <= binding!.UpdatedAt,
            await PostgresSubjectRepository.ReadStatementsAsync(connection, transaction, subjectId, post.PostId, ct));
    }

    /// <summary>Finds the run a span is about: the one on its days, else the one an update moved off them.</summary>
    private OccurrenceEntity? Find(IReadOnlyCollection<OccurrenceEntity> rows, EventSpan span, EventStatement by, EventStatements said)
    {
        if (Match(rows, span, by.EditionYear) is { } match)
            return match;

        // A post that only now states these days is not repeating what an update overtook.
        bool isNew = by.PostId == said.Current.PostId && said.Previous is { } previous && !previous.Spans.Any(stated => HasOverlap(stated, span));

        return isNew ? null : Changes.Live(rows).FirstOrDefault(row => EarlierDates(row).Any(was => HasOverlap(was, span))
            && said.All.Any(other => other.Role == "update" && other.Spans.Any(stated => IsSame(row, stated))));
    }

    /// <summary>Returns the runs still ahead that this post stated and that no live post states any more.</summary>
    private List<OccurrenceEntity> Outdated(List<OccurrenceEntity> rows, EventStatements said)
    {
        if (!said.IsBound)
            return [];

        var kept = said.Current.Spans.Select(span => Find(rows, span, said.Current, said)).ToList();

        return [.. Changes.Live(rows).Where(row => IsAhead(row) && !row.IsPredicted && !kept.Contains(row)
            && !said.Others.Any(by => IsUpholding(by, row))
            && (said.Previous is not { } previous || row.Id == previous.OccurrenceId || previous.Spans.Any(span => IsStating(span, row))))];
    }

    /// <summary>Moves runs to the dates an update states; returns those it moved or added.</summary>
    private List<OccurrenceEntity> MoveRuns(SubjectEntity subject, List<OccurrenceEntity> rows, EventStatements said, Guid postId)
    {
        var moved = new List<OccurrenceEntity>();
        var named = said.Current.Spans.Select(span => (Span: span, Run: Find(rows, span, said.Current, said))).ToList();
        foreach (var (span, known) in named)
        {
            // A run the update also names by its own date moves only later: "from the 20th to the 27th".
            var open = Changes.Live(rows).Where(row => !row.IsPredicted && !moved.Contains(row) && IsOfEdition(row, said.Current.EditionYear)
                && row.Status is not (OccurrenceStatus.Held or OccurrenceStatus.Cancelled) && IsWithinUpdateWindow(row, span.Starts)
                && named.All(other => other.Run != row || other.Span.Starts < span.Starts)).ToList();
            var run = known ?? open.FirstOrDefault(row => row.Id == said.Current.OccurrenceId) ?? Closest(open, span);

            if (run is null && span.IsStated)
                rows.Add(run = NewOccurrence(subject, span, said.Current));
            else if (run is not null && CanRestate(run, span, rows, said))
                MoveDates(run, span, postId);
            else
                continue;

            moved.Add(run);
        }

        return moved;
    }

    /// <summary>Whether the post's dates replace a run's: as its news, or when no live post states the run's.</summary>
    private bool CanRestate(OccurrenceEntity row, EventSpan span, IReadOnlyCollection<OccurrenceEntity> rows, EventStatements said)
    {
        if (IsSame(row, span))
            return false;
        if (!said.All.Any(by => by.Spans.Any(stated => IsSame(row, stated))))
            return true;

        bool isOverlapping = IsOverlapping(row, span);
        if (row.Certainty == "stated" && !span.IsStated || isOverlapping && Rank(span.Precision) < Rank(row.Precision))
            return false;
        // A finer date refines a year or a month; a time of day must not cut a run of days short.
        if (row.Certainty != "stated" && span.IsStated || isOverlapping && Rank(span.Precision) > Rank(row.Precision)
            && (Rank(row.Precision) < DayRank || row.Starts == span.Starts && SubjectEntityRules.Last(row) == span.Last))
            return true;

        return said.Previous is { } previous && RunsOf(previous, rows, said).Contains(row.Id) ? !previous.Spans.Contains(span)
            : said is { IsRepeat: false, Current.Role: "update" } && (!said.IsBound || said.Previous is not null || !EarlierDates(row).Contains(span));
    }

    /// <summary>Brings the runs to what live posts state now: none ahead is missing, none is unsupported.</summary>
    /// <param name="subject">The event.</param>
    /// <param name="rows">Its occurrences.</param>
    /// <param name="said">What its live posts state.</param>
    /// <param name="about">The runs whose place and status the resolving post states.</param>
    /// <param name="postId">The resolving post, if any.</param>
    private void Settle(SubjectEntity subject, List<OccurrenceEntity> rows, EventStatements said, IReadOnlyCollection<OccurrenceEntity> about, Guid? postId)
    {
        var told = about.ToList();
        foreach (var row in Changes.Live(rows).Where(row => IsAhead(row) && !row.IsPredicted).ToList())
            if (!TrySettleDates(row, rows, said, told, postId))
                Changes.Remove(row);
        // A date that an update moved a run off gets its run back once that update is gone.
        foreach (var by in said.Others.Where(by => by.Role == "announcement"))
            foreach (var span in by.Spans.Where(span => IsAhead(span.Last) && Find(rows, span, by, said) is null))
                rows.Add(NewOccurrence(subject, span, by));

        // An announcement tells about the runs on its dates; the one it is bound to may have moved off them.
        var voices = said.All.Select(by => (By: by,
            Runs: RunsOf(by is { Role: "announcement", Spans.Count: > 0 } ? by with { OccurrenceId = null } : by, rows, said))).ToList();
        var earlier = said.Previous is { } previous ? RunsOf(previous, rows, said) : [];
        foreach (var row in Changes.Live(rows))
        {
            var run = new StatedRun(row, told.Contains(row) ? said.Current : null, earlier.Contains(row.Id) ? said.Previous : null,
                [.. voices.Where(voice => voice.Runs.Contains(row.Id)).Select(voice => voice.By)], IsAhead(row));
            SettleStatus(run, said, postId);
            // A prediction repeats the place of the last run; no post states it.
            if (!row.IsPredicted)
                SettlePlace(subject, run, said, postId);
        }
    }

    /// <summary>Keeps a run on dates a live post states, moving it if needed; false when none does.</summary>
    /// <remarks>A run moved to a date of the resolving post joins the runs that post tells about.</remarks>
    private bool TrySettleDates(OccurrenceEntity row, List<OccurrenceEntity> rows, EventStatements said, List<OccurrenceEntity> told, Guid? postId)
    {
        if (said.All.Any(by => by.Spans.Any(span => IsSame(row, span))))
            return true;

        var telling = said.All.Where(by => by.Role is "announcement" or "update" or "report").ToList();
        var others = rows.Where(other => other.Id != row.Id).ToList();
        // Else the days of a post whose own run this must be, because no other run is on them.
        var stated = telling.SelectMany(by => by.Spans).FirstOrDefault(span => IsStating(span, row))
            ?? telling.Where(by => by.Role != "report").Select(by => by.Spans.Where(span => Find(others, span, by, said) is null)
                .MinBy(span => Math.Abs(span.Starts.DayNumber - row.Starts.DayNumber))).FirstOrDefault(span => span is not null);

        if (stated is null)
            return said.All.Any(by => IsUpholding(by, row));

        MoveDates(row, stated, postId);
        if (said.Current.Spans.Contains(stated))
            told.Add(row);

        return true;
    }

    private void SettleStatus(StatedRun run, EventStatements said, Guid? postId)
    {
        var (shown, stated) = (run.Row.Status, run.Current?.Status);

        if (stated == shown)
            return;

        bool isLoose = run.IsAhead && !run.Voices.Any(by => by.Answer is null || by.Status == shown);
        if (stated is { } status)
        {
            // An announcement calls a run it did not state before cancelled or postponed; "scheduled" is no news there.
            bool isOverruling = said.Current.Role != "announcement" || status is OccurrenceStatus.Cancelled or OccurrenceStatus.Postponed;
            string? before = run.Previous?.Status is { } earlier ? SubjectJson.Wire(earlier) : null, wire = SubjectJson.Wire(status);
            if (isLoose || IsNews(said, before, wire, isOverruling, Earlier(run.Row, "status").Any(was => (string?)was == wire)))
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

    private void SettlePlace(SubjectEntity subject, StatedRun run, EventStatements said, Guid? postId)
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
        SubjectEntityRules.Record(run.Row, Changes, "place", run.Row.Place, place, postId, now);
        run.Row.Place = PlaceParts.All(part => place[part] is null) ? null : place;
    }

    /// <summary>Returns the part of a run's place its live posts state now.</summary>
    private static string? PlacePart(string part, StatedRun run, EventStatements said)
    {
        string? shown = SubjectJson.Text(run.Row.Place, part), stated = SubjectJson.Text(run.Current?.Place, part);
        string? shownKey = PlaceKey(part, shown), statedKey = PlaceKey(part, stated);

        if (stated is not null && (shown is null || statedKey == shownKey))
            return shown ?? stated;

        bool isLoose = run.IsAhead && (shown is null || !run.Voices.Any(by => by.Answer is null || KeyOf(by) == shownKey));

        if (stated is not null)
            return isLoose || IsNews(said, KeyOf(run.Previous), statedKey!, said.Current.HasUpdate(SubjectPostUpdateType.Place),
                Earlier(run.Row, "place").Any(was => PlaceKey(part, SubjectJson.Text(was, part)) == statedKey)) ? stated : shown;
        if (!isLoose)
            return shown;

        return run.Voices.Select(by => SubjectJson.Text(by.Place, part)).FirstOrDefault(known => known is not null);

        string? KeyOf(EventStatement? by) => PlaceKey(part, SubjectJson.Text(by?.Place, part));
    }

    /// <summary>Whether the post tells a new value for a run, against the one others still state.</summary>
    /// <param name="said">What the event's live posts state.</param>
    /// <param name="before">The value the post's earlier text stated for the run, if any.</param>
    /// <param name="value">The value it states now.</param>
    /// <param name="isOverruling">Whether such a post changes a run it did not state before.</param>
    /// <param name="wasHeld">Whether the run already had the value and lost it.</param>
    private static bool IsNews(EventStatements said, string? before, string value, bool isOverruling, bool wasHeld) =>
        before is not null ? before != value : isOverruling && !said.IsRepeat && (!said.IsBound || said.Previous is not null || !wasHeld);

    /// <summary>Returns the ids of the runs a statement is about, by its post's binding and by its dates.</summary>
    private HashSet<Guid> RunsOf(EventStatement by, IReadOnlyCollection<OccurrenceEntity> rows, EventStatements said) =>
        [.. by.Spans.Select(span => Find(rows, span, by, said)?.Id).Append(by.OccurrenceId).OfType<Guid>()];

    /// <summary>Whether a statement keeps a run: it states its days, or changed the run it is bound to.</summary>
    private static bool IsUpholding(EventStatement by, OccurrenceEntity row) => by.Spans.Any(span => IsStating(span, row))
        || by.OccurrenceId == row.Id && (by.Answer is null || by.Role is "update" or "report" && by.Status is not null);

    /// <summary>Whether a span states the days of an occurrence, no coarser and no less sure.</summary>
    private static bool IsStating(EventSpan span, OccurrenceEntity row) => IsOverlapping(row, span) && (span.IsStated || row.Certainty != "stated")
        && Math.Min(Rank(span.Precision), DayRank) >= Math.Min(Rank(row.Precision), DayRank);

    private static bool IsSame(OccurrenceEntity row, EventSpan span) =>
        row.Starts == span.Starts && row.Ends == span.Ends && row.Precision == span.Precision && row.Certainty == span.Certainty;

    private static bool IsOverlapping(OccurrenceEntity row, EventSpan span) =>
        SubjectDates.HasOverlap(row.Starts, SubjectEntityRules.Last(row), span.Starts, span.Last, 0);

    private static bool HasOverlap(EventSpan left, EventSpan right) => SubjectDates.HasOverlap(left.Starts, left.Last, right.Starts, right.Last, 0);

    /// <summary>Whether a run ends today or later; one before that is history.</summary>
    private bool IsAhead(OccurrenceEntity row) => IsAhead(SubjectEntityRules.Last(row));

    private bool IsAhead(DateOnly last) => last >= DateOnly.FromDateTime(now.UtcDateTime);

    /// <summary>Returns the dates a run had before each move.</summary>
    private static IEnumerable<EventSpan> EarlierDates(OccurrenceEntity row) => Earlier(row, "dates")
        .Where(was => SubjectDates.Parse(SubjectJson.Text(was, "starts"), "day") is not null)
        .Select(was => new EventSpan(SubjectDates.Parse(SubjectJson.Text(was, "starts"), "day")!.Value,
            SubjectDates.Parse(SubjectJson.Text(was, "ends"), "day"), SubjectJson.Text(was, "precision")!, SubjectJson.Text(was, "certainty")!));

    /// <summary>Returns the values a run's field had before each change.</summary>
    private static IEnumerable<JsonNode?> Earlier(OccurrenceEntity row, string field) =>
        row.History.Where(entry => SubjectJson.Text(entry, "field") == field).Select(entry => entry!["from"]);

    /// <summary>Returns what a place's part compares by: a venue as written, the rest across languages.</summary>
    private static string? PlaceKey(string part, string? value) =>
        value is null ? null : part == "venue" || SubjectNames.PlaceKey(value) is not { Length: > 0 } key ? value.ToLowerInvariant() : key;

    /// <summary>Represents one run beside the statements about it.</summary>
    /// <param name="Row">The run.</param>
    /// <param name="Current">The resolving post's statement, when it tells the run's place and status.</param>
    /// <param name="Previous">The post's earlier statement, when it was about the run.</param>
    /// <param name="Voices">Every live statement about the run.</param>
    /// <param name="IsAhead">Whether the run ends today or later.</param>
    private sealed record StatedRun(OccurrenceEntity Row, EventStatement? Current, EventStatement? Previous, List<EventStatement> Voices,
        bool IsAhead);
}
