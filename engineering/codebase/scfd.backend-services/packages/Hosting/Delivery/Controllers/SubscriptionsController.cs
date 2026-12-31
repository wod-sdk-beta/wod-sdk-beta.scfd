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
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Commands;
using WoD.Sdk.Beta.Be.Mediator;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Delivery.Controllers;

/// <summary>Exposes tenant-owned pipeline and selector subscriptions and resumable pull delivery.</summary>
[ApiController]
[Route(DeliveryRouteConstants.Subscriptions)]
public sealed class SubscriptionsController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Subscribes a tenant to a pipeline, or with a selector to Layer 1 tags and sources.</summary>
    [HttpPost]
    [Authorize(Policy = ScfdScopeConstants.SubscriptionsManage)]
    public async Task<IActionResult> Subscribe([FromBody] SubscriptionDeclaration declaration, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SubscribeToPostsCommand(declaration, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => StatusCode(StatusCodes.Status201Created, ApiResponse<SubscriptionModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Gets all the caller's subscriptions, or only those whose context names a catalog.</summary>
    [HttpGet]
    [Authorize(Policy = AccessPolicies.AnyCaller)]
    public async Task<IActionResult> GetAll(
        [FromQuery(Name = DeliveryRouteConstants.TenantIdParameter)] Guid? tenantId,
        [FromQuery(Name = DeliveryRouteConstants.CatalogParameter)] string? catalog,
        CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SubscriptionGetAllQuery(tenantId, catalog, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<SubscriptionModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a subscription owned by the caller.</summary>
    [HttpGet("{subscriptionId:guid}")]
    [Authorize(Policy = ScfdScopeConstants.EventsRead)]
    public async Task<IActionResult> Get(Guid subscriptionId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetSubscriptionQuery(subscriptionId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SubscriptionModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a snapshot-stable event page, returning a cursor suitable for a later poll.</summary>
    [HttpGet("{subscriptionId:guid}/" + DeliveryRouteConstants.Events)]
    [Authorize(Policy = ScfdScopeConstants.EventsRead)]
    public async Task<IActionResult> Pull(
        Guid subscriptionId,
        [FromQuery(Name = DeliveryRouteConstants.CursorParameter)] string? cursor,
        [FromQuery(Name = DeliveryRouteConstants.LimitParameter)] int limit = 100,
        CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new PullSubscriptionEventsQuery(subscriptionId, cursor, limit, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<CursorPage<DeliveryEvent>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Replaces a selector subscription's selector and re-judges its window on the same cursor.</summary>
    [HttpPut("{subscriptionId:guid}/" + DeliveryRouteConstants.Selector)]
    [Authorize(Policy = ScfdScopeConstants.SubscriptionsManage)]
    public async Task<IActionResult> SetSelector(
        Guid subscriptionId,
        [FromBody] SelectorUpdate update,
        CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SetSubscriptionSelectorCommand(subscriptionId, update, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SelectorUpdateModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Moves a subscription between active and suspended, or to archived, which is final.</summary>
    [HttpPut("{subscriptionId:guid}/" + DeliveryRouteConstants.State)]
    [Authorize(Policy = ScfdScopeConstants.SubscriptionsManage)]
    public async Task<IActionResult> SetState(
        Guid subscriptionId,
        [FromBody] SubscriptionStateUpdate update,
        CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SetSubscriptionStateCommand(subscriptionId, update, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SubscriptionModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
