using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Handlers;

internal sealed class SubjectsRequestHandler(ISubjectsBroker subjects, IValidator<SubjectPostsPage> postsValidator)
    : IQueryHandler<SearchSubjectsQuery, AppResult<CursorPage<SubjectSummaryModel>>>,
        IQueryHandler<GetSubjectQuery, AppResult<SubjectTimelineModel>>,
        IQueryHandler<SubjectPostGetAllQuery, AppResult<CursorPage<SubjectPostModel>>>,
        IQueryHandler<ReadSubjectCalendarQuery, AppResult<IReadOnlyList<SubjectCalendarEntryModel>>>,
        IQueryHandler<ReadSubjectEventsQuery, AppResult<CursorPage<SubjectEvent>>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<CursorPage<SubjectSummaryModel>>> HandleAsync(SearchSubjectsQuery message, CancellationToken ct)
    {
        var (page, resolvedCaller) = message;

        if (AccessError(resolvedCaller) is { } error)
            return AppResult<CursorPage<SubjectSummaryModel>>.Fail(error);

        // The query's validator has read the type, so it names a member or nothing.
        SubjectQueryRules.TryRead<SubjectType>(page.Type, out var type);

        return (await subjects.SearchAsync(page.SearchText, page.Year, type, page.Domain, page.Limit, page.Cursor, ct)).ToAppResult();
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
    public async ValueTask<AppResult<CursorPage<SubjectPostModel>>> HandleAsync(SubjectPostGetAllQuery message, CancellationToken ct)
    {
        var (subjectId, page, cursor, resolvedCaller) = message;

        if (AccessError(resolvedCaller) is { } error)
            return AppResult<CursorPage<SubjectPostModel>>.Fail(error);
        // The broker takes a role already read, so the role as sent is judged here.
        if (postsValidator.Check(page) is { } invalid)
            return AppResult<CursorPage<SubjectPostModel>>.Fail(invalid);

        SubjectQueryRules.TryRead<SubjectRoleType>(page.Role, out var role);

        return (await subjects.GetAllPostsAsync(subjectId, page.Year, role, page.Limit, cursor, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<SubjectCalendarEntryModel>>> HandleAsync(ReadSubjectCalendarQuery message, CancellationToken ct)
    {
        var (window, resolvedCaller) = message;

        if (AccessError(resolvedCaller) is { } error)
            return AppResult<IReadOnlyList<SubjectCalendarEntryModel>>.Fail(error);

        SubjectQueryRules.TryRead<SubjectType>(window.Type, out var type);

        return (await subjects.CalendarAsync(window.From!.Value, window.To!.Value, window.Domain, type, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<CursorPage<SubjectEvent>>> HandleAsync(ReadSubjectEventsQuery message, CancellationToken ct)
    {
        var (cursor, page, resolvedCaller) = message;

        if (AccessError(resolvedCaller) is { } error)
            return AppResult<CursorPage<SubjectEvent>>.Fail(error);

        SubjectQueryRules.TryRead<SubjectType>(page.Type, out var type);

        return (await subjects.PullEventsAsync(cursor, page.Limit, type, page.Domain, ct)).ToAppResult();
    }

    // Route scopes are the only limit: any known caller reads the whole pool.
    private static AppError? AccessError(Caller? resolvedCaller)
    {
        return resolvedCaller is null ? AppErrorFactory.Unauthorized() : null;
    }
}
