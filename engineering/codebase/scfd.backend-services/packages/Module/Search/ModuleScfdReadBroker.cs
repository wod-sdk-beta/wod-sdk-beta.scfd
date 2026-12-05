using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Reads;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;

/// <summary>Integrates the SCFD read contract over the local store with operator access.</summary>
internal sealed class ModuleScfdReadBroker(IPostSearchService search, IPostBroker posts) : IScfdReadBroker
{
    /// <inheritdoc />
    public Task<Result<PostSearchSources>> GetAllPostSources(CancellationToken cancellationToken = default) =>
        search.GetAllPostSources(cancellationToken);

    /// <inheritdoc />
    public Task<Result<PostModel>> GetPostById(Guid postId, CancellationToken cancellationToken = default) =>
        posts.GetPostAsync(postId, cancellationToken);
}
