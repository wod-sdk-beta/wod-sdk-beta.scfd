using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Binds a post's extraction answers to subjects in the caller's transaction and subjects lock.</summary>
/// <remarks>Described in <c>engineering/development/subjects.md</c>.</remarks>
internal sealed partial class SubjectResolver(NpgsqlConnection connection, NpgsqlTransaction transaction, SubjectOptions options, DateTimeOffset now)
{
    private const string EventUseCase = PostExtractionConstants.EventUseCase;
    private const string ListingUseCase = PostExtractionConstants.ListingUseCase;
    private const int DayRank = 2;

    /// <summary>Holds the day of the post that is told again; none takes today.</summary>
    private DateOnly? toldOn;

    /// <summary>Gets the day a run counts as ahead or passed on.</summary>
    private DateOnly Today => toldOn ?? DateOnly.FromDateTime(now.UtcDateTime);

    /// <summary>Gets the occurrences this resolver added, changed and removed.</summary>
    internal OccurrenceChanges Changes { get; } = new();

    /// <summary>Resolves one answer of the post, with a model's advice on an event's identity, if any.</summary>
    internal async Task<SubjectResolveOutcome> ResolveAsync(SubjectPost post, SubjectAnswer answer, IReadOnlyList<PostTagsDomain> domains,
        EventMatchSuggestion? advice, CancellationToken ct)
    {
        if (answer.UseCase == EventUseCase && PostExtractionDefinitions.Parse<ExtractEventAnswer>(answer.Json) is { } eventAnswer)
            return await EventAsync(post, eventAnswer, answer, domains, advice, ct);
        if (answer.UseCase == ListingUseCase && PostExtractionDefinitions.Parse<ExtractListingAnswer>(answer.Json) is { } listingAnswer)
            return await ListingAsync(post, listingAnswer, answer.Role, domains, ct);

        return new SubjectResolveOutcome { UseCase = answer.UseCase, Outcome = "unsure", Reason = "answer-unreadable" };
    }

    private async Task<SubjectResolveOutcome> EventAsync(SubjectPost post, ExtractEventAnswer answer, SubjectAnswer saved,
        IReadOnlyList<PostTagsDomain> domains, EventMatchSuggestion? advice, CancellationToken ct)
    {
        string role = saved.Role;
        string? english = Clean(answer.Name?.En), original = Clean(answer.Name?.Original);
        string[] keys = Keys(answer);

        if (keys.Length == 0)
            return await UnsureAsync(post, EventUseCase, "name", "no-name", null, null, ct);

        var (decision, bindings, apart) = await MatchEventAsync(post, answer, keys, Spans(answer.Occurrences), SubjectNames.Year(answer.EditionLabel),
            domains, ct);
        if (advice is not null && decision.Type != DecisionType.Bind
            && post.ContentHash.AsSpan().SequenceEqual(advice.ContentHash) && saved.UpdatedAt == advice.AnswerUpdatedAt)
        {
            if (advice.Decision is { Decision: "link", SubjectId: { } id } && !apart.Contains(id)
                && await ReadConfirmedCandidateAsync(id, advice.SubjectUpdatedAt, ct) is { } candidate)
                decision = new(DecisionType.Bind, candidate);
            else if (advice.Decision.Decision == "create")
                decision = new(DecisionType.Create, null);
            else if (advice.Decision.Decision == "review" || advice.Decision.Decision == "link")
                return await UnsureAsync(post, EventUseCase, "match", "needs-event-review", advice.Decision.SubjectId, null, ct);
        }

        if (decision.Type == DecisionType.Create && role is "mention" or "unsure")
            return await UnsureAsync(post, EventUseCase, "match", "mention-without-event", null, null, ct);
        if (decision.Type is DecisionType.Weak or DecisionType.Ambiguous)
            return await UnsureAsync(post, EventUseCase, "match", decision.Type == DecisionType.Weak ? "weak-match" : "ambiguous",
                decision.Candidate!.Subject.Id, Confidence(decision.Candidate.Score), ct);

        bool created = decision.Type == DecisionType.Create;
        var subject = created ? NewSubject(post, SubjectConstants.EventType, english ?? original!, domains) : decision.Candidate!.Subject;
        List<OccurrenceEntity> rows = created ? [] : decision.Candidate!.Occurrences;
        var before = created ? null : SubjectEventLog.Take(subject, rows);
        SubjectEntityRules.AddAlias(subject, english);
        SubjectEntityRules.AddAlias(subject, original);
        subject.PrimaryDomain ??= Primary(domains);

        var said = await ReadStatementsAsync(post, answer, saved, subject.Id, bindings.FirstOrDefault(row => row.SubjectId == subject.Id), ct);
        var (target, updates, bound) = Tell(subject, rows, said);
        Recompute(subject, rows);
        if (target is not null && Changes.IsRemoved(target))
            target = null;
        SubjectEntityRules.Seen(subject, post);

        await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, subject, now, ct);
        await PostgresSubjectRepository.SaveOccurrenceRangeAsync(connection, transaction, rows, Changes, now, ct);
        decimal confidence = created ? 1m : Confidence(decision.Candidate!.Score);
        var left = await PostgresSubjectRepository.BindAsync(connection, transaction, post, EventUseCase, subject.Id, target?.Id, role, updates, null,
            confidence, now, ct);
        foreach (var (postId, runId) in bound.Where(row => row.Key != post.PostId))
            await PostgresSubjectRepository.RebindAsync(connection, transaction, postId, subject.Id,
                runId is { } id && !Changes.Removed.Contains(id) ? id : null, ct);
        await SubjectEventLog.AppendAsync(connection, transaction, SubjectEventLog.Diff(before, subject, rows, post.PostId, now, Changes), ct);
        foreach (var subjectId in left)
            await LeaveAsync(post, subjectId, ct);

