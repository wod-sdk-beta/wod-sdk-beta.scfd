namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Represents a host's pause state before it was cleared.</summary>
/// <param name="HostKey">The host.</param>
/// <param name="Lane">The one lane the write cleared, or null when it cleared every lane of the host.</param>
/// <param name="AtUtc">When the write ran: a value after it was a pause in force.</param>
/// <param name="Lanes">Each cleared lane's values before the write, ordered by lane.</param>
/// <param name="HostPausedUntilUtc">The host's own pause (<c>host_state.paused_until</c>) before the write.</param>
/// <param name="RetryAfterUntilUtc">The host's Retry-After (<c>host_state.retry_after_until</c>) before the write.</param>
/// <param name="PauseReasonType">The host's pause reason (<c>host_state.pause_reason</c>) before the write.</param>
public sealed record HostUnpause(
    string HostKey,
    string? Lane,
    DateTimeOffset AtUtc,
    IReadOnlyList<HostLaneUnpause> Lanes,
    DateTimeOffset? HostPausedUntilUtc,
    DateTimeOffset? RetryAfterUntilUtc,
    string? PauseReasonType)
{
    /// <summary>Gets whether any pause the write cleared was still in force: a lane's, the host's or its Retry-After.</summary>
    public bool WasPaused => HostPausedUntilUtc > AtUtc || RetryAfterUntilUtc > AtUtc || Lanes.Any(lane => lane.PausedUntilUtc > AtUtc);
}

/// <summary>Represents a host lane's pause state before it was cleared.</summary>
/// <param name="Lane">The lane.</param>
/// <param name="PausedUntilUtc">The lane's pause (<c>host_lane.paused_until</c>).</param>
/// <param name="ConsecutiveFailures">The lane's refusals in a row (<c>host_lane.consecutive_failures</c>).</param>
/// <param name="LastChallengeType">The lane's last challenge, which the write keeps.</param>
public sealed record HostLaneUnpause(string Lane, DateTimeOffset? PausedUntilUtc, int ConsecutiveFailures, string? LastChallengeType);
