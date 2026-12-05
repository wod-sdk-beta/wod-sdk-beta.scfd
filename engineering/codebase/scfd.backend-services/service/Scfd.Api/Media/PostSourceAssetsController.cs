using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scfd.Application.Media.Queries;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Mediator;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;

namespace Scfd.Api.Media;

/// <summary>Streams private Files assets after checking access to their owning source.</summary>
[ApiController]
[Authorize(Policy = AccessPolicies.AnyCaller)]
public sealed class PostSourceAssetsController(ISender sender, CallerResolver callers) : ControllerBase
{
    [HttpGet("/" + RegistrationRouteConstants.PostSources + "/{postSourceId:guid}/" + PostSourceRouteConstants.Assets + "/{assetId:guid}")]
    public async Task<IActionResult> Read(Guid postSourceId, Guid assetId, [FromQuery] string? preset, CancellationToken ct)
    {
        var caller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ReadPostSourceAssetQuery(postSourceId, assetId, preset, caller), ct);

        return result.Match<IActionResult>(
            success =>
            {
                Response.Headers.CacheControl = "private, max-age=300";
                Response.Headers.XContentTypeOptions = "nosniff";
                return File(success.Data.Content, success.Data.ContentType);
            },
            failure => failure.Error.Type switch
            {
                AppErrorType.Unauthorized => Unauthorized(),
                AppErrorType.NotFound => NotFound(),
                AppErrorType.Forbidden => StatusCode(StatusCodes.Status403Forbidden),
                AppErrorType.Validation => BadRequest(new ProblemDetails { Title = failure.Error.Message }),
                _ => this.ToProblem(failure.Error),
            });
    }
}
