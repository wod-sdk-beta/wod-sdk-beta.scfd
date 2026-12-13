using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;

namespace WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

/// <summary>Represents the key of a content source, in lowercase snake_case.</summary>
/// <param name="Value">The key's text, such as <c>olx_uz_website</c>.</param>
[JsonConverter(typeof(StringKeyJsonConverter<ContentSourceKey>))]
public readonly record struct ContentSourceKey(string Value) : IStringKey<ContentSourceKey>
{
    /// <summary>Holds the longest allowed key length.</summary>
    public const int MaxLength = 64;

    /// <summary>Holds the pattern for a key: lowercase snake_case.</summary>
    public const string Pattern = KeyConstants.SnakeCasePattern;

    /// <inheritdoc />
    static string IStringKey<ContentSourceKey>.Pattern => Pattern;

    /// <inheritdoc />
    static int IStringKey<ContentSourceKey>.MaxLength => MaxLength;

    /// <inheritdoc />
    string IStringKey<ContentSourceKey>.Value => Value;

    /// <inheritdoc />
    static ContentSourceKey IStringKey<ContentSourceKey>.Create(string value)
    {
        return new ContentSourceKey(value);
    }

    /// <summary>Gets the key as its text.</summary>
    /// <returns>The key's text.</returns>
    public override string ToString()
    {
        return Value;
    }
}
