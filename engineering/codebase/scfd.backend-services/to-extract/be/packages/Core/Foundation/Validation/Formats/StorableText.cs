using System.Buffers;
using System.Text;
using System.Text.Json;

namespace WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

/// <summary>Tells what PostgreSQL takes as text: no NUL character and no unpaired surrogate.</summary>
public static class StorableText
{
    /// <summary>Whether the store can hold a text.</summary>
    /// <param name="text">The text.</param>
    public static bool IsStorable(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var rest = text.AsSpan();
        while (!rest.IsEmpty)
        {
            if (Rune.DecodeFromUtf16(rest, out var rune, out var length) != OperationStatus.Done || rune.Value == 0)
                return false;

            rest = rest[length..];
        }

        return true;
    }

    /// <summary>Whether a text is one JSON value whose names and strings the store can hold.</summary>
    /// <param name="json">The text.</param>
    public static bool IsStorableJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        try
        {
            using var document = JsonDocument.Parse(json);
            return IsStorable(document.RootElement);
        }
        // An unpaired surrogate throws ArgumentException when raw and InvalidOperationException when escaped.
        catch (Exception error) when (error is JsonException or ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool IsStorable(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => IsStorable(element.GetString()!),
            JsonValueKind.Object => element.EnumerateObject().All(property => IsStorable(property.Name) && IsStorable(property.Value)),
            JsonValueKind.Array => element.EnumerateArray().All(IsStorable),
            _ => true,
        };
    }
}
