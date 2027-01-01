using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Applies what one post states, in its role, to the runs and facts of its event.</summary>
/// <param name="runs">The event's runs as of the day the post is told.</param>
/// <remarks>Described in <c>engineering/development/subjects.md</c>.</remarks>
internal sealed class EventRoles(EventRuns runs)
{
    /// <summary>Applies the post in its role; returns its run, its updates and every run it tells about.</summary>
    internal (OccurrenceEntity? Target, List<string> Updates, List<OccurrenceEntity> About) Apply(
        SubjectEntity subject,
        List<OccurrenceEntity> rows,
        EventStatements said)
    {
        var (postId, answer) = (said.Current.PostId, said.Current.Answer!);
        var facts = EventAnswerMapper.Facts(answer);
        var (spans, editionYear) = (said.Current.Spans, said.Current.EditionYear);
        var updates = new List<string>();
        var about = new List<OccurrenceEntity>();
        OccurrenceEntity? target = null;
        switch (said.Current.Role)
        {
            case "announcement":
                SubjectJson.FillMissing(subject.Facts, facts);
                var outdated = Outdated(rows, said);
                foreach (var span in spans)
                {
                    var match = runs.Find(rows, span, said.Current, said);
                    if (match is null && EventRuns.Closest(outdated, span) is { } corrected)
                    {
                        outdated.Remove(corrected);
                        runs.MoveDates(match = corrected, span, postId);
                        match.Label = EventAnswerMapper.Label(answer.EditionLabel) ?? match.Label;
                    }
                    else if ((match is null || match.IsPredicted) && !CanAdd(span, said))
                        continue;
                    else if (match is null)
                        rows.Add(match = runs.NewOccurrence(subject, span, said.Current));
                    else if (match.IsPredicted)
                        runs.Confirm(match, span, said.Current.Place, postId);
                    // The run takes the post's days, or those of another announcement that share a day with them and end later.
                    else if (runs.CanChange(match, said.Current) && CanRestate(match, span, rows, said)
                             && EventRuns.Lengthened(span, [.. runs.Changes.Live(rows).Where(other => other.Id != match.Id)], said) is var days
                             && !EventSpans.IsSame(match, days))
                        runs.MoveDates(match, days, postId);
                    about.Add(match);
                }
                // A run that took the longer days of one date may have left another date of the post without one.
                foreach (var span in spans.Where(span => CanAdd(span, said) && runs.Find(rows, span, said.Current, said) is null).ToList())
                {
                    rows.Add(runs.NewOccurrence(subject, span, said.Current));
                    about.Add(rows[^1]);
                }
                // A repeat whose days have no run and get none keeps the one it is bound to.
                target = about.FirstOrDefault() ?? (spans.Count == 0 ? runs.ByYear(rows, editionYear)
                    : said.IsRepeat ? runs.Changes.Live(rows).FirstOrDefault(row => row.Id == said.Current.OccurrenceId) : null);
                about.RemoveAll(row => !runs.CanChange(row, said.Current));
                break;

            case "update":
                updates = [.. (answer.Relation?.Updates ?? []).Select(update => update.ToString().ToLowerInvariant()).Distinct()];
                bool isMoving = said.Current.IsMoving;
                ConfirmNamed(rows, said, postId);
                about = isMoving ? MoveRuns(subject, rows, said, postId) : [];
                target = about.FirstOrDefault() ?? Target(rows, said, isStrict: !isMoving);
                if (target is null && spans.Count > 0 && CanAdd(runs.Main(said.Current), said))
                    rows.Add(target = runs.NewOccurrence(subject, runs.Main(said.Current), said.Current));
                if (said.Current.Status != OccurrenceStatus.Postponed)
                    about.AddRange(spans.Select(span => runs.Find(rows, span, said.Current, said)).OfType<OccurrenceEntity>());
                if (target is not null)
                    about.Add(target);
                about.RemoveAll(row => !runs.CanChange(row, said.Current));
                // An update about a run that passed, or one with no run ahead of it, changes nothing.
                if (about.Count > 0 || !runs.Changes.Live(rows).Any(row => !row.IsPredicted))
                    foreach (var (update, key) in new[] { ("price", "prices"), ("registration", "registration"), ("deadline", "registration"), ("place", "place") })
                        if (updates.Contains(update))
                            Overwrite(subject.Facts, facts, key, rows, target, said, postId);
                SubjectJson.FillMissing(subject.Facts, facts);
                break;

            case "report":
                target = Target(rows, said, isStrict: true);
                if (target is null && spans.Count > 0)
                    rows.Add(target = runs.NewOccurrence(subject, spans[0], said.Current));
                else if (target is { IsPredicted: true })
                    runs.Confirm(target, spans.FirstOrDefault(span => runs.HasOverlap(target, span)), said.Current.Place, postId);
                if (target is not null)
                    about.Add(target);
                SubjectJson.FillMissing(subject.Facts, facts);
                break;

            default:
                target = spans.Select(span => runs.Find(rows, span, said.Current, said)).FirstOrDefault(match => match is not null)
                    ?? (spans.Count == 0 ? runs.ByYear(rows, editionYear) : null)
                    ?? rows.FirstOrDefault(row => row.Id == said.Current.OccurrenceId && !runs.Changes.IsRemoved(row)
                        && EventRuns.IsOfEdition(row, editionYear));
                break;
        }

        return (target, updates, about);
    }

