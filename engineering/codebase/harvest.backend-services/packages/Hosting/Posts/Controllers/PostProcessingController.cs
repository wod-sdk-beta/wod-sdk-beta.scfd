using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Posts.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Posts.Controllers;

/// <summary>Exposes versioned processor results to authorized post readers.</summary>
[ApiController]
[Route("api/posts/{postId:guid}/processing")]
public sealed class PostProcessingController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Reads results for a visible post without starting a model call.</summary>
    [HttpGet]
    [Authorize(Policy = HarvestScopeConstants.PostsRead)]
    public async Task<IActionResult> List(Guid postId, [FromQuery] Guid containerId, [FromQuery] int limit = 50,
        [FromQuery] Guid? sourceId = null, CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListPostProcessingQuery(postId, containerId, limit, sourceId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PostProcessingModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
