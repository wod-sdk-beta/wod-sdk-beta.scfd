using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Controllers;

/// <summary>Exposes one source group's short display name over HTTP; groups are declared and listed under
/// <c>api/sources/groups</c>, and a group's name is its identity and never changes here.</summary>
[ApiController]
[Route(SourceRouteConstants.Group)]
public sealed class SourceGroupsController(ISender sender) : ControllerBase
{
    /// <summary>Sets a group's short display name (operator only, as for a source's display name).</summary>
    /// <param name="groupId">The group's identifier.</param>
    /// <param name="update">The short name to set; blank or null clears it.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPut("{groupId:guid}")]
    [Authorize(Policy = AccessPolicies.ManageSources)]
    [ProducesResponseType<ApiResponse<SourceGroupModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid groupId, [FromBody] SourceGroupUpdate update, CancellationToken ct)
    {
        var result = await sender.SendAsync(new UpdateSourceGroupCommand(groupId, update), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SourceGroupModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
