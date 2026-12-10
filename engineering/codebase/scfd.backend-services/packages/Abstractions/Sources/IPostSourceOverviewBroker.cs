using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Reads the console's Sources area: source overviews, a source's posts and a post's revisions.</summary>
/// <remarks>Read-only; <c>PostSourceOverviewBrokerConformance</c> runs against every form.</remarks>
public interface IPostSourceOverviewBroker
{
    /// <summary>Reads one overview per registered source of a container; no source is invented.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The overviews, by name; <c>NotFound</c> for an unknown container.</returns>
    Task<Result<IReadOnlyList<PostSourceOverviewModel>>> ListOverviewAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads one source's Overview tab: attention, section stages and activity by UTC day.</summary>
    /// <param name="postSourceId">The source.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The summary; <c>NotFound</c> for an unknown source.</returns>
    Task<Result<PostSourceSummaryModel>> GetSummaryAsync(Guid postSourceId, CancellationToken cancellationToken = default);

    /// <summary>Lists the surviving posts a source shows, newest first.</summary>
    /// <param name="postSourceId">The source.</param>
    /// <param name="limit">The most posts to return, 1–500.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The posts; <c>NotFound</c> for an unknown source, <c>Validation</c> for a limit not in 1–500.</returns>
    Task<Result<IReadOnlyList<PostSourcePostModel>>> ListPostSourcePostsAsync(Guid postSourceId, int limit = PostQueryConstants.DefaultPostsLimit, CancellationToken cancellationToken = default);

    /// <summary>Searches a source's posts, with counts over the full result set and a continuation.</summary>
    /// <param name="postSourceId">The source.</param>
    /// <param name="query">The search, facets, page size and cursor.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>A page and its facet counts, or a validation or source lookup error.</returns>
    Task<Result<PostSourcePostPage>> QueryPostSourcePostsAsync(Guid postSourceId, PostSourcePostQuery query, CancellationToken cancellationToken = default);

    /// <summary>Lists one page of the source's processed posts with their tags and extraction summary.</summary>
    /// <remarks>Request 1 to <see cref="PostSourceProcessedQuery.MaxLimit"/> posts.</remarks>
    /// <param name="postSourceId">The source.</param>
    /// <param name="query">The filters, page size and cursor (<see cref="PostSourceProcessedQueryRules"/>).</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The page; <c>NotFound</c> for an unknown source, <c>Validation</c> for a refused query.</returns>
    Task<Result<PostSourceProcessedPage>> QueryPostSourceProcessedAsync(Guid postSourceId, PostSourceProcessedQuery query, CancellationToken cancellationToken = default);

    /// <summary>Reads one processed post in full: the post, the quotes behind its fields and each AI pass.</summary>
    /// <param name="postSourceId">The source.</param>
    /// <param name="postId">The post.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The details; <c>NotFound</c> for an unknown source or a post the processed list omits.</returns>
    Task<Result<PostSourceProcessedPostDetailsModel>> GetPostSourceProcessedPostAsync(Guid postSourceId, Guid postId, CancellationToken cancellationToken = default);

    /// <summary>Lists a post's revisions, newest first; a post from before revisions were kept has none.</summary>
    /// <param name="postId">The post.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The revisions; <c>NotFound</c> when the container holds no such post.</returns>
    Task<Result<IReadOnlyList<PostRevisionModel>>> ListPostRevisionsAsync(Guid postId, CancellationToken cancellationToken = default);
}