        return new SubjectResolveOutcome
        {
            UseCase = EventUseCase, Outcome = created ? "created" : "bound", SubjectId = subject.Id, OccurrenceId = target?.Id, Role = role,
            Updates = updates, Confidence = confidence,
        };
    }

    /// <summary>Whether the stored names, places and dates bind this event answer to one subject, with no advice.</summary>
    internal async Task<bool> CanBindEventAsync(SubjectPost post, ExtractEventAnswer answer, IReadOnlyList<PostTagsDomain> domains, CancellationToken ct)
    {
        var (decision, _, _) = await MatchEventAsync(post, answer, Keys(answer), Spans(answer.Occurrences), SubjectNames.Year(answer.EditionLabel),
            domains, ct);
        return decision.Type == DecisionType.Bind;
    }

    /// <summary>Scores the events near an answer and picks one, with the post's bindings and kept-apart ids.</summary>
    private async Task<(Decision Decision, List<SubjectBinding> Bindings, HashSet<Guid> Apart)> MatchEventAsync(SubjectPost post,
        ExtractEventAnswer answer, string[] keys, List<EventSpan> spans, int? editionYear, IReadOnlyList<PostTagsDomain> domains, CancellationToken ct)
    {
        string cityKey = SubjectNames.PlaceKey(answer.Place?.City);
        var bindings = await PostgresSubjectRepository.ReadBindingsAsync(connection, transaction, post.PostId, EventUseCase, ct);
        var bound = bindings.Select(binding => binding.SubjectId).ToHashSet();
        var apart = await PostgresSubjectRepository.ReadKeptApartAsync(connection, transaction, bound, ct);

        var scored = new List<Candidate>();
        foreach (var (candidate, nameScore) in await PostgresSubjectRepository.ReadEventCandidatesAsync(connection, transaction, keys,
                     options.CandidateFloor, ct))
        {
            if (apart.Contains(candidate.Id) || !HasDomainOverlap(domains, candidate.PrimaryDomain))
                continue;

            double score = nameScore;
            string theirCity = SubjectNames.PlaceKey(SubjectJson.Text(candidate.Facts, "place", "city"));
            if (cityKey.Length > 0 && theirCity.Length > 0)
            {
                bool isSamePlace = SubjectNames.IsSamePlace(cityKey, theirCity);
                // The city of an event no other post tells about is this post's to correct.
                if (!isSamePlace && !(bound.Contains(candidate.Id)
                    && (await PostgresSubjectRepository.ReadStatementsAsync(connection, transaction, candidate.Id, post.PostId, ct)).Count == 0))
                    continue;

                score += isSamePlace ? 0.1 : 0;
            }
            var occurrences = await PostgresSubjectRepository.ReadOccurrencesAsync(connection, transaction, candidate.Id, ct);
            if (spans.Any(span => Match(occurrences, span, editionYear) is not null))
                score += 0.1;
            scored.Add(new(candidate, occurrences, score));
        }

        return (Decide(scored, bound), bindings, apart);
    }

    private async Task<Candidate?> ReadConfirmedCandidateAsync(Guid candidateId, DateTimeOffset? version,
        CancellationToken ct)
    {
        if (version is not { } stamp || await connection.ScalarAsync(transaction, """
            SELECT 1 FROM scfd.subjects WHERE id=@id AND subject_type='event'
                AND merged_into IS NULL AND updated_at=@version
            """, ct, ("id", candidateId), ("version", stamp)) is null
            || await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, candidateId, ct) is not { } subject)
            return null;

        return new(subject, await PostgresSubjectRepository.ReadOccurrencesAsync(connection, transaction, candidateId, ct), options.MinMatchConfidence);
    }

    /// <summary>Applies the post in its role; returns its run, its updates and every run it tells about.</summary>
    private (OccurrenceEntity? Target, List<string> Updates, List<OccurrenceEntity> About) ApplyEvent(SubjectEntity subject,
        List<OccurrenceEntity> rows, EventStatements said)
    {
        var (postId, answer) = (said.Current.PostId, said.Current.Answer!);
        var facts = EventFacts(answer);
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
                    var match = Find(rows, span, said.Current, said);
                    if (match is null && Closest(outdated, span) is { } corrected)
                    {
                        outdated.Remove(corrected);
                        MoveDates(match = corrected, span, postId);
                        match.Label = Label(answer.EditionLabel) ?? match.Label;
                    }
                    else if ((match is null || match.IsPredicted) && !CanAdd(span, said))
                        continue;
                    else if (match is null)
                        rows.Add(match = NewOccurrence(subject, span, said.Current));
                    else if (match.IsPredicted)
                        Confirm(match, span, said.Current.Place, postId);
                    // The run takes the post's days, or those of another announcement that share a day with them and end later.
                    else if (CanChange(match, said.Current) && CanRestate(match, span, rows, said)
                             && Lengthened(span, [.. Changes.Live(rows).Where(other => other.Id != match.Id)], said) is var days && !IsSame(match, days))
                        MoveDates(match, days, postId);
                    about.Add(match);
                }
                // A run that took the longer days of one date may have left another date of the post without one.
                foreach (var span in spans.Where(span => CanAdd(span, said) && Find(rows, span, said.Current, said) is null).ToList())
                {
                    rows.Add(NewOccurrence(subject, span, said.Current));
                    about.Add(rows[^1]);
                }
                // A repeat whose days have no run and get none keeps the one it is bound to.
                target = about.FirstOrDefault() ?? (spans.Count == 0 ? ByYear(rows, editionYear)
                    : said.IsRepeat ? Changes.Live(rows).FirstOrDefault(row => row.Id == said.Current.OccurrenceId) : null);
                about.RemoveAll(row => !CanChange(row, said.Current));
                break;

            case "update":
                updates = [.. (answer.Relation?.Updates ?? []).Select(update => update.ToString().ToLowerInvariant()).Distinct()];
                bool isMoving = said.Current.IsMoving;
                ConfirmNamed(rows, said, postId);
                about = isMoving ? MoveRuns(subject, rows, said, postId) : [];
                target = about.FirstOrDefault() ?? Target(rows, said, isStrict: !isMoving);
                if (target is null && spans.Count > 0 && CanAdd(Main(said.Current), said))
                    rows.Add(target = NewOccurrence(subject, Main(said.Current), said.Current));
                if (said.Current.Status != OccurrenceStatus.Postponed)
                    about.AddRange(spans.Select(span => Find(rows, span, said.Current, said)).OfType<OccurrenceEntity>());
                if (target is not null)
                    about.Add(target);
                about.RemoveAll(row => !CanChange(row, said.Current));
                // An update about a run that passed, or one with no run ahead of it, changes nothing.
                if (about.Count > 0 || !Changes.Live(rows).Any(row => !row.IsPredicted))
                    foreach (var (update, key) in new[] { ("price", "prices"), ("registration", "registration"), ("deadline", "registration"), ("place", "place") })
                        if (updates.Contains(update))
                            Overwrite(subject.Facts, facts, key, rows, target, said, postId);
                SubjectJson.FillMissing(subject.Facts, facts);
                break;

            case "report":
                target = Target(rows, said, isStrict: true);
                if (target is null && spans.Count > 0)
                    rows.Add(target = NewOccurrence(subject, spans[0], said.Current));
                else if (target is { IsPredicted: true })
                    Confirm(target, spans.FirstOrDefault(span => HasOverlap(target, span)), said.Current.Place, postId);
                if (target is not null)
                    about.Add(target);
                SubjectJson.FillMissing(subject.Facts, facts);
                break;

            default:
                target = spans.Select(span => Find(rows, span, said.Current, said)).FirstOrDefault(match => match is not null)
                    ?? (spans.Count == 0 ? ByYear(rows, editionYear) : null)
                    ?? rows.FirstOrDefault(row => row.Id == said.Current.OccurrenceId && !Changes.IsRemoved(row) && IsOfEdition(row, editionYear));
                break;
        }

        return (target, updates, about);
    }

    private async Task<SubjectResolveOutcome> ListingAsync(SubjectPost post, ExtractListingAnswer answer, string role,
        IReadOnlyList<PostTagsDomain> domains, CancellationToken ct)
    {
        var ad = ListingFactsOf(answer);
        var bindings = await PostgresSubjectRepository.ReadBindingsAsync(connection, transaction, post.PostId, ListingUseCase, ct);
        var bound = bindings.Select(binding => binding.SubjectId).ToHashSet();
        Guid? linked = bindings.FirstOrDefault()?.SubjectId
            ?? await PostgresSubjectRepository.ReadListingByLinkAsync(connection, transaction, post.ContentSourceId, post.ExternalKey, post.PostId, ct);

        SubjectEntity? subject = null;
        bool created = false, sameAuthor = false;
        decimal confidence = 1m;
        if (linked is { } id && await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, id, ct) is { MergedInto: null } existing)
        {
            subject = existing;
            sameAuthor = true;
        }
        else
        {
            var apart = await PostgresSubjectRepository.ReadKeptApartAsync(connection, transaction, bound, ct);
            var candidates = (await PostgresSubjectRepository.ReadListingCandidatesAsync(connection, transaction, ad.OfferType,
                    Nullable(SubjectNames.PlaceKey(ad.City)), ct))
                .Where(candidate => !apart.Contains(candidate.Id) && HasDomainOverlap(domains, candidate.PrimaryDomain)).ToList();
            var authored = await PostgresSubjectRepository.ReadAuthoredAsync(connection, transaction, candidates.Select(candidate => candidate.Id).ToArray(),
                post.AuthorKey, ct);
            var scored = candidates
                .Select(candidate => new Candidate(candidate, [], ListingIdentity.Score(ad, ListingFactsOf(candidate.Facts),
                    authored.Contains(candidate.Id), options)))
                .Where(candidate => candidate.Score > 0).ToList();
            var decision = Decide(scored, bound);

            if (decision.Type is DecisionType.Weak or DecisionType.Ambiguous)
                return await UnsureAsync(post, ListingUseCase, "match", decision.Type == DecisionType.Weak ? "weak-match" : "ambiguous",
                    decision.Candidate!.Subject.Id, Confidence(decision.Candidate.Score), ct);

            if (decision.Type == DecisionType.Create)
            {
                created = true;
                subject = NewSubject(post, SubjectConstants.ListingType, Clean(answer.Title) ?? ad.CategoryPath.LastOrDefault() ?? "Listing", domains);
            }
            else
            {
                subject = decision.Candidate!.Subject;
                sameAuthor = authored.Contains(subject.Id);
                confidence = Confidence(decision.Candidate.Score);
            }
        }
        var before = created ? null : SubjectEventLog.Take(subject, []);
        subject.PrimaryDomain ??= Primary(domains);

        string effective = role is "mention" or "unsure" ? role : !created && sameAuthor ? "update" : "announcement";
        List<(Guid PostId, JsonObject Offer)> offers = created ? [] : await PostgresSubjectRepository.ReadOffersAsync(connection, transaction, subject.Id, ct);
        var offer = effective is "announcement" or "update" ? Offer(post, answer) : null;
        var updates = new List<string>();
        if (effective == "update")
        {
            var previous = offers.LastOrDefault(row => row.PostId == post.PostId).Offer
                ?? offers.LastOrDefault(row => post.AuthorKey is not null && SubjectJson.Text(row.Offer, "authorKey") == post.AuthorKey).Offer;
            if (previous is not null && !SubjectJson.IsSame(previous["price"], offer!["price"]))
                updates.Add("price");
            if (role == "update")
                updates.AddRange((answer.Relation?.Updates ?? []).Select(update => update.ToString().ToLowerInvariant()));
            SubjectStatus? status = answer.Relation?.Status switch
            {
                RelationStatus.SoldOut => SubjectStatus.Sold,
                RelationStatus.Withdrawn => SubjectStatus.Withdrawn,
                _ => null,
            };
            if (status is { } changed && subject.Status != changed)
            {
                subject.Status = changed;
                updates.Add("status");
            }
            updates = [.. updates.Distinct()];
        }
        SubjectJson.FillMissing(subject.Facts, ListingFactsJson(answer));
        if (offer is not null)
        {
            offers.RemoveAll(row => row.PostId == post.PostId);
            offers.Add((post.PostId, offer));
        }
        subject.Facts["priceSpread"] = Spread(offers);
        SubjectEntityRules.Seen(subject, post);

        await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, subject, now, ct);
        var left = await PostgresSubjectRepository.BindAsync(connection, transaction, post, ListingUseCase, subject.Id, null, effective, updates, offer,
            confidence, now, ct);
        await SubjectEventLog.AppendAsync(connection, transaction, SubjectEventLog.Diff(before, subject, [], post.PostId, now, Changes), ct);
        foreach (var subjectId in left)
            await LeaveAsync(post, subjectId, ct);

        return new SubjectResolveOutcome
        {
            UseCase = ListingUseCase, Outcome = created ? "created" : "bound", SubjectId = subject.Id, Role = effective, Updates = updates,
            Confidence = confidence,
        };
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
            && SubjectCadence.Predict(last.Starts, estimate.Cadence, Today) is { } next)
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

    /// <summary>Matches an overlapping occurrence first; disjoint stated spans stay separate occurrences.</summary>
    internal OccurrenceEntity? Match(IEnumerable<OccurrenceEntity> rows, EventSpan span, int? editionYear)
    {
        var live = Changes.Live(rows).ToList();
        var exact = Closest(live.Where(row => SubjectDates.HasOverlap(row.Starts, SubjectEntityRules.Last(row), span.Starts, span.Last, 0)), span);

        if (exact is not null)
            return exact;

        var uncertain = live.Where(row => row.Certainty != "stated" || span.Certainty != "stated").ToList();
        return Closest(uncertain.Where(row => HasOverlap(row, span)), span) ?? ByYear(uncertain, editionYear);
    }

    private static OccurrenceEntity? Closest(IEnumerable<OccurrenceEntity> rows, EventSpan span) =>
        rows.OrderBy(row => row.IsPredicted)
            .ThenBy(row => Math.Abs(row.Starts.DayNumber - span.Starts.DayNumber))
            .ThenBy(row => Math.Abs(SubjectEntityRules.Last(row).DayNumber - span.Last.DayNumber)).FirstOrDefault();

    private bool HasOverlap(OccurrenceEntity row, EventSpan span) =>
        SubjectDates.HasOverlap(row.Starts, SubjectEntityRules.Last(row), span.Starts, span.Last, options.EventDateWindowDays);

    private OccurrenceEntity? ByYear(IEnumerable<OccurrenceEntity> rows, int? year)
    {
        if (year is null)
            return null;

        var edition = OfEdition(Changes.Live(rows), year);
        return edition.Count == 1 ? edition[0] : null;
    }

    /// <summary>Returns the runs of a stated edition year: those it names, else those that last into it.</summary>
    private static List<OccurrenceEntity> OfEdition(IEnumerable<OccurrenceEntity> rows, int? year)
    {
        var edition = rows.Where(row => IsOfEdition(row, year)).ToList();
        var named = edition.Where(row => Year(row) == year).ToList();
        return named.Count > 0 ? named : edition;
    }

    /// <summary>Whether an occurrence is the edition of a stated year; no stated year rules none out.</summary>
    /// <remarks>A run that keeps its default label, its start year, is the edition of every year it touches.</remarks>
    private static bool IsOfEdition(OccurrenceEntity row, int? year) => year is null || Year(row) == year
        || Year(row) == row.Starts.Year && year > row.Starts.Year && year <= SubjectEntityRules.Last(row).Year;

    private static int Year(OccurrenceEntity row) => SubjectNames.Year(row.Label) ?? row.Starts.Year;

    /// <summary>Finds the run an update or report is about, by dates or name, else the nearest to the post's date.</summary>
    /// <param name="rows">The event's occurrences.</param>
    /// <param name="said">What the event's live posts state.</param>
    /// <param name="isStrict">Whether a stated date that no run has is a run of its own.</param>
    private OccurrenceEntity? Target(List<OccurrenceEntity> rows, EventStatements said, bool isStrict)
    {
        bool isReport = said.Current.Role == "report";
        var (spans, editionYear) = (said.Current.Spans, said.Current.EditionYear);
        // A repeat stays with its run: a run other posts added since is no news of this one.
        var held = said.IsRepeat ? Changes.Live(rows).FirstOrDefault(row => row.Id == said.Current.OccurrenceId) : null;
        if (held is not null || said.IsRepeat && spans.Count == 0)
            return held;

        // A report of the days a run was moved off is about those days, not about the moved run.
        var named = spans.Select(span => isReport ? Match(rows, span, editionYear) : Find(rows, span, said.Current, said)).OfType<OccurrenceEntity>().ToList();
        var matched = named.FirstOrDefault(row => row.Id == said.Current.OccurrenceId) ?? named.FirstOrDefault()
            ?? (spans.Count == 0 ? ByYear(rows.Where(row => !row.IsPredicted), editionYear) ?? ByYear(rows, editionYear) : null);

        if (matched is not null || isStrict && spans.Any(span => span.IsStated))
            return matched;

        // A post that names its edition year never falls back to a run of another year.
        var edition = Changes.Live(rows).Where(row => IsOfEdition(row, editionYear)).ToList();
        var bound = edition.FirstOrDefault(row => row.Id == said.Current.OccurrenceId);

        if (bound is not null)
            return bound;

        var reference = spans.Count > 0 ? spans[0].Starts : said.Current.ToldOn;
        var real = OfEdition(edition.Where(row => !row.IsPredicted && IsWithinUpdateWindow(row, reference)), editionYear);

        if (isReport)
            return real.Where(row => row.Starts <= reference && row.Status != OccurrenceStatus.Cancelled).MaxBy(row => row.Starts);

        return spans.Count == 0 ? real.Where(row => SubjectEntityRules.Last(row) >= reference).MinBy(row => row.Starts)
            : real.Where(row => IsAhead(row) && row.Status is not (OccurrenceStatus.Held or OccurrenceStatus.Cancelled))
                .MinBy(row => Math.Abs(row.Starts.DayNumber - reference.DayNumber));
    }

    private bool IsWithinUpdateWindow(OccurrenceEntity row, DateOnly date) => Math.Abs(row.Starts.DayNumber - date.DayNumber) <= options.UpdateWindowDays;

    /// <summary>Makes a predicted run whose days an update states a real one, on the closest of them.</summary>
    private void ConfirmNamed(List<OccurrenceEntity> rows, EventStatements said, Guid postId)
    {
        if (said.IsRepeat)
            return;

        foreach (var guess in Changes.Live(rows).Where(row => row.IsPredicted).ToList())
            if (said.Current.Spans.Where(span => Find(rows, span, said.Current, said) == guess)
                    .MinBy(span => Math.Abs(span.Starts.DayNumber - guess.Starts.DayNumber)) is { } named)
                Confirm(guess, named, said.Current.Place, postId);
    }

    /// <summary>Turns a predicted occurrence real with the post's dates and place.</summary>
    private void Confirm(OccurrenceEntity row, EventSpan? span, JsonObject? place, Guid postId)
    {
        SubjectEntityRules.Record(row, Changes, "predicted", SubjectEntityRules.Dates(row), span is null ? null : Dates(span), postId, now);
        row.IsPredicted = false;
        row.Place = place;
        if (span is not null)
            SetDates(row, span);
    }

    private void MoveDates(OccurrenceEntity row, EventSpan span, Guid? postId)
    {
        SubjectEntityRules.Record(row, Changes, "dates", SubjectEntityRules.Dates(row), Dates(span), postId, now);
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

    private void SetStatus(OccurrenceEntity row, OccurrenceStatus status, Guid? postId)
    {
        SubjectEntityRules.Record(row, Changes, "status", SubjectJson.Wire(row.Status), SubjectJson.Wire(status), postId, now);
        row.Status = status;
    }

    private void Overwrite(JsonObject facts, JsonObject incoming, string key, List<OccurrenceEntity> rows, OccurrenceEntity? target,
        EventStatements said, Guid postId)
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

        if (target is not null && !Earlier(target, $"facts.{key}").Any(was => SubjectJson.IsSame(was, previous)))
            SubjectEntityRules.Record(target, Changes, $"facts.{key}", previous, value, postId, now);
        facts[key] = value.DeepClone();
    }

    private OccurrenceEntity NewOccurrence(SubjectEntity subject, EventSpan span, EventStatement by)
    {
        var occurrence = new OccurrenceEntity
        {
            Id = Guid.CreateVersion7(now), SubjectId = subject.Id,
            Label = Label(by.Answer!.EditionLabel) ?? span.Starts.Year.ToString(CultureInfo.InvariantCulture),
            Starts = span.Starts, Ends = span.Ends, Precision = span.Precision, Certainty = span.Certainty, Status = by.Status ?? Status(by.Answer.Status),
            Place = by.Place,
        };
        Changes.Add(occurrence);

        return occurrence;
    }

    private static string? Label(string? editionLabel) => SubjectJson.Clip(Clean(editionLabel), 40);

    private Decision Decide(List<Candidate> scored, HashSet<Guid> bound)
    {
        var ordered = scored.OrderByDescending(candidate => candidate.Score).ThenByDescending(candidate => bound.Contains(candidate.Subject.Id))
            .ThenByDescending(candidate => candidate.Subject.LastSeenAt).ToList();

        if (ordered.Count == 0 || ordered[0].Score < options.CandidateFloor)
            return new(DecisionType.Create, null);

        var best = ordered[0];

        if (best.Score < options.MinMatchConfidence)
            return new(DecisionType.Weak, best);

        var close = ordered.Where(candidate => candidate.Score >= options.MinMatchConfidence
            && best.Score - candidate.Score < options.AmbiguityMargin).ToList();

        if (close.FirstOrDefault(candidate => bound.Contains(candidate.Subject.Id)) is { } sticky)
            return new(DecisionType.Bind, sticky);

        return close.Count > 1 ? new(DecisionType.Ambiguous, best) : new(DecisionType.Bind, best);
    }

    private async Task<SubjectResolveOutcome> UnsureAsync(SubjectPost post, string useCase, string field, string reason, Guid? candidate,
        decimal? confidence, CancellationToken ct)
    {
        await PostgresSubjectRepository.FlagAsync(connection, transaction, post, useCase, field, reason, candidate, confidence, now, ct);

        return new SubjectResolveOutcome { UseCase = useCase, Outcome = "unsure", SubjectId = candidate, Confidence = confidence, Reason = reason };
    }

    private SubjectEntity NewSubject(SubjectPost post, string type, string name, IReadOnlyList<PostTagsDomain> domains)
    {
        string canonical = SubjectJson.Clip(name.Trim(), 300)!;
        return new SubjectEntity
        {
            Id = Guid.CreateVersion7(now), SubjectType = type, Name = canonical, NameKey = SubjectNames.Key(canonical),
            PrimaryDomain = Primary(domains), FirstSeenAt = post.FirstSeenAt, LastSeenAt = post.LastUpdatedAt,
        };
    }

    /// <summary>Returns the keys of the names an answer gives the event.</summary>
    private static string[] Keys(ExtractEventAnswer answer) =>
        [.. new[] { SubjectNames.Key(Clean(answer.Name?.En)), SubjectNames.Key(Clean(answer.Name?.Original)) }.Where(key => key.Length > 0).Distinct()];

    /// <summary>Returns the dates an answer's occurrences state; one without a readable date states none.</summary>
    /// <remarks>Stated days that share a day are one run's, from the first of them to the last.</remarks>
    internal static List<EventSpan> Spans(IReadOnlyList<EventOccurrence>? occurrences)
    {
        var spans = new List<EventSpan>();
        foreach (var occurrence in occurrences ?? [])
        {
            if (occurrence is null)
                continue;

            string precision = occurrence.PrecisionLevel.ToString().ToLowerInvariant();

            if (SubjectDates.Parse(occurrence.Starts, precision) is not { } starts)
                continue;

            var ends = SubjectDates.Parse(occurrence.Ends, precision);
            if (ends is { } end && end < starts)
                ends = null;
            Join(spans, new(starts, ends, precision, occurrence.CertaintyType == DateCertaintyType.Stated ? "stated" : "estimated"));
        }

        return spans;
    }

    /// <summary>Adds a span, made one with each it shares a stated day with; a month or a year stays apart.</summary>
    private static void Join(List<EventSpan> spans, EventSpan span)
    {
        int at = spans.Count;
        for (int index = spans.Count - 1; index >= 0; index--)
        {
            var other = spans[index];
            if (!HasDays(span) || !HasDays(other) || !HasOverlap(span, other))
                continue;

            var starts = other.Starts < span.Starts ? other.Starts : span.Starts;
            var last = other.Last > span.Last ? other.Last : span.Last;
            var precision = Rank(other.Precision) < Rank(span.Precision) ? other.Precision : span.Precision;
            span = new(starts, last > starts ? last : null, precision, span.Certainty);
            spans.RemoveAt(at = index);
        }
        spans.Insert(at, span);
    }

    /// <summary>Whether a span states days, as a source wrote them.</summary>
    private static bool HasDays(EventSpan span) => span.IsStated && Rank(span.Precision) >= DayRank;

    private static JsonObject Dates(EventSpan span) => new()
    {
        ["starts"] = SubjectDates.Format(span.Starts), ["ends"] = span.Ends is { } ends ? SubjectDates.Format(ends) : null,
        ["precision"] = span.Precision, ["certainty"] = span.Certainty,
    };

    /// <summary>Ranks a date's precision, finer higher; <see cref="DayRank"/> is a day.</summary>
    private static int Rank(string precision) => precision switch
    {
        "year" => 0,
        "month" => 1,
        "day" => DayRank,
        _ => DayRank + 1,
    };

    /// <summary>Returns the occurrence status an answer's status names.</summary>
    internal static OccurrenceStatus Status(EventStatus status) => status switch
    {
        EventStatus.Scheduled => OccurrenceStatus.Scheduled,
        EventStatus.Cancelled => OccurrenceStatus.Cancelled,
        EventStatus.Postponed => OccurrenceStatus.Postponed,
        EventStatus.Held => OccurrenceStatus.Held,
        _ => OccurrenceStatus.Unknown,
    };

    /// <summary>Returns the event's facts without occurrences, relation, flags, status or evidence quotes.</summary>
    private static JsonObject EventFacts(ExtractEventAnswer answer)
    {
        var facts = JsonSerializer.SerializeToNode(answer, EvidenceWire.Options) as JsonObject ?? new JsonObject();
        foreach (var key in new[] { "occurrences", "relation", "flags", "status", "editionLabel" })
            facts.Remove(key);
        if (answer.Languages is { Count: > 0 } languages)
            facts["languages"] = JsonSerializer.SerializeToNode(languages.Select(language => language.Code));
        StripEvidence(facts);
        return facts;
    }

    /// <summary>Returns an answer's place as an occurrence keeps it, or null when it names nothing.</summary>
    internal static JsonObject? PlaceOf(EventPlace? place)
    {
        if (place is null || Clean(place.Venue) is null && Clean(place.City) is null && Clean(place.Country) is null)
            return null;

        return new JsonObject { ["venue"] = Clean(place.Venue), ["city"] = Clean(place.City), ["country"] = Clean(place.Country) };
    }

    private static ListingFacts ListingFactsOf(ExtractListingAnswer answer) => new()
    {
        OfferType = Offer(answer.OfferType), CategoryPath = answer.CategoryPath ?? [], City = Clean(answer.Location?.City),
        District = Clean(answer.Location?.District), Rooms = answer.Item?.Rooms, AreaM2 = answer.Item?.AreaM2?.Total, Floor = answer.Item?.Floor,
        Floors = answer.Item?.Floors, Building = Clean(answer.Item?.Building), YearBuilt = answer.Item?.YearBuilt,
        Prices = answer.Price is { BasisType: null } price
            ? [new ListingPrice(price.Amount, CurrencyCode(price.CurrencyType), PeriodName(price.PeriodType))] : [],
    };

    /// <summary>Reads a listing's merged facts and its offers' price range back into comparable facts.</summary>
    internal static ListingFacts ListingFactsOf(JsonObject facts)
    {
        var prices = new List<ListingPrice>();
        if (facts["priceSpread"] is JsonArray spread)
            foreach (var band in spread)
                foreach (var bound in new[] { "min", "max" })
                    if (SubjectJson.Number(band, bound) is { } amount)
                        prices.Add(new(amount, SubjectJson.Text(band, "currency"), SubjectJson.Text(band, "period")));

        return new ListingFacts
        {
            OfferType = SubjectJson.Text(facts, "offerType"),
            CategoryPath = facts["categoryPath"] is JsonArray path ? [.. path.Select(step => step?.GetValue<string>()).OfType<string>()] : [],
            City = SubjectJson.Text(facts, "location", "city"), District = SubjectJson.Text(facts, "location", "district"),
            Rooms = (int?)SubjectJson.Number(facts, "item", "rooms"), AreaM2 = SubjectJson.Number(facts, "item", "areaM2"),
            Floor = (int?)SubjectJson.Number(facts, "item", "floor"), Floors = (int?)SubjectJson.Number(facts, "item", "floors"),
            Building = SubjectJson.Text(facts, "item", "building"), YearBuilt = (int?)SubjectJson.Number(facts, "item", "yearBuilt"),
            Prices = prices,
        };
    }

    private static JsonObject ListingFactsJson(ExtractListingAnswer answer)
    {
        var item = answer.Item;
        var facts = new JsonObject
        {
            ["title"] = Clean(answer.Title),
            ["offerType"] = Offer(answer.OfferType),
            ["categoryPath"] = new JsonArray([.. (answer.CategoryPath ?? []).Select(step => (JsonNode?)JsonValue.Create(step))]),
            ["location"] = new JsonObject
            {
                ["district"] = Clean(answer.Location?.District), ["city"] = Clean(answer.Location?.City),
                ["cityKey"] = Nullable(SubjectNames.PlaceKey(answer.Location?.City)),
            },
            ["item"] = new JsonObject
            {
                ["rooms"] = item?.Rooms, ["areaM2"] = item?.AreaM2?.Total, ["floor"] = item?.Floor, ["floors"] = item?.Floors,
                ["building"] = Clean(item?.Building), ["yearBuilt"] = item?.YearBuilt,
            },
            ["price"] = answer.Price is { BasisType: null } ? Price(answer.Price) : null,
        };
        if (answer.PropertyType is { } kind && kind != ListingType.Unsure)
            facts["propertyType"] = Wire(kind);
        if (answer.Space is { } space)
            facts["space"] = new JsonObject
            {
                ["use"] = space.UseType is { } use ? Wire(use) : null,
                ["level"] = space.Level is { } level ? Wire(level) : null,
                ["commercialType"] = space.CommercialType is { } commercial ? Wire(commercial) : null,
            };

        return facts;
    }

    private static JsonObject Offer(SubjectPost post, ExtractListingAnswer answer) => new()
    {
        ["authorKind"] = Wire(answer.Author?.Type ?? ListingAuthorType.Unknown),
        ["authorKey"] = post.AuthorKey,
        ["price"] = Price(answer.Price),
        ["link"] = post.Url,
        ["contentSourceId"] = post.ContentSourceId?.ToString("D"),
        ["contentSource"] = post.ContentSource,
        ["externalKey"] = post.ExternalKey,
        ["firstSeenAt"] = post.FirstSeenAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
    };

    private static JsonObject? Price(ListingAsk? ask)
    {
        if (ask is null)
            return null;

        var price = new JsonObject { ["amount"] = ask.Amount, ["currency"] = CurrencyCode(ask.CurrencyType), ["period"] = PeriodName(ask.PeriodType) };
        if (ask.BasisType is { } basis)
            price["basis"] = Wire(basis);

        return price;
    }

    /// <summary>Computes the price spread over each author's latest offer, per currency and period.</summary>
    internal static JsonArray Spread(IEnumerable<(Guid PostId, JsonObject Offer)> offers)
    {
        var latest = offers.GroupBy(row => SubjectJson.Text(row.Offer, "authorKey") ?? row.PostId.ToString("D")).Select(group => group.Last().Offer);
        var bands = latest
            .Where(offer => SubjectJson.Text(offer, "price", "basis") is null)
            .Select(offer => (Amount: SubjectJson.Number(offer, "price", "amount"), Currency: SubjectJson.Text(offer, "price", "currency"),
                Period: SubjectJson.Text(offer, "price", "period")))
            .Where(price => price.Amount is > 0)
            .GroupBy(price => (price.Currency, price.Period))
            .OrderBy(group => group.Key.Currency, StringComparer.Ordinal).ThenBy(group => group.Key.Period, StringComparer.Ordinal);
        return new JsonArray([.. bands.Select(group => (JsonNode?)new JsonObject
        {
            ["currency"] = group.Key.Currency, ["period"] = group.Key.Period, ["min"] = group.Min(price => price.Amount),
            ["max"] = group.Max(price => price.Amount), ["offers"] = group.Count(),
        })]);
    }

    private static string? Offer(ListingOfferType type) => type == ListingOfferType.Unsure ? null : Wire(type);

    /// <summary>Names a price's currency as the facts keep it (<c>USD</c>, <c>UZS</c>); unsure has none.</summary>
    private static string? CurrencyCode(ListingCurrencyType currency) => currency switch
    {
        ListingCurrencyType.Usd => "USD",
        ListingCurrencyType.Uzs => "UZS",
        _ => null,
    };

    /// <summary>Names a rent price's period as the answer writes it; none and an unsure period read as none.</summary>
    private static string? PeriodName(ListingAskPeriodType? period) => period is { } named && named != ListingAskPeriodType.Unsure ? Wire(named) : null;

    /// <summary>Names an enum value as the answer writes it (<c>rent-or-sale</c>, <c>management-company</c>).</summary>
    internal static string Wire<T>(T value) where T : struct, Enum => JsonSerializer.SerializeToElement(value, EvidenceWire.Options).GetString()!;

    private static void StripEvidence(JsonNode? node)
    {
        if (node is JsonObject json)
        {
            json.Remove("evidence");
            foreach (var (_, value) in json.ToList())
                StripEvidence(value);
        }
        else if (node is JsonArray array)
            foreach (var value in array)
                StripEvidence(value);
    }

    /// <summary>Whether a subject shares a tier-1 domain with the post's nodes; unknown never rules out.</summary>
    internal static bool HasDomainOverlap(IReadOnlyList<PostTagsDomain> domains, string? primary)
    {
        if (string.IsNullOrEmpty(primary) || domains.Count == 0)
            return true;

        string top = Top(primary);
        return domains.Any(domain => Top(domain.Node) == top);
    }

    private static string Top(string node) => node.Split('/', 2)[0];

    private static string? Primary(IReadOnlyList<PostTagsDomain> domains) =>
        domains.FirstOrDefault(domain => domain.Primary)?.Node ?? domains.FirstOrDefault()?.Node;

    private static decimal Confidence(double score) => Math.Round((decimal)Math.Clamp(score, 0, 1), 3, MidpointRounding.AwayFromZero);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? Nullable(string value) => value.Length == 0 ? null : value;

    private enum DecisionType { Create, Bind, Weak, Ambiguous }

    private sealed record Candidate(SubjectEntity Subject, List<OccurrenceEntity> Occurrences, double Score);

    private sealed record Decision(DecisionType Type, Candidate? Candidate);
}
