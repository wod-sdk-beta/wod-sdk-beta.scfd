using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoD.Sdk.Beta.Be.Mediator;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Controllers;

/// <summary>Exposes the operator's tenant and credential registry.</summary>
[ApiController]
[Route(RegistrationRouteConstants.Tenants)]
public sealed class TenantsController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Registers a tenant.</summary>
    /// <param name="registration">The tenant to register.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost]
    [Authorize(Policy = ScfdScopeConstants.TenantsManage)]
    [ProducesResponseType<ApiResponse<TenantModel>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Register([FromBody] TenantRegistration registration, CancellationToken ct)
    {
        var result = await sender.SendAsync(new RegisterTenantCommand(registration), ct);

        return result.Match<IActionResult>(
            success => StatusCode(StatusCodes.Status201Created, ApiResponse<TenantModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Gets every tenant for an operator, or the browser session's own tenant.</summary>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet]
    [Authorize(Policy = AccessPolicies.TenantsRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<TenantModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new TenantGetAllQuery(resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<TenantModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a tenant.</summary>
    /// <param name="tenantId">The tenant's identifier.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("{tenantId:guid}")]
    [Authorize(Policy = AccessPolicies.TenantsRead)]
    [ProducesResponseType<ApiResponse<TenantModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid tenantId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetTenantQuery(tenantId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<TenantModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Issues an API key to a tenant; the secret is in this answer only.</summary>
    /// <param name="tenantId">The tenant the key acts for.</param>
    /// <param name="issue">The key's name, scopes and expiry.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost("{tenantId:guid}/" + RegistrationRouteConstants.TenantApiKeys)]
    [Authorize(Policy = ScfdScopeConstants.TenantsManage)]
    [ProducesResponseType<ApiResponse<IssuedApiKeyModel>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> IssueKey(
        Guid tenantId,
        [FromBody] ApiKeyIssue issue,
        CancellationToken ct)
    {
        var result = await sender.SendAsync(new IssueTenantApiKeyCommand(tenantId, issue), ct);

        return result.Match<IActionResult>(
            success => StatusCode(StatusCodes.Status201Created, ApiResponse<IssuedApiKeyModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Gets all of a tenant's API keys.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("{tenantId:guid}/" + RegistrationRouteConstants.TenantApiKeys)]
    [Authorize(Policy = ScfdScopeConstants.TenantsManage)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<ApiKeyModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllKeys(Guid tenantId, CancellationToken ct)
    {
        var result = await sender.SendAsync(new TenantApiKeyGetAllQuery(tenantId), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<ApiKeyModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Revokes a tenant's API key.</summary>
    /// <param name="tenantId">The tenant the key acts for.</param>
    /// <param name="keyId">The key's identifier.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpDelete("{tenantId:guid}/" + RegistrationRouteConstants.TenantApiKeys + "/{keyId:guid}")]
    [Authorize(Policy = ScfdScopeConstants.TenantsManage)]
    [ProducesResponseType<ApiResponse<ApiKeyModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RevokeKey(
        Guid tenantId,
        Guid keyId,
        CancellationToken ct)
    {
        var result = await sender.SendAsync(new RevokeTenantApiKeyCommand(tenantId, keyId), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<ApiKeyModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
