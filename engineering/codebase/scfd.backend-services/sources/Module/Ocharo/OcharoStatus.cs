using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Represents the status of Ocharo's provisioned registry channels.</summary>
/// <param name="TenantId">The Ocharo tenant.</param>
/// <param name="Channels">One row per selected registry channel, in registry order.</param>
/// <param name="Subscriptions">The tenant's subscriptions that are not archived, oldest first.</param>
public sealed record OcharoStatus(
    Guid TenantId,
    IReadOnlyList<OcharoChannelStatus> Channels,
    IReadOnlyList<SubscriptionModel> Subscriptions);

/// <summary>Represents the pipeline status of one Ocharo registry channel.</summary>
/// <param name="ContentPublisherId">The publisher in the registry.</param>
/// <param name="ChannelId">The channel in the publisher.</param>
/// <param name="Pipeline">The channel's pipeline and schedules, if provisioned.</param>
public sealed record OcharoChannelStatus(
    string ContentPublisherId,
    string ChannelId,
    PipelineModel? Pipeline);
