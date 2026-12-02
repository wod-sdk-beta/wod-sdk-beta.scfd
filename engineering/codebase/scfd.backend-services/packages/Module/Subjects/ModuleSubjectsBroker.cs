using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Reads subjects, their years, posts and calendar, and the change feed over PostgreSQL, inside one container.</summary>
internal sealed class ModuleSubjectsBroker([FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource) : ISubjectsBroker
{
    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SubjectSummaryModel>>> SearchAsync(Guid containerId, string? query, string? subjectType = null,
        string? domain = null, int limit = SubjectRouteConstants.DefaultSearchLimit, CancellationToken cancellationToken = default)
    {
        string? text = SubjectQueryRules.Text(query), type = SubjectQueryRules.Normalize(subjectType), key = SubjectQueryRules.Normalize(domain);

        if (SubjectQueryRules.Search(text, type, key, limit) is { } invalid)
            return Result<IReadOnlyList<SubjectSummaryModel>>.Fail(invalid);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        if (!await SubjectReadStore.ContainerExistsAsync(connection, containerId, cancellationToken))
            return Result<IReadOnlyList<SubjectSummaryModel>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        string nameKey = text is null ? "" : SubjectNames.Key(text);
        var hits = await SubjectReadStore.SearchAsync(connection, containerId, nameKey.Length > 0 ? [nameKey] : [], text, type, key, limit,
            cancellationToken);
        var ids = hits.Select(hit => hit.Id).ToArray();
        var years = await SubjectReadStore.YearsAsync(connection, ids, cancellationToken);
        var counts = await SubjectReadStore.CountsAsync(connection, ids, cancellationToken);

        return Result<IReadOnlyList<SubjectSummaryModel>>.Ok([.. hits.Select(hit => new SubjectSummaryModel
        {
            Id = hit.Id, ContainerId = containerId, SubjectType = hit.SubjectType, Name = hit.Name, Aliases = hit.Aliases, PrimaryDomain = hit.PrimaryDomain,
            Status = hit.Status, Cadence = hit.Cadence, Score = hit.Score, Years = years[hit.Id], Predicted = counts[hit.Id].Predicted,
            Occurrences = counts[hit.Id].Occurrences, Posts = counts[hit.Id].Posts, Sources = counts[hit.Id].Sources, LastSeenAtUtc = hit.LastSeenAt,
        })]);
    }

    /// <inheritdoc />
    public async Task<Result<SubjectTimelineModel>> GetAsync(Guid containerId, Guid subjectId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        if (await SubjectReadStore.ResolveAsync(connection, containerId, subjectId, cancellationToken) is not { } subject)
            return Result<SubjectTimelineModel>.Fail(await MissingAsync(connection, containerId, subjectId, cancellationToken));

        var occurrences = (await SubjectStore.ReadOccurrencesAsync(connection, null, subject.Id, cancellationToken)).Select(SubjectEventLog.Model).ToList();
        var years = (await SubjectReadStore.YearsAsync(connection, [subject.Id], cancellationToken))[subject.Id];
        var counts = (await SubjectReadStore.CountsAsync(connection, [subject.Id], cancellationToken))[subject.Id];

        return Result<SubjectTimelineModel>.Ok(new SubjectTimelineModel
        {
            Id = subject.Id, RequestedId = subject.Id == subjectId ? null : subjectId, ContainerId = containerId, SubjectType = subject.SubjectType,
            Name = subject.Name, Aliases = subject.Aliases, PrimaryDomain = subject.PrimaryDomain, Status = subject.Status, Cadence = subject.Cadence,
            CadenceConfidence = subject.CadenceConfidence, FirstSeenAtUtc = subject.FirstSeenAt, LastSeenAtUtc = subject.LastSeenAt, Posts = counts.Posts,
            Sources = counts.Sources,
            Years = [.. years.Select(year => new SubjectTimelineYearModel
            {
                Year = year.Year, Posts = year.Posts,
                Occurrences = [.. occurrences.Where(occurrence => occurrence.Starts.Year == year.Year).OrderBy(occurrence => occurrence.Starts)
                    .ThenBy(occurrence => occurrence.Id)],
            })],
        });
    }

    /// <inheritdoc />
    public async Task<Result<CursorPage<SubjectPostModel>>> ListPostsAsync(Guid containerId, Guid subjectId, int? year = null, string? role = null,
        int limit = SubjectRouteConstants.DefaultPostsLimit, string? cursor = null, CancellationToken cancellationToken = default)
    {
        string? kept = SubjectQueryRules.Normalize(role);

        if (SubjectQueryRules.Posts(year, kept, limit) is { } invalid)
            return Result<CursorPage<SubjectPostModel>>.Fail(invalid);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        if (await SubjectReadStore.ResolveAsync(connection, containerId, subjectId, cancellationToken) is not { } subject)
            return Result<CursorPage<SubjectPostModel>>.Fail(await MissingAsync(connection, containerId, subjectId, cancellationToken));
        if (!SubjectCursors.TryPosts(subject.Id, cursor, out var afterKey, out var afterPost))
            return Result<CursorPage<SubjectPostModel>>.Fail(SubjectErrors.InvalidCursor());

        var rows = await SubjectReadStore.PostsAsync(connection, subject.Id, year, kept, limit + 1, afterKey, afterPost, cancellationToken);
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
    public async Task<Result<IReadOnlyList<SubjectCalendarEntryModel>>> CalendarAsync(Guid containerId, DateOnly from, DateOnly to, string? domain = null,
        string? subjectType = null, CancellationToken cancellationToken = default)
    {
        string? type = SubjectQueryRules.Normalize(subjectType), key = SubjectQueryRules.Normalize(domain);

        if (SubjectQueryRules.Calendar(from, to, type, key) is { } invalid)
            return Result<IReadOnlyList<SubjectCalendarEntryModel>>.Fail(invalid);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        if (!await SubjectReadStore.ContainerExistsAsync(connection, containerId, cancellationToken))
            return Result<IReadOnlyList<SubjectCalendarEntryModel>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        return Result<IReadOnlyList<SubjectCalendarEntryModel>>.Ok(
            await SubjectReadStore.CalendarAsync(connection, containerId, from, to, type, key, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<CursorPage<SubjectEvent>>> PullEventsAsync(Guid containerId, string? cursor = null,
        int limit = SubjectRouteConstants.DefaultEventsLimit, string? subjectType = null, string? domain = null, CancellationToken cancellationToken = default)
    {
        string? type = SubjectQueryRules.Normalize(subjectType), key = SubjectQueryRules.Normalize(domain);

        if (SubjectQueryRules.Events(limit, type, key) is { } invalid)
            return Result<CursorPage<SubjectEvent>>.Fail(invalid);
        if (!SubjectCursors.TryFeed(containerId, cursor, out var transactionId, out var rowId))
            return Result<CursorPage<SubjectEvent>>.Fail(SubjectErrors.InvalidCursor());

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        if (!await SubjectReadStore.ContainerExistsAsync(connection, containerId, cancellationToken))
            return Result<CursorPage<SubjectEvent>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        var rows = await SubjectReadStore.EventsAsync(connection, containerId, transactionId, rowId, limit + 1, type, key, cancellationToken);
        bool hasMore = rows.Count > limit;
        if (hasMore)
            rows.RemoveAt(rows.Count - 1);
        string next = rows.Count == 0 ? cursor ?? SubjectCursors.Feed(containerId, transactionId, rowId)
            : SubjectCursors.Feed(containerId, rows[^1].TransactionId, rows[^1].RowId);
        return Result<CursorPage<SubjectEvent>>.Ok(new CursorPage<SubjectEvent> { Data = [.. rows.Select(row => row.Event)], Next = next, HasMore = hasMore });
    }

    /// <summary>Names what is missing: the container, else the subject in it.</summary>
    private static async Task<AppError> MissingAsync(NpgsqlConnection connection, Guid containerId, Guid subjectId, CancellationToken ct) =>
        await SubjectReadStore.ContainerExistsAsync(connection, containerId, ct)
            ? SubjectErrors.SubjectNotFound(subjectId) : RegistrationErrors.ContainerNotFound(containerId);
}
