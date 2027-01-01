using System.Collections;
using Microsoft.Extensions.Logging;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Logging;

namespace WoD.Sdk.Beta.Be.Observability.Logging;

/// <summary>Takes the message of every exception out of each event before the provider's sinks see it.</summary>
/// <remarks>It wraps the factory, so it holds for every category, the framework's and EF's included.</remarks>
/// <param name="inner">The provider's factory.</param>
internal sealed class RedactingLoggerFactory(ILoggerFactory inner) : ILoggerFactory
{
    /// <summary>Holds the shortest message looked for in an event's text; a shorter one carries nothing.</summary>
    private const int MinMessageLength = 4;

    private const string TemplateKey = "{OriginalFormat}";

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName)
    {
        return new RedactingLogger(inner.CreateLogger(categoryName));
    }

    /// <inheritdoc />
    public void AddProvider(ILoggerProvider provider)
    {
        inner.AddProvider(provider);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        inner.Dispose();
    }

    private sealed class RedactingLogger(ILogger inner) : ILogger
    {
        /// <inheritdoc />
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            if (state is Exception error)
                return inner.BeginScope(ExceptionText.Of(error));
            if (state is not IEnumerable<KeyValuePair<string, object?>> values || CarriedBy(values) is not { Count: > 0 } carried)
                return inner.BeginScope(state);

            var redaction = new Redaction(carried);
            return inner.BeginScope(redaction.State(redaction.Clean(state.ToString() ?? string.Empty), values));
        }

        /// <inheritdoc />
        public bool IsEnabled(LogLevel logLevel)
        {
            return inner.IsEnabled(logLevel);
        }

        /// <inheritdoc />
        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var values = state as IReadOnlyList<KeyValuePair<string, object?>>;
            var carried = CarriedBy(values ?? []);
            if (exception is not null)
                carried.Insert(0, exception);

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
                inner.Log(logLevel, eventId, redaction.State(message, values), stand, static (written, _) => written.ToString());
        }

        /// <summary>Returns the exceptions among the values, those of a list one by one.</summary>
        private static List<Exception> CarriedBy(IEnumerable<KeyValuePair<string, object?>> values)
        {
            List<Exception> carried = [];
            foreach (var (_, value) in values)
            {
                if (value is Exception error)
                    carried.Add(error);
                else if (value is IEnumerable<Exception> errors)
                    carried.AddRange(errors);
            }

            return carried;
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

            // An AppException's message is the error catalogue's text, which an event may carry; a start refusal is the host's.
            _replacements.AddRange(carried.SelectMany(ExceptionText.ChainOf)
                .Where(error => error is not AppException && ExceptionText.RefusalOf(error) is null
                    && error.Message.Length >= MinMessageLength)
                .Select(error => (error.Message, ExceptionNames.NameOf(error)))
                .OrderByDescending(replacement => replacement.Message.Length));
        }

        public string Clean(string text)
        {
            return _replacements.Aggregate(text, (written, replacement) =>
                written.Replace(replacement.Text, replacement.Stand, StringComparison.Ordinal));
        }

        public RedactedState State(string message, IEnumerable<KeyValuePair<string, object?>> values)
        {
            return new(message, [.. values.Select(pair => KeyValuePair.Create(pair.Key, Value(pair)))]);
        }

        private object? Value(KeyValuePair<string, object?> pair)
        {
            switch (pair.Value)
            {
                case null:
                    return null;
                case Exception error when pair.Key != TemplateKey:
                    return ExceptionText.Of(error);
                case IEnumerable<Exception> errors:
                    return errors.Select(ExceptionText.Of).ToArray();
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
        public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
        {
            return values.GetEnumerator();
        }

        /// <inheritdoc />
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        public override string ToString()
        {
            return message;
        }
    }
}
