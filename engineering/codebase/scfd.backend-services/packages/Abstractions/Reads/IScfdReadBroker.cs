using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Reads;

/// <summary>Integrates SCFD's source directory and post reads.</summary>
public interface IScfdReadBroker
{
    /// <summary>Lists the sources and groups available as search filters in the container.</summary>
    Task<Result<PostSearchSources>> GetAllSources(Guid containerId, CancellationToken cancellationToken = default);

    /// <summary>Reads one canonical post by its ID in the container.</summary>
    Task<Result<PostModel>> GetPostById(Guid containerId, Guid postId, CancellationToken cancellationToken = default);

}
