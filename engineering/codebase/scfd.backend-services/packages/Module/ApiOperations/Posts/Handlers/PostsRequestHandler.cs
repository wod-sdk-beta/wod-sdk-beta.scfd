using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Queries;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Handlers;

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
        var (visible, readable) = await ScopeAsync(containerId, resolvedCaller, ct);

        if (!visible)
            return AppResult<IReadOnlyList<PostModel>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        var read = await posts.ListPostsAsync(containerId, limit, ct);

        return readable is not null && read is Result<IReadOnlyList<PostModel>>.Success { Value: var listed }
            ? AppResult<IReadOnlyList<PostModel>>.Ok(listed.Where(post => Shown(post, readable)).Select(post => Trim(post, readable)).ToArray())
            : read.ToAppResult();
    }

    public async ValueTask<AppResult<PostModel>> HandleAsync(GetPostByIdQuery message, CancellationToken ct)
    {
        var (postId, containerId, resolvedCaller) = message;
        var (visible, readable) = await ScopeAsync(containerId, resolvedCaller, ct);

        if (!visible)
            return AppResult<PostModel>.Fail(AppErrorFactory.NotFound("The post was not found."));

        var read = await posts.GetPostAsync(containerId, postId, ct);

        if (readable is null || read is not Result<PostModel>.Success { Value: var post })
            return read.ToAppResult();

        return Shown(post, readable)
            ? AppResult<PostModel>.Ok(Trim(post, readable))
            : AppResult<PostModel>.Fail(AppErrorFactory.NotFound("The post was not found."));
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

    /// <summary>Reads whether the caller may see the container and, for a tenant reading the pool, the sources whose links it
    /// may see; null means every source.</summary>
    private async Task<(bool Visible, HashSet<Guid>? Readable)> ScopeAsync(Guid containerId, Caller? resolvedCaller, CancellationToken ct)
    {
        if (resolvedCaller is not { } caller
            || await registry.GetContainerAsync(containerId, ct) is not Result<ContainerModel>.Success { Value: var container }
            || !caller.CanRead(container))
            return (false, null);
        if (caller.IsOperator || container.Kind != ContainerKind.Pool)
            return (true, null);

        return await registry.ListSourcesAsync(containerId, ct) is Result<IReadOnlyList<SourceModel>>.Success { Value: var sources }
            ? (true, sources.Where(source => caller.CanRead(container, source)).Select(source => source.Id).ToHashSet())
            : (false, null);
    }

    /// <summary>Tells whether a post has a link from a readable source.</summary>
    private static bool Shown(PostModel post, HashSet<Guid> readable) => post.Links.Any(link => readable.Contains(link.SourceId));

    /// <summary>Keeps only a post's links and field sources from readable sources.</summary>
    private static PostModel Trim(PostModel post, HashSet<Guid> readable) => post with
    {
        Links = post.Links.Where(link => readable.Contains(link.SourceId)).ToArray(),
        FieldSources = post.FieldSources.Where(pair => readable.Contains(pair.Value)).ToDictionary(pair => pair.Key, pair => pair.Value),
    };
}
