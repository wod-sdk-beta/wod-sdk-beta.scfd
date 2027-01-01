using System.Collections.Immutable;
using System.Reflection;
using System.Text;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Logging;

namespace WoD.Sdk.Beta.Be.Observability.Logging;

/// <summary>Writes an exception as its type, SQLSTATE and stack frames, without its message.</summary>
internal static class ExceptionText
{
    /// <summary>Holds the start of the refusal of a store at another level, which names sets and migrations.</summary>
    private const string LevelRefusalPrefix = "The database does not match this build";

    /// <summary>Holds the start of the service container's assembly names; its messages name types only.</summary>
    private const string ContainerAssemblyPrefix = "Microsoft.Extensions.DependencyInjection";

    private const int MaxDepth = 10;

    /// <summary>Holds the starts of the refusals a host authors; the crash report and the spans are process-wide too.</summary>
    private static ImmutableHashSet<string> _refusalStarts = [LevelRefusalPrefix];

    /// <summary>Adds starts of refusals the host authors, for the life of the process.</summary>
    internal static void KeepRefusals(IReadOnlyCollection<string> starts)
    {
        foreach (string start in starts)
            ArgumentException.ThrowIfNullOrWhiteSpace(start, nameof(starts));

        ImmutableInterlocked.Update(ref _refusalStarts, static (known, added) => known.Union(added), starts);
    }

    /// <summary>Returns the exception's type and frames, then those of each exception inside it.</summary>
    internal static string Of(Exception error)
    {
        return Write(error, RefusalOf);
    }

    /// <summary>Returns the same for an exception that ends the process, with why a start or a verb was refused.</summary>
    internal static string OfCrash(Exception error)
    {
        return Write(error, static raised => RefusalOf(raised) ?? CatalogueTextOf(raised));
    }

    /// <summary>Returns the exception and each one inside it.</summary>
    internal static IEnumerable<Exception> ChainOf(Exception error)
    {
        return ChainOf(error, depth: 0);
    }

    /// <summary>Returns the reason of a refused start, the one message kept everywhere; null otherwise.</summary>
    /// <remarks>It names only settings, migrations and types, and without it an operator cannot act.</remarks>
    internal static string? RefusalOf(Exception error)
    {
        return error is InvalidOperationException
            && (_refusalStarts.Any(start => error.Message.StartsWith(start, StringComparison.Ordinal))
                || error.Source?.StartsWith(ContainerAssemblyPrefix, StringComparison.Ordinal) is true)
                ? error.Message
                : null;
    }

    /// <summary>Returns the text of a broken setting rule or of the error catalogue; null otherwise.</summary>
    private static string? CatalogueTextOf(Exception error)
    {
        return error switch
        {
            OptionsValidationException => error.Message,
            // An unexpected error can quote what the database said; a failed migration has its own event.
            AppException { Error.Type: not AppErrorType.Unexpected } => error.Message,
            _ => null,
        };
    }

    private static IEnumerable<Exception> ChainOf(Exception error, int depth)
    {
        return depth < MaxDepth
            ? InsideOf(error).SelectMany(inner => ChainOf(inner, depth + 1)).Prepend(error)
            : [error];
    }

    private static IEnumerable<Exception> InsideOf(Exception error)
    {
        return error switch
        {
            AggregateException aggregate => aggregate.InnerExceptions,
            ReflectionTypeLoadException load => load.LoaderExceptions.OfType<Exception>(),
            { InnerException: { } inner } => [inner],
            _ => [],
        };
    }

    private static string Write(Exception error, Func<Exception, string?> reasonOf)
    {
        var text = new StringBuilder();
        Append(text, error, reasonOf, depth: 0);

        return text.ToString();
    }

    private static void Append(
        StringBuilder text,
        Exception error,
        Func<Exception, string?> reasonOf,
        int depth)
    {
        text.Append(ExceptionNames.NameOf(error));
        if (reasonOf(error) is { } reason)
            text.Append(": ").Append(reason);
        if (error.StackTrace is { } frames)
            text.AppendLine().Append(frames);

        if (depth >= MaxDepth)
            return;

        foreach (var inner in InsideOf(error))
        {
            text.AppendLine().Append(" ---> ");
            Append(text, inner, reasonOf, depth + 1);
        }
    }
}
