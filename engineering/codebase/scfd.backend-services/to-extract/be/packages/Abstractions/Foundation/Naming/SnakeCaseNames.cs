using System.Text;

namespace WoD.Sdk.Beta.Be.Foundation.Naming;

/// <summary>Converts an identifier to snake_case: its words, lowercased, joined by <c>_</c>.</summary>
/// <remarks>Described in <c>to-extract/be/packages/Abstractions/README.md</c>.</remarks>
public static class SnakeCaseNames
{
    /// <summary>Converts an identifier to snake_case.</summary>
    /// <param name="value">The identifier, such as <c>TVStand</c>.</param>
    /// <returns>The snake_case name; empty for an empty value.</returns>
    public static string Of(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        List<string> words = [];
        StringBuilder current = new(value.Length);

        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];

            if (c is '_' or '-' || char.IsWhiteSpace(c))
            {
                Flush(words, current);
                continue;
            }

            if (current.Length > 0 && IsBoundary(value, i))
                Flush(words, current);

            current.Append(char.ToLowerInvariant(c));
        }

        Flush(words, current);
        return string.Join('_', words);
    }

    private static bool IsBoundary(string value, int i)
    {
        var previous = value[i - 1];
        var current = value[i];

        if (char.IsDigit(previous) != char.IsDigit(current))
            return true;
        if (!char.IsUpper(previous) && char.IsUpper(current))
            return true;

        // An acronym ends before its last capital when a lowercase letter follows: HTTPServer reads http_server.
        return char.IsUpper(previous) && char.IsUpper(current) && i + 1 < value.Length && char.IsLower(value[i + 1]);
    }

    private static void Flush(List<string> words, StringBuilder current)
    {
        if (current.Length == 0)
            return;

        words.Add(current.ToString());
        current.Clear();
    }
}
