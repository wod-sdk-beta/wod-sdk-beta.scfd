using System.Globalization;
using System.Text.Json;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

/// <summary>Reads values of a source's JSON; a shape the source changed reads as absent, never as a failure.</summary>
public static class SourceJson
{
    /// <summary>Parses JSON a page carries.</summary>
    /// <param name="json">The text.</param>
    /// <returns>The root value; an undefined one when the text is empty or not JSON.</returns>
    public static JsonElement Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return default;

        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return default;
        }
    }

    /// <summary>Reads an object's property.</summary>
    /// <param name="node">The object.</param>
    /// <param name="name">The property.</param>
    /// <returns>The value; an undefined one when the node is no object or has no such property.</returns>
    public static JsonElement Property(JsonElement node, string name)
    {
        return node.ValueKind == JsonValueKind.Object && node.TryGetProperty(name, out JsonElement value)
            ? value
            : default;
    }

    /// <summary>Reads an array's items.</summary>
    /// <param name="array">The array.</param>
    /// <returns>The items; none when the value is no array.</returns>
    public static IEnumerable<JsonElement> Items(JsonElement array)
    {
        return array.ValueKind == JsonValueKind.Array ? array.EnumerateArray() : [];
    }

    /// <summary>Reads a string trimmed, or a number as written.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text; null for a blank string or any other kind.</returns>
    public static string? TextOrNumber(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String when value.GetString()?.Trim() is { Length: > 0 } text => text,
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };
    }

    /// <summary>Reads a property with <see cref="TextOrNumber(JsonElement)"/>.</summary>
    /// <param name="node">The object.</param>
    /// <param name="name">The property.</param>
    /// <returns>The text, or null.</returns>
    public static string? TextOrNumber(JsonElement node, string name)
    {
        return TextOrNumber(Property(node, name));
    }

    /// <summary>Reads a string trimmed, a number as written, or a boolean as <c>true</c> or <c>false</c>.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text; null for a blank string or any other kind.</returns>
    public static string? Scalar(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => TextOrNumber(value),
        };
    }

    /// <summary>Reads a property with <see cref="Scalar(JsonElement)"/>.</summary>
    /// <param name="node">The object.</param>
    /// <param name="name">The property.</param>
    /// <returns>The text, or null.</returns>
    public static string? Scalar(JsonElement node, string name)
    {
        return Scalar(Property(node, name));
    }

    /// <summary>Reads a property that holds a string, as written.</summary>
    /// <param name="node">The object.</param>
    /// <param name="name">The property.</param>
    /// <returns>The string; null for any other kind.</returns>
    public static string? String(JsonElement node, string name)
    {
        return Property(node, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
    }

    /// <summary>Reads a property that holds a boolean.</summary>
    /// <param name="node">The object.</param>
    /// <param name="name">The property.</param>
    /// <returns>The value; null for any other kind, a string included.</returns>
    public static bool? Boolean(JsonElement node, string name)
    {
        return Property(node, name).ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        };
    }

    /// <summary>Reads a number written as a JSON number or string, with a decimal point and no grouping.</summary>
    /// <param name="node">The object.</param>
    /// <param name="name">The property.</param>
    /// <returns>The number, or null.</returns>
    public static decimal? Number(JsonElement node, string name)
    {
        return decimal.TryParse(Scalar(node, name), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number) ? number : null;
    }

    /// <summary>Reads a whole number written as a JSON number or string.</summary>
    /// <param name="node">The object.</param>
    /// <param name="name">The property.</param>
    /// <returns>The number, or null.</returns>
    public static long? Integer(JsonElement node, string name)
    {
        return long.TryParse(Scalar(node, name), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number) ? number : null;
    }
}
