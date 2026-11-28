using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Commands;
using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Search.Models;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;

namespace Harvest.Tests.E2E;

/// <summary>Exercises the reusable ranking engine through a test-only controller.</summary>
[ApiController]
[Route("api/_test/post-search")]
public sealed class PostSearchEngineProbeController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Finds ranked posts with their original URLs.</summary>
    [HttpGet]
    [Authorize(Policy = HarvestScopeConstants.PostsRead)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<ApiResponse<PostSearchResult>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchPosts([FromQuery] ProbeSearchParameters parameters, CancellationToken ct)
    {
        var caller = await callers.ResolveAsync(User, ct);
        var query = parameters.ToQuery(
            caller,
            Request.Query["dateFilter.type"].Count > 1 ||
            Request.Query["dateFilter.start"].Count > 1 ||
            Request.Query["dateFilter.end"].Count > 1,
            kind: parameters.Kind);

        var result = await sender.SendAsync(query, ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSearchResult>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Embeds one batch of new or changed posts for an opted-in container.</summary>
    [HttpPost("index")]
    [Authorize(Policy = AccessPolicies.ManageStorage)]
    [ProducesResponseType<ApiResponse<PostSearchIndexed>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Index([FromQuery] Guid containerId, [FromQuery] int limit = 32, CancellationToken ct = default)
    {
        var caller = await callers.ResolveAsync(User, ct);

        var result = await sender.SendAsync(new IndexSearchPostsCommand(containerId, limit, caller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSearchIndexed>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Exposes the generic post-kind filter to engine tests.</summary>
    public sealed class ProbeSearchParameters : PostSearchParameters
    {
        /// <summary>Gets or sets a generic post kind.</summary>
        public PostSearchKind? Kind { get; set; }
    }
}
