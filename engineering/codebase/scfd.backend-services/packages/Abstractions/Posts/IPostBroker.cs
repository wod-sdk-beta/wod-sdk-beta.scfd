using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Stores captures, resolves their posts and records reversible link membership changes.</summary>
public interface IPostBroker
{
    /// <summary>Stores changed content and its extraction atomically with subscription events.</summary>
    /// <remarks>
    /// A changed content projection creates a capture. Matching content can still refresh link evidence, scheduling and
    /// state. Stale observations return the existing post.
    /// </remarks>
    Task<Result<CaptureSaveResult>> SaveCaptureAsync(Guid postSourceId, Guid? runId, Capture capture, PostEnvelope envelope, CancellationToken cancellationToken = default);
    /// <summary>Applies existence evidence to a source-local link and rolls up the post state.</summary>
    Task<Result<PostModel>> ObserveLinkAsync(Guid postSourceId, LinkObservation observation, Guid? runId = null, CancellationToken cancellationToken = default);
    /// <summary>Reads a post, restricted to its owning container.</summary>
    Task<Result<PostModel>> GetPostAsync(Guid postId, CancellationToken cancellationToken = default);
    /// <summary>Lists the container's surviving posts, most recently changed first.</summary>
    Task<Result<IReadOnlyList<PostModel>>> ListPostsAsync(int limit = 100, CancellationToken cancellationToken = default);
    /// <summary>Moves one post's links to another and records the exact moved set.</summary>
    Task<Result<PostMergeModel>> MergeAsync(Guid survivorId, Guid loserId, CancellationToken cancellationToken = default);
    /// <summary>Restores a merge's link membership and keeps the posts apart during future deduplication.</summary>
    Task<Result<PostMergeModel>> UnmergeAsync(Guid mergeId, CancellationToken cancellationToken = default);
}
