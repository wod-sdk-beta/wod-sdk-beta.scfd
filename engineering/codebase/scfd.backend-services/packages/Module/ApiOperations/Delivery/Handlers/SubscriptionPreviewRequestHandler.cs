using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Queries;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Handlers;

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
