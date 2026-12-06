using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Handlers;

internal sealed class PostProcessingRequestHandler(IPostProcessingBroker results)
    : IQueryHandler<ListPostProcessingQuery, AppResult<IReadOnlyList<PostProcessingModel>>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<PostProcessingModel>>> HandleAsync(ListPostProcessingQuery message, CancellationToken ct)
    {
        var (postId, limit, postSourceId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<IReadOnlyList<PostProcessingModel>>.Fail(AppErrorFactory.NotFound("The post was not found."));

        return (await results.ListAsync(postId, limit, postSourceId, ct)).ToAppResult();
    }
}
