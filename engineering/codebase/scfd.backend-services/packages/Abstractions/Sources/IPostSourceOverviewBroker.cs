using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Reads the console's Sources area: each source's overview, the posts one source shows and a post's
/// revisions.</summary>
/// <remarks>Read-only over the registry, run, post and delivery stores; <c>PostSourceOverviewBrokerConformance</c> runs
/// against every form. Failures are <c>Validation</c> for a malformed request and <c>NotFound</c> for an unknown
/// reference; the HTTP form adds <c>Unauthorized</c>, <c>Forbidden</c> and <c>ExternalUnavailable</c>.</remarks>
public interface IPostSourceOverviewBroker
{
    /// <summary>Reads one overview per registered source of a container; no source is invented.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The overviews, by name; <c>NotFound</c> for an unknown container.</returns>
    Task<Result<IReadOnlyList<PostSourceOverviewModel>>> ListOverviewAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads one source's Overview tab: what needs the operator, each section's available stages now and next, and
    /// its activity by UTC day over the last <see cref="PostSourceSummaryRules.Days"/> days.</summary>
    /// <param name="postSourceId">The source.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The summary; <c>NotFound</c> for an unknown source.</returns>
    Task<Result<PostSourceSummaryModel>> GetSummaryAsync(Guid postSourceId, CancellationToken cancellationToken = default);

    /// <summary>Lists the surviving posts a source shows, newest first.</summary>
    /// <param name="postSourceId">The source.</param>
    /// <param name="limit">The most posts to return, 1–500.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The posts; <c>NotFound</c> for an unknown source, <c>Validation</c> for a limit outside 1–500.</returns>
    Task<Result<IReadOnlyList<PostSourcePostModel>>> ListPostSourcePostsAsync(Guid postSourceId, int limit = PostSourceConstants.DefaultPostsLimit, CancellationToken cancellationToken = default);

    /// <summary>Searches a source's posts with counts across the full result set and an optional continuation.</summary>
    /// <param name="postSourceId">The source.</param>
    /// <param name="query">The search, facets, page size and cursor.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>A page and its facet counts, or a validation or source lookup error.</returns>
    Task<Result<PostSourcePostPage>> QueryPostSourcePostsAsync(Guid postSourceId, PostSourcePostQuery query, CancellationToken cancellationToken = default);

    /// <summary>Lists one page of the source's posts the AI passes processed — every surviving post with a
    /// completed <c>post-tags</c> answer — with its tags and extraction summary, newest first seen first.</summary>
    /// <remarks>
    /// The type facet selects subject types. Request 1 to <see cref="PostSourceProcessedQuery.MaxLimit"/> posts.
    /// </remarks>
    /// <param name="postSourceId">The source.</param>
    /// <param name="query">The filters, page size and cursor (<see cref="PostSourceProcessedQueryRules"/>).</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The page and the total over its filters; <c>NotFound</c> for an unknown source, <c>Validation</c> for
    /// a filter, limit or cursor the rules refuse.</returns>
    Task<Result<PostSourceProcessedPage>> QueryPostSourceProcessedAsync(Guid postSourceId, PostSourceProcessedQuery query, CancellationToken cancellationToken = default);

    /// <summary>Reads one processed post in full: the post as the processed list shows it, the quotes behind its extracted
    /// fields and each AI pass with the inference it ran as.</summary>
    /// <param name="postSourceId">The source.</param>
    /// <param name="postId">The post.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The post's details; <c>NotFound</c> for an unknown source, and for a post the source does not show or the
    /// tags pass has not completed successfully (the processed list's own rule).</returns>
    Task<Result<PostSourceProcessedPostDetailsModel>> GetPostSourceProcessedPostAsync(Guid postSourceId, Guid postId, CancellationToken cancellationToken = default);

    /// <summary>Lists a post's revisions, newest first; a post from before revisions were kept has none.</summary>
    /// <param name="postId">The post.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The revisions; <c>NotFound</c> when the container holds no such post.</returns>
    Task<Result<IReadOnlyList<PostRevisionModel>>> ListPostRevisionsAsync(Guid postId, CancellationToken cancellationToken = default);
}
