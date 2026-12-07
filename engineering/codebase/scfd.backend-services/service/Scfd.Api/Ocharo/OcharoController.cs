using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Queries;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using OcharoPostSourceRegistry = WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoPostSourceRegistry;

namespace Scfd.Api.Ocharo;

/// <summary>Applies the reviewed private source preset under the operator's authority.</summary>
[ApiController]
[Route("api/ocharo/post-sources")]
[Authorize(Policy = ScfdScopeConstants.TenantsManage)]
public sealed class OcharoController(ISender sender) : ControllerBase
{
    /// <summary>Lists the reviewed presets without writing registry rows or starting network calls.</summary>
    [HttpGet("presets")]
    public async Task<IActionResult> Presets(CancellationToken ct)
    {
        var result = await sender.SendAsync(new ListOcharoPostSourcePresetsQuery(), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<OcharoPostSourcePreset>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists publishers, channel roles and collection strategies without starting any runs.</summary>
    [HttpGet("registry")]
    public async Task<IActionResult> Registry(CancellationToken ct)
    {
        var result = await sender.SendAsync(new ReadOcharoPostSourceRegistryQuery(), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<OcharoPostSourceRegistry>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Creates missing private registry rows; repeated calls preserve existing operator settings. Every publisher it
    /// sets up joins the instance's source catalog and is turned on; a request that names no publisher skips the publishers the
    /// instance turned off and lists them under <c>skipped</c>, while naming a publisher turns that publisher on even when it was off.</summary>
    [HttpPost("setup")]
    public async Task<IActionResult> Setup([FromBody] OcharoSetupRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.SendAsync(new SetUpOcharoPostSourcesCommand(request), cancellationToken);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<OcharoSetup>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
