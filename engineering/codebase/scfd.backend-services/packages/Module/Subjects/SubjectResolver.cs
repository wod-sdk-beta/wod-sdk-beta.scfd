using System.Text.Json.Nodes;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Binds a post's extraction answers to subjects in the caller's transaction and subjects lock.</summary>
/// <remarks>Described in <c>engineering/development/subjects.md</c>.</remarks>
internal sealed class SubjectResolver(
    NpgsqlConnection connection,
    NpgsqlTransaction transaction,
    SubjectOptions options,
    DateTimeOffset now)
{
    private const string EventUseCase = PostExtractionConstants.EventUseCase;
    private const string ListingUseCase = PostExtractionConstants.ListingUseCase;

    /// <summary>Gets the rules for the runs of an event as of today.</summary>
    internal EventRuns Runs { get; } = new(options, now, DateOnly.FromDateTime(now.UtcDateTime), new OccurrenceChanges());

    /// <summary>Gets the occurrences this resolver added, changed and removed.</summary>
    internal OccurrenceChanges Changes => Runs.Changes;

    /// <summary>Resolves one answer of the post, with a model's advice on an event's identity, if any.</summary>
    internal async Task<SubjectResolveOutcome> ResolveAsync(
        SubjectPost post,
        SubjectAnswer answer,
        IReadOnlyList<PostTagsDomain> domains,
        EventMatchSuggestion? advice,
        CancellationToken ct)
    {
        if (answer.UseCase == EventUseCase && PostExtractionDefinitions.Parse<ExtractEventAnswer>(answer.Json) is { } eventAnswer)
            return await EventAsync(post, eventAnswer, answer, domains, advice, ct);
        if (answer.UseCase == ListingUseCase && PostExtractionDefinitions.Parse<ExtractListingAnswer>(answer.Json) is { } listingAnswer)
            return await ListingAsync(post, listingAnswer, answer.Role, domains, ct);

        return new SubjectResolveOutcome { UseCase = answer.UseCase, Outcome = "unsure", Reason = "answer-unreadable" };
    }

    private async Task<SubjectResolveOutcome> EventAsync(
        SubjectPost post,
        ExtractEventAnswer answer,
        SubjectAnswer saved,
        IReadOnlyList<PostTagsDomain> domains,
        EventMatchSuggestion? advice,
        CancellationToken ct)
    {
        string role = saved.Role;
        string? english = SubjectJson.Clean(answer.Name?.En), original = SubjectJson.Clean(answer.Name?.Original);
        string[] keys = EventAnswerMapper.Keys(answer);

        if (keys.Length == 0)
            return await UnsureAsync(post, EventUseCase, "name", "no-name", null, null, ct);

        var (decision, bindings, apart) = await MatchEventAsync(post, answer, keys, EventSpans.Read(answer.Occurrences),
            SubjectNames.Year(answer.EditionLabel), domains, ct);
        if (advice is not null && decision.Type != SubjectDecisionType.Bind
            && post.ContentHash.AsSpan().SequenceEqual(advice.ContentHash) && saved.UpdatedAt == advice.AnswerUpdatedAt)
        {
            if (advice.Decision is { Decision: "link", SubjectId: { } id } && !apart.Contains(id)
                && await ReadConfirmedCandidateAsync(id, advice.SubjectUpdatedAt, ct) is { } candidate)
                decision = new(SubjectDecisionType.Bind, candidate);
            else if (advice.Decision.Decision == "create")
                decision = new(SubjectDecisionType.Create, null);
            else if (advice.Decision.Decision == "review" || advice.Decision.Decision == "link")
                return await UnsureAsync(post, EventUseCase, "match", "needs-event-review", advice.Decision.SubjectId, null, ct);
        }

        if (decision.Type == SubjectDecisionType.Create && role is "mention" or "unsure")
            return await UnsureAsync(post, EventUseCase, "match", "mention-without-event", null, null, ct);
        if (decision.Type is SubjectDecisionType.Weak or SubjectDecisionType.Ambiguous)
            return await UnsureAsync(post, EventUseCase, "match", decision.Type == SubjectDecisionType.Weak ? "weak-match" : "ambiguous",
                decision.Candidate!.Subject.Id, SubjectMatching.Confidence(decision.Candidate.Score), ct);

        bool created = decision.Type == SubjectDecisionType.Create;
        var subject = created ? NewSubject(post, SubjectConstants.EventType, english ?? original!, domains) : decision.Candidate!.Subject;
        List<OccurrenceEntity> rows = created ? [] : decision.Candidate!.Occurrences;
        var before = created ? null : SubjectEventLog.Take(subject, rows);
        SubjectEntityRules.AddAlias(subject, english);
        SubjectEntityRules.AddAlias(subject, original);
        subject.PrimaryDomain ??= Primary(domains);

        var said = await ReadStatementsAsync(post, answer, saved, subject.Id, bindings.FirstOrDefault(row => row.SubjectId == subject.Id), ct);
        var (target, updates, bound) = new EventReplay(Runs).Tell(subject, rows, said);
        Runs.Recompute(subject, rows);
        if (target is not null && Changes.IsRemoved(target))
            target = null;
        SubjectEntityRules.Seen(subject, post);

        await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, subject, now, ct);
        await PostgresSubjectRepository.SaveOccurrenceRangeAsync(connection, transaction, rows, Changes, now, ct);
        decimal confidence = created ? 1m : SubjectMatching.Confidence(decision.Candidate!.Score);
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
    internal async Task<bool> CanBindEventAsync(
        SubjectPost post,
        ExtractEventAnswer answer,
        IReadOnlyList<PostTagsDomain> domains,
        CancellationToken ct)
    {
        var (decision, _, _) = await MatchEventAsync(post, answer, EventAnswerMapper.Keys(answer), EventSpans.Read(answer.Occurrences),
            SubjectNames.Year(answer.EditionLabel), domains, ct);
        return decision.Type == SubjectDecisionType.Bind;
    }

    /// <summary>Scores the events near an answer and picks one, with the post's bindings and kept-apart ids.</summary>
    private async Task<(SubjectDecision Decision, List<SubjectBinding> Bindings, HashSet<Guid> Apart)> MatchEventAsync(
        SubjectPost post,
        ExtractEventAnswer answer,
        string[] keys,
        List<EventSpan> spans,
        int? editionYear,
        IReadOnlyList<PostTagsDomain> domains,
        CancellationToken ct)
    {
        string cityKey = SubjectNames.PlaceKey(answer.Place?.City);
        var bindings = await PostgresSubjectRepository.ReadBindingsAsync(connection, transaction, post.PostId, EventUseCase, ct);
        var bound = bindings.Select(binding => binding.SubjectId).ToHashSet();
        var apart = await PostgresSubjectRepository.ReadKeptApartAsync(connection, transaction, bound, ct);

        var scored = new List<SubjectCandidate>();
        foreach (var (candidate, nameScore) in await PostgresSubjectRepository.ReadEventCandidatesAsync(connection, transaction, keys,
                     options.CandidateFloor, ct))
        {
            if (apart.Contains(candidate.Id) || !SubjectMatching.HasDomainOverlap(domains, candidate.PrimaryDomain))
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
            if (spans.Any(span => Runs.Match(occurrences, span, editionYear) is not null))
                score += 0.1;
            scored.Add(new(candidate, occurrences, score));
        }

        return (SubjectMatching.Decide(scored, bound, options), bindings, apart);
    }

    /// <summary>Reads the event a model linked, unless it changed since the model was asked.</summary>
    private async Task<SubjectCandidate?> ReadConfirmedCandidateAsync(
        Guid candidateId,
        DateTimeOffset? version,
        CancellationToken ct)
    {
        if (version is not { } stamp || !await PostgresSubjectRepository.IsEventUnchangedAsync(connection, transaction, candidateId, stamp, ct)
            || await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, candidateId, ct) is not { } subject)
            return null;

        return new(subject, await PostgresSubjectRepository.ReadOccurrencesAsync(connection, transaction, candidateId, ct), options.MinMatchConfidence);
    }

    /// <summary>Reads what the post states now and before, and what the event's other live posts state.</summary>
    private async Task<EventStatements> ReadStatementsAsync(
        SubjectPost post,
        ExtractEventAnswer answer,
        SubjectAnswer saved,
        Guid subjectId,
        SubjectBinding? binding,
        CancellationToken ct)
    {
        bool isSameText = binding is not null && binding.ContentHash.AsSpan().SequenceEqual(post.ContentHash);
        var earlier = EventStatement.ToldEarlier(post.PostId, binding?.OccurrenceId, post.Telling, post.FirstSeenAt, post.PostedAt);
        var told = EventStatement.Told(post.PostId, binding?.OccurrenceId, saved.Role, answer, post.Telling);

        return new(told.After(isSameText ? null : earlier) with { WasAway = binding is { WasAway: true } },
            binding is not null, isSameText && saved.UpdatedAt <= binding!.UpdatedAt,
            await PostgresSubjectRepository.ReadStatementsAsync(connection, transaction, subjectId, post.PostId, ct)) { Earlier = told.After(earlier).Previous };
    }

    private async Task<SubjectResolveOutcome> ListingAsync(
        SubjectPost post,
        ExtractListingAnswer answer,
        string role,
        IReadOnlyList<PostTagsDomain> domains,
        CancellationToken ct)
    {
        var ad = ListingFactsMapper.FactsOf(answer);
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
            var candidates = (await PostgresSubjectRepository.ReadListingCandidatesAsync(connection, transaction, ad, options, ct))
                .Where(candidate => !apart.Contains(candidate.Id) && SubjectMatching.HasDomainOverlap(domains, candidate.PrimaryDomain)).ToList();
            var authored = await PostgresSubjectRepository.ReadAuthoredAsync(connection, transaction, candidates.Select(candidate => candidate.Id).ToArray(),
                post.AuthorKey, ct);
            var scored = candidates
                .Select(candidate => new SubjectCandidate(candidate, [], ListingIdentity.Score(ad, ListingFactsMapper.FactsOf(candidate.Facts),
                    authored.Contains(candidate.Id), options)))
                .Where(candidate => candidate.Score > 0).ToList();
            var decision = SubjectMatching.Decide(scored, bound, options);

            if (decision.Type is SubjectDecisionType.Weak or SubjectDecisionType.Ambiguous)
                return await UnsureAsync(post, ListingUseCase, "match", decision.Type == SubjectDecisionType.Weak ? "weak-match" : "ambiguous",
                    decision.Candidate!.Subject.Id, SubjectMatching.Confidence(decision.Candidate.Score), ct);

            if (decision.Type == SubjectDecisionType.Create)
            {
                created = true;
                subject = NewSubject(post, SubjectConstants.ListingType, SubjectJson.Clean(answer.Title) ?? ad.CategoryPath.LastOrDefault() ?? "Listing",
                    domains);
            }
            else
            {
                subject = decision.Candidate!.Subject;
                sameAuthor = authored.Contains(subject.Id);
                confidence = SubjectMatching.Confidence(decision.Candidate.Score);
            }
        }
        var before = created ? null : SubjectEventLog.Take(subject, []);
        subject.PrimaryDomain ??= Primary(domains);

        string effective = role is "mention" or "unsure" ? role : !created && sameAuthor ? "update" : "announcement";
        List<(Guid PostId, JsonObject Offer)> offers = created ? [] : await PostgresSubjectRepository.ReadOffersAsync(connection, transaction, subject.Id, ct);
        var offer = effective is "announcement" or "update" ? ListingFactsMapper.Offer(post, answer) : null;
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
        SubjectJson.FillMissing(subject.Facts, ListingFactsMapper.FactsJson(answer));
        if (offer is not null)
        {
            offers.RemoveAll(row => row.PostId == post.PostId);
            offers.Add((post.PostId, offer));
        }
        subject.Facts["priceSpread"] = ListingFactsMapper.Spread(offers);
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

    /// <summary>Brings an event's runs to what its live posts state, without the post that left it.</summary>
    /// <param name="subject">The event.</param>
    /// <param name="rows">Its occurrences.</param>
    /// <param name="leftBy">The post that left the event; none for a check of the stored state.</param>
    /// <param name="ct">The token that cancels the reads.</param>
    internal async Task SettleAsync(
        SubjectEntity subject,
        List<OccurrenceEntity> rows,
        Guid? leftBy,
        CancellationToken ct)
    {
        var others = await PostgresSubjectRepository.ReadStatementsAsync(connection, transaction, subject.Id, leftBy, ct);
        new EventSettlement(Runs).Settle(subject, rows,
            new(new(leftBy ?? Guid.Empty, null, "unsure", null, now, null), IsBound: false, IsRepeat: false, others), [], leftBy);
        Runs.Recompute(subject, rows);
    }

    /// <summary>Takes a post out of the subjects of a use case it no longer serves, and settles each.</summary>
    /// <returns>The subjects it left.</returns>
    internal async Task<IReadOnlyList<Guid>> LeaveAsync(
        SubjectPost post,
        string useCase,
        CancellationToken ct)
    {
        var left = await PostgresSubjectRepository.UnbindAsync(connection, transaction, post.PostId, useCase, now, ct);
        foreach (var subjectId in left)
            await LeaveAsync(post, subjectId, ct);

        return left;
    }

    /// <summary>Settles the event or listing a post left, in the feed as that post's change.</summary>
    private async Task LeaveAsync(
        SubjectPost post,
        Guid subjectId,
        CancellationToken ct)
    {
        if (await PostgresSubjectRepository.ReadSubjectAsync(connection, transaction, subjectId, ct) is not { MergedInto: null } subject)
            return;

        var rows = await PostgresSubjectRepository.ReadOccurrencesAsync(connection, transaction, subjectId, ct);
        var before = SubjectEventLog.Take(subject, rows);
        if (subject.SubjectType == SubjectConstants.EventType)
            await SettleAsync(subject, rows, post.PostId, ct);
        else
            subject.Facts["priceSpread"] = ListingFactsMapper.Spread(await PostgresSubjectRepository.ReadOffersAsync(connection, transaction, subjectId, ct));
        var events = SubjectEventLog.Diff(before, subject, rows, post.PostId, now, Changes);
        if (events.Count == 0)
            return;

        await PostgresSubjectRepository.SaveOccurrenceRangeAsync(connection, transaction, rows, Changes, now, ct);
        await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, subject, now, ct);
        await SubjectEventLog.AppendAsync(connection, transaction, events, ct);
    }

    private async Task<SubjectResolveOutcome> UnsureAsync(
        SubjectPost post,
        string useCase,
        string field,
        string reason,
        Guid? candidate,
        decimal? confidence,
        CancellationToken ct)
    {
        await PostgresSubjectRepository.FlagAsync(connection, transaction, post, useCase, field, reason, candidate, confidence, now, ct);

        return new SubjectResolveOutcome { UseCase = useCase, Outcome = "unsure", SubjectId = candidate, Confidence = confidence, Reason = reason };
    }

    private SubjectEntity NewSubject(
        SubjectPost post,
        string type,
        string name,
        IReadOnlyList<PostTagsDomain> domains)
    {
        string canonical = SubjectJson.Clip(name.Trim(), 300)!;
        return new SubjectEntity
        {
            Id = Guid.CreateVersion7(now), SubjectType = type, Name = canonical, NameKey = SubjectNames.Key(canonical),
            PrimaryDomain = Primary(domains), FirstSeenAt = post.FirstSeenAt, LastSeenAt = post.LastUpdatedAt,
        };
    }

    private static string? Primary(IReadOnlyList<PostTagsDomain> domains)
    {
        return domains.FirstOrDefault(domain => domain.Primary)?.Node ?? domains.FirstOrDefault()?.Node;
    }
}
