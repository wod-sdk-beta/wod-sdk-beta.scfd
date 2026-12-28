using System.Collections;
using Microsoft.Extensions.Logging;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Logging;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Logging;

/// <summary>Takes the message of every exception out of each event before the provider's sinks see it.</summary>
/// <remarks>It wraps the factory, so it holds for every category, the framework's and EF's included.</remarks>
/// <param name="inner">The provider's factory.</param>
internal sealed class RedactingLoggerFactory(ILoggerFactory inner) : ILoggerFactory
{
    /// <summary>Holds the shortest message looked for in an event's text; a shorter one carries nothing.</summary>
    private const int MinMessageLength = 4;

    private const string TemplateKey = "{OriginalFormat}";

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new RedactingLogger(inner.CreateLogger(categoryName));

    /// <inheritdoc />
    public void AddProvider(ILoggerProvider provider) => inner.AddProvider(provider);

    /// <inheritdoc />
    public void Dispose() => inner.Dispose();

    private sealed class RedactingLogger(ILogger inner) : ILogger
    {
        /// <inheritdoc />
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => inner.BeginScope(state);

        /// <inheritdoc />
        public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);

        /// <inheritdoc />
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var values = state as IReadOnlyList<KeyValuePair<string, object?>>;
            List<Exception> carried = exception is null ? [] : [exception];
            for (int index = 0; values is not null && index < values.Count; index++)
                if (values[index].Value is Exception value)
                    carried.Add(value);

            if (carried.Count == 0)
            {
                inner.Log(logLevel, eventId, state, exception, formatter);
                return;
            }

            if (!inner.IsEnabled(logLevel))
                return;

            var redaction = new Redaction(carried);
            string message = redaction.Clean(formatter(state, exception));
            var stand = exception is null ? null : new RedactedException(exception);
            if (values is null)
                inner.Log(logLevel, eventId, message, stand, static (written, _) => written);
            else
                inner.Log(logLevel, eventId,
                    new RedactedState(message, [.. values.Select(pair => KeyValuePair.Create(pair.Key, redaction.Value(pair)))]),
                    stand, static (written, _) => written.ToString());
        }
    }

    /// <summary>The texts one event's exceptions would leak, and what stands for each.</summary>
    private sealed class Redaction
    {
        private readonly List<(string Text, string Stand)> _replacements = [];

        public Redaction(IReadOnlyList<Exception> carried)
        {
            // A whole rendering first: it holds the messages, and replacing those would break it apart.
            foreach (var error in carried)
                _replacements.Add((error.ToString(), ExceptionText.Of(error)));

            // An AppException's message is the error catalogue's text, which an event may carry; a start refusal is SCFD's.
            _replacements.AddRange(carried.SelectMany(ExceptionText.ChainOf)
                .Where(error => error is not AppException && ExceptionText.RefusalOf(error) is null
                    && error.Message.Length >= MinMessageLength)
                .Select(error => (error.Message, ExceptionNames.NameOf(error)))
                .OrderByDescending(replacement => replacement.Message.Length));
        }

        public string Clean(string text) =>
            _replacements.Aggregate(text, (written, replacement) =>
                written.Replace(replacement.Text, replacement.Stand, StringComparison.Ordinal));

        public object? Value(KeyValuePair<string, object?> pair)
        {
            switch (pair.Value)
            {
                case null:
                    return null;
                case Exception error when pair.Key != TemplateKey:
                    return ExceptionText.Of(error);
                default:
                    string written = pair.Value.ToString() ?? string.Empty;
                    string cleaned = Clean(written);

                    // A value that carries no message keeps its type, so a number stays a number in a structured sink.
                    return string.Equals(written, cleaned, StringComparison.Ordinal) ? pair.Value : cleaned;
            }
        }
    }

    /// <summary>An event's state with its values cleaned, read by a provider as the original would be.</summary>
    private sealed class RedactedState(string message, IReadOnlyList<KeyValuePair<string, object?>> values)
        : IReadOnlyList<KeyValuePair<string, object?>>
    {
        /// <inheritdoc />
        public int Count => values.Count;

        /// <inheritdoc />
        public KeyValuePair<string, object?> this[int index] => values[index];

        /// <inheritdoc />
        public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => values.GetEnumerator();

        /// <inheritdoc />
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public override string ToString() => message;
    }
}
