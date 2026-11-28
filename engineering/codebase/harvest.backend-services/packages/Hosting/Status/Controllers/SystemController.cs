using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Status.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Status.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Status.Controllers;

/// <summary>Exposes system status over HTTP.</summary>
[ApiController]
[Route("api/system")]
public sealed class SystemController(ISender sender) : ControllerBase
{
    /// <summary>Holds the name the service reports.</summary>
    private const string ServiceName = "harvest";

    /// <summary>Reports service liveness.</summary>
    /// <returns>The service name, liveness, running version and local worker setting.</returns>
    [HttpGet("status")]
    [AllowAnonymous]
    [ProducesResponseType<ApiResponse<SystemStatusDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Status(CancellationToken cancellationToken)
    {
        var result = await sender.SendAsync(new GetSystemStatusQuery(), cancellationToken);

        return result.Match<IActionResult>(success => Ok(ApiResponse<SystemStatusDto>.Ok(new SystemStatusDto
        {
            Service = ServiceName,
            Status = "ok",
            Version = success.Data.Version,
            LocalWorkerEnabled = success.Data.LocalWorkerEnabled,
        })), failure => this.ToProblem(failure.Error));
    }
}
