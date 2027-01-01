namespace WoD.Sdk.Beta.Be.Testing.Texts;

/// <summary>Checks a declared text: present, within a maximum length and trimmed.</summary>
public static class TextChecks
{
    /// <summary>Checks a declared text.</summary>
    /// <param name="value">The text.</param>
    /// <param name="subject">What the text is, for the message, such as <c>publisher name</c>.</param>
    /// <param name="maxLength">The most characters the text may hold.</param>
    /// <returns>The failure; null when the text passes.</returns>
    public static string? FailureOf(
        string? value,
        string subject,
        int maxLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);

        if (string.IsNullOrWhiteSpace(value))
            return $"Supply the {subject}.";
        if (value.Length > maxLength)
            return $"Supply the {subject} within {maxLength} characters.";

        return value.AsSpan().Trim().Length == value.Length ? null : $"Supply the {subject} without leading or trailing whitespace.";
    }
}
