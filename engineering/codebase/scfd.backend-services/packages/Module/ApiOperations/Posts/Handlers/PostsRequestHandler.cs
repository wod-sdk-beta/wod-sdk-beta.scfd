using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Posts.Queries;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Posts.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Posts.Handlers;

internal sealed class PostsRequestHandler(IPostBroker posts, IRegistrationBroker registry)
    : IQueryHandler<ListPostsQuery, AppResult<IReadOnlyList<PostModel>>>,
        IQueryHandler<GetPostByIdQuery, AppResult<PostModel>>,
        ICommandHandler<SavePostCaptureCommand, AppResult<CaptureSaveResult>>,
        ICommandHandler<ObservePostLinkCommand, AppResult<PostModel>>,
        ICommandHandler<MergePostsCommand, AppResult<PostMergeModel>>,
        ICommandHandler<UnmergePostsCommand, AppResult<PostMergeModel>>
{
    public async ValueTask<AppResult<IReadOnlyList<PostModel>>> HandleAsync(ListPostsQuery message, CancellationToken ct)
    {
        var (containerId, limit, resolvedCaller) = message;

        if (!await VisibleAsync(containerId, ct, resolvedCaller))
            return AppResult<IReadOnlyList<PostModel>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        return (await posts.ListPostsAsync(containerId, limit, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<PostModel>> HandleAsync(GetPostByIdQuery message, CancellationToken ct)
    {
        var (postId, containerId, resolvedCaller) = message;

        if (!await VisibleAsync(containerId, ct, resolvedCaller))
            return AppResult<PostModel>.Fail(AppErrorFactory.NotFound("The post was not found."));

        return (await posts.GetPostAsync(containerId, postId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<CaptureSaveResult>> HandleAsync(SavePostCaptureCommand message, CancellationToken ct)
    {
        var request = message.Request;

        return (await posts.SaveCaptureAsync(request.ContainerId, request.SourceId, request.RunId,
            request.Capture, request.Envelope, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<PostModel>> HandleAsync(ObservePostLinkCommand message, CancellationToken ct)
    {
        var request = message.Request;

        return (await posts.ObserveLinkAsync(request.ContainerId, request.SourceId, request.Observation,
            request.RunId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<PostMergeModel>> HandleAsync(MergePostsCommand message, CancellationToken ct)
    {
        return (await posts.MergeAsync(message.ContainerId, message.SurvivorId, message.LoserId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<PostMergeModel>> HandleAsync(UnmergePostsCommand message, CancellationToken ct)
    {
        var (mergeId, containerId) = message;

        return (await posts.UnmergeAsync(containerId, mergeId, ct)).ToAppResult();
    }

    private async Task<bool> VisibleAsync(Guid containerId, CancellationToken ct, Caller? resolvedCaller)
    {
        Caller? caller = resolvedCaller;

        return caller is not null && await registry.GetContainerAsync(containerId, ct) is Result<ContainerModel>.Success { Value: var container }
            && caller.CanRead(container);
    }
}
