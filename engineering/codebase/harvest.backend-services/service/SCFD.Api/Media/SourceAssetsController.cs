using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SCFD.Application.Media.Queries;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Mediator;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;

namespace SCFD.Api.Media;

/// <summary>Streams private Files assets after checking access to their owning source.</summary>
[ApiController]
[Authorize(Policy = AccessPolicies.AnyCaller)]
public sealed class SourceAssetsController(ISender sender, CallerResolver callers) : ControllerBase
{
    [HttpGet("/" + RegistrationRouteConstants.Sources + "/{sourceId:guid}/" + SourceRouteConstants.Assets + "/{assetId:guid}")]
    public async Task<IActionResult> Read(Guid sourceId, Guid assetId, [FromQuery] string? preset, CancellationToken ct)
    {
        var caller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ReadSourceAssetQuery(sourceId, assetId, preset, caller), ct);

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
