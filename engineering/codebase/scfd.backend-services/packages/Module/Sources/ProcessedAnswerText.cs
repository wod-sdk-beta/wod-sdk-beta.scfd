using System.Globalization;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Reads the enum names of a processed row and the fields of a stored extraction answer.</summary>
internal static class ProcessedAnswerText
{
    /// <summary>Returns the kind a post row names; none or a comma-separated list reads as other.</summary>
    internal static PostType StoredKind(string text)
    {
        return !text.Contains(',') && Enum.TryParse<PostType>(text, ignoreCase: true, out var kind)
            ? kind
            : PostType.Other;
    }

    /// <summary>Returns the member a stored value names; a kebab-case value loses its hyphens first.</summary>
    internal static TEnum Stored<TEnum>(string text) where TEnum : struct, Enum
    {
        return Enum.Parse<TEnum>(text.Replace("-", string.Empty, StringComparison.Ordinal), ignoreCase: true);
    }

    internal static TEnum? StoredOrNone<TEnum>(string? text) where TEnum : struct, Enum
    {
        return text is null ? null : Stored<TEnum>(text);
    }

    internal static string UseCaseText(ExtractionUseCaseType useCase)
    {
        return JsonNamingPolicy.KebabCaseLower.ConvertName(useCase.ToString());
    }

    internal static JsonElement Child(JsonElement parent, string name)
    {
        return parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value) ? value : default;
    }

    internal static IEnumerable<JsonElement> Items(JsonElement parent, string name)
    {
        return Child(parent, name) is { ValueKind: JsonValueKind.Array } list
            ? list.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object)
            : [];
    }

    internal static string? Str(JsonElement parent, string name)
    {
        return Child(parent, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
    }

    internal static int? Int(JsonElement parent, string name)
    {
        return Child(parent, name) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out int number) ? number : null;
    }

    internal static decimal? Dec(JsonElement parent, string name)
    {
        return Child(parent, name) is { ValueKind: JsonValueKind.Number } value && value.TryGetDecimal(out var number)
            ? number
            : Child(parent, name) is { ValueKind: JsonValueKind.String } text
              && decimal.TryParse(text.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) ? parsed
            : null;
    }
}
