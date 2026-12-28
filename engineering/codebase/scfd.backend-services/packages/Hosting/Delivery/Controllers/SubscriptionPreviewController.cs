using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Queries;
using WoD.Sdk.Beta.Be.Mediator;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Delivery.Controllers;

/// <summary>Counts what a selector would deliver over the stored posts, before a subscription holds it.</summary>
[ApiController]
[Route(DeliveryRouteConstants.SubscriptionPreview)]
public sealed class SubscriptionPreviewController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Judges a window's changed live and suspect posts against a selector, saved or not; writes nothing.</summary>
    [HttpPost]
    [Authorize(Policy = ScfdScopeConstants.SubscriptionsManage)]
    public async Task<IActionResult> Preview([FromBody] SubscriptionPreviewRequest request, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new PreviewSubscriptionQuery(request, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SubscriptionPreviewModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
