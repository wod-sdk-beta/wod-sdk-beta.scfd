using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Reads the console's Sources area: source overviews, a source's posts and a post's revisions.</summary>
/// <remarks>Read-only; <c>ContentSourceOverviewBrokerConformance</c> runs against every form.</remarks>
public interface IContentSourceOverviewBroker
{
    /// <summary>Reads one overview per registered source; no source is invented.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The overviews, by name.</returns>
    Task<Result<IReadOnlyList<ContentSourceOverviewModel>>> GetAllOverviewsAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads one source's Overview tab: attention, section stages and activity by UTC day.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The summary; <c>NotFound</c> for an unknown source.</returns>
    Task<Result<ContentSourceSummaryModel>> GetSummaryAsync(Guid contentSourceId, CancellationToken cancellationToken = default);

    /// <summary>Gets all surviving posts a source shows, newest first.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="limit">The most posts to return, 1–500.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The posts; <c>NotFound</c> for an unknown source, <c>Validation</c> for a limit not in 1–500.</returns>
    Task<Result<IReadOnlyList<ContentSourcePostModel>>> GetAllContentSourcePostsAsync(
        Guid contentSourceId,
        int limit = PostQueryConstants.DefaultPostsLimit,
        CancellationToken cancellationToken = default);

    /// <summary>Searches a source's posts, with counts over the full result set and a continuation.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="query">The search, facets, page size and cursor.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>A page and its facet counts, or a validation or source lookup error.</returns>
    Task<Result<ContentSourcePostPage>> QueryContentSourcePostsAsync(
        Guid contentSourceId,
        ContentSourcePostQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Lists one page of the source's processed posts with their tags and extraction summary.</summary>
    /// <remarks>Request 1 to <see cref="ContentSourceProcessedQuery.MaxLimit"/> posts.</remarks>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="query">The filters, page size and cursor (<see cref="ContentSourceProcessedQueryRules"/>).</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The page; <c>NotFound</c> for an unknown source, <c>Validation</c> for a refused query.</returns>
    Task<Result<ContentSourceProcessedPage>> QueryContentSourceProcessedAsync(
        Guid contentSourceId,
        ContentSourceProcessedQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Reads one processed post in full: the post, the quotes behind its fields and each AI pass.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="postId">The post.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The details; <c>NotFound</c> for an unknown source or a post the processed list omits.</returns>
    Task<Result<ContentSourceProcessedPostDetailsModel>> GetContentSourceProcessedPostAsync(
        Guid contentSourceId,
        Guid postId,
        CancellationToken cancellationToken = default);

    /// <summary>Gets a post's revisions, newest first; a post from before revisions were kept has none.</summary>
    /// <param name="postId">The post.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The revisions; <c>NotFound</c> when no post has the id.</returns>
    Task<Result<IReadOnlyList<PostRevisionModel>>> GetAllPostRevisionsAsync(Guid postId, CancellationToken cancellationToken = default);
}
