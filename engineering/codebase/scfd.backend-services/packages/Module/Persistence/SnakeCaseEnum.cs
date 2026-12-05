using System.Text;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Maps an enum to the snake_case text the schema's CHECK constraints name, and back.</summary>
/// <typeparam name="TEnum">The enum type.</typeparam>
internal static class SnakeCaseEnum<TEnum> where TEnum : struct, Enum
{
    private static readonly Dictionary<TEnum, string> Texts = Enum.GetValues<TEnum>().ToDictionary(value => value, value => ToSnake(value.ToString()));
    private static readonly Dictionary<string, TEnum> Values = Texts.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

    /// <summary>Returns the stored text of a value.</summary>
    public static string ToText(TEnum value) => Texts[value];

    /// <summary>Returns the value of a stored text.</summary>
    public static TEnum Parse(string text) =>
        Values.TryGetValue(text, out var value)
            ? value
            : throw new InvalidOperationException($"'{text}' is not a stored {typeof(TEnum).Name}.");

    /// <summary>Reads a stored text into a value, ignoring case, and reports whether the text names one.</summary>
    /// <param name="text">The snake_case text, such as <c>post_follow_up_capture</c>.</param>
    /// <param name="value">The value, or the default when the text names none.</param>
    /// <returns>Whether the text names a value.</returns>
    public static bool TryParse(string text, out TEnum value) =>
        Values.TryGetValue(text.ToLowerInvariant(), out value);

    /// <summary>Reads stored text that is the schema's snake_case form or, in a row an older writer left, the member's own
    /// name (<c>RateLimited</c>), and reports no value for text that names neither, comma-separated names included.</summary>
    /// <param name="text">The stored text; null reads as no value.</param>
    /// <returns>The value, or null when the text is null or names none.</returns>
    public static TEnum? ReadStored(string? text)
    {
        if (text is null)
            return null;

        if (Values.TryGetValue(text, out var stored))
            return stored;

        return !int.TryParse(text, out _) && !text.Contains(',') && Enum.TryParse<TEnum>(text, ignoreCase: true, out var named) && Enum.IsDefined(named) ? named : null;
    }

    private static string ToSnake(string name)
    {
        var builder = new StringBuilder(name.Length + 4);
        for (var index = 0; index < name.Length; index++)
        {
            if (char.IsUpper(name[index]) && index > 0)
                builder.Append('_');
            builder.Append(char.ToLowerInvariant(name[index]));
        }

        return builder.ToString();
    }
}
