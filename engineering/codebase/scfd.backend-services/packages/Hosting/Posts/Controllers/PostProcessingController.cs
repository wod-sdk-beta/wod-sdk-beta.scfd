using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Posts.Controllers;

/// <summary>Exposes versioned processor results to authorized post readers.</summary>
[ApiController]
[Route("api/posts/{postId:guid}/processing")]
public sealed class PostProcessingController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Reads results for a visible post without starting a model call.</summary>
    [HttpGet]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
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
