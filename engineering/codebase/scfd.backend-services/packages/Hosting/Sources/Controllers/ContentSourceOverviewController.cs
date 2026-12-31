using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;
using WoD.Sdk.Beta.Be.Mediator;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Sources.Controllers;

/// <summary>Exposes the console's Sources reads.</summary>
[ApiController]
public sealed class ContentSourceOverviewController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Reads one overview per registered source.</summary>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + ContentSourceRouteConstants.Overview)]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<ContentSourceOverviewModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Overview(CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ContentSourceOverviewGetAllQuery(resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<ContentSourceOverviewModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a visible source's Overview tab summary.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + RegistrationRouteConstants.ContentSources + "/{contentSourceId:guid}/" + ContentSourceRouteConstants.Summary)]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<ContentSourceSummaryModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary(Guid contentSourceId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetContentSourceSummaryQuery(contentSourceId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<ContentSourceSummaryModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists the posts a visible source shows, newest first.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="limit">The most posts to return, 1–500.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + RegistrationRouteConstants.ContentSources + "/{contentSourceId:guid}/" + ContentSourceRouteConstants.Posts)]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<ContentSourcePostModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Posts(
        Guid contentSourceId,
        [FromQuery(Name = ContentSourceRouteConstants.LimitParameter)] int limit = PostQueryConstants.DefaultPostsLimit,
        CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ContentSourcePostGetAllQuery(contentSourceId, limit, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<ContentSourcePostModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Queries the visible source's full Posts collection and returns one page with facet counts.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="query">The search, filters, and page request.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost("/" + RegistrationRouteConstants.ContentSources + "/{contentSourceId:guid}/" + ContentSourceRouteConstants.PostQuery)]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [RequestSizeLimit(16_384)]
    [ProducesResponseType<ApiResponse<ContentSourcePostPage>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> QueryPosts(
        Guid contentSourceId,
        [FromBody] ContentSourcePostQuery query,
        CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SearchContentSourcePostsQuery(contentSourceId, query, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<ContentSourcePostPage>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Queries one page of the visible source's processed posts, as the Posts query does.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="query">The search, filters, order and page request.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost("/" + RegistrationRouteConstants.ContentSources + "/{contentSourceId:guid}/" + ContentSourceRouteConstants.ProcessedQuery)]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [RequestSizeLimit(16_384)]
    [ProducesResponseType<ApiResponse<ContentSourceProcessedPage>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Processed(
        Guid contentSourceId,
        [FromBody] ContentSourceProcessedQuery query,
        CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ProcessedContentSourcePostGetAllQuery(contentSourceId, query, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<ContentSourceProcessedPage>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads one processed post of the visible source in full.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="postId">The post.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + RegistrationRouteConstants.ContentSources + "/{contentSourceId:guid}/" + ContentSourceRouteConstants.Processed + "/{postId:guid}")]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<ContentSourceProcessedPostDetailsModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ProcessedPost(
        Guid contentSourceId,
        Guid postId,
        CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetProcessedContentSourcePostQuery(contentSourceId, postId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<ContentSourceProcessedPostDetailsModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists a visible post's revisions, newest first.</summary>
    /// <param name="postId">The post.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + PostRouteConstants.Posts + "/{postId:guid}/" + ContentSourceRouteConstants.Revisions)]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<PostRevisionModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Revisions(Guid postId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new PostRevisionGetAllQuery(postId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PostRevisionModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
