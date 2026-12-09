using Microsoft.Extensions.Logging;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;

internal static class SubjectMatchLookup
{
    internal static async Task<EventMatchSuggestion?> AdviseAsync(NpgsqlDataSource dataSource, IEventMatchAdvisor advisor,
        ILogger logger, Guid postId, byte[]? expectedHash, CancellationToken ct)
    {
        EventMatchEvidence evidence;
        EventMatchModel[] initial;
        SubjectPost post;
        SubjectAnswer answer;
        await using (var connection = await dataSource.OpenConnectionAsync(ct))
        {
            if (await PostgresSubjectRepository.ReadPostAsync(connection, null, postId, ct) is not { IsCurrent: true } current
                || (expectedHash is not null && !expectedHash.AsSpan().SequenceEqual(current.ContentHash)))
                return null;

            post = current;
            var answers = await PostgresSubjectRepository.ReadAnswersAsync(connection, null, postId, post.ContentHash, ct);
            var saved = answers.FirstOrDefault(row => row.UseCase == PostExtractionConstants.EventUseCase);

            if (saved is null || PostExtractionDefinitions.Parse<ExtractEventAnswer>(saved.Json) is not { } extract)
                return null;

            answer = saved;
            var date = extract.Occurrences?.FirstOrDefault(o => o.CertaintyType == DateCertaintyType.Stated);
            string? text = await PostgresEventMatchRepository.ReadPostTextAsync(connection, postId, ct);
            evidence = new(
                Clip(extract.Name?.En), Clip(extract.Name?.Original), Clip(extract.Organizer), Clip(extract.Place?.Venue),
                Clip(extract.Place?.City), SubjectResolver.Wire(extract.FormatType), Clip(extract.EditionLabel),
                MatchableUrl(extract.Registration?.Link), answer.Role,
                date?.Starts, date?.Ends, PostTagsContent.Cut(PhoneScrub.Apply(text), PostgresEventMatchRepository.EvidenceLimit));
            initial = await PostgresEventMatchRepository.FindAsync(connection, post.PostId, evidence, null, ct);
        }

        if (initial.Length == 0 || (initial.Length == 1 && initial[0].NameScore >= .9
                && initial[0].Candidate.City == evidence.City && initial[0].Candidate.Format == evidence.Format))
            return null;

        logger.LogDebug("Event lookup found {Count} candidates for post {PostId}.", initial.Length, postId);

        EventMatchModel[] returned = [];
        bool used = false;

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
                    returned = await PostgresEventMatchRepository.FindAsync(connection, post.PostId, evidence, Clip(alternateName), cancellationToken);
                }

                return returned.Select(row => row.Candidate).ToArray();
            }, ct);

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
            logger.LogWarning(exception, "Event matching advice failed for {PostId}", post.PostId);
        }

        return null;
    }

    private static string? MatchableUrl(string? value) =>
        value is { Length: <= 200 } && Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https" && uri.UserInfo.Length == 0 && uri.Query.Length == 0
        && uri.AbsolutePath.Trim('/').Length >= 3 ? value : null;

    private static string? Clip(string? value) => PostgresEventMatchRepository.Clip(value);
}
