using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Queries;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Delivery.Controllers;

/// <summary>Exposes tenant-owned pipeline and selector subscriptions and resumable pull delivery.</summary>
[ApiController]
[Route("api/subscriptions")]
public sealed class SubscriptionsController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Subscribes a tenant to a pipeline in an accessible container, or with a selector to Layer 1 tags and sources over one.</summary>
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

    /// <summary>Lists subscriptions owned by the caller.</summary>
    [HttpGet]
    [Authorize(Policy = AccessPolicies.AnyCaller)]
    public async Task<IActionResult> List([FromQuery] Guid? tenantId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListSubscriptionsQuery(tenantId, resolvedCaller), ct);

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
    [HttpGet("{subscriptionId:guid}/events")]
    [Authorize(Policy = ScfdScopeConstants.EventsRead)]
    public async Task<IActionResult> Pull(Guid subscriptionId, [FromQuery] string? cursor, [FromQuery] int limit = 100, CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new PullSubscriptionEventsQuery(subscriptionId, cursor, limit, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<CursorPage<DeliveryEvent>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Replaces a selector subscription's selector and re-judges its window on the same cursor.</summary>
    [HttpPut("{subscriptionId:guid}/selector")]
    [Authorize(Policy = ScfdScopeConstants.SubscriptionsManage)]
    public async Task<IActionResult> SetSelector(Guid subscriptionId, [FromBody] SelectorUpdate update, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SetSubscriptionSelectorCommand(subscriptionId, update, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SelectorUpdateModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Moves a subscription between active and suspended, or to archived, which is final.</summary>
    [HttpPut("{subscriptionId:guid}/state")]
    [Authorize(Policy = ScfdScopeConstants.SubscriptionsManage)]
    public async Task<IActionResult> SetState(Guid subscriptionId, [FromBody] SubscriptionStateUpdate update, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SetSubscriptionStateCommand(subscriptionId, update, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SubscriptionModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
