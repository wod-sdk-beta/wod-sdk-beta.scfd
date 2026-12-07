namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Keeps the newest <see cref="MaximumEntries"/> checkpoints in memory for the process; the oldest go first.</summary>
public sealed class InMemorySourceCollectionCheckpointRepository : ISourceCollectionCheckpointRepository
{
    /// <summary>Holds the maximum number of retained checkpoints.</summary>
    public const int MaximumEntries = 65536;

    private readonly Lock gate = new();
    private readonly Dictionary<(string Pipeline, string ExternalKey), string> hashes = [];
    private readonly Queue<(string Pipeline, string ExternalKey)> order = new();

    /// <inheritdoc />
    public Task<bool> HasAsync(SourceCollectionCheckpoint checkpoint, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);
        lock (gate)
            return Task.FromResult(hashes.TryGetValue((checkpoint.Pipeline, checkpoint.ExternalKey), out var hash)
                && string.Equals(hash, checkpoint.SummaryHash, StringComparison.Ordinal));
    }

    /// <inheritdoc />
    public Task SaveAsync(SourceCollectionCheckpoint checkpoint, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);
        var key = (checkpoint.Pipeline, checkpoint.ExternalKey);
        lock (gate)
        {
            if (!hashes.ContainsKey(key))
            {
                order.Enqueue(key);
                while (order.Count > MaximumEntries)
                    hashes.Remove(order.Dequeue());
            }
            hashes[key] = checkpoint.SummaryHash;
        }

        return Task.CompletedTask;
    }
}
