using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Brings an event to what its posts tell in the order they told it, not the order of their answers.</summary>
/// <param name="runs">The event's runs as of today.</param>
/// <remarks>Described in <c>engineering/development/subjects.md</c>.</remarks>
internal sealed class EventReplay(EventRuns runs)
{
    /// <summary>Brings the event to what its posts tell once this one is among them.</summary>
    /// <returns>The post's run and updates, and the run of every post that was told again.</returns>
    internal (OccurrenceEntity? Target, List<string> Updates, IReadOnlyDictionary<Guid, Guid?> Bound) Tell(
        SubjectEntity subject,
        List<OccurrenceEntity> rows,
        EventStatements said)
    {
        if (said.IsOutOfOrder)
            return TellAgain(subject, rows, said);

        var (target, updates, about) = new EventRoles(runs).Apply(subject, rows, said);
        new EventSettlement(runs).Settle(subject, rows, said with { Current = said.Current with { OccurrenceId = target?.Id } }, about, said.Current.PostId);

        return (target, updates, new Dictionary<Guid, Guid?>());
    }

    /// <summary>Tells the event's posts again in the order they were told, each on its own day.</summary>
    private (OccurrenceEntity? Target, List<string> Updates, IReadOnlyDictionary<Guid, Guid?> Bound) TellAgain(
        SubjectEntity subject,
        List<OccurrenceEntity> rows,
        EventStatements said)
    {
        var changes = new OccurrenceChanges();
        var stored = runs.Changes.Live(rows).ToList();
        var retold = new List<OccurrenceEntity>();
        var known = subject.Facts;
        subject.Facts = new JsonObject();

        var told = new Dictionary<Guid, (EventStatement By, OccurrenceEntity? Run)>();
        // The resolving post is told as the others are: its text before, then the present one.
        var all = said.Others.Prepend(said.Current with { Previous = said.Current.Previous ?? said.Earlier });
        foreach (var by in all.SelectMany(by => new[] { by.Previous, by }).OfType<EventStatement>().Where(by => by.Answer is not null).OrderBy(by => by.Order))
        {
            var before = told.TryGetValue(by.PostId, out var earlier) ? earlier.By : null;
            var step = new EventStatements(by with { OccurrenceId = before?.OccurrenceId, Previous = before }, before is not null, IsRepeat: false,
                [.. told.Values.Select(other => other.By).Where(other => other.PostId != by.PostId)]);
            var day = runs.On(by.ToldOn, changes);
            // The post is told over the guess of its day, which it may name.
            day.Recompute(subject, retold);
            var (run, _, about) = new EventRoles(day).Apply(subject, retold, step);
            step = step with { Current = step.Current with { OccurrenceId = run?.Id } };
            new EventSettlement(day).Settle(subject, retold, step, about, by.PostId);
            told[by.PostId] = (step.Current, run);
        }

        SubjectJson.FillMissing(subject.Facts, known);
        Adopt(rows, stored, [.. changes.Live(retold).Where(row => !row.IsPredicted)], said);

        var bound = told.ToDictionary(post => post.Key, post => post.Value.Run is { } run && rows.Contains(run) ? run.Id : (Guid?)null);

        EventStatement Rebound(EventStatement by)
        {
            return by with
            {
                OccurrenceId = bound.TryGetValue(by.PostId, out var id) ? id : by.OccurrenceId,
                WasAway = false
            };
        }

        // Told once more as a repeat: what the post said before its edit is behind it by now.
        var current = Rebound(said.Current) with { Previous = null };
        var (target, updates, _) = Tell(subject, rows, new(current, IsBound: true, IsRepeat: true, [.. said.Others.Select(Rebound)]));

        return (target, updates, bound);
    }

