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
        Settle(subject, rows, new(new(leftBy ?? Guid.Empty, null, "unsure", null, now, null), IsBound: false, IsRepeat: false, others), [], leftBy);
        Recompute(subject, rows);
    }

    /// <summary>Takes a post out of the subjects of a use case it no longer serves, and settles each.</summary>
    /// <returns>The subjects it left.</returns>
    internal async Task<IReadOnlyList<Guid>> LeaveAsync(SubjectPost post, string useCase, CancellationToken ct)
    {
        var left = await PostgresSubjectRepository.UnbindAsync(connection, transaction, post.PostId, useCase, now, ct);
        foreach (var subjectId in left)
            await LeaveAsync(post, subjectId, ct);

        return left;
    }

    /// <summary>Settles the event or listing a post left, in the feed as that post's change.</summary>
    private async Task LeaveAsync(SubjectPost post, Guid subjectId, CancellationToken ct)
    {
        if (await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, subjectId, ct) is not { MergedInto: null } subject)
            return;

        var rows = await PostgresSubjectRepository.ReadOccurrencesAsync(connection, transaction, subjectId, ct);
        var before = SubjectEventLog.Take(subject, rows);
        if (subject.SubjectType == SubjectConstants.EventType)
            await SettleAsync(subject, rows, post.PostId, ct);
        else
            subject.Facts["priceSpread"] = Spread(await PostgresSubjectRepository.ReadOffersAsync(connection, transaction, subjectId, ct));
        var events = SubjectEventLog.Diff(before, subject, rows, post.PostId, now, Changes);
        if (events.Count == 0)
            return;

        await PostgresSubjectRepository.SaveOccurrenceRangeAsync(connection, transaction, rows, Changes, now, ct);
        await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, subject, now, ct);
        await SubjectEventLog.AppendAsync(connection, transaction, events, ct);
    }

    /// <summary>Reads what the post states now and before, and what the event's other live posts state.</summary>
    private async Task<EventStatements> ReadStatementsAsync(SubjectPost post, ExtractEventAnswer answer, SubjectAnswer saved, Guid subjectId,
        SubjectBinding? binding, CancellationToken ct)
    {
        bool isSameText = binding is not null && binding.ContentHash.AsSpan().SequenceEqual(post.ContentHash);
        var earlier = EventStatement.ToldEarlier(post.PostId, binding?.OccurrenceId, post.Telling, post.FirstSeenAt, post.PostedAt);
        var told = EventStatement.Told(post.PostId, binding?.OccurrenceId, saved.Role, answer, post.Telling);

        return new(told.After(isSameText ? null : earlier) with { WasAway = binding is { WasAway: true } },
            binding is not null, isSameText && saved.UpdatedAt <= binding!.UpdatedAt,
            await PostgresSubjectRepository.ReadStatementsAsync(connection, transaction, subjectId, post.PostId, ct)) { Earlier = told.After(earlier).Previous };
    }

    /// <summary>Brings the event to what its posts tell once this one is among them.</summary>
    /// <returns>The post's run and updates, and the run of every post that was told again.</returns>
    private (OccurrenceEntity? Target, List<string> Updates, IReadOnlyDictionary<Guid, Guid?> Bound) Tell(SubjectEntity subject,
        List<OccurrenceEntity> rows, EventStatements said)
    {
        if (said.IsOutOfOrder)
            return TellAgain(subject, rows, said);

        var (target, updates, about) = ApplyEvent(subject, rows, said);
        Settle(subject, rows, said with { Current = said.Current with { OccurrenceId = target?.Id } }, about, said.Current.PostId);

        return (target, updates, new Dictionary<Guid, Guid?>());
    }

    /// <summary>Tells the event's posts again in the order they were told, each on its own day.</summary>
    private (OccurrenceEntity? Target, List<string> Updates, IReadOnlyDictionary<Guid, Guid?> Bound) TellAgain(SubjectEntity subject,
        List<OccurrenceEntity> rows, EventStatements said)
    {
        var teller = new SubjectResolver(connection, transaction, options, now);
        var stored = Changes.Live(rows).ToList();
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
            teller.toldOn = by.ToldOn;
            // The post is told over the guess of its day, which it may name.
            teller.Recompute(subject, retold);
            var (run, _, about) = teller.ApplyEvent(subject, retold, step);
            step = step with { Current = step.Current with { OccurrenceId = run?.Id } };
            teller.Settle(subject, retold, step, about, by.PostId);
            told[by.PostId] = (step.Current, run);
        }

        SubjectJson.FillMissing(subject.Facts, known);
        Adopt(rows, stored, [.. teller.Changes.Live(retold).Where(row => !row.IsPredicted)], said);

        var bound = told.ToDictionary(post => post.Key, post => post.Value.Run is { } run && rows.Contains(run) ? run.Id : (Guid?)null);
        EventStatement Rebound(EventStatement by) =>
            by with { OccurrenceId = bound.TryGetValue(by.PostId, out var id) ? id : by.OccurrenceId, WasAway = false };
        // Told once more as a repeat: what the post said before its edit is behind it by now.
        var current = Rebound(said.Current) with { Previous = null };
        var (target, updates, _) = Tell(subject, rows, new(current, IsBound: true, IsRepeat: true, [.. said.Others.Select(Rebound)]));

        return (target, updates, bound);
    }

    /// <summary>Gives the stored runs the values of the retold ones, adds those that are new and removes the rest.</summary>
    private void Adopt(List<OccurrenceEntity> rows, List<OccurrenceEntity> stored, List<OccurrenceEntity> retold, EventStatements said)
    {
        bool CanRemove(OccurrenceEntity row) => !row.IsPredicted && IsAhead(row) && !said.Others.Any(by => by.Answer is null && by.OccurrenceId == row.Id);
        bool IsToldNow(OccurrenceEntity row) => said.ToldNow.Any(by => IsTellingOf(by, row));

        foreach (var find in new Func<OccurrenceEntity, OccurrenceEntity?>[]
                 {
                     run => stored.FirstOrDefault(row => IsSame(row, SpanOf(run))),
                     run => Match(stored, SpanOf(run), null),
                     run => stored.FirstOrDefault(row => !row.IsPredicted && (WasOn(run, SpanOf(row)) || WasOn(row, SpanOf(run)))),
                     run => IsAhead(run) ? Closest(stored.Where(CanRemove), SpanOf(run)) : null,
                 })
            foreach (var run in retold.ToList())
                if (find(run) is { } row)
                {
                    retold.Remove(run);
                    stored.Remove(row);
                    // A run that has passed changes only by a post told now that states the days it is on or was on, or when a
                    // postponement, told in its place, moved it off them.
                    if (!row.IsPredicted && !IsAhead(row) && !IsToldNow(row) && !said.ToldNow.Any(by => by.Spans.Any(span => WasOn(run, span)))
                        && !IsPostponedOff(run, row, said))
                        continue;

                    Replace(row, run, said.Current.PostId);
                    rows[rows.IndexOf(row)] = run;
                }

        foreach (var run in retold)
        {
            Changes.Add(run);
            rows.Add(run);
        }
        // A run that has passed and that the posts told again do not make goes when one told now states its days.
        foreach (var row in stored.Where(row => CanRemove(row)
                     || !row.IsPredicted && !IsAhead(row) && said.ToldNow.Any(by => by.Spans.Any(span => IsOn(row, span)))))
            Changes.Remove(row);
    }

    /// <summary>Whether a postponement moved a retold run clear of the days a stored run is on.</summary>
    private bool IsPostponedOff(OccurrenceEntity run, OccurrenceEntity row, EventStatements said) => !IsOverlapping(run, SpanOf(row))
        && WasOn(run, SpanOf(row)) && said.All.Any(by => by.Status == OccurrenceStatus.Postponed && IsMover(by, run));

    /// <summary>Makes a retold run the next state of a stored one: its id, and its history with what changes now.</summary>
    private void Replace(OccurrenceEntity row, OccurrenceEntity run, Guid postId)
    {
        var moves = run.History.Where(entry => SubjectJson.Text(entry, "field") == "dates" && SpanOf(entry!["from"]) is { } was && !EarlierDates(row).Contains(was)).ToList();
        var replayed = EarlierDates(run).ToList();
        (run.Id, run.History) = (row.Id, row.History);
        // A move the replay does not make came of the order the answers had: no later post takes it for one.
        var unmade = run.History.Where(entry => SubjectJson.Text(entry, "field") == "dates" && entry!["isRetold"] is null
            && SpanOf(entry["from"]) is { } was && !replayed.Contains(was)).ToList();
        foreach (var entry in unmade)
            entry!["isRetold"] = true;
        foreach (var move in moves)
            run.History.Add(move!.DeepClone());

        if (row.IsPredicted)
            SubjectEntityRules.Record(run, Changes, "predicted", SubjectEntityRules.Dates(row), SubjectEntityRules.Dates(run), postId, now);
        else if (moves.Count == 0 && !IsSame(row, SpanOf(run)))
        {
            SubjectEntityRules.Record(run, Changes, "dates", SubjectEntityRules.Dates(row), SubjectEntityRules.Dates(run), postId, now);
            // The event only showed the old dates for want of this answer: no post moved the run off them.
            run.History[^1]!["isRetold"] = true;
        }
        if (row.Status != run.Status)
            SubjectEntityRules.Record(run, Changes, "status", SubjectJson.Wire(row.Status), SubjectJson.Wire(run.Status), postId, now);
        if (!SubjectJson.IsSame(row.Place, run.Place))
            SubjectEntityRules.Record(run, Changes, "place", row.Place, run.Place, postId, now);
        if (moves.Count > 0 || unmade.Count > 0 || row.Label != run.Label)
            Changes.Change(run);
    }

    /// <summary>Finds the run a span is about: the one on its days, else the one an update moved off them.</summary>
    private OccurrenceEntity? Find(IReadOnlyCollection<OccurrenceEntity> rows, EventSpan span, EventStatement by, EventStatements said)
    {
        // A date that only shares its edition's year with a run that passed is not that run's, and for an update it is no
        // predicted run's either: an update names a prediction by its days.
        if (Match(rows.Where(row => !IsTaken(row, span, by)), span, by.EditionYear) is { } match
            && (by.Role is not ("announcement" or "update") || CanChange(match, by))
            && (by.Role != "update" || !match.IsPredicted || IsOn(match, span)))
            return match;

        // A post that only now states these days is not repeating what an update overtook.
        bool isNew = by.PostId == said.Current.PostId && by.Previous is { } previous && !previous.Spans.Any(stated => HasOverlap(stated, span));

        // Once both have passed, a run keeps the days it was moved off. Before, a post told after the run was over tells of another.
        return isNew ? null : Changes.Live(rows).FirstOrDefault(row => WasOn(row, span) && (!IsAhead(row) && !IsAhead(span.Last)
            || by.ToldOn <= SubjectEntityRules.Last(row) && said.All.Any(other => IsMover(other, row))));
    }

    /// <summary>Whether another date of the post holds a run that a guessed day apart from it never joins.</summary>
    private static bool IsTaken(OccurrenceEntity row, EventSpan span, EventStatement by) =>
        (row.Certainty != "stated" || !span.IsStated) && !IsOverlapping(row, span) && by.Spans.Any(other => IsSame(row, other));

    /// <summary>Whether a post may make a run of these days: a repeat makes none for days that have passed.</summary>
    private bool CanAdd(EventSpan span, EventStatements said) => !said.IsRepeat || IsAhead(span.Last);

    /// <summary>Whether a post is an update that states new dates, those of this run among them.</summary>
    private static bool IsMover(EventStatement by, OccurrenceEntity row) => by.IsMoving && by.Spans.Any(span => IsSame(row, span));

    /// <summary>Returns the days ahead that a post states, that no run is on and that make a run of their own.</summary>
    private IEnumerable<EventSpan> Unmet(EventStatement by, IReadOnlyCollection<OccurrenceEntity> rows, EventStatements said)
    {
        // An update that moves no date makes a run only when none of its dates has one, as when it is resolved itself.
        bool hasNone = by.Spans.All(span => Find(rows, span, by, said) is null);

        return by.Spans.Where(span => IsAhead(span.Last) && Find(rows, span, by, said) is null
            && (by.Role == "announcement" || by.Role == "update" && span.IsStated && (by.IsMoving || hasNone && span == Main(by))));
    }

    /// <summary>Returns the days an update that names several is about when no run is on any: the first ones ahead.</summary>
    private EventSpan Main(EventStatement by) => by.Spans.FirstOrDefault(span => IsAhead(span.Last)) ?? by.Spans[0];

    /// <summary>Returns the runs still ahead that this post stated and that no live post states any more.</summary>
    private List<OccurrenceEntity> Outdated(List<OccurrenceEntity> rows, EventStatements said)
    {
        if (!said.IsBound)
            return [];

        var kept = said.Current.Spans.Select(span => Find(rows, span, said.Current, said)).ToList();

        return [.. Changes.Live(rows).Where(row => IsAhead(row) && !row.IsPredicted && !kept.Contains(row)
            && !said.Others.Any(by => IsUpholding(by, row, _ => true))
            && (said.Current.Previous is not { } previous || row.Id == previous.OccurrenceId || previous.Spans.Any(span => IsStating(span, row))))];
    }

    /// <summary>Moves runs to the dates an update states; returns those it moved or added.</summary>
    private List<OccurrenceEntity> MoveRuns(SubjectEntity subject, List<OccurrenceEntity> rows, EventStatements said, Guid postId)
    {
        var moved = new List<OccurrenceEntity>();
        var named = said.Current.Spans.Select(span => (Span: span, Run: Find(rows, span, said.Current, said))).ToList();
        var movable = Changes.Live(rows).Where(row => !row.IsPredicted && IsOfEdition(row, said.Current.EditionYear)).ToList();
        bool isLate = IsLate(said, movable);
        // The dates a run already has are read first, so "to the 27th from the 20th" reads as "from the 20th to the 27th".
        foreach (var (span, held) in named.OrderBy(pair => pair.Run is null))
        {
            // A run that held two of the dates keeps one; the other then needs its own.
            var known = held is not null && moved.Contains(held) && !IsOn(held, span) ? null : held;
            if (known is not null && !CanChange(known, said.Current))
                continue;

            // A run the update also names by its own date moves only later: "from the 20th to the 27th".
            var open = movable.Where(row => !moved.Contains(row) && (IsAhead(row) && IsAhead(span.Last) || isLate && moved.Count == 0 && span.Last >= said.Current.ToldOn)
                && row.Status is not (OccurrenceStatus.Held or OccurrenceStatus.Cancelled) && IsWithinUpdateWindow(row, span.Starts)
                && named.All(other => other.Run != row || other.Span.Starts < span.Starts)).ToList();
            var run = known ?? open.FirstOrDefault(row => row.Id == said.Current.OccurrenceId) ?? Closest(open, span);

            if (run is not null && CanRestate(run, span, rows, said))
                MoveDates(run, span, postId);
            else if (known is null && span.IsStated && CanAdd(span, said))
                rows.Add(run = NewOccurrence(subject, span, said.Current));
            else
                continue;

            moved.Add(run);
        }

        return moved;
    }

    /// <summary>Whether the post is a postponement with no run ahead of it, so about the run that just passed.</summary>
    private bool IsLate(EventStatements said, IEnumerable<OccurrenceEntity> rows) =>
        said.Current.Status == OccurrenceStatus.Postponed && !said.IsRepeat && !rows.Any(row => !row.IsPredicted && IsAhead(row));

    /// <summary>Whether the post's dates replace a run's: as news, as later days, or when no live post states them.</summary>
    private bool CanRestate(OccurrenceEntity row, EventSpan span, IReadOnlyCollection<OccurrenceEntity> rows, EventStatements said)
    {
        // A post that tells nothing new changes nothing.
        if (said.IsRepeat || IsSame(row, span))
            return false;
        if (row.Certainty == "stated" && !span.IsStated && said.All.Any(by => by.Spans.Any(stated => stated.IsStated && IsOverlapping(row, stated))))
            return false;
        if (!said.All.Any(by => by.Spans.Any(stated => IsSame(row, stated))))
            return true;

        bool isOverlapping = IsOverlapping(row, span);
        if (row.Certainty == "stated" && !span.IsStated || isOverlapping && Rank(span.Precision) < Rank(row.Precision))
            return false;
        if (said.Current.Role == "announcement" && IsLengthening(span, SpanOf(row), Changes.Live(rows).Where(other => other.Id != row.Id), said))
            return true;
        // A finer date refines a year or a month; a time of day must not cut a run of days short.
        if (row.Certainty != "stated" && span.IsStated || isOverlapping && Rank(span.Precision) > Rank(row.Precision)
            && (Rank(row.Precision) < DayRank || row.Starts == span.Starts && SubjectEntityRules.Last(row) == span.Last))
            return true;

        return said.Current.Previous is { } previous && RunsOf(previous, rows, said).Contains(row.Id) ? !previous.Spans.Contains(span)
            : said.Current.Role == "update";
    }

    /// <summary>Whether an announcement's days are those of the run on other days: they share a day and end later.</summary>
    /// <remarks>Days a moving update states hold, and so does another run that lasts as long.</remarks>
    private static bool IsLengthening(EventSpan span, EventSpan days, IEnumerable<OccurrenceEntity> others, EventStatements said) =>
        HasDays(span) && HasDays(days) && HasOverlap(span, days) && span.Last > days.Last
        && !said.All.Any(by => by.IsMoving && by.Spans.Contains(days))
        && !others.Any(other => !other.IsPredicted && IsOverlapping(other, span) && SubjectEntityRules.Last(other) >= span.Last);

    /// <summary>Returns the days of the run these days belong to: those of the announcement that ends last.</summary>
    private static EventSpan Lengthened(EventSpan days, IReadOnlyCollection<OccurrenceEntity> others, EventStatements said)
    {
        while (said.All.Where(by => by.Role == "announcement").SelectMany(by => by.Spans).Where(span => IsLengthening(span, days, others, said))
                   .MaxBy(span => span.Last) is { } longer)
            days = longer;

        return days;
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
        // A run that has passed, which the resolving post states, takes the days of an announcement that still go on.
        foreach (var row in told.Where(row => !row.IsPredicted && !said.IsRepeat && !ahead.Contains(row) && CanChange(row, said.Current)).ToList())
            if (Lengthened(SpanOf(row), [.. Changes.Live(rows).Where(other => other.Id != row.Id)], said) is var days && IsAhead(days.Last) && !IsSame(row, days))
                MoveDates(row, days, postId);
        // A date that another post moved a run off gets its run back once that post is gone.
        foreach (var by in said.Others.OrderBy(by => by.Rank))
            foreach (var span in Unmet(by, rows, said))
                rows.Add(NewOccurrence(subject, span, by));

        // An announcement tells about the runs on its dates; the one it is bound to may have moved off them.
        var voices = said.All.Select(by => (By: by,
            Runs: RunsOf(by is { Role: "announcement", Spans.Count: > 0 } ? by with { OccurrenceId = null } : by, rows, said))).ToList();
        // A post that tells nothing new adds nothing to a run that has passed.
        if (said.IsRepeat)
            told.RemoveAll(row => !ahead.Contains(row));
        // A correction may have moved another run onto the announced dates; the post then tells about that one alone.
        if (said.Current is { Role: "announcement", Spans.Count: > 0 })
            told.RemoveAll(row => !voices[0].Runs.Contains(row.Id));
        var earlier = said.Current.Previous is { } previous ? RunsOf(previous, rows, said) : [];
        foreach (var row in Changes.Live(rows))
        {
            var run = new StatedRun(row, told.Contains(row) ? said.Current : null, earlier.Contains(row.Id) ? said.Current.Previous : null,
                [.. voices.Where(voice => voice.Runs.Contains(row.Id)).Select(voice => voice.By).OrderBy(by => by.Rank)], IsAhead(row) || ahead.Contains(row));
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

        var kept = surer is null && said.All.Any(by => by.Spans.Any(span => IsSame(row, span) && IsFree(span))) ? SpanOf(row) : null;
        var telling = said.All.Where(by => by.Role is "announcement" or "update" or "report").OrderBy(by => by.Rank).ToList();
        // Else the days of a post whose own run this must be, because no other run is on them.
        var stated = kept ?? surer ?? telling.SelectMany(by => by.Spans).FirstOrDefault(span => IsStating(span, row) && IsFree(span))
            ?? telling.Where(by => by.Role != "report").Select(by => by.Spans
                    .Where(span => Find(others, span, by, said) is null && (IsAhead(span.Last) || WasOn(row, span)))
                    .MinBy(span => (!span.IsStated, Math.Abs(span.Starts.DayNumber - row.Starts.DayNumber))))
                .OfType<EventSpan>().OrderBy(span => !span.IsStated).FirstOrDefault();

        if (stated is null)
            return said.All.Any(by => IsUpholding(by, row, IsFree));

        stated = Lengthened(stated, others, said);
        if (IsSame(row, stated))
            return true;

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
            return isLoose || IsNews(said, KeyOf(run.Previous), statedKey!, said.Current.HasUpdate(SubjectPostUpdateType.Place)) ? stated : shown;
        if (!isLoose)
            return shown;

        return run.Voices.Select(by => SubjectJson.Text(by.Place, part)).FirstOrDefault(known => known is not null);

        string? KeyOf(EventStatement? by) => PlaceKey(part, SubjectJson.Text(by?.Place, part));
    }

    /// <summary>Whether the post tells a new value for a run, against the one others still state.</summary>
    /// <param name="said">What the event's live posts state.</param>
    /// <param name="before">The value the post told for the run before, if any.</param>
    /// <param name="stated">The value it tells now.</param>
    /// <param name="isOverruling">Whether the post changes a run it did not state before.</param>
    private static bool IsNews(EventStatements said, string? before, string stated, bool isOverruling) =>
        !said.IsRepeat && (before is null ? isOverruling : before != stated);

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
    private bool CanChange(OccurrenceEntity row, EventStatement by) => row.IsPredicted || IsAhead(row) || by.Spans.Any(span => IsOn(row, span));

    /// <summary>Whether a run is on the days of a span; an estimate counts within the window.</summary>
    private bool IsOn(OccurrenceEntity row, EventSpan span) =>
        IsOverlapping(row, span) || (row.Certainty != "stated" || !span.IsStated) && HasOverlap(row, span);

    /// <summary>Whether a run ends today or later; one before that is history.</summary>
    private bool IsAhead(OccurrenceEntity row) => IsAhead(SubjectEntityRules.Last(row));

    private bool IsAhead(DateOnly last) => last >= Today;

    /// <summary>Whether a post states the days a run is on, or was moved off.</summary>
    private bool IsTellingOf(EventStatement by, OccurrenceEntity row) => by.Spans.Any(span => IsOn(row, span) || WasOn(row, span));

    /// <summary>Whether a run was moved off the days of a span; an estimate counts within the window.</summary>
    private bool WasOn(OccurrenceEntity row, EventSpan span) => EarlierDates(row).Any(was => SubjectDates.HasOverlap(was.Starts, was.Last,
        span.Starts, span.Last, was.IsStated && span.IsStated ? 0 : options.EventDateWindowDays));

    /// <summary>Returns the dates a run had before each move.</summary>
    private static IEnumerable<EventSpan> EarlierDates(OccurrenceEntity row) => Earlier(row, "dates").Select(SpanOf).OfType<EventSpan>();

    private static EventSpan SpanOf(OccurrenceEntity row) => new(row.Starts, row.Ends, row.Precision, row.Certainty);

    /// <summary>Reads the dates a history entry holds, or null when it holds none.</summary>
    private static EventSpan? SpanOf(JsonNode? was) => SubjectDates.Parse(SubjectJson.Text(was, "starts"), "day") is not { } starts ? null
        : new(starts, SubjectDates.Parse(SubjectJson.Text(was, "ends"), "day"), SubjectJson.Text(was, "precision")!, SubjectJson.Text(was, "certainty")!);

    /// <summary>Returns the values a run's field had before each change that a post told.</summary>
    private static IEnumerable<JsonNode?> Earlier(OccurrenceEntity row, string field) =>
        row.History.Where(entry => SubjectJson.Text(entry, "field") == field && entry!["isRetold"] is null).Select(entry => entry!["from"]);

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
