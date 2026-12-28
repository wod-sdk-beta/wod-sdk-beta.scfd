using Scfd.Application.Media.Models;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scfd.Application.Media.Commands;
using Scfd.Application.Media.Queries;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;

namespace Scfd.Api.Media;

/// <summary>Exposes the instance image policy to SCFD operators.</summary>
[ApiController]
[Route(ContentSourceRouteConstants.ImageSettings)]
[Authorize(Policy = ScfdScopeConstants.TenantsManage)]
public sealed class ContentSourceImagePolicyController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Returns the instance image policy to an operator.</summary>
    [HttpGet]
    public async Task<IActionResult> Read(CancellationToken ct)
    {
        if (await callers.ResolveAsync(User, ct) is not { IsOperator: true })
            return Forbid();

        return Answer(await sender.SendAsync(new ReadContentSourceImagePolicyQuery(), ct));
    }

    /// <summary>Sets the post image presets for an operator.</summary>
    [HttpPut]
    public async Task<IActionResult> Save([FromBody] ContentSourceImagePolicyUpdate update, CancellationToken ct)
    {
        if (await callers.ResolveAsync(User, ct) is not { IsOperator: true })
            return Forbid();
        return Answer(await sender.SendAsync(new SaveContentSourceImagePolicyCommand(update.PostPresets), ct));
    }

    private IActionResult Answer(AppResult<ContentSourceImagePolicyModel> result)
    {
        return result.Match<IActionResult>(
            success => Ok(ApiResponse<ContentSourceImagePolicyModel>.Ok(success.Data)),
            failure => failure.Error is ValidationError validation && validation.Failures is [var field]
                ? BadRequest(new ProblemDetails { Title = field.Message })
                : this.ToProblem(failure.Error));
    }
}

/// <summary>Represents the request body for setting post image presets.</summary>
/// <param name="PostPresets">The selected presets. An empty selection preserves the original images.</param>
public sealed record ContentSourceImagePolicyUpdate(IReadOnlyList<string>? PostPresets);
