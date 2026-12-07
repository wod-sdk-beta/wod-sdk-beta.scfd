using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Represents the status of Ocharo's provisioned registry channels.</summary>
/// <param name="TenantId">The Ocharo tenant.</param>
/// <param name="Channels">One row per selected registry channel, in registry order.</param>
public sealed record OcharoStatus(Guid TenantId, IReadOnlyList<OcharoChannelStatus> Channels);

/// <summary>Represents the pipeline status of one Ocharo registry channel.</summary>
/// <param name="PostPublisherId">The publisher in the registry.</param>
/// <param name="ChannelId">The channel in the publisher.</param>
/// <param name="Pipeline">The channel's pipeline and schedules, if provisioned.</param>
public sealed record OcharoChannelStatus(string PostPublisherId, string ChannelId, PipelineModel? Pipeline);
