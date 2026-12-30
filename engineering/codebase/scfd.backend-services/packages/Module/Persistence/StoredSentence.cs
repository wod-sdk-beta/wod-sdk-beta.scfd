using System.Globalization;
using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Postgres.Text;
using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Writes and reads the key and the arguments a stored sentence keeps beside its English text.</summary>
/// <remarks>Described in <c>packages/Abstractions/Errors/errors.md</c> § Sentences a run keeps.</remarks>
internal static class StoredSentence
{
    /// <summary>Holds how long the arguments may be; a sentence with more of them keeps its English text alone.</summary>
    internal const int MaxArgumentsLength = 4096;

    private const string KeyMember = "key", ArgumentsMember = "args";

    /// <summary>Returns the key and the arguments to store beside the text; both null for a text from outside.</summary>
    /// <param name="sentence">The sentence, or null.</param>
    internal static (string? Key, string? Arguments) Columns(LocalizableText? sentence)
    {
        if (sentence?.Key is not { } key)
            return (null, null);
        if (sentence.Arguments.Count == 0)
            return (key, null);

        string arguments = StoredText.CleanJson(StoreJson.Write(Values(sentence.Arguments)));

        return arguments.Length > MaxArgumentsLength ? (null, null) : (key, arguments);
    }

    /// <summary>Reads a sentence from three columns in a row: the text, its key and its arguments.</summary>
    /// <param name="reader">The reader positioned on the row.</param>
    /// <param name="text">The position of the text.</param>
    /// <param name="key">The position of the key, with the arguments right after it.</param>
    internal static LocalizableText? Read(
        NpgsqlDataReader reader,
        int text,
        int key) => reader.IsDBNull(text) ? null
        : Read(reader.GetString(text), reader.IsDBNull(key) ? null : reader.GetString(key), reader.IsDBNull(key + 1) ? null : reader.GetString(key + 1));

    /// <summary>Reads a sentence; arguments that do not read leave its English text alone.</summary>
    /// <param name="text">The English text.</param>
    /// <param name="key">The stored key, or null.</param>
    /// <param name="arguments">The stored arguments as JSON, or null.</param>
    internal static LocalizableText Read(
        string text,
        string? key,
        string? arguments)
    {
        if (key is null || arguments is null)
            return new(text, key, null);

        try
        {
            using JsonDocument document = JsonDocument.Parse(arguments);

            return new(text, key, Values(document.RootElement));
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or ArgumentException)
        {
            return new(text);
        }
    }

    // A number and a truth value stay what they are, so a plural form can count; a sentence inside another keeps its own key.
    private static Dictionary<string, object?> Values(IReadOnlyDictionary<string, object?> arguments) =>
        arguments.ToDictionary(argument => argument.Key, argument => argument.Value switch
        {
            null or bool or byte or short or int or long or float or double or decimal => argument.Value,
            ErrorText word => Nested(word.ToText()),
            LocalizableText { Key: not null } sentence => Nested(sentence),
            IFormattable value => value.ToString(null, CultureInfo.InvariantCulture),
            _ => argument.Value.ToString(),
        }, StringComparer.Ordinal);

    private static Dictionary<string, object?> Nested(LocalizableText sentence) => new(StringComparer.Ordinal)
    {
        [KeyMember] = sentence.Key, [ArgumentsMember] = sentence.Arguments.Count == 0 ? null : Values(sentence.Arguments),
    };

    private static Dictionary<string, object?> Values(JsonElement arguments) =>
        arguments.EnumerateObject().ToDictionary(member => member.Name, member => Value(member.Value), StringComparer.Ordinal);

    private static object? Value(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.TryGetInt64(out long whole) ? whole : value.GetDecimal(),
        JsonValueKind.True or JsonValueKind.False => value.GetBoolean(),
        JsonValueKind.Object => new LocalizableText(string.Empty, value.GetProperty(KeyMember).GetString(),
            value.TryGetProperty(ArgumentsMember, out JsonElement nested) && nested.ValueKind == JsonValueKind.Object ? Values(nested) : null),
        _ => null,
    };
}
