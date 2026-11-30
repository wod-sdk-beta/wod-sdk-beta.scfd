using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Delivery;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Delivery.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Delivery.Controllers;

/// <summary>Counts what a selector would deliver over a container's posts, before a subscription holds it.</summary>
[ApiController]
[Route("api/subscriptions/preview")]
public sealed class SubscriptionPreviewController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Judges the container's live posts that changed in the window against a selector, saved or not, and writes nothing.</summary>
    [HttpPost]
    [Authorize(Policy = HarvestScopeConstants.SubscriptionsManage)]
    public async Task<IActionResult> Preview([FromBody] SubscriptionPreviewRequest request, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new PreviewSubscriptionQuery(request, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SubscriptionPreviewModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
