using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Serialization.Converters;
using WoD.Sdk.Beta.Be.Foundation.Text;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Represents a post as resolution reads it: location, content hash, times, title link, author key.</summary>
/// <remarks><c>PostedAt</c> is the source's own date.</remarks>
internal sealed record SubjectPost(
    Guid PostId,
    byte[] ContentHash,
    bool IsCurrent,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastUpdatedAt,
    string? PostedAt,
    SubjectTelling Telling,
    Guid? ContentSourceId,
    string? ContentSource,
    string? ExternalKey,
    string? Url,
    string? AuthorKey);

/// <summary>Represents one done extraction answer resolution reads.</summary>
internal sealed record SubjectAnswer(
    string UseCase,
    string Role,
    string Json,
    DateTimeOffset UpdatedAt);

/// <summary>Represents when a post's text was told, and the event answer of the text it had before, if any.</summary>
/// <remarks>Its dates are the first shower's; <c>EditedAt</c> is set when the text replaced an answered one.</remarks>
internal sealed record SubjectTelling(
    DateTimeOffset FirstSeenAt,
    string? PostedAt,
    DateTimeOffset? EditedAt,
    string? EarlierRole,
    string? EarlierJson);

/// <summary>Represents a post's existing binding for one use case.</summary>
/// <remarks><c>WasAway</c> tells that a merge took the post away since it was bound, and was undone.</remarks>
internal sealed record SubjectBinding(
    Guid SubjectId,
    Guid? OccurrenceId,
    byte[] ContentHash,
    DateTimeOffset UpdatedAt,
    bool WasAway);

/// <summary>Represents one run an answer states: its first and last day, precision and certainty.</summary>
internal sealed record EventSpan(
    DateOnly Starts,
    DateOnly? Ends,
    string Precision,
    string Certainty)
{
    /// <summary>Gets the last day the span covers.</summary>
    internal DateOnly Last => Ends ?? SubjectDates.Cover(Starts, Precision);

    /// <summary>Gets whether a source stated the dates.</summary>
    internal bool IsStated => Certainty == "stated";
}

/// <summary>Reads and writes the dates subject rows keep.</summary>
internal static class SubjectDates
{
    /// <summary>Returns the last day a date covers at its precision: the year's or month's end, else the day.</summary>
    internal static DateOnly Cover(DateOnly starts, string precision)
    {
        return precision switch
        {
            "year" => new DateOnly(starts.Year, 12, 31),
            "month" => new DateOnly(starts.Year, starts.Month, DateTime.DaysInMonth(starts.Year, starts.Month)),
            _ => starts,
        };
    }

    /// <summary>Reads an ISO date at a precision into its first day, or null.</summary>
    internal static DateOnly? Parse(string? value, string precision)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string text = value.Trim();
        string[] formats = precision switch
        {
            "year" => ["yyyy"],
            "month" => ["yyyy-MM"],
            _ => ["yyyy-MM-dd", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"],
        };
        return DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? DateOnly.FromDateTime(parsed) : null;
    }

    /// <summary>Formats a date as <c>yyyy-MM-dd</c>.</summary>
    internal static string Format(DateOnly date)
    {
        return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <summary>Whether two spans overlap once the first is widened by <paramref name="windowDays"/>.</summary>
    internal static bool HasOverlap(
        DateOnly starts,
        DateOnly last,
        DateOnly otherStarts,
        DateOnly otherLast,
        int windowDays)
    {
        return starts.AddDays(-windowDays) <= otherLast && otherStarts <= last.AddDays(windowDays);
    }
}

/// <summary>Holds the JSON helpers subject rows share.</summary>
internal static class SubjectJson
{
    /// <summary>Gets the web options rows are written with.</summary>
    internal static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new StrictEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Reads a stored wire string as its enum member; an unknown value throws.</summary>
    internal static TEnum Read<TEnum>(string value) where TEnum : struct, Enum
    {
        return JsonSerializer.SerializeToElement(value).Deserialize<TEnum>(Options);
    }

    /// <summary>Writes an enum member as its wire string.</summary>
    internal static string Wire<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        return JsonSerializer.SerializeToElement(value, Options).GetString()!;
    }

    /// <summary>Names an enum value as an answer writes it (<c>rent-or-sale</c>, <c>management-company</c>).</summary>
    internal static string AnswerWire<T>(T value) where T : struct, Enum
    {
        return JsonSerializer.SerializeToElement(value, EvidenceWire.Options).GetString()!;
    }

    /// <summary>Parses a jsonb object column, or returns an empty object.</summary>
    internal static JsonObject Object(NpgsqlDataReader reader, int ordinal)
    {
        return StoreJson.Deserialize<JsonNode>(reader, ordinal, JsonSerializerOptions.Default) as JsonObject ?? new JsonObject();
    }

    /// <summary>Parses a jsonb array column, or returns an empty array.</summary>
    internal static JsonArray Array(NpgsqlDataReader reader, int ordinal)
    {
        return StoreJson.Deserialize<JsonNode>(reader, ordinal, JsonSerializerOptions.Default) as JsonArray
            ?? new JsonArray();
    }

    /// <summary>Reads a string at a path of object keys, or null.</summary>
    internal static string? Text(JsonNode? node, params string[] path)
    {
        foreach (var key in path)
            node = node is JsonObject json && json.TryGetPropertyValue(key, out var next) ? next : null;

        return node is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text : null;
    }

    /// <summary>Reads a number at a path of object keys, or null.</summary>
    internal static decimal? Number(JsonNode? node, params string[] path)
    {
        foreach (var key in path)
            node = node is JsonObject json && json.TryGetPropertyValue(key, out var next) ? next : null;

        return node is JsonValue value && value.TryGetValue<decimal>(out var number) ? number : null;
    }

    /// <summary>Whether two JSON values hold the same data.</summary>
    internal static bool IsSame(JsonNode? left, JsonNode? right)
    {
        return JsonNode.DeepEquals(left, right);
    }

    /// <summary>Trims a text; one of spaces alone is none.</summary>
    internal static string? Clean(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>Cuts a text to <paramref name="max"/> characters without splitting a surrogate pair.</summary>
    internal static string? Clip(string? value, int max)
    {
        return value is null ? null : TextExtensions.Cut(value, max);
    }

    /// <summary>Copies each key of <paramref name="source"/> the target lacks or holds as null.</summary>
    internal static void FillMissing(JsonObject target, JsonObject source)
    {
        foreach (var (key, value) in source)
        {
            if (value is null)
                continue;

            if (!target.TryGetPropertyValue(key, out var existing) || existing is null)
                target[key] = value.DeepClone();
            else if (existing is JsonObject inner && value is JsonObject incoming)
                FillMissing(inner, incoming);
            else if (existing is JsonArray { Count: 0 } && value is JsonArray { Count: > 0 })
                target[key] = value.DeepClone();
        }
    }
}
