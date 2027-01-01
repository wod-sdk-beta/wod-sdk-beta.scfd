namespace WoD.Sdk.Beta.Be.Foundation.Naming;

/// <summary>Maps an enum to the snake_case text a store keeps, and back.</summary>
/// <typeparam name="TEnum">The enum type.</typeparam>
public static class SnakeCaseEnum<TEnum> where TEnum : struct, Enum
{
    /// <summary>Returns the stored text of a value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Its snake_case name.</returns>
    public static string ToText(TEnum value)
    {
        return EnumSnakeCaseNames<TEnum>.Names[value];
    }

    /// <summary>Returns the value of a stored text.</summary>
    /// <param name="text">The stored text, as <see cref="ToText"/> writes it.</param>
    /// <returns>The value.</returns>
    /// <exception cref="InvalidOperationException">The text names no member.</exception>
    public static TEnum Parse(string text)
    {
        return EnumSnakeCaseNames<TEnum>.Members.TryGetValue(text, out var value)
            ? value
            : throw new InvalidOperationException($"'{text}' is not a stored {typeof(TEnum).Name}.");
    }

    /// <summary>Reads a stored text into a value, ignoring case, and reports whether the text names one.</summary>
    /// <param name="text">The snake_case text, such as <c>post_follow_up_capture</c>.</param>
    /// <param name="value">The value, or the default when the text names none.</param>
    /// <returns>Whether the text names a value.</returns>
    public static bool TryParse(string? text, out TEnum value)
    {
        value = default;

        return text is not null && EnumSnakeCaseNames<TEnum>.Members.TryGetValue(text.ToLowerInvariant(), out value);
    }

    /// <summary>Reads stored text in the snake_case form or an older writer's member name; else null.</summary>
    /// <param name="text">The stored text; null reads as no value.</param>
    /// <returns>The value, or null when the text is null or names none.</returns>
    public static TEnum? ReadStored(string? text)
    {
        if (text is null)
            return null;

        if (EnumSnakeCaseNames<TEnum>.Members.TryGetValue(text, out var stored))
            return stored;

        return Enum.GetNames<TEnum>().FirstOrDefault(name => string.Equals(name, text, StringComparison.OrdinalIgnoreCase)) is { } member
            ? Enum.Parse<TEnum>(member) : null;
    }
}
