using System.Globalization;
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
        Settle(subject, rows, new(new(leftBy ?? Guid.Empty, null, "unsure", null), null, IsBound: false, IsRepeat: false, null, others), [], leftBy);
        Recompute(subject, rows);
    }

    /// <summary>Takes a post that tells about no event any more out of its events and settles each.</summary>
    /// <returns>The events it left.</returns>
    internal async Task<IReadOnlyList<Guid>> LeaveAsync(SubjectPost post, CancellationToken ct)
    {
        var left = await PostgresSubjectRepository.UnbindAsync(connection, transaction, post.PostId, EventUseCase, ct);
        foreach (var subjectId in left)
            await LeaveAsync(post, subjectId, ct);

        return left;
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
            isSameText && saved.UpdatedAt <= binding!.UpdatedAt, binding?.AwaySince,
            await PostgresSubjectRepository.ReadStatementsAsync(connection, transaction, subjectId, post.PostId, ct));
    }

    /// <summary>Finds the run a span is about: the one on its days, else the one an update moved off them.</summary>
    private OccurrenceEntity? Find(IReadOnlyCollection<OccurrenceEntity> rows, EventSpan span, EventStatement by, EventStatements said)
    {
        // A date that only shares its edition's year with a run that passed is not that run's.
        if (Match(rows, span, by.EditionYear) is { } match && (by.Role is not ("announcement" or "update") || CanChange(match, by)))
            return match;

        // A post that only now states these days is not repeating what an update overtook.
        bool isNew = by.PostId == said.Current.PostId && said.Previous is { } previous && !previous.Spans.Any(stated => HasOverlap(stated, span));

        return isNew ? null : Changes.Live(rows).FirstOrDefault(row => WasOn(row, span)
            && said.All.Any(other => other.IsMoving && other.Spans.Any(stated => IsSame(row, stated))));
    }

    /// <summary>Returns the runs still ahead that this post stated and that no live post states any more.</summary>
    private List<OccurrenceEntity> Outdated(List<OccurrenceEntity> rows, EventStatements said)
    {
        if (!said.IsBound)
            return [];

        var kept = said.Current.Spans.Select(span => Find(rows, span, said.Current, said)).ToList();

        return [.. Changes.Live(rows).Where(row => IsAhead(row) && !row.IsPredicted && !kept.Contains(row)
            && !said.Others.Any(by => IsUpholding(by, row, _ => true))
            && (said.Previous is not { } previous || row.Id == previous.OccurrenceId || previous.Spans.Any(span => IsStating(span, row))))];
    }

    /// <summary>Moves runs to the dates an update states; returns those it moved or added.</summary>
    private List<OccurrenceEntity> MoveRuns(SubjectEntity subject, List<OccurrenceEntity> rows, EventStatements said, Guid postId)
    {
        var moved = new List<OccurrenceEntity>();
        var named = said.Current.Spans.Select(span => (Span: span, Run: Find(rows, span, said.Current, said))).ToList();
        // A postponement with no run ahead of it is about the run that just passed.
        bool isLate = said.Current.Status == OccurrenceStatus.Postponed && said is not { IsRepeat: true, AwaySince: null }
            && !Changes.Live(rows).Any(row => !row.IsPredicted && IsAhead(row) && IsOfEdition(row, said.Current.EditionYear));
        foreach (var (span, known) in named)
        {
            if (known is not null && !CanChange(known, said.Current))
                continue;

            // A run the update also names by its own date moves only later: "from the 20th to the 27th".
            var open = Changes.Live(rows).Where(row => !row.IsPredicted && !moved.Contains(row) && IsOfEdition(row, said.Current.EditionYear)
                && (IsAhead(row) && IsAhead(span.Last) || isLate && moved.Count == 0)
                && row.Status is not (OccurrenceStatus.Held or OccurrenceStatus.Cancelled) && IsWithinUpdateWindow(row, span.Starts)
                && named.All(other => other.Run != row || other.Span.Starts < span.Starts)).ToList();
            var run = known ?? open.FirstOrDefault(row => row.Id == said.Current.OccurrenceId) ?? Closest(open, span);

            if (run is not null && CanRestate(run, span, rows, said))
                MoveDates(run, span, postId);
            else if (known is null && span.IsStated)
                rows.Add(run = NewOccurrence(subject, span, said.Current));
            else
                continue;

            moved.Add(run);
        }

        return moved;
    }

    /// <summary>Whether the post's dates replace a run's: as its news, or when no live post states the run's.</summary>
    private bool CanRestate(OccurrenceEntity row, EventSpan span, IReadOnlyCollection<OccurrenceEntity> rows, EventStatements said)
    {
        bool isLost = HasLost(row, "dates", said, said.Current.Role == "update", was => SpanOf(was) == span,
            by => by.Role == "update" && by.Spans.Any(stated => IsSame(row, stated)));

        if (IsSame(row, span))
            return false;
        // A post that tells nothing new gives a run back only what it lost.
        if (said.IsRepeat)
            return isLost;
        if (row.Certainty == "stated" && !span.IsStated && said.All.Any(by => by.Spans.Any(stated => stated.IsStated && IsOverlapping(row, stated))))
            return false;
        if (isLost || !said.All.Any(by => by.Spans.Any(stated => IsSame(row, stated))))
            return true;

        bool isOverlapping = IsOverlapping(row, span);
        if (row.Certainty == "stated" && !span.IsStated || isOverlapping && Rank(span.Precision) < Rank(row.Precision))
            return false;
        // A finer date refines a year or a month; a time of day must not cut a run of days short.
        if (row.Certainty != "stated" && span.IsStated || isOverlapping && Rank(span.Precision) > Rank(row.Precision)
            && (Rank(row.Precision) < DayRank || row.Starts == span.Starts && SubjectEntityRules.Last(row) == span.Last))
            return true;

        return said.Previous is { } previous && RunsOf(previous, rows, said).Contains(row.Id) ? !previous.Spans.Contains(span)
            : said.Current.Role == "update" && (!said.IsBound || said.Previous is not null || !EarlierDates(row).Contains(span));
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
        // Known before the dates move: a run that goes back to a date that passed gets its place and status back too.
        var ahead = Changes.Live(rows).Where(IsAhead).ToList();
        foreach (var row in ahead.Where(row => !row.IsPredicted))
            if (!TrySettleDates(row, rows, said, told, postId))
                Changes.Remove(row);
        // A date that another post moved a run off gets its run back once that post is gone.
        foreach (var by in said.Others.Where(by => by.Role is "announcement" or "update"))
        {
            // An update that moves no date makes a run only when none of its dates has one, as when it is resolved itself.
            bool hasNone = by.Spans.All(span => Find(rows, span, by, said) is null);
            foreach (var span in by.Spans.Where(span => IsAhead(span.Last) && Find(rows, span, by, said) is null
                && (by.Role == "announcement" || span.IsStated && (by.IsMoving || hasNone && span == by.Spans[0]))))
                rows.Add(NewOccurrence(subject, span, by));
        }

        // An announcement tells about the runs on its dates; the one it is bound to may have moved off them.
        var voices = said.All.Select(by => (By: by,
            Runs: RunsOf(by is { Role: "announcement", Spans.Count: > 0 } ? by with { OccurrenceId = null } : by, rows, said))).ToList();
        // A correction may have moved another run onto the announced dates; the post then tells about that one alone.
        if (said.Current is { Role: "announcement", Spans.Count: > 0 })
            told.RemoveAll(row => !voices[0].Runs.Contains(row.Id));
        var earlier = said.Previous is { } previous ? RunsOf(previous, rows, said) : [];
        foreach (var row in Changes.Live(rows))
        {
            var run = new StatedRun(row, told.Contains(row) ? said.Current : null, earlier.Contains(row.Id) ? said.Previous : null,
                [.. voices.Where(voice => voice.Runs.Contains(row.Id)).Select(voice => voice.By)], IsAhead(row) || ahead.Contains(row));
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
        var others = Changes.Live(rows).Where(other => other.Id != row.Id).ToList();
        // Dates that another run is on are taken: two runs never share them.
        bool IsFree(EventSpan span) => !others.Any(other => !other.IsPredicted && IsSame(other, span));

        // An estimate gives way to a date that an announcement or a move states for the same run.
        var surer = row.Certainty == "stated" ? null : said.All.Where(by => by.Role == "announcement" || by.IsMoving)
            .SelectMany(by => by.Spans.Where(span => span.IsStated && HasOverlap(row, span) && IsFree(span) && Find(others, span, by, said) is null))
            .FirstOrDefault();

        if (surer is null && said.All.Any(by => by.Spans.Any(span => IsSame(row, span) && IsFree(span))))
            return true;

        var telling = said.All.Where(by => by.Role is "announcement" or "update" or "report").ToList();
        // Else the days of a post whose own run this must be, because no other run is on them.
        var stated = surer ?? telling.SelectMany(by => by.Spans).FirstOrDefault(span => IsStating(span, row) && IsFree(span))
            ?? telling.Where(by => by.Role != "report").Select(by => by.Spans
                    .Where(span => Find(others, span, by, said) is null && (IsAhead(span.Last) || WasOn(row, span)))
                    .MinBy(span => (!span.IsStated, Math.Abs(span.Starts.DayNumber - row.Starts.DayNumber))))
                .OfType<EventSpan>().OrderBy(span => !span.IsStated).FirstOrDefault();

        if (stated is null)
            return said.All.Any(by => IsUpholding(by, row, IsFree));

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
            bool isOverruling = IsOverrulingStatus(said.Current);
            string? before = run.Previous?.Status is { } earlier ? SubjectJson.Wire(earlier) : null, wire = SubjectJson.Wire(status);
            if (isLoose || IsNews(said, before, wire, isOverruling, Earlier(run.Row, "status").Any(was => (string?)was == wire))
                || HasLost(run.Row, "status", said, isOverruling, was => (string?)was == wire, by => by.Status == shown && IsOverrulingStatus(by)))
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

    /// <summary>Whether a post's status changes a run it did not state before; an announced "scheduled" does not.</summary>
    private static bool IsOverrulingStatus(EventStatement by) =>
        by.Role != "announcement" || by.Status is OccurrenceStatus.Cancelled or OccurrenceStatus.Postponed;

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
                    Earlier(run.Row, "place").Any(was => PlaceKey(part, SubjectJson.Text(was, part)) == statedKey))
                || HasLost(run.Row, "place", said, said.Current.HasUpdate(SubjectPostUpdateType.Place),
                    was => PlaceKey(part, SubjectJson.Text(was, part)) == statedKey,
                    by => KeyOf(by) == shownKey && by.HasUpdate(SubjectPostUpdateType.Place)) ? stated : shown;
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

    /// <summary>Whether a run lost what a post states only because that post was merged into another for a while.</summary>
    /// <param name="row">The run.</param>
    /// <param name="field">The field, as the run's history names it.</param>
    /// <param name="said">What the event's live posts state.</param>
    /// <param name="isOverruling">Whether the post's value holds against others for a run made while it was away.</param>
    /// <param name="isStated">Whether an earlier value of the field is the one the post states.</param>
    /// <param name="isNewer">Whether another post told the value the run has now as its own news.</param>
    private static bool HasLost(OccurrenceEntity row, string field, EventStatements said, bool isOverruling, Func<JsonNode?, bool> isStated,
        Func<EventStatement, bool> isNewer)
    {
        if (said.AwaySince is not { } since)
            return false;

        var changes = row.History.Where(entry => SubjectJson.Text(entry, "field") == field
            && DateTimeOffset.Parse(SubjectJson.Text(entry, "at")!, CultureInfo.InvariantCulture) >= since).ToList();
        if (changes.Count == 0)
            return isOverruling && row.CreatedAt >= since && !said.Others.Any(isNewer);

        return isStated(changes[0]!["from"])
            && !said.Others.Any(by => by.PostId.ToString("D") == SubjectJson.Text(changes[^1], "postId") && isNewer(by));
    }

    /// <summary>Returns the ids of the runs a statement is about, by its post's binding and by its dates.</summary>
    private HashSet<Guid> RunsOf(EventStatement by, IReadOnlyCollection<OccurrenceEntity> rows, EventStatements said) =>
        [.. by.Spans.Select(span => Find(rows, span, by, said)?.Id).Append(by.OccurrenceId).OfType<Guid>()];

    /// <summary>Whether a statement keeps a run: it states its days, or changed the run it is bound to.</summary>
    private static bool IsUpholding(EventStatement by, OccurrenceEntity row, Func<EventSpan, bool> isFree) =>
        by.Spans.Any(span => IsStating(span, row) && isFree(span))
        || by.OccurrenceId == row.Id && (by.Answer is null || by.Role is "update" or "report" && by.Status is not null);

    /// <summary>Whether a span states the days of an occurrence, no coarser and no less sure.</summary>
    private static bool IsStating(EventSpan span, OccurrenceEntity row) => IsOverlapping(row, span) && (span.IsStated || row.Certainty != "stated")
        && Math.Min(Rank(span.Precision), DayRank) >= Math.Min(Rank(row.Precision), DayRank);

    private static bool IsSame(OccurrenceEntity row, EventSpan span) =>
        row.Starts == span.Starts && row.Ends == span.Ends && row.Precision == span.Precision && row.Certainty == span.Certainty;

    private static bool IsOverlapping(OccurrenceEntity row, EventSpan span) =>
        SubjectDates.HasOverlap(row.Starts, SubjectEntityRules.Last(row), span.Starts, span.Last, 0);

    private static bool HasOverlap(EventSpan left, EventSpan right) => SubjectDates.HasOverlap(left.Starts, left.Last, right.Starts, right.Last, 0);

    /// <summary>Whether a post may change a run: one still ahead, or one that passed whose dates it states.</summary>
    private bool CanChange(OccurrenceEntity row, EventStatement by) => row.IsPredicted || IsAhead(row) || by.Spans.Any(span => IsOverlapping(row, span)
        || (row.Certainty != "stated" || !span.IsStated) && HasOverlap(row, span));

    /// <summary>Whether a run ends today or later; one before that is history.</summary>
    private bool IsAhead(OccurrenceEntity row) => IsAhead(SubjectEntityRules.Last(row));

    private bool IsAhead(DateOnly last) => last >= DateOnly.FromDateTime(now.UtcDateTime);

    /// <summary>Whether a run was moved off the days of a span; an estimate counts within the window.</summary>
    private bool WasOn(OccurrenceEntity row, EventSpan span) => EarlierDates(row).Any(was => SubjectDates.HasOverlap(was.Starts, was.Last,
        span.Starts, span.Last, was.IsStated && span.IsStated ? 0 : options.EventDateWindowDays));

    /// <summary>Returns the dates a run had before each move.</summary>
    private static IEnumerable<EventSpan> EarlierDates(OccurrenceEntity row) => Earlier(row, "dates").Select(SpanOf).OfType<EventSpan>();

    /// <summary>Reads the dates a history entry holds, or null when it holds none.</summary>
    private static EventSpan? SpanOf(JsonNode? was) => SubjectDates.Parse(SubjectJson.Text(was, "starts"), "day") is not { } starts ? null
        : new(starts, SubjectDates.Parse(SubjectJson.Text(was, "ends"), "day"), SubjectJson.Text(was, "precision")!, SubjectJson.Text(was, "certainty")!);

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
    /// <param name="IsAhead">Whether the run ends today or later, or did before its dates were settled.</param>
    private sealed record StatedRun(OccurrenceEntity Row, EventStatement? Current, EventStatement? Previous, List<EventStatement> Voices,
        bool IsAhead);
}
