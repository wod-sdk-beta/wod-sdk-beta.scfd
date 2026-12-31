using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Queries;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Commands;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using OcharoContentSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoContentSourceRegistry;

namespace Scfd.Api.Ocharo;

/// <summary>Applies the reviewed private source preset under the operator's authority.</summary>
[ApiController]
[Route("api/ocharo/content-sources")]
[Authorize(Policy = ScfdScopeConstants.TenantsManage)]
public sealed class OcharoController(ISender sender) : ControllerBase
{
    /// <summary>Lists the reviewed presets without writing registry rows or starting network calls.</summary>
    [HttpGet("presets")]
    public async Task<IActionResult> Presets(CancellationToken ct)
    {
        var result = await sender.SendAsync(new OcharoContentSourcePresetGetAllQuery(), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<OcharoContentSourcePreset>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists publishers, channel roles and collection strategies without starting any runs.</summary>
    [HttpGet("registry")]
    public async Task<IActionResult> Registry(CancellationToken ct)
    {
        var result = await sender.SendAsync(new ReadOcharoContentSourceRegistryQuery(), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<OcharoContentSourceRegistry>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Creates missing private registry rows; repeated calls preserve existing operator settings.</summary>
    [HttpPost("setup")]
    public async Task<IActionResult> Setup([FromBody] OcharoSetupRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.SendAsync(new SetUpOcharoContentSourcesCommand(request), cancellationToken);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<OcharoSetup>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
