using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Handlers;

internal sealed class SubjectsRequestHandler(ISubjectsBroker subjects, IRegistrationBroker registry)
    : IQueryHandler<SearchSubjectsQuery, AppResult<IReadOnlyList<SubjectSummaryModel>>>,
        IQueryHandler<GetSubjectQuery, AppResult<SubjectTimelineModel>>,
        IQueryHandler<ListSubjectPostsQuery, AppResult<CursorPage<SubjectPostModel>>>,
        IQueryHandler<ReadSubjectCalendarQuery, AppResult<IReadOnlyList<SubjectCalendarEntryModel>>>,
        IQueryHandler<ReadSubjectEventsQuery, AppResult<CursorPage<SubjectEvent>>>
{
    public async ValueTask<AppResult<IReadOnlyList<SubjectSummaryModel>>> HandleAsync(SearchSubjectsQuery message, CancellationToken ct)
    {
        var (containerId, query, type, domain, limit, resolvedCaller) = message;

        if (await AccessErrorAsync(containerId, ct, resolvedCaller) is { } error)
            return AppResult<IReadOnlyList<SubjectSummaryModel>>.Fail(error);

        return (await subjects.SearchAsync(containerId, query, type, domain, limit, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SubjectTimelineModel>> HandleAsync(GetSubjectQuery message, CancellationToken ct)
    {
        var (subjectId, containerId, resolvedCaller) = message;

        if (await AccessErrorAsync(containerId, ct, resolvedCaller) is { } error)
            return AppResult<SubjectTimelineModel>.Fail(error);

        return (await subjects.GetAsync(containerId, subjectId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<CursorPage<SubjectPostModel>>> HandleAsync(ListSubjectPostsQuery message, CancellationToken ct)
    {
        var (subjectId, containerId, year, role, limit, cursor, resolvedCaller) = message;

        if (await AccessErrorAsync(containerId, ct, resolvedCaller) is { } error)
            return AppResult<CursorPage<SubjectPostModel>>.Fail(error);

        return (await subjects.ListPostsAsync(containerId, subjectId, year, role, limit, cursor, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<IReadOnlyList<SubjectCalendarEntryModel>>> HandleAsync(ReadSubjectCalendarQuery message, CancellationToken ct)
    {
        var (containerId, from, to, domain, type, resolvedCaller) = message;

        if (await AccessErrorAsync(containerId, ct, resolvedCaller) is { } error)
            return AppResult<IReadOnlyList<SubjectCalendarEntryModel>>.Fail(error);

        if (from is not { } first || to is not { } last)
            return AppResult<IReadOnlyList<SubjectCalendarEntryModel>>.Fail(SubjectErrors.Invalid("The calendar takes from and to, as yyyy-MM-dd."));

        return (await subjects.CalendarAsync(containerId, first, last, domain, type, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<CursorPage<SubjectEvent>>> HandleAsync(ReadSubjectEventsQuery message, CancellationToken ct)
    {
        var (containerId, cursor, limit, type, domain, resolvedCaller) = message;

        if (await AccessErrorAsync(containerId, ct, resolvedCaller) is { } error)
            return AppResult<CursorPage<SubjectEvent>>.Fail(error);

        return (await subjects.PullEventsAsync(containerId, cursor, limit, type, domain, ct)).ToAppResult();
    }

    private async Task<AppError?> AccessErrorAsync(Guid containerId, CancellationToken ct, Caller? resolvedCaller)
    {
        if (resolvedCaller is not { } caller)
            return AppErrorFactory.Unauthorized();
        if (await registry.GetContainerAsync(containerId, ct) is not Result<ContainerModel>.Success { Value: var container } || !caller.CanRead(container))
            return RegistrationErrors.ContainerNotFound(containerId);

        return null;
    }
}
