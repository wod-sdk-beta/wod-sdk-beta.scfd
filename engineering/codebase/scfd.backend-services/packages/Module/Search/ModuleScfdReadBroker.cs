using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Reads;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Search;

/// <summary>Integrates the SCFD read contract over the local store with operator access.</summary>
internal sealed class ModuleScfdReadBroker(IPostSearchService search, IPostBroker posts) : IScfdReadBroker
{
    /// <inheritdoc />
    public Task<Result<PostSearchSources>> GetAllContentSources(CancellationToken cancellationToken = default) =>
        search.GetAllContentSources(cancellationToken);

    /// <inheritdoc />
    public Task<Result<PostModel>> GetPostById(Guid postId, CancellationToken cancellationToken = default) =>
        posts.GetPostAsync(postId, cancellationToken);
}
