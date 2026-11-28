using SCFD.Application.Media.Models;
using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SCFD.Application.Media.Commands;
using SCFD.Application.Media.Queries;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;

namespace SCFD.Api.Media;

/// <summary>Exposes the instance image policy to SCFD operators.</summary>
[ApiController]
[Route("api/settings/source-images")]
[Authorize(Policy = HarvestScopeConstants.TenantsManage)]
public sealed class SourceImagePolicyController(ISender sender, CallerResolver callers) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Read(CancellationToken ct)
    {
        if (await callers.ResolveAsync(User, ct) is not { IsOperator: true })
            return Forbid();

        return Answer(await sender.SendAsync(new ReadSourceImagePolicyQuery(), ct));
    }

    [HttpPut]
    public async Task<IActionResult> Save([FromBody] SourceImagePolicyUpdate update, CancellationToken ct)
    {
        if (await callers.ResolveAsync(User, ct) is not { IsOperator: true })
            return Forbid();
        return Answer(await sender.SendAsync(new SaveSourceImagePolicyCommand(update.PostPresets), ct));
    }

    private IActionResult Answer(AppResult<SourceImagePolicyModel> result)
    {
        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SourceImagePolicyModel>.Ok(success.Data)),
            failure => failure.Error is ValidationError validation && validation.Failures is [var field]
                ? BadRequest(new ProblemDetails { Title = field.Message })
                : this.ToProblem(failure.Error));
    }
}

/// <summary>Requests the preset selection for future media copies. An empty selection keeps the originals.</summary>
public sealed record SourceImagePolicyUpdate(IReadOnlyList<string>? PostPresets);