    /// <summary>Finds the run an update or report is about, by dates or name, else the nearest to the post's date.</summary>
    /// <param name="rows">The event's occurrences.</param>
    /// <param name="said">What the event's live posts state.</param>
    /// <param name="isStrict">Whether a stated date that no run has is a run of its own.</param>
    private OccurrenceEntity? Target(
        List<OccurrenceEntity> rows,
        EventStatements said,
        bool isStrict)
    {
        bool isReport = said.Current.Role == "report";
        var (spans, editionYear) = (said.Current.Spans, said.Current.EditionYear);
        // A repeat stays with its run: a run other posts added since is no news of this one.
        var held = said.IsRepeat ? runs.Changes.Live(rows).FirstOrDefault(row => row.Id == said.Current.OccurrenceId) : null;
        if (held is not null || said.IsRepeat && spans.Count == 0)
            return held;

        // A report of the days a run was moved off is about those days, not about the moved run.
        var named = spans.Select(span => isReport ? runs.Match(rows, span, editionYear) : runs.Find(rows, span, said.Current, said))
            .OfType<OccurrenceEntity>().ToList();
        var matched = named.FirstOrDefault(row => row.Id == said.Current.OccurrenceId) ?? named.FirstOrDefault()
            ?? (spans.Count == 0 ? runs.ByYear(rows.Where(row => !row.IsPredicted), editionYear) ?? runs.ByYear(rows, editionYear) : null);

        if (matched is not null || isStrict && spans.Any(span => span.IsStated))
            return matched;

        // A post that names its edition year never falls back to a run of another year.
        var edition = runs.Changes.Live(rows).Where(row => EventRuns.IsOfEdition(row, editionYear)).ToList();
        var bound = edition.FirstOrDefault(row => row.Id == said.Current.OccurrenceId);

        if (bound is not null)
            return bound;

        var reference = spans.Count > 0 ? spans[0].Starts : said.Current.ToldOn;
        var real = EventRuns.OfEdition(edition.Where(row => !row.IsPredicted && runs.IsWithinUpdateWindow(row, reference)), editionYear);

        if (isReport)
            return real.Where(row => row.Starts <= reference && row.Status != OccurrenceStatus.Cancelled).MaxBy(row => row.Starts);

        return spans.Count == 0 ? real.Where(row => SubjectEntityRules.Last(row) >= reference).MinBy(row => row.Starts)
            : real.Where(row => runs.IsAhead(row) && row.Status is not (OccurrenceStatus.Held or OccurrenceStatus.Cancelled))
                .MinBy(row => Math.Abs(row.Starts.DayNumber - reference.DayNumber));
    }

    /// <summary>Makes a predicted run whose days an update states a real one, on the closest of them.</summary>
    private void ConfirmNamed(
        List<OccurrenceEntity> rows,
        EventStatements said,
        Guid postId)
    {
        if (said.IsRepeat)
            return;

        foreach (var guess in runs.Changes.Live(rows).Where(row => row.IsPredicted).ToList())
            if (said.Current.Spans.Where(span => runs.Find(rows, span, said.Current, said) == guess)
                    .MinBy(span => Math.Abs(span.Starts.DayNumber - guess.Starts.DayNumber)) is { } named)
                runs.Confirm(guess, named, said.Current.Place, postId);
    }

    /// <summary>Whether a post may make a run of these days: a repeat makes none for days that have passed.</summary>
    private bool CanAdd(EventSpan span, EventStatements said)
    {
        return !said.IsRepeat || runs.IsAhead(span.Last);
    }

    /// <summary>Returns the runs still ahead that this post stated and that no live post states any more.</summary>
    private List<OccurrenceEntity> Outdated(List<OccurrenceEntity> rows, EventStatements said)
    {
        if (!said.IsBound)
            return [];

        var kept = said.Current.Spans.Select(span => runs.Find(rows, span, said.Current, said)).ToList();

        return [.. runs.Changes.Live(rows).Where(row => runs.IsAhead(row) && !row.IsPredicted && !kept.Contains(row)
            && !said.Others.Any(by => EventRuns.IsUpholding(by, row, _ => true))
            && (said.Current.Previous is not { } previous || row.Id == previous.OccurrenceId || previous.Spans.Any(span => EventSpans.IsStating(span, row))))];
    }

