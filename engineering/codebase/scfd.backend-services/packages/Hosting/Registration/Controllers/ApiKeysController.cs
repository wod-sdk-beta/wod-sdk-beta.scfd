using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Controllers;

/// <summary>Exposes API key metadata by key identifier — operator scope <c>tenants:manage</c>.</summary>
[ApiController]
[Route(RegistrationRouteConstants.ApiKeys)]
[Authorize(Policy = HarvestScopeConstants.TenantsManage)]
public sealed class ApiKeysController(ISender sender) : ControllerBase
{
    /// <summary>Reads an API key's metadata.</summary>
    /// <param name="keyId">The key's identifier.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("{keyId:guid}")]
    [ProducesResponseType<ApiResponse<ApiKeyModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid keyId, CancellationToken ct)
    {
        var result = await sender.SendAsync(new GetApiKeyQuery(keyId), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<ApiKeyModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
