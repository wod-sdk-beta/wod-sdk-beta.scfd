using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Queries;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Handlers;

internal sealed class PostProcessingRequestHandler(IPostProcessingBroker results)
    : IQueryHandler<ListPostProcessingQuery, AppResult<IReadOnlyList<PostProcessingModel>>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<PostProcessingModel>>> HandleAsync(ListPostProcessingQuery message, CancellationToken ct)
    {
        var (postId, limit, contentSourceId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<IReadOnlyList<PostProcessingModel>>.Fail(AppErrorFactory.NotFound("The post was not found."));

        return (await results.ListAsync(postId, limit, contentSourceId, ct)).ToAppResult();
    }
}
