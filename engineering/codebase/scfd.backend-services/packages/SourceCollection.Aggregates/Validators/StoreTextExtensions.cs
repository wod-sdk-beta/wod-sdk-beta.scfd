using System.Buffers;
using System.Text;
using System.Text.Json;
using FluentValidation;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Validators;

/// <summary>Tells what the store takes as text: no NUL character and no unpaired surrogate.</summary>
internal static class StoreTextExtensions
{
    /// <summary>Refuses a text the store cannot hold; a null passes.</summary>
    internal static IRuleBuilderOptions<T, string?> MustBeStorableText<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(text => text is null || IsStorableText(text)).WithMessage("Supply text without a NUL or an unpaired surrogate.");

    /// <summary>Whether a text is one JSON value whose names and strings the store can hold.</summary>
    internal static bool IsStorableJson(string json)
    {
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

    private static bool IsStorable(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => IsStorableText(element.GetString()!),
        JsonValueKind.Object => element.EnumerateObject().All(property => IsStorableText(property.Name) && IsStorable(property.Value)),
        JsonValueKind.Array => element.EnumerateArray().All(IsStorable),
        _ => true,
    };

    private static bool IsStorableText(string text)
    {
        var rest = text.AsSpan();
        while (!rest.IsEmpty)
        {
            if (Rune.DecodeFromUtf16(rest, out var rune, out var length) != OperationStatus.Done || rune.Value == 0)
                return false;

            rest = rest[length..];
        }

        return true;
    }
}