    /// <summary>Moves runs to the dates an update states; returns those it moved or added.</summary>
    private List<OccurrenceEntity> MoveRuns(
        SubjectEntity subject,
        List<OccurrenceEntity> rows,
        EventStatements said,
        Guid postId)
    {
        var moved = new List<OccurrenceEntity>();
        var named = said.Current.Spans.Select(span => (Span: span, Run: runs.Find(rows, span, said.Current, said))).ToList();
        var movable = runs.Changes.Live(rows).Where(row => !row.IsPredicted && EventRuns.IsOfEdition(row, said.Current.EditionYear)).ToList();
        bool isLate = IsLate(said, movable);
        // The dates a run already has are read first, so "to the 27th from the 20th" reads as "from the 20th to the 27th".
        foreach (var (span, held) in named.OrderBy(pair => pair.Run is null))
        {
            // A run that held two of the dates keeps one; the other then needs its own.
            var known = held is not null && moved.Contains(held) && !runs.IsOn(held, span) ? null : held;
            if (known is not null && !runs.CanChange(known, said.Current))
                continue;

            // A run the update also names by its own date moves only later: "from the 20th to the 27th".
            var open = movable.Where(row => !moved.Contains(row)
                && (runs.IsAhead(row) && runs.IsAhead(span.Last) || isLate && moved.Count == 0 && span.Last >= said.Current.ToldOn)
                && row.Status is not (OccurrenceStatus.Held or OccurrenceStatus.Cancelled) && runs.IsWithinUpdateWindow(row, span.Starts)
                && named.All(other => other.Run != row || other.Span.Starts < span.Starts)).ToList();
            var run = known ?? open.FirstOrDefault(row => row.Id == said.Current.OccurrenceId) ?? EventRuns.Closest(open, span);

            if (run is not null && CanRestate(run, span, rows, said))
                runs.MoveDates(run, span, postId);
            else if (known is null && span.IsStated && CanAdd(span, said))
                rows.Add(run = runs.NewOccurrence(subject, span, said.Current));
            else
                continue;

            moved.Add(run);
        }

        return moved;
    }

    /// <summary>Whether the post is a postponement with no run ahead of it, so about the run that just passed.</summary>
    private bool IsLate(EventStatements said, IEnumerable<OccurrenceEntity> rows)
    {
        return said.Current.Status == OccurrenceStatus.Postponed && !said.IsRepeat && !rows.Any(row => !row.IsPredicted && runs.IsAhead(row));
    }

    /// <summary>Whether the post's dates replace a run's: as news, as later days, or when no live post states them.</summary>
    private bool CanRestate(
        OccurrenceEntity row,
        EventSpan span,
        IReadOnlyCollection<OccurrenceEntity> rows,
        EventStatements said)
    {
        // A post that tells nothing new changes nothing.
        if (said.IsRepeat || EventSpans.IsSame(row, span))
            return false;
        if (row.Certainty == "stated" && !span.IsStated && said.All.Any(by => by.Spans.Any(stated => stated.IsStated && EventSpans.IsOverlapping(row, stated))))
            return false;
        if (!said.All.Any(by => by.Spans.Any(stated => EventSpans.IsSame(row, stated))))
            return true;

        bool isOverlapping = EventSpans.IsOverlapping(row, span);
        if (row.Certainty == "stated" && !span.IsStated || isOverlapping && EventSpans.Rank(span.Precision) < EventSpans.Rank(row.Precision))
            return false;
        if (said.Current.Role == "announcement"
            && EventRuns.IsLengthening(span, EventSpans.Of(row), runs.Changes.Live(rows).Where(other => other.Id != row.Id), said))
            return true;
        // A finer date refines a year or a month; a time of day must not cut a run of days short.
        if (row.Certainty != "stated" && span.IsStated || isOverlapping && EventSpans.Rank(span.Precision) > EventSpans.Rank(row.Precision)
            && (EventSpans.Rank(row.Precision) < EventSpans.DayRank || row.Starts == span.Starts && SubjectEntityRules.Last(row) == span.Last))
            return true;

        return said.Current.Previous is { } previous && runs.RunsOf(previous, rows, said).Contains(row.Id) ? !previous.Spans.Contains(span)
            : said.Current.Role == "update";
    }

    private void Overwrite(
        JsonObject facts,
        JsonObject incoming,
        string key,
        List<OccurrenceEntity> rows,
        OccurrenceEntity? target,
        EventStatements said,
        Guid postId)
    {
        if (!incoming.TryGetPropertyValue(key, out var value) || value is null or JsonArray { Count: 0 })
            return;

        var previous = facts.TryGetPropertyValue(key, out var old) ? old : null;
        if (key == "place")
        {
            // A place without a venue is no new place; the parts an update leaves out stay as they are.
            if (SubjectJson.Text(value, "venue") is null)
                return;

            value = value.DeepClone();
            SubjectJson.FillMissing(value.AsObject(), previous as JsonObject ?? new JsonObject());
        }

        if (SubjectJson.IsSame(previous, value))
            return;
        // Resolved again with the same text, an older update does not undo a later one.
        if (said.IsRepeat)
            return;

        if (target is not null && !SubjectEntityRules.Earlier(target, $"facts.{key}").Any(was => SubjectJson.IsSame(was, previous)))
            runs.Record(target, $"facts.{key}", previous, value, postId);
        facts[key] = value.DeepClone();
    }
}
