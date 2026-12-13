namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Streams the writes of <c>scfd.runs</c> as they commit.</summary>
/// <remarks>Described in <c>packages/Module/Engine/engine.md</c> § Run feed.</remarks>
public interface IRunChangeFeed
{
    /// <summary>Subscribes at once and streams each change until <paramref name="cancellationToken"/> is cancelled.</summary>
    /// <remarks>Cancel the token to release the subscription, even when the sequence is never enumerated.</remarks>
    /// <param name="cancellationToken">Ends the subscription and releases its buffer.</param>
    /// <returns>The run changes; a resync item marks changes that may have been missed.</returns>
    IAsyncEnumerable<RunChange> SubscribeAsync(CancellationToken cancellationToken);
}