    /// <summary>Gives the stored runs the values of the retold ones, adds those that are new and removes the rest.</summary>
    private void Adopt(
        List<OccurrenceEntity> rows,
        List<OccurrenceEntity> stored,
        List<OccurrenceEntity> retold,
        EventStatements said)
    {
        bool CanRemove(OccurrenceEntity row)
        {
            return !row.IsPredicted && runs.IsAhead(row) && !said.Others.Any(by => by.Answer is null && by.OccurrenceId == row.Id);
        }

        bool IsToldNow(OccurrenceEntity row)
        {
            return said.ToldNow.Any(by => IsTellingOf(by, row));
        }

        foreach (var find in new Func<OccurrenceEntity, OccurrenceEntity?>[]
                 {
                     run => stored.FirstOrDefault(row => EventSpans.IsSame(row, EventSpans.Of(run))),
                     run => runs.Match(stored, EventSpans.Of(run), null),
                     run => stored.FirstOrDefault(row => !row.IsPredicted && (runs.WasOn(run, EventSpans.Of(row)) || runs.WasOn(row, EventSpans.Of(run)))),
                     run => runs.IsAhead(run) ? EventRuns.Closest(stored.Where(CanRemove), EventSpans.Of(run)) : null,
                 })
            foreach (var run in retold.ToList())
                if (find(run) is { } row)
                {
                    retold.Remove(run);
                    stored.Remove(row);
                    // A run that has passed changes only by a post told now that states the days it is on or was on, or when a
                    // postponement, told in its place, moved it off them.
                    if (!row.IsPredicted && !runs.IsAhead(row) && !IsToldNow(row) && !said.ToldNow.Any(by => by.Spans.Any(span => runs.WasOn(run, span)))
                        && !IsPostponedOff(run, row, said))
                        continue;

                    Replace(row, run, said.Current.PostId);
                    rows[rows.IndexOf(row)] = run;
                }

        foreach (var run in retold)
        {
            runs.Changes.Add(run);
            rows.Add(run);
        }
        // A run that has passed and that the posts told again do not make goes when one told now states its days, or when a
        // postponement moved it onto another stored run.
        foreach (var row in stored.Where(row => CanRemove(row) || !row.IsPredicted && !runs.IsAhead(row)
                     && (said.ToldNow.Any(by => by.Spans.Any(span => runs.IsOn(row, span)))
                         || runs.Changes.Live(rows).Any(run => IsPostponedOff(run, row, said)))).ToList())
            runs.Changes.Remove(row);
    }

    /// <summary>Whether a postponement moved a retold run clear of the days a stored run is on.</summary>
    private bool IsPostponedOff(
        OccurrenceEntity run,
        OccurrenceEntity row,
        EventStatements said)
    {
        return !EventSpans.IsOverlapping(run, EventSpans.Of(row))
            && runs.WasOn(run, EventSpans.Of(row)) && said.All.Any(by => by.Status == OccurrenceStatus.Postponed && EventRuns.IsMover(by, run));
    }

    /// <summary>Whether a post states the days a run is on, or was moved off.</summary>
    private bool IsTellingOf(EventStatement by, OccurrenceEntity row)
    {
        return by.Spans.Any(span => runs.IsOn(row, span) || runs.WasOn(row, span));
    }

    /// <summary>Makes a retold run the next state of a stored one: its id, and its history with what changes now.</summary>
    private void Replace(
        OccurrenceEntity row,
        OccurrenceEntity run,
        Guid postId)
    {
        var moves = run.History.Where(entry => SubjectJson.Text(entry, "field") == "dates"
            && EventSpans.Of(entry!["from"]) is { } was && !EventSpans.EarlierDates(row).Contains(was)).ToList();
        var replayed = EventSpans.EarlierDates(run).ToList();
        (run.Id, run.History) = (row.Id, row.History);
        // A move the replay does not make came of the order the answers had: no later post takes it for one.
        var unmade = run.History.Where(entry => SubjectJson.Text(entry, "field") == "dates" && entry!["isRetold"] is null
            && EventSpans.Of(entry["from"]) is { } was && !replayed.Contains(was)).ToList();
        foreach (var entry in unmade)
            entry!["isRetold"] = true;
        foreach (var move in moves)
            run.History.Add(move!.DeepClone());

        if (row.IsPredicted)
            runs.Record(run, "predicted", SubjectEntityRules.Dates(row), SubjectEntityRules.Dates(run), postId);
        else if (moves.Count == 0 && !EventSpans.IsSame(row, EventSpans.Of(run)))
        {
            runs.Record(run, "dates", SubjectEntityRules.Dates(row), SubjectEntityRules.Dates(run), postId);
            // The event only showed the old dates for want of this answer: no post moved the run off them.
            run.History[^1]!["isRetold"] = true;
        }
        if (row.Status != run.Status)
            runs.Record(run, "status", SubjectJson.Wire(row.Status), SubjectJson.Wire(run.Status), postId);
        if (!SubjectJson.IsSame(row.Place, run.Place))
            runs.Record(run, "place", row.Place, run.Place, postId);
        if (moves.Count > 0 || unmade.Count > 0 || row.Label != run.Label)
            runs.Changes.Change(run);
    }
}
