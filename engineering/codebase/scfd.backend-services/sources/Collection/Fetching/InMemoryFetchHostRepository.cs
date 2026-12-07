using System.Collections.Concurrent;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Keeps host state in process: one lock and one state per host, and a bounded validator cache.</summary>
/// <remarks>The default repository of <c>AddSourceCollection</c>. Pacing, pauses and robots last for the process; a restart reads
/// robots again and starts each host at its minimum gap. Validators keep the newest <see cref="MaximumValidators"/> URLs and
/// drop the oldest. A host that runs several workers, or needs the state to survive a restart, registers its own
/// <see cref="IFetchHostRepository"/>.</remarks>
public sealed class InMemoryFetchHostRepository : IFetchHostRepository
{
    /// <summary>Holds the maximum number of URLs with retained response validators.</summary>
    public const int MaximumValidators = 1024;

    private readonly ConcurrentDictionary<string, Host> _hosts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ResponseValidators> _validators = new(StringComparer.Ordinal);
    private readonly Queue<string> _validatorOrder = new();
    private readonly Lock _validatorLock = new();

    /// <inheritdoc />
    public async Task<IFetchHostLease> AcquireAsync(string host, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        var entry = _hosts.GetOrAdd(host, _ => new Host());
        await entry.Gate.WaitAsync(cancellationToken);
        return new Lease(this, entry);
    }

    private ResponseValidators? GetValidators(string url)
    {
        lock (_validatorLock)
            return _validators.GetValueOrDefault(url);
    }

    private void SaveValidators(string url, ResponseValidators validators)
    {
        lock (_validatorLock)
        {
            if (!_validators.ContainsKey(url))
            {
                _validatorOrder.Enqueue(url);
                while (_validatorOrder.Count > MaximumValidators)
                    _validators.Remove(_validatorOrder.Dequeue());
            }

            _validators[url] = validators;
        }
    }

    private sealed class Host
    {
        internal SemaphoreSlim Gate { get; } = new(1, 1);
        internal FetchHostState State { get; } = new();
    }

    private sealed class Lease(InMemoryFetchHostRepository repository, Host host) : IFetchHostLease
    {
        private int _disposed;

        /// <inheritdoc />
        public FetchHostState State => host.State;

        /// <inheritdoc />
        public Task SaveAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        /// <inheritdoc />
        public Task<ResponseValidators?> GetValidatorsAsync(string url, CancellationToken cancellationToken) =>
            Task.FromResult(repository.GetValidators(url));

        /// <inheritdoc />
        public Task SaveValidatorsAsync(string url, ResponseValidators validators, CancellationToken cancellationToken)
        {
            repository.SaveValidators(url, validators);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
                host.Gate.Release();
            return ValueTask.CompletedTask;
        }
    }
}
