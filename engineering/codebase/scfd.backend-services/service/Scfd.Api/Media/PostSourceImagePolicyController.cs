using Scfd.Application.Media.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scfd.Application.Media.Commands;
using Scfd.Application.Media.Queries;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;

namespace Scfd.Api.Media;

/// <summary>Exposes the instance image policy to SCFD operators.</summary>
[ApiController]
[Route("api/settings/post-source-images")]
[Authorize(Policy = ScfdScopeConstants.TenantsManage)]
public sealed class PostSourceImagePolicyController(ISender sender, CallerResolver callers) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Read(CancellationToken ct)
    {
        if (await callers.ResolveAsync(User, ct) is not { IsOperator: true })
            return Forbid();

        return Answer(await sender.SendAsync(new ReadPostSourceImagePolicyQuery(), ct));
    }

    [HttpPut]
    public async Task<IActionResult> Save([FromBody] PostSourceImagePolicyUpdate update, CancellationToken ct)
    {
        if (await callers.ResolveAsync(User, ct) is not { IsOperator: true })
            return Forbid();
        return Answer(await sender.SendAsync(new SavePostSourceImagePolicyCommand(update.PostPresets), ct));
    }

    private IActionResult Answer(AppResult<PostSourceImagePolicyModel> result)
    {
        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSourceImagePolicyModel>.Ok(success.Data)),
            failure => failure.Error is ValidationError validation && validation.Failures is [var field]
                ? BadRequest(new ProblemDetails { Title = field.Message })
                : this.ToProblem(failure.Error));
    }
}

/// <summary>Represents the request body for setting post image presets.</summary>
/// <param name="PostPresets">The selected presets. An empty selection preserves the original images.</param>
public sealed record PostSourceImagePolicyUpdate(IReadOnlyList<string>? PostPresets);
