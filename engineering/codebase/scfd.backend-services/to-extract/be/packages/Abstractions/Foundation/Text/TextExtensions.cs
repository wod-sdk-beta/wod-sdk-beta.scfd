namespace WoD.Sdk.Beta.Be.Foundation.Text;

/// <summary>Extends text with a length cut that keeps it well formed.</summary>
/// <remarks>Described in <c>to-extract/be/packages/Abstractions/README.md</c>.</remarks>
public static class TextExtensions
{
    /// <summary>Cuts a text to a length, one character shorter where the cut would split a surrogate pair.</summary>
    /// <param name="value">The text.</param>
    /// <param name="maxLength">The most UTF-16 characters to keep, zero or more.</param>
    /// <returns>The value itself when it already fits.</returns>
    public static string Cut(string value, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);

        if (value.Length <= maxLength)
            return value;

        return value[..(maxLength > 0 && char.IsHighSurrogate(value[maxLength - 1]) ? maxLength - 1 : maxLength)];
    }
}
