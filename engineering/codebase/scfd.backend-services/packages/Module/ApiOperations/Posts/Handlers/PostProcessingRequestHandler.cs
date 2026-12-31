using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Queries;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Handlers;

internal sealed class PostProcessingRequestHandler(IPostProcessingBroker results)
    : IQueryHandler<PostProcessingGetAllQuery, AppResult<IReadOnlyList<PostProcessingModel>>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<PostProcessingModel>>> HandleAsync(PostProcessingGetAllQuery message, CancellationToken ct)
    {
        var (postId, limit, contentSourceId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<IReadOnlyList<PostProcessingModel>>.Fail(PostErrors.NotFound());

        return (await results.GetAllAsync(postId, limit, contentSourceId, ct)).ToAppResult();
    }
}
