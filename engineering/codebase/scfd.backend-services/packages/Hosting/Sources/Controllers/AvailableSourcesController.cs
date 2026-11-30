using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Queries;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Sources.Controllers;

/// <summary>Exposes the sources a caller can read within a container.</summary>
[ApiController]
[Route(PostSearchRouteConstants.Sources)]
public sealed class AvailableSourcesController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Lists visible source and group IDs for the container.</summary>
    [HttpGet]
    [Authorize(Policy = HarvestScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<PostSearchSources>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllSources([FromQuery] Guid containerId, CancellationToken ct)
    {
        var caller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetAllSearchSourcesQuery(containerId, caller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSearchSources>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
