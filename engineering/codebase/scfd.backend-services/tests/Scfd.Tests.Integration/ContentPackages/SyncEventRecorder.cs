using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Records every event of a host with its category, level, id, properties and rendered text.</summary>
/// <remarks>Swap in <c>FakeLogCollector</c> once the tests reference its package.</remarks>
internal sealed class SyncEventRecorder : ILoggerProvider
{
    private readonly ConcurrentQueue<RecordedEvent> _events = new();

    /// <summary>Gets the recorded events in order.</summary>
    internal IReadOnlyList<RecordedEvent> Events => [.. _events];

    /// <summary>Gets the events of the sync boundary and coordinator at <c>Information</c> or above.</summary>
    internal IReadOnlyList<RecordedEvent> SyncEvents =>
        [.. _events.Where(item => item.Level >= LogLevel.Information && item.Category.Contains("ContentPackageSync", StringComparison.Ordinal))];

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName)
    {
        return new Recorder(categoryName, _events);
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }

    /// <summary>Represents one logged event.</summary>
    /// <param name="Category">The logger's category.</param>
    /// <param name="Level">The event's level.</param>
    /// <param name="Id">The event id.</param>
    /// <param name="Properties">The structured properties by name.</param>
    /// <param name="Message">The rendered message.</param>
    /// <param name="Exception">The exception passed to the event; none for a sync event.</param>
    internal sealed record RecordedEvent(
        string Category,
        LogLevel Level,
        int Id,
        IReadOnlyDictionary<string, object?> Properties,
        string Message,
        Exception? Exception);

    private sealed class Recorder(string category, ConcurrentQueue<RecordedEvent> events) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            events.Enqueue(new RecordedEvent(
                category,
                logLevel,
                eventId.Id,
                state is IReadOnlyList<KeyValuePair<string, object?>> properties ? properties.ToDictionary() : new Dictionary<string, object?>(),
                formatter(state, exception),
                exception));
        }
    }
}
