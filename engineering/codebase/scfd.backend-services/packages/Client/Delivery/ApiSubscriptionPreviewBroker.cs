using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Delivery;

/// <summary>Integrates selector previews over the SCFD service.</summary>
internal sealed class ApiSubscriptionPreviewBroker(HttpClient http) : ISubscriptionPreviewBroker
{
    /// <inheritdoc />
    public Task<Result<SubscriptionPreviewModel>> PreviewAsync(SubscriptionPreviewRequest request, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<SubscriptionPreviewModel>(http, HttpMethod.Post, DeliveryRouteConstants.SubscriptionPreview, request, cancellationToken);
}
