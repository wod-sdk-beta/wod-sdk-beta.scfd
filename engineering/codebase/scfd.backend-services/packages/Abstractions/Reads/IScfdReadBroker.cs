using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Reads;

/// <summary>Integrates SCFD's source directory and post reads.</summary>
public interface IScfdReadBroker
{
    /// <summary>Lists the sources and publishers available as search filters in the container.</summary>
    Task<Result<PostSearchSources>> GetAllContentSources(CancellationToken cancellationToken = default);

    /// <summary>Reads one canonical post by its ID in the container.</summary>
    Task<Result<PostModel>> GetPostById(Guid postId, CancellationToken cancellationToken = default);

}
