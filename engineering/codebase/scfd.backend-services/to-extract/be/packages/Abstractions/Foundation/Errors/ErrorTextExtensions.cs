using System.Reflection;

namespace WoD.Sdk.Beta.Be.Foundation.Errors;

/// <summary>Reads the key of an error and the texts an assembly declares.</summary>
public static class ErrorTextExtensions
{
    /// <summary>Returns the stable key of the error's text, or null when the error names none.</summary>
    /// <param name="error">The error, built here or read from a problem body.</param>
    public static string? MessageKey(this AppError error)
    {
        ArgumentNullException.ThrowIfNull(error);

        return error.Metadata?.TryGetValue(ErrorText.KeyMetadata, out var key) == true ? key as string : null;
    }

    /// <summary>Returns the error with the key and the arguments of its text, as a problem body carries them.</summary>
    /// <param name="error">The error.</param>
    /// <param name="key">The text's key.</param>
    /// <param name="arguments">The arguments by name; a name the problem body or its headers reserve is left out.</param>
    public static AppError WithMessageKey(
        this AppError error,
        string key,
        IReadOnlyDictionary<string, object?> arguments)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(arguments);

        var known = arguments.Where(entry => !ErrorText.IsReserved(entry.Key)).ToArray();

        return error with { Metadata = new ErrorTextMetadata(key, [.. known.Select(entry => entry.Key)], [.. known.Select(entry => entry.Value)]) };
    }

    /// <summary>Lists the error texts an assembly declares in static fields.</summary>
    /// <param name="assembly">The assembly.</param>
    /// <returns>The texts, by declaring type and field name; empty when it declares none.</returns>
    public static IReadOnlyList<ErrorText> DeclaredErrorTexts(this Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        return
        [
            .. assembly.GetTypes()
                .Where(type => !type.ContainsGenericParameters)
                .SelectMany(type => type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                .Where(field => field.FieldType == typeof(ErrorText))
                .OrderBy(field => field.DeclaringType!.FullName, StringComparer.Ordinal).ThenBy(field => field.Name, StringComparer.Ordinal)
                .Select(field => (ErrorText)field.GetValue(null)!),
        ];
    }
}
