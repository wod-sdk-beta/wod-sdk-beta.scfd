using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Asks the advisor about an event the resolver cannot bind alone, if budget and sources allow.</summary>
/// <remarks>Described in <c>engineering/development/subjects.md</c> § Model assistance.</remarks>
internal static class SubjectMatchLookup
{
    /// <summary>Holds the share of a claim's lease one advice may take, its retries included.</summary>
    internal const double MaxLeaseShare = 0.75;

    /// <summary>Returns the advice for a post, or null when no model may be asked or none is needed.</summary>
    /// <param name="dataSource">The module's data source.</param>
    /// <param name="advisor">The advisor.</param>
    /// <param name="budget">The spend guard.</param>
    /// <param name="options">The subject options the resolver scores with.</param>
    /// <param name="clock">The clock the host answer is judged at.</param>
    /// <param name="timeProvider">The provider that times out the model call.</param>
    /// <param name="logger">The caller's logger.</param>
    /// <param name="postId">The post.</param>
    /// <param name="expectedHash">The content a queued row holds; none when an operator named the post.</param>
    /// <param name="ct">The token that cancels the call.</param>
    internal static async Task<EventMatchSuggestion?> AdviseAsync(
        NpgsqlDataSource dataSource,
        IEventMatchAdvisor advisor,
        IProcessingBudget budget,
        SubjectOptions options,
        IUtcClock clock,
        TimeProvider timeProvider,
        ILogger logger,
        Guid postId,
        byte[]? expectedHash,
        CancellationToken ct)
    {
        if (await budget.ReadAsync(ct) is { Status: BudgetStatus.Hard })
            return null;

        EventMatchEvidence evidence;
        EventMatchModel[] initial;
        SubjectPost post;
        SubjectAnswer answer;
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        await using (var connection = await dataSource.OpenConnectionAsync(ct))
        {
            if (await PostgresSubjectRepository.ReadPostAsync(connection, null, postId, ct) is not { IsCurrent: true } current
                || (expectedHash is not null && !expectedHash.AsSpan().SequenceEqual(current.ContentHash)))
                return null;

            post = current;
            // A post its tags rule out as an event only leaves its event, which needs no advice.
            var tags = await PostgresPostExtractionRepository.ReadTagsAsync(connection, null, postId, post.ContentHash, ct);
            if (tags is not null && PostExtractionConstants.RuledOutBy(tags.SubjectType).Contains(PostExtractionConstants.EventUseCase))
                return null;

            var answers = await PostgresSubjectRepository.ReadAnswersAsync(connection, null, postId, post.ContentHash, ct);
            var saved = answers.FirstOrDefault(row => row.UseCase == PostExtractionConstants.EventUseCase);

            if (saved is null || PostExtractionDefinitions.Parse<ExtractEventAnswer>(saved.Json) is not { } extract)
                return null;

            // Only an operator who names the post may send a manual source's text.
            var mode = await PostgresEventMatchRepository.ReadModeAsync(connection, postId, ct);
            if (mode != ModelProcessingModeType.Auto && (expectedHash is not null || mode != ModelProcessingModeType.Manual))
                return null;

            if (await CanResolveAloneAsync(connection, options, clock.UtcNow, post, extract, tags?.Domains ?? [], ct))
                return null;

            answer = saved;
            var date = extract.Occurrences?.FirstOrDefault(o => o.CertaintyType == DateCertaintyType.Stated);
            string? text = await PostgresEventMatchRepository.ReadPostTextAsync(connection, postId, ct);
            evidence = new(
                Clip(extract.Name?.En), Clip(extract.Name?.Original), Clip(extract.Organizer), Clip(extract.Place?.Venue),
                Clip(extract.Place?.City), SubjectJson.AnswerWire(extract.FormatType), Clip(extract.EditionLabel),
                MatchableUrl(extract.Registration?.Link), answer.Role,
                date?.Starts, date?.Ends, PostTagsContent.Cut(PhoneScrub.Apply(text), PostgresEventMatchRepository.EvidenceLimit));
            initial = await PostgresEventMatchRepository.ReadMatchesAsync(
                connection, post.PostId, evidence, null, today, ct);
        }

        if (initial.Length == 0 || (initial.Length == 1 && initial[0].NameScore >= .9
                && initial[0].Candidate.City == evidence.City && initial[0].Candidate.Format == evidence.Format))
            return null;

        logger.EventCandidatesFound(initial.Length, postId);

        EventMatchModel[] returned = [];
        bool used = false;
        // Past the claim's lease another host asks and pays for the same post, so the rest of it stays for the write.
        using var timeout = new CancellationTokenSource(options.LeaseDuration * MaxLeaseShare, timeProvider);
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);

        try
        {
            var decision = await advisor.AdviseAsync(evidence, async (alternateName, cancellationToken) =>
            {
                if (used)
                    return [];

                used = true;
                if (string.IsNullOrWhiteSpace(alternateName))
                    returned = initial;
                else
                {
                    await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
                    returned = await PostgresEventMatchRepository.ReadMatchesAsync(connection, post.PostId, evidence, Clip(alternateName), today, cancellationToken);
                }

                return returned.Select(row => row.Candidate).ToArray();
            }, limited.Token);

            if (returned.Length == 0 || decision is null)
                return null;
            if (decision is { Decision: "link", SubjectId: { } id }
                && returned.FirstOrDefault(row => row.Candidate.SubjectId == id) is { } match)
                return new(decision, post.ContentHash, answer.UpdatedAt, match.UpdatedAt);
            if (decision is { Decision: "review", SubjectId: null })
                return new(decision, post.ContentHash, answer.UpdatedAt, null);
            if (decision is { Decision: "create", SubjectId: null } && evidence.StartsOn is not null
                && evidence.Role is "announcement" or "report")
                return new(decision, post.ContentHash, answer.UpdatedAt, null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.EventAdviceFailed(post.PostId, ExceptionNames.NameOf(exception));
        }

        return null;
    }

    /// <summary>Whether the resolver binds the post on its own, read in a transaction that writes nothing.</summary>
    private static async Task<bool> CanResolveAloneAsync(
        NpgsqlConnection connection,
        SubjectOptions options,
        DateTimeOffset now,
        SubjectPost post,
        ExtractEventAnswer extract,
        IReadOnlyList<PostTagsDomain> domains,
        CancellationToken ct)
    {
        await using var transaction = await connection.BeginTransactionAsync(ct);
        return await new SubjectResolver(connection, transaction, options, now).CanBindEventAsync(post, extract, domains, ct);
    }

    private static string? MatchableUrl(string? value) =>
        value is { Length: <= 200 } && Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https" && uri.UserInfo.Length == 0 && uri.Query.Length == 0
        && uri.AbsolutePath.Trim('/').Length >= 3 ? value : null;

    private static string? Clip(string? value) => PostgresEventMatchRepository.ToClippedText(value);
}
