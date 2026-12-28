using System.Reflection;
using System.Text;
using WoD.Sdk.Beta.Be.Foundation.Logging;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Logging;

/// <summary>Writes an exception as its type, SQLSTATE and stack frames, without its message.</summary>
/// <remarks>Described in <c>engineering/engineering.md</c> § Exceptions in outputs.</remarks>
internal static class ExceptionText
{
    /// <summary>Holds the first word of SCFD's own start refusals, which this code authors.</summary>
    private const string RefusalPrefix = "SCFD ";

    private const int MaxDepth = 10;

    /// <summary>Returns the exception's type and frames, then those of each exception inside it.</summary>
    internal static string Of(Exception error)
    {
        var text = new StringBuilder();
        Append(text, error, depth: 0);

        return text.ToString();
    }

    /// <summary>Returns the exception and each one inside it.</summary>
    internal static IEnumerable<Exception> ChainOf(Exception error) => ChainOf(error, depth: 0);

    /// <summary>Returns the reason of a start SCFD refused itself, the one message kept; null otherwise.</summary>
    /// <remarks>It names only settings of the database and the host, and without it an operator cannot act.</remarks>
    internal static string? RefusalOf(Exception error) =>
        error is InvalidOperationException && error.Message.StartsWith(RefusalPrefix, StringComparison.Ordinal)
            ? error.Message
            : null;

    private static IEnumerable<Exception> ChainOf(Exception error, int depth) =>
        depth < MaxDepth
            ? InsideOf(error).SelectMany(inner => ChainOf(inner, depth + 1)).Prepend(error)
            : [error];

    private static IEnumerable<Exception> InsideOf(Exception error) => error switch
    {
        AggregateException aggregate => aggregate.InnerExceptions,
        ReflectionTypeLoadException load => load.LoaderExceptions.OfType<Exception>(),
        { InnerException: { } inner } => [inner],
        _ => [],
    };

    private static void Append(StringBuilder text, Exception error, int depth)
    {
        text.Append(ExceptionNames.NameOf(error));
        if (RefusalOf(error) is { } reason)
            text.Append(": ").Append(reason);
        if (error.StackTrace is { } frames)
            text.AppendLine().Append(frames);

        if (depth >= MaxDepth)
            return;

        foreach (var inner in InsideOf(error))
        {
            text.AppendLine().Append(" ---> ");
            Append(text, inner, depth + 1);
        }
    }
}
