namespace WoD.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Accesses the newest <see cref="MaximumEntries"/> checkpoints in memory; the oldest go first.</summary>
public sealed class InMemorySourceCollectionCheckpointRepository : ISourceCollectionCheckpointRepository
{
    /// <summary>Holds the maximum number of retained checkpoints.</summary>
    public const int MaximumEntries = 65536;

    private readonly Lock _gate = new();
    private readonly Dictionary<(string Pipeline, string ExternalKey), string> _hashes = [];
    private readonly Queue<(string Pipeline, string ExternalKey)> _order = new();

    /// <inheritdoc />
    public Task<bool> HasAsync(SourceCollectionCheckpoint checkpoint, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);
        lock (_gate)
            return Task.FromResult(_hashes.TryGetValue((checkpoint.Pipeline, checkpoint.ExternalKey), out var hash)
                && string.Equals(hash, checkpoint.SummaryHash, StringComparison.Ordinal));
    }

    /// <inheritdoc />
    public Task SaveAsync(SourceCollectionCheckpoint checkpoint, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);
        var key = (checkpoint.Pipeline, checkpoint.ExternalKey);
        lock (_gate)
        {
            if (!_hashes.ContainsKey(key))
            {
                _order.Enqueue(key);
                while (_order.Count > MaximumEntries)
                    _hashes.Remove(_order.Dequeue());
            }
            _hashes[key] = checkpoint.SummaryHash;
        }

        return Task.CompletedTask;
    }
}
