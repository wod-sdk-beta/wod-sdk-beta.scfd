using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console.Queries;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Console;

/// <summary>Exposes the console sign-in mode and the session's SCFD permissions.</summary>
[ApiController]
[Route("api/console/access")]
public sealed class ConsoleAccessController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Reads the sign-in mode and permissions available through the browser session.</summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var caller = await callers.ResolveAsync(User, cancellationToken);
        var result = await sender.SendAsync(new GetConsoleAccessQuery(caller), cancellationToken);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<ConsoleAccessModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
