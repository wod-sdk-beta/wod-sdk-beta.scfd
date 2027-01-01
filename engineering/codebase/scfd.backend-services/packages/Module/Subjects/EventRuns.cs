using System.Globalization;
using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Finds, adds and changes the runs of an event as of one day, and tracks what changed for the save.</summary>
/// <param name="options">The windows an estimated date and an update may miss by, and the cadence settings.</param>
/// <param name="now">When the changes are made.</param>
/// <param name="today">The day a run counts as ahead or passed on.</param>
/// <param name="changes">The runs added, changed and removed so far.</param>
/// <remarks>Described in <c>engineering/development/subjects.md</c>.</remarks>
internal sealed class EventRuns(
    SubjectOptions options,
    DateTimeOffset now,
    DateOnly today,
    OccurrenceChanges changes)
{
    /// <summary>Gets the runs added, changed and removed.</summary>
    internal OccurrenceChanges Changes { get; } = changes;

    /// <summary>Returns the same rules as of another day, with changes of their own.</summary>
    internal EventRuns On(DateOnly day, OccurrenceChanges ownChanges)
    {
        return new(options, now, day, ownChanges);
    }

    /// <summary>Matches an overlapping occurrence first; disjoint stated spans stay separate occurrences.</summary>
    internal OccurrenceEntity? Match(
        IEnumerable<OccurrenceEntity> rows,
        EventSpan span,
        int? editionYear)
    {
        var live = Changes.Live(rows).ToList();
        var exact = Closest(live.Where(row => SubjectDates.HasOverlap(row.Starts, SubjectEntityRules.Last(row), span.Starts, span.Last, 0)), span);

        if (exact is not null)
            return exact;

        var uncertain = live.Where(row => row.Certainty != "stated" || span.Certainty != "stated").ToList();
        return Closest(uncertain.Where(row => HasOverlap(row, span)), span) ?? ByYear(uncertain, editionYear);
    }

    /// <summary>Finds the run a span is about: the one on its days, else the one an update moved off them.</summary>
    internal OccurrenceEntity? Find(
        IReadOnlyCollection<OccurrenceEntity> rows,
        EventSpan span,
        EventStatement by,
        EventStatements said)
    {
        // A date that only shares its edition's year with a run that passed is not that run's, and for an update it is no
        // predicted run's either: an update names a prediction by its days.
        if (Match(rows.Where(row => !IsTaken(row, span, by)), span, by.EditionYear) is { } match
            && (by.Role is not ("announcement" or "update") || CanChange(match, by))
            && (by.Role != "update" || !match.IsPredicted || IsOn(match, span)))
            return match;

        // A post that only now states these days is not repeating what an update overtook.
        bool isNew = by.PostId == said.Current.PostId && by.Previous is { } previous && !previous.Spans.Any(stated => EventSpans.HasOverlap(stated, span));

        // Once both have passed, a run keeps the days it was moved off. Before, a post told after the run was over tells of another.
        return isNew ? null : Changes.Live(rows).FirstOrDefault(row => WasOn(row, span) && (!IsAhead(row) && !IsAhead(span.Last)
            || by.ToldOn <= SubjectEntityRules.Last(row) && said.All.Any(other => IsMover(other, row))));
    }

    /// <summary>Whether another date of the post holds a run that a guessed day apart from it never joins.</summary>
    private static bool IsTaken(
        OccurrenceEntity row,
        EventSpan span,
        EventStatement by)
    {
        return (row.Certainty != "stated" || !span.IsStated) && !EventSpans.IsOverlapping(row, span) && by.Spans.Any(other => EventSpans.IsSame(row, other));
    }

    /// <summary>Returns the run nearest a span, a real one first.</summary>
    internal static OccurrenceEntity? Closest(IEnumerable<OccurrenceEntity> rows, EventSpan span)
    {
        return rows.OrderBy(row => row.IsPredicted)
            .ThenBy(row => Math.Abs(row.Starts.DayNumber - span.Starts.DayNumber))
            .ThenBy(row => Math.Abs(SubjectEntityRules.Last(row).DayNumber - span.Last.DayNumber)).FirstOrDefault();
    }

    /// <summary>Returns the one run of a stated edition year; none when several or no runs are of it.</summary>
    internal OccurrenceEntity? ByYear(IEnumerable<OccurrenceEntity> rows, int? year)
    {
        if (year is null)
            return null;

        var edition = OfEdition(Changes.Live(rows), year);
        return edition.Count == 1 ? edition[0] : null;
    }

    /// <summary>Returns the runs of a stated edition year: those it names, else those that last into it.</summary>
    internal static List<OccurrenceEntity> OfEdition(IEnumerable<OccurrenceEntity> rows, int? year)
    {
        var edition = rows.Where(row => IsOfEdition(row, year)).ToList();
        var named = edition.Where(row => Year(row) == year).ToList();
        return named.Count > 0 ? named : edition;
    }

    /// <summary>Whether an occurrence is the edition of a stated year; no stated year rules none out.</summary>
    /// <remarks>A run that keeps its default label, its start year, is the edition of every year it touches.</remarks>
    internal static bool IsOfEdition(OccurrenceEntity row, int? year)
    {
        return year is null || Year(row) == year
            || Year(row) == row.Starts.Year && year > row.Starts.Year && year <= SubjectEntityRules.Last(row).Year;
    }

    private static int Year(OccurrenceEntity row)
    {
        return SubjectNames.Year(row.Label) ?? row.Starts.Year;
    }

    /// <summary>Returns the ids of the runs a statement is about, by its post's binding and by its dates.</summary>
    internal HashSet<Guid> RunsOf(
        EventStatement by,
        IReadOnlyCollection<OccurrenceEntity> rows,
        EventStatements said)
    {
        return [.. by.Spans.Select(span => Find(rows, span, by, said)?.Id).Append(by.OccurrenceId).OfType<Guid>()];
    }

    /// <summary>Whether a run ends today or later; one before that is history.</summary>
    internal bool IsAhead(OccurrenceEntity row)
    {
        return IsAhead(SubjectEntityRules.Last(row));
    }

    /// <summary>Whether a last day is today or later.</summary>
    internal bool IsAhead(DateOnly last)
    {
        return last >= today;
    }

    /// <summary>Whether a run is on the days of a span; an estimate counts within the window.</summary>
    internal bool IsOn(OccurrenceEntity row, EventSpan span)
    {
        return EventSpans.IsOverlapping(row, span)
            || (row.Certainty != "stated" || !span.IsStated) && HasOverlap(row, span);
    }

    /// <summary>Whether a run was moved off the days of a span; an estimate counts within the window.</summary>
    internal bool WasOn(OccurrenceEntity row, EventSpan span)
    {
        return EventSpans.EarlierDates(row).Any(was => SubjectDates.HasOverlap(was.Starts, was.Last,
            span.Starts, span.Last, was.IsStated && span.IsStated ? 0 : options.EventDateWindowDays));
    }

    /// <summary>Whether a run is on the days of a span or within the window around them.</summary>
    internal bool HasOverlap(OccurrenceEntity row, EventSpan span)
    {
        return SubjectDates.HasOverlap(row.Starts, SubjectEntityRules.Last(row), span.Starts, span.Last, options.EventDateWindowDays);
    }

    /// <summary>Whether a run is near enough to a date for an update to move it there.</summary>
    internal bool IsWithinUpdateWindow(OccurrenceEntity row, DateOnly date)
    {
        return Math.Abs(row.Starts.DayNumber - date.DayNumber) <= options.UpdateWindowDays;
    }

    /// <summary>Whether a post may change a run: one still ahead, or one that passed whose dates it states.</summary>
    internal bool CanChange(OccurrenceEntity row, EventStatement by)
    {
        return row.IsPredicted || IsAhead(row) || by.Spans.Any(span => IsOn(row, span));
    }

    /// <summary>Returns the days an update that names several is about when no run is on any: the first ones ahead.</summary>
    internal EventSpan Main(EventStatement by)
    {
        return by.Spans.FirstOrDefault(span => IsAhead(span.Last)) ?? by.Spans[0];
    }

    /// <summary>Whether a post is an update that states new dates, those of this run among them.</summary>
    internal static bool IsMover(EventStatement by, OccurrenceEntity row)
    {
        return by.IsMoving && by.Spans.Any(span => EventSpans.IsSame(row, span));
    }

    /// <summary>Whether a statement keeps a run: it states its days, or changed the run it is bound to.</summary>
    internal static bool IsUpholding(
        EventStatement by,
        OccurrenceEntity row,
        Func<EventSpan, bool> isFree)
    {
        return by.Spans.Any(span => EventSpans.IsStating(span, row) && isFree(span))
            || by.OccurrenceId == row.Id
                && (by.Answer is null || by.Role is "update" or "report" && by.Status is not null);
    }

    /// <summary>Whether an announcement's days are those of the run on other days: they share a day and end later.</summary>
    /// <remarks>Days a moving update states hold, and so does another run that lasts as long.</remarks>
    internal static bool IsLengthening(
        EventSpan span,
        EventSpan days,
        IEnumerable<OccurrenceEntity> others,
        EventStatements said)
    {
        return EventSpans.HasDays(span) && EventSpans.HasDays(days) && EventSpans.HasOverlap(span, days) && span.Last > days.Last
            && !said.All.Any(by => by.IsMoving && by.Spans.Contains(days))
            && !others.Any(other => !other.IsPredicted && EventSpans.IsOverlapping(other, span) && SubjectEntityRules.Last(other) >= span.Last);
    }

    /// <summary>Returns the days of the run these days belong to: those of the announcement that ends last.</summary>
    internal static EventSpan Lengthened(
        EventSpan days,
        IReadOnlyCollection<OccurrenceEntity> others,
        EventStatements said)
    {
        while (said.All.Where(by => by.Role == "announcement").SelectMany(by => by.Spans).Where(span => IsLengthening(span, days, others, said))
                   .MaxBy(span => span.Last) is { } longer)
            days = longer;

        return days;
    }

    /// <summary>Makes a run of the days a post states, with that post's label, status and place.</summary>
    internal OccurrenceEntity NewOccurrence(
        SubjectEntity subject,
        EventSpan span,
        EventStatement by)
    {
        var occurrence = new OccurrenceEntity
        {
            Id = Guid.CreateVersion7(now), SubjectId = subject.Id,
            Label = EventAnswerMapper.Label(by.Answer!.EditionLabel) ?? span.Starts.Year.ToString(CultureInfo.InvariantCulture),
            Starts = span.Starts, Ends = span.Ends, Precision = span.Precision, Certainty = span.Certainty,
            Status = by.Status ?? EventAnswerMapper.Status(by.Answer.Status), Place = by.Place,
        };
        Changes.Add(occurrence);

        return occurrence;
    }

    /// <summary>Turns a predicted occurrence real with the post's dates and place.</summary>
    internal void Confirm(
        OccurrenceEntity row,
        EventSpan? span,
        JsonObject? place,
        Guid postId)
    {
        Record(row, "predicted", SubjectEntityRules.Dates(row), span is null ? null : EventSpans.Dates(span), postId);
        row.IsPredicted = false;
        row.Place = place;
        if (span is not null)
            SetDates(row, span);
    }

    /// <summary>Moves a run to other days and records the ones it was on.</summary>
    internal void MoveDates(
        OccurrenceEntity row,
        EventSpan span,
        Guid? postId)
    {
        Record(row, "dates", SubjectEntityRules.Dates(row), EventSpans.Dates(span), postId);
        SetDates(row, span);
    }

    private void SetDates(OccurrenceEntity row, EventSpan span)
    {
        if (row.Label == row.Starts.Year.ToString(CultureInfo.InvariantCulture))
            row.Label = span.Starts.Year.ToString(CultureInfo.InvariantCulture);
        row.Starts = span.Starts;
        row.Ends = span.Ends;
        row.Precision = span.Precision;
        row.Certainty = span.Certainty;
        Changes.Change(row);
    }

    /// <summary>Records a change in a run's history with its post, then marks the run changed.</summary>
    internal void Record(
        OccurrenceEntity row,
        string field,
        JsonNode? from,
        JsonNode? to,
        Guid? postId)
    {
        SubjectEntityRules.Record(row, Changes, field, from, to, postId, now);
    }

    /// <summary>Infers the event's cadence and keeps one predicted occurrence, on or after today.</summary>
    internal void Recompute(SubjectEntity subject, List<OccurrenceEntity> rows)
    {
        var real = rows.Where(row => !Changes.IsRemoved(row) && !row.IsPredicted).ToList();
        var estimate = SubjectCadence.Infer(real.Where(row => row.Certainty == "stated").Select(row => row.Starts), options.Cadence);
        subject.Cadence = estimate.Cadence;
        subject.CadenceConfidence = estimate.Confidence;
        var predicted = rows.Where(row => !Changes.IsRemoved(row) && row.IsPredicted).ToList();
        var last = real.MaxBy(row => row.Starts);
        OccurrenceEntity? keep = null;
        if (last is not null && SubjectCadence.CanPredict(estimate, options.Cadence)
            && SubjectCadence.Predict(last.Starts, estimate.Cadence, today) is { } next)
        {
            DateOnly? ends = last.Ends is { } end ? next.AddDays(end.DayNumber - last.Starts.DayNumber) : null;
            keep = predicted.FirstOrDefault(row => row.Starts == next && row.Ends == ends);
            if (keep is null)
            {
                rows.Add(keep = new OccurrenceEntity
                {
                    Id = Guid.CreateVersion7(now), SubjectId = subject.Id, Label = next.Year.ToString(CultureInfo.InvariantCulture), Starts = next,
                    Ends = ends, Precision = last.Precision is "year" or "month" ? last.Precision : "day", Certainty = "estimated",
                    IsPredicted = true, Status = OccurrenceStatus.Scheduled, Place = last.Place?.DeepClone() as JsonObject,
                });
                Changes.Add(keep);
            }
        }
        foreach (var row in predicted.Where(row => keep is null || row.Id != keep.Id))
            Changes.Remove(row);
    }
}
