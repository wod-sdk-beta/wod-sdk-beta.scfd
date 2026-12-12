namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Streams the writes of <c>scfd.runs</c> as they commit, so a host can push them instead of being polled.</summary>
/// <remarks>Described in <c>engineering/codebase/scfd.backend-services/packages/Module/Engine/engine.md</c> § Run feed.</remarks>
public interface IRunChangeFeed
{
    /// <summary>Subscribes at once and streams each change until <paramref name="cancellationToken"/> is cancelled.</summary>
    /// <remarks>
    /// The subscription's buffer exists from this call, not from the first read, so a write right after the call is not missed. It
    /// lives until the enumeration ends or <paramref name="cancellationToken"/> is cancelled, so a caller that never enumerates must
    /// still cancel the token to release it.
    /// </remarks>
    /// <param name="cancellationToken">Ends the subscription, and releases its buffer even if the sequence was never enumerated.</param>
    /// <returns>The changes; a full buffer drops its oldest and the subscriber reads one resync item before its next change, and a reconnect adds one resync item to every subscriber.</returns>
    IAsyncEnumerable<RunChange> SubscribeAsync(CancellationToken cancellationToken);
}
