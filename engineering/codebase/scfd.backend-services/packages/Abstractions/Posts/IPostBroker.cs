using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Stores captures, resolves their posts and records reversible link membership changes.</summary>
public interface IPostBroker
{
    /// <summary>Stores changed content and its extraction atomically with subscription events.</summary>
    /// <remarks>Only changed content creates a capture; a stale observation returns the existing post.</remarks>
    Task<Result<CaptureSaveResult>> SaveCaptureAsync(
        Guid contentSourceId,
        Guid? runId,
        Capture capture,
        PostEnvelope envelope,
        CancellationToken cancellationToken = default);
    /// <summary>Applies existence evidence to a source-local link and rolls up the post state.</summary>
    Task<Result<PostModel>> ObserveLinkAsync(
        Guid contentSourceId,
        LinkObservation observation,
        Guid? runId = null,
        CancellationToken cancellationToken = default);
    /// <summary>Reads a post.</summary>
    Task<Result<PostModel>> GetPostAsync(Guid postId, CancellationToken cancellationToken = default);
    /// <summary>Gets all surviving posts, most recently changed first.</summary>
    Task<Result<IReadOnlyList<PostModel>>> GetAllPostsAsync(int limit = 100, CancellationToken cancellationToken = default);
    /// <summary>Moves one post's links to another and records the exact moved set.</summary>
    Task<Result<PostMergeModel>> MergeAsync(
        Guid survivorId,
        Guid loserId,
        CancellationToken cancellationToken = default);
    /// <summary>Restores a merge's link membership and keeps the posts apart during future deduplication.</summary>
    Task<Result<PostMergeModel>> UnmergeAsync(Guid mergeId, CancellationToken cancellationToken = default);
}
