using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Reads subjects, years, posts, the calendar and the change feed over PostgreSQL.</summary>
internal sealed class ModuleSubjectsBroker([FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IValidator<SubjectSearchPage> searchValidator, IValidator<SubjectPostsPage> postsValidator,
    IValidator<SubjectCalendarWindow> calendarValidator, IValidator<SubjectFeedPage> feedValidator) : ISubjectsBroker
{
    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SubjectSummaryModel>>> SearchAsync(string? query, int? year, SubjectType? subjectType = null,
        string? domain = null, int limit = SubjectRouteConstants.DefaultSearchLimit, CancellationToken cancellationToken = default)
    {
        string? text = SubjectQueryRules.Text(query), type = subjectType?.ToString().ToLowerInvariant(), key = SubjectQueryRules.Normalize(domain);

        if (searchValidator.Check(new(query, year, subjectType?.ToString(), domain, limit)) is { } invalid)
            return Result<IReadOnlyList<SubjectSummaryModel>>.Fail(invalid);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        string nameKey = text is null ? "" : SubjectNames.Key(text);
        var hits = await PostgresSubjectRepository.SearchAsync(connection, nameKey.Length > 0 ? [nameKey] : [], text, year, type, key, limit,
            cancellationToken);
        var ids = hits.Select(hit => hit.Id).ToArray();
        var years = await PostgresSubjectRepository.ReadYearsAsync(connection, ids, cancellationToken);
        var counts = await PostgresSubjectRepository.ReadCountsAsync(connection, ids, cancellationToken);
        var labels = await PostgresSubjectRepository.ReadDomainLabelsAsync(connection, hits.Select(hit => hit.PrimaryDomain), cancellationToken);

        return Result<IReadOnlyList<SubjectSummaryModel>>.Ok([.. hits.Select(hit => new SubjectSummaryModel
        {
            Id = hit.Id, SubjectType = SubjectJson.Read<SubjectType>(hit.SubjectType), Name = hit.Name, Aliases = hit.Aliases, PrimaryDomain = hit.PrimaryDomain,
            PrimaryDomainLabel = DomainLabel(labels, hit.PrimaryDomain),
            Status = hit.Status, CadenceType = SubjectJson.Read<CadenceType>(hit.Cadence), Score = hit.Score, Years = years[hit.Id], Predicted = counts[hit.Id].Predicted,
            Occurrences = counts[hit.Id].Occurrences, Posts = counts[hit.Id].Posts, ContentSources = counts[hit.Id].ContentSources, LastSeenAtUtc = hit.LastSeenAt,
        })]);
    }

    /// <inheritdoc />
    public async Task<Result<SubjectTimelineModel>> GetAsync(Guid subjectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        if (await PostgresSubjectRepository.ReadSurvivorAsync(connection, subjectId, cancellationToken) is not { } subject)
            return Result<SubjectTimelineModel>.Fail(SubjectErrors.SubjectNotFound(subjectId));

        var occurrences = (await PostgresSubjectRepository.ReadOccurrencesAsync(connection, null, subject.Id, cancellationToken))
            .Select(SubjectEventLog.Model).ToList();
        var years = (await PostgresSubjectRepository.ReadYearsAsync(connection, [subject.Id], cancellationToken))[subject.Id];
        var counts = (await PostgresSubjectRepository.ReadCountsAsync(connection, [subject.Id], cancellationToken))[subject.Id];
        var labels = await PostgresSubjectRepository.ReadDomainLabelsAsync(connection, [subject.PrimaryDomain], cancellationToken);

        return Result<SubjectTimelineModel>.Ok(new SubjectTimelineModel
        {
            Id = subject.Id, RequestedId = subject.Id == subjectId ? null : subjectId, SubjectType = SubjectJson.Read<SubjectType>(subject.SubjectType),
            Name = subject.Name, Aliases = subject.Aliases, PrimaryDomain = subject.PrimaryDomain,
            PrimaryDomainLabel = DomainLabel(labels, subject.PrimaryDomain), Status = subject.Status, CadenceType = SubjectJson.Read<CadenceType>(subject.Cadence),
            CadenceConfidence = subject.CadenceConfidence, FirstSeenAtUtc = subject.FirstSeenAt, LastSeenAtUtc = subject.LastSeenAt, Posts = counts.Posts,
            ContentSources = counts.ContentSources,
            Years = [.. years.Select(year => new SubjectTimelineYearModel
            {
                Year = year.Year, Posts = year.Posts,
                Occurrences = [.. occurrences.Where(occurrence => SubjectQueryRules.IsInYear(occurrence, year.Year)).OrderBy(occurrence => occurrence.Starts)
                    .ThenBy(occurrence => occurrence.Id)],
            })],
        });
    }

    /// <inheritdoc />
    public async Task<Result<CursorPage<SubjectPostModel>>> ListPostsAsync(Guid subjectId, int? year = null, SubjectRoleType? role = null,
        int limit = SubjectRouteConstants.DefaultPostsLimit, string? cursor = null, CancellationToken cancellationToken = default)
    {
        string? kept = role?.ToString().ToLowerInvariant();

        if (postsValidator.Check(new(year, role?.ToString(), limit)) is { } invalid)
            return Result<CursorPage<SubjectPostModel>>.Fail(invalid);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        if (await PostgresSubjectRepository.ReadSurvivorAsync(connection, subjectId, cancellationToken) is not { } subject)
            return Result<CursorPage<SubjectPostModel>>.Fail(SubjectErrors.SubjectNotFound(subjectId));
        if (!SubjectCursors.TryPosts(subject.Id, cursor, out var afterKey, out var afterPost))
            return Result<CursorPage<SubjectPostModel>>.Fail(SubjectErrors.InvalidCursor().AtField(SubjectRouteConstants.CursorParameter));

        var rows = await PostgresSubjectRepository.ReadPostPageAsync(connection, subject.Id, year, kept, limit + 1, afterKey, afterPost, cancellationToken);
        bool hasMore = rows.Count > limit;
        if (hasMore)
            rows.RemoveAt(rows.Count - 1);
        string next = rows.Count == 0 ? cursor ?? "" : SubjectCursors.Posts(subject.Id, rows[^1].Post.PostId, rows[^1].SortKey);
        return Result<CursorPage<SubjectPostModel>>.Ok(new CursorPage<SubjectPostModel>
        {
            Data = [.. rows.Select(row => row.Post)], Next = next, HasMore = hasMore,
        });
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SubjectCalendarEntryModel>>> CalendarAsync(DateOnly from, DateOnly to, string? domain = null,
        SubjectType? subjectType = null, CancellationToken cancellationToken = default)
    {
        string? type = subjectType?.ToString().ToLowerInvariant(), key = SubjectQueryRules.Normalize(domain);

        if (calendarValidator.Check(new(from, to, subjectType?.ToString(), domain)) is { } invalid)
            return Result<IReadOnlyList<SubjectCalendarEntryModel>>.Fail(invalid);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        return Result<IReadOnlyList<SubjectCalendarEntryModel>>.Ok(
            await PostgresSubjectRepository.ReadCalendarAsync(connection, from, to, type, key, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<CursorPage<SubjectEvent>>> PullEventsAsync(string? cursor = null,
        int limit = SubjectRouteConstants.DefaultEventsLimit, SubjectType? subjectType = null, string? domain = null, CancellationToken cancellationToken = default)
    {
        string? type = subjectType?.ToString().ToLowerInvariant(), key = SubjectQueryRules.Normalize(domain);

        if (feedValidator.Check(new(subjectType?.ToString(), domain, limit)) is { } invalid)
            return Result<CursorPage<SubjectEvent>>.Fail(invalid);
        if (!SubjectCursors.TryFeed(cursor, out var transactionId, out var rowId))
            return Result<CursorPage<SubjectEvent>>.Fail(SubjectErrors.InvalidCursor().AtField(SubjectRouteConstants.CursorParameter));

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var (rows, last) = await PostgresSubjectRepository.ReadFeedAsync(connection, transactionId, rowId, limit + 1, type, key, cancellationToken);
        bool hasMore = rows.Count > limit;
        if (hasMore)
            rows.RemoveAt(rows.Count - 1);
        // A page the filters emptied moves past the events they skipped, so no poll reads them again.
        string next = rows.Count > 0 ? SubjectCursors.Feed(rows[^1].TransactionId, rows[^1].RowId)
            : last is { } skipped ? SubjectCursors.Feed(skipped.TransactionId, skipped.RowId)
            : cursor ?? SubjectCursors.Feed(transactionId, rowId);
        return Result<CursorPage<SubjectEvent>>.Ok(new CursorPage<SubjectEvent> { Data = [.. rows.Select(row => row.Event)], Next = next, HasMore = hasMore });
    }

    /// <summary>Returns a node's label, else its key, as a processed post's domains do.</summary>
    private static LocalizedText? DomainLabel(Dictionary<string, LocalizedText> labels, string? node) =>
        node is null ? null : labels.GetValueOrDefault(node, node);
}
