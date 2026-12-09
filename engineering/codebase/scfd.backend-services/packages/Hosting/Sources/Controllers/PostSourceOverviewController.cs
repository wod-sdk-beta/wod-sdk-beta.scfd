using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Sources.Controllers;

/// <summary>Exposes the console's Sources reads inside the containers a caller may see: the overview, a source's summary and
/// publishers take <c>pipelines:read</c>, a source's posts and a post's revisions take <c>posts:read</c>.</summary>
[ApiController]
public sealed class PostSourceOverviewController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Reads one overview per registered source of a visible container.</summary>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + PostSourceRouteConstants.Overview)]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<PostSourceOverviewModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Overview(CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListPostSourceOverviewsQuery(resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PostSourceOverviewModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a visible source's Overview tab summary: what needs the operator, each section's available stages now
    /// and next, and its activity by UTC day over 53 weeks.</summary>
    /// <param name="postSourceId">The source.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + RegistrationRouteConstants.PostSources + "/{postSourceId:guid}/" + PostSourceRouteConstants.Summary)]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<PostSourceSummaryModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary(Guid postSourceId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetPostSourceSummaryQuery(postSourceId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSourceSummaryModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists the posts a visible source shows, newest first.</summary>
    /// <param name="postSourceId">The source.</param>
    /// <param name="limit">The most posts to return, 1–500.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + RegistrationRouteConstants.PostSources + "/{postSourceId:guid}/" + PostSourceRouteConstants.Posts)]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<PostSourcePostModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Posts(Guid postSourceId, [FromQuery(Name = PostSourceRouteConstants.LimitParameter)] int limit = PostSourceConstants.DefaultPostsLimit,
        CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListPostSourcePostsQuery(postSourceId, limit, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PostSourcePostModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Queries the visible source's full Posts collection and returns one page with facet counts.</summary>
    /// <param name="postSourceId">The source.</param>
    /// <param name="query">The search, filters, and page request.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost("/" + RegistrationRouteConstants.PostSources + "/{postSourceId:guid}/" + PostSourceRouteConstants.PostQuery)]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [RequestSizeLimit(16_384)]
    [ProducesResponseType<ApiResponse<PostSourcePostPage>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> QueryPosts(Guid postSourceId, [FromBody] PostSourcePostQuery query, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SearchPostSourcePostsQuery(postSourceId, query, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSourcePostPage>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Queries one page of the visible source's processed posts with the Posts query's search, filters and
    /// order: tags and extraction summary, with each answer's provider, model, prompt version, cost and latency.</summary>
    /// <param name="postSourceId">The source.</param>
    /// <param name="query">The search, filters, order and page request.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost("/" + RegistrationRouteConstants.PostSources + "/{postSourceId:guid}/" + PostSourceRouteConstants.ProcessedQuery)]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [RequestSizeLimit(16_384)]
    [ProducesResponseType<ApiResponse<PostSourceProcessedPage>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Processed(Guid postSourceId, [FromBody] PostSourceProcessedQuery query, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListProcessedPostSourcePostsQuery(postSourceId, query, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSourceProcessedPage>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads one processed post of the visible source in full: the post as the list shows it, the quotes behind its
    /// extracted fields and each AI pass with its inference id.</summary>
    /// <param name="postSourceId">The source.</param>
    /// <param name="postId">The post.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + RegistrationRouteConstants.PostSources + "/{postSourceId:guid}/" + PostSourceRouteConstants.Processed + "/{postId:guid}")]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<PostSourceProcessedPostDetailsModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ProcessedPost(Guid postSourceId, Guid postId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetProcessedPostSourcePostQuery(postSourceId, postId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSourceProcessedPostDetailsModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists a visible post's revisions, newest first; the container may be named, else the caller's visible
    /// containers are searched.</summary>
    /// <param name="postId">The post.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + PostRouteConstants.Posts + "/{postId:guid}/" + PostSourceRouteConstants.Revisions)]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<PostRevisionModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Revisions(Guid postId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListPostRevisionsQuery(postId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PostRevisionModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
