using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Handlers;

internal sealed class SubjectsRequestHandler(ISubjectsBroker subjects)
    : IQueryHandler<SearchSubjectsQuery, AppResult<IReadOnlyList<SubjectSummaryModel>>>,
        IQueryHandler<GetSubjectQuery, AppResult<SubjectTimelineModel>>,
        IQueryHandler<ListSubjectPostsQuery, AppResult<CursorPage<SubjectPostModel>>>,
        IQueryHandler<ReadSubjectCalendarQuery, AppResult<IReadOnlyList<SubjectCalendarEntryModel>>>,
        IQueryHandler<ReadSubjectEventsQuery, AppResult<CursorPage<SubjectEvent>>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<SubjectSummaryModel>>> HandleAsync(SearchSubjectsQuery message, CancellationToken ct)
    {
        var (query, type, domain, limit, resolvedCaller) = message;

        if (AccessError(resolvedCaller) is { } error)
            return AppResult<IReadOnlyList<SubjectSummaryModel>>.Fail(error);

        return (await subjects.SearchAsync(query, type, domain, limit, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<SubjectTimelineModel>> HandleAsync(GetSubjectQuery message, CancellationToken ct)
    {
        var (subjectId, resolvedCaller) = message;

        if (AccessError(resolvedCaller) is { } error)
            return AppResult<SubjectTimelineModel>.Fail(error);

        return (await subjects.GetAsync(subjectId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<CursorPage<SubjectPostModel>>> HandleAsync(ListSubjectPostsQuery message, CancellationToken ct)
    {
        var (subjectId, year, role, limit, cursor, resolvedCaller) = message;

        if (AccessError(resolvedCaller) is { } error)
            return AppResult<CursorPage<SubjectPostModel>>.Fail(error);

        return (await subjects.ListPostsAsync(subjectId, year, role, limit, cursor, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<SubjectCalendarEntryModel>>> HandleAsync(ReadSubjectCalendarQuery message, CancellationToken ct)
    {
        var (from, to, domain, type, resolvedCaller) = message;

        if (AccessError(resolvedCaller) is { } error)
            return AppResult<IReadOnlyList<SubjectCalendarEntryModel>>.Fail(error);

        if (from is not { } first || to is not { } last)
            return AppResult<IReadOnlyList<SubjectCalendarEntryModel>>.Fail(SubjectErrors.Invalid("The calendar takes from and to, as yyyy-MM-dd."));

        return (await subjects.CalendarAsync(first, last, domain, type, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<CursorPage<SubjectEvent>>> HandleAsync(ReadSubjectEventsQuery message, CancellationToken ct)
    {
        var (cursor, limit, type, domain, resolvedCaller) = message;

        if (AccessError(resolvedCaller) is { } error)
            return AppResult<CursorPage<SubjectEvent>>.Fail(error);

        return (await subjects.PullEventsAsync(cursor, limit, type, domain, ct)).ToAppResult();
    }

    // Route scopes are the only limit: any known caller reads the whole pool.
    private static AppError? AccessError(Caller? resolvedCaller) => resolvedCaller is null ? AppErrorFactory.Unauthorized() : null;
}
