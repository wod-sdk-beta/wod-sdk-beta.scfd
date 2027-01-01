using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>Records the range upsert events with their properties.</summary>
/// <remarks>Swap in <c>FakeLogCollector</c> once the tests reference its package.</remarks>
internal sealed class RangeEventRecorder : ILoggerProvider, ILogger
{
    private const int RangeUpsertedId = 2101;

    private readonly ConcurrentQueue<(LogLevel Level, IReadOnlyDictionary<string, object?> Properties)> _events = new();

    /// <summary>Gets the recorded events in order.</summary>
    internal IReadOnlyList<(LogLevel Level, IReadOnlyDictionary<string, object?> Properties)> Events => [.. _events];

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName)
    {
        return this;
    }

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        return null;
    }

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    /// <inheritdoc />
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (eventId.Id == RangeUpsertedId && state is IReadOnlyList<KeyValuePair<string, object?>> properties)
            _events.Enqueue((logLevel, properties.ToDictionary()));
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
