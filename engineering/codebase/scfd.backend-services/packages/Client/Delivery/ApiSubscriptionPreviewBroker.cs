using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Delivery;

/// <summary>Integrates selector previews over the SCFD service.</summary>
internal sealed class ApiSubscriptionPreviewBroker(HttpClient http) : ISubscriptionPreviewBroker
{
    /// <inheritdoc />
    public Task<Result<SubscriptionPreviewModel>> PreviewAsync(SubscriptionPreviewRequest request, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<SubscriptionPreviewModel>(http, HttpMethod.Post, DeliveryRouteConstants.SubscriptionPreview, request, cancellationToken);
    }
}
