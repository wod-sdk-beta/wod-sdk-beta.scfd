using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Ocharo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Ocharo;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Ocharo.Queries;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Ocharo.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace SCFD.Api.Ocharo;

/// <summary>Applies the reviewed private source preset under the operator's authority.</summary>
[ApiController]
[Route("api/ocharo/sources")]
[Authorize(Policy = HarvestScopeConstants.TenantsManage)]
public sealed class OcharoController(ISender sender) : ControllerBase
{
    /// <summary>Lists the reviewed presets without writing registry rows or starting network calls.</summary>
    [HttpGet("presets")]
    public async Task<IActionResult> Presets(CancellationToken ct)
    {
        var result = await sender.SendAsync(new ListOcharoSourcePresetsQuery(), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<OcharoSourcePreset>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists publisher groups, channel roles and collection strategies without starting any runs.</summary>
    [HttpGet("registry")]
    public async Task<IActionResult> Registry(CancellationToken ct)
    {
        var result = await sender.SendAsync(new ReadOcharoSourceRegistryQuery(), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<OcharoSourceRegistry>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Creates missing private registry rows; repeated calls preserve existing operator settings. Every publisher it
    /// sets up joins the instance's source catalog and is turned on; a request that names no group skips the publishers the
    /// instance turned off and lists them under <c>skipped</c>, while naming a group turns that publisher on even when it was off.</summary>
    [HttpPost("setup")]
    public async Task<IActionResult> Setup([FromBody] OcharoSetupRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.SendAsync(new SetUpOcharoSourcesCommand(request), cancellationToken);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<OcharoSetup>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
