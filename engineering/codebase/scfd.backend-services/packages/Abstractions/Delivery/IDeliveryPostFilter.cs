using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Selects which captured posts enter subscriptions that request a host-registered filter.</summary>
public interface IDeliveryPostFilter
{
    /// <summary>Gets the stable, versioned key persisted by subscriptions.</summary>
    string Key { get; }

    /// <summary>Returns whether the captured envelope matches; a failure withholds delivery, not the capture.</summary>
    bool IsMatch(PostEnvelope envelope);

    /// <summary>Gets whether a tag-only revision goes without its <c>post.changed</c>; false by default.</summary>
    bool ShouldIgnoreTagOnlyUpdate => false;
}
