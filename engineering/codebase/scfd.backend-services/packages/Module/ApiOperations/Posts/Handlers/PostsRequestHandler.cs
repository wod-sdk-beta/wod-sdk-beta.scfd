using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Commands;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Handlers;

internal sealed class PostsRequestHandler(IPostBroker posts, IUtcClock clock)
    : IQueryHandler<ListPostsQuery, AppResult<IReadOnlyList<PostModel>>>,
        IQueryHandler<GetPostByIdQuery, AppResult<PostModel>>,
        ICommandHandler<SavePostCaptureCommand, AppResult<CaptureSaveResult>>,
        ICommandHandler<ObservePostLinkCommand, AppResult<PostModel>>,
        ICommandHandler<MergePostsCommand, AppResult<PostMergeModel>>,
        ICommandHandler<UnmergePostsCommand, AppResult<PostMergeModel>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<PostModel>>> HandleAsync(ListPostsQuery message, CancellationToken ct)
    {
        var (limit, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<IReadOnlyList<PostModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await posts.ListPostsAsync(limit, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostModel>> HandleAsync(GetPostByIdQuery message, CancellationToken ct)
    {
        var (postId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<PostModel>.Fail(AppErrorFactory.Unauthorized());

        return (await posts.GetPostAsync(postId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<CaptureSaveResult>> HandleAsync(SavePostCaptureCommand message, CancellationToken ct)
    {
        var request = message.Request;

        // A reader in this host stamps a capture with the host's own clock; a caller's clock is another one.
        if (PostEvidenceRules.IsAhead(request.Capture?.CapturedAtUtc, clock.UtcNow))
            return AppResult<CaptureSaveResult>.Fail(AppErrorFactory.Validation(PostEvidenceRules.AheadMessage("CapturedAtUtc")));

        return (await posts.SaveCaptureAsync(request.ContentSourceId, request.RunId,
            request.Capture!, request.Envelope, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostModel>> HandleAsync(ObservePostLinkCommand message, CancellationToken ct)
    {
        var request = message.Request;

        return (await posts.ObserveLinkAsync(request.ContentSourceId, request.Observation,
            request.RunId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostMergeModel>> HandleAsync(MergePostsCommand message, CancellationToken ct)
    {
        return (await posts.MergeAsync(message.SurvivorId, message.LoserId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostMergeModel>> HandleAsync(UnmergePostsCommand message, CancellationToken ct)
    {
        var mergeId = message.MergeId;

        return (await posts.UnmergeAsync(mergeId, ct)).ToAppResult();
    }
}
