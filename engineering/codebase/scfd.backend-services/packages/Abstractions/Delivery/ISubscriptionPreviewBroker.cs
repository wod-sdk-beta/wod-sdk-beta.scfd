using WoW.Two.Sdk.Beta.Be.Foundation.Results;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Counts what a selector would deliver over a window of one container's posts, before it is saved.</summary>
public interface ISubscriptionPreviewBroker
{
    /// <summary>Reports a selector's counts per verdict, source and clause over a window; writes nothing.</summary>
    Task<Result<SubscriptionPreviewModel>> PreviewAsync(SubscriptionPreviewRequest request, CancellationToken cancellationToken = default);
}
