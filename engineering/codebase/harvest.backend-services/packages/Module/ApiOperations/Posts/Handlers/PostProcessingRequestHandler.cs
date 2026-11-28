using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Posts.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Posts.Handlers;

internal sealed class PostProcessingRequestHandler(IPostProcessingBroker results, IRegistrationBroker registry)
    : IQueryHandler<ListPostProcessingQuery, AppResult<IReadOnlyList<PostProcessingModel>>>
{
    public async ValueTask<AppResult<IReadOnlyList<PostProcessingModel>>> HandleAsync(ListPostProcessingQuery message, CancellationToken ct)
    {
        var (postId, containerId, limit, sourceId, resolvedCaller) = message;

        Caller? caller = resolvedCaller;

        if (caller is null || await registry.GetContainerAsync(containerId, ct) is not Result<ContainerModel>.Success { Value: var container }
            || !caller.CanRead(container))
            return AppResult<IReadOnlyList<PostProcessingModel>>.Fail(AppErrorFactory.NotFound("The post was not found."));

        var read = await results.ListAsync(containerId, postId, limit, sourceId, ct);

        if (read is Result<IReadOnlyList<PostProcessingModel>>.Failure failure)
            return AppResult<IReadOnlyList<PostProcessingModel>>.Fail(failure.Error);

        var value = ((Result<IReadOnlyList<PostProcessingModel>>.Success)read).Value;
        if (!caller.IsOperator && container.Kind == ContainerKind.Pool)
        {
            var visible = new HashSet<Guid>();
            foreach (Guid resultSourceId in value.Select(item => item.SourceId).Distinct())
                if (await registry.GetSourceAsync(resultSourceId, ct) is Result<SourceModel>.Success { Value: var source }
                    && source.ContainerId == containerId && source.PoolShareable)
                    visible.Add(resultSourceId);
            value = value.Where(item => visible.Contains(item.SourceId)).ToArray();
        }

        return AppResult<IReadOnlyList<PostProcessingModel>>.Ok(value);
    }
}
