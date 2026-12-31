using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Reads saved processing results without executing a processor or modifying captured facts.</summary>
public interface IPostProcessingBroker
{
    /// <summary>Reads the newest results for an unpurged post.</summary>
    /// <param name="postId">The captured post.</param>
    /// <param name="limit">The maximum results, from 1 to 100.</param>
    /// <param name="contentSourceId">An optional source restriction, applied before the result limit.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    Task<Result<IReadOnlyList<PostProcessingModel>>> GetAllAsync(
        Guid postId,
        int limit = 50,
        Guid? contentSourceId = null,
        CancellationToken cancellationToken = default);
}
