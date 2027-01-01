using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Serialization;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Writes and reads the store's jsonb columns in the SDK's wire shape.</summary>
internal static class StoreJson
{
    // The encoding Npgsql reads a string column with: a broken byte throws.
    private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Serializes a value for a jsonb column.</summary>
    public static string Write<T>(T value)
    {
        return JsonSerializer.Serialize(value, JsonOptionsConstants.Default);
    }

    /// <summary>Deserializes a jsonb column, or returns <paramref name="fallback"/> for an empty document.</summary>
    public static T Read<T>(string json, T fallback) where T : class
    {
        return string.IsNullOrWhiteSpace(json) ? fallback : JsonSerializer.Deserialize<T>(json, JsonOptionsConstants.Default) ?? fallback;
    }

    /// <summary>Deserializes a jsonb column from its bytes, or returns <paramref name="fallback"/> for <c>null</c>.</summary>
    public static T Read<T>(
        NpgsqlDataReader reader,
        int ordinal,
        T fallback) where T : class
    {
        return Deserialize<T>(reader, ordinal, JsonOptionsConstants.Default) ?? fallback;
    }

    /// <summary>Hands a column's document to the JSON reader as bytes; no string is made of it.</summary>
    /// <remarks>A NULL column and invalid UTF-8 throw what reading the column as a string throws.</remarks>
    public static T? Deserialize<T>(
        NpgsqlDataReader reader,
        int ordinal,
        JsonSerializerOptions options)
    {
        using var column = reader.GetStream(ordinal);
        int length = (int)column.Length;
        byte[] buffer = ArrayPool<byte>.Shared.Rent(length);

        try
        {
            column.ReadExactly(buffer, 0, length);
            return Deserialize<T>(buffer.AsSpan(0, length), options);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>Deserializes a stored document's bytes, checked as a string column's are.</summary>
    public static T? Deserialize<T>(ReadOnlySpan<byte> document, JsonSerializerOptions options)
    {
        // The JSON reader passes a broken byte in a member it skips.
        if (!Utf8.IsValid(document))
            _ = Strict.GetString(document);

        return JsonSerializer.Deserialize<T>(document, options);
    }
}
