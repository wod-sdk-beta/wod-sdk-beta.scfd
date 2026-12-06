using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Handlers;

internal sealed class SubscriptionPreviewRequestHandler(ISubscriptionPreviewBroker preview)
    : IQueryHandler<PreviewSubscriptionQuery, AppResult<SubscriptionPreviewModel>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<SubscriptionPreviewModel>> HandleAsync(PreviewSubscriptionQuery message, CancellationToken ct)
    {
        var (request, resolvedCaller) = message;

        Caller? caller = resolvedCaller;

        if (caller is null || (!caller.IsOperator && caller.TenantId != request.TenantId))
            return AppResult<SubscriptionPreviewModel>.Fail(AppErrorFactory.NotFound("The tenant was not found."));

        return (await preview.PreviewAsync(request, ct)).ToAppResult();
    }
}
