using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Represents an engine host lane's pause in force and its queue.</summary>
public sealed record HostHealthModel
{
    /// <summary>Gets the source host.</summary>
    public required string HostKey { get; init; }
    /// <summary>Gets the step lane.</summary>
    public required string Lane { get; init; }
    /// <summary>Gets when the lane's work may be claimed again (UTC); null when no pause holds it.</summary>
    public DateTimeOffset? PausedUntilUtc { get; init; }
    /// <summary>Gets whose pause lasts longest, the host's or the lane's; null when not paused.</summary>
    public HostPauseScopeType? PauseScopeType { get; init; }
    /// <summary>Gets what the host answered that paused it; null when not paused or it names no outcome.</summary>
    public FetchOutcomeType? PauseReasonType { get; init; }
    /// <summary>Gets the challenge behind that pause; null when not paused or none was met.</summary>
    [JsonConverter(typeof(PascalCaseEnumConverter<ChallengeType>))]
    public ChallengeType? PauseChallengeType { get; init; }
    /// <summary>Gets the lane's consecutive failures.</summary>
    public int ConsecutiveFailures { get; init; }
    /// <summary>Gets the last challenge kind.</summary>
    [JsonConverter(typeof(PascalCaseEnumConverter<ChallengeType>))]
    public ChallengeType? LastChallengeType { get; init; }
    /// <summary>Gets the number of queued items.</summary>
    public int Queued { get; init; }
    /// <summary>Gets the number of running items.</summary>
    public int Running { get; init; }
}
