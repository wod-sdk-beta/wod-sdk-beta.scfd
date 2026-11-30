using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Delivery;
using WoW.Two.Sdk.Beta.Be.Harvest.Entities;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Entities.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Entities.Handlers;

internal sealed class EntitiesRequestHandler(IEntitiesBroker entities, IRegistrationBroker registry)
    : IQueryHandler<SearchEntitiesQuery, AppResult<IReadOnlyList<EntitySummaryModel>>>,
        IQueryHandler<GetEntityQuery, AppResult<EntityTimelineModel>>,
        IQueryHandler<ListEntityPostsQuery, AppResult<CursorPage<EntityPostModel>>>,
        IQueryHandler<ReadEntityCalendarQuery, AppResult<IReadOnlyList<EntityCalendarEntryModel>>>,
        IQueryHandler<ReadEntityEventsQuery, AppResult<CursorPage<EntityEvent>>>
{
    public async ValueTask<AppResult<IReadOnlyList<EntitySummaryModel>>> HandleAsync(SearchEntitiesQuery message, CancellationToken ct)
    {
        var (containerId, query, type, domain, limit, resolvedCaller) = message;

        if (await AccessErrorAsync(containerId, ct, resolvedCaller) is { } error)
            return AppResult<IReadOnlyList<EntitySummaryModel>>.Fail(error);

        return (await entities.SearchAsync(containerId, query, type, domain, limit, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<EntityTimelineModel>> HandleAsync(GetEntityQuery message, CancellationToken ct)
    {
        var (entityId, containerId, resolvedCaller) = message;

        if (await AccessErrorAsync(containerId, ct, resolvedCaller) is { } error)
            return AppResult<EntityTimelineModel>.Fail(error);

        return (await entities.GetAsync(containerId, entityId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<CursorPage<EntityPostModel>>> HandleAsync(ListEntityPostsQuery message, CancellationToken ct)
    {
        var (entityId, containerId, year, role, limit, cursor, resolvedCaller) = message;

        if (await AccessErrorAsync(containerId, ct, resolvedCaller) is { } error)
            return AppResult<CursorPage<EntityPostModel>>.Fail(error);

        return (await entities.ListPostsAsync(containerId, entityId, year, role, limit, cursor, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<IReadOnlyList<EntityCalendarEntryModel>>> HandleAsync(ReadEntityCalendarQuery message, CancellationToken ct)
    {
        var (containerId, from, to, domain, type, resolvedCaller) = message;

        if (await AccessErrorAsync(containerId, ct, resolvedCaller) is { } error)
            return AppResult<IReadOnlyList<EntityCalendarEntryModel>>.Fail(error);

        if (from is not { } first || to is not { } last)
            return AppResult<IReadOnlyList<EntityCalendarEntryModel>>.Fail(EntityErrors.Invalid("The calendar takes from and to, as yyyy-MM-dd."));

        return (await entities.CalendarAsync(containerId, first, last, domain, type, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<CursorPage<EntityEvent>>> HandleAsync(ReadEntityEventsQuery message, CancellationToken ct)
    {
        var (containerId, cursor, limit, type, domain, resolvedCaller) = message;

        if (await AccessErrorAsync(containerId, ct, resolvedCaller) is { } error)
            return AppResult<CursorPage<EntityEvent>>.Fail(error);

        return (await entities.PullEventsAsync(containerId, cursor, limit, type, domain, ct)).ToAppResult();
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
