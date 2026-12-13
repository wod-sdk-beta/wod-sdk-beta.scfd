using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;

namespace WoD.Sdk.Beta.Be.Omd.Organizations.Models;

/// <summary>Represents the key of an organization, in lowercase snake_case.</summary>
/// <param name="Value">The key's text, such as <c>olx_uz</c>.</param>
[JsonConverter(typeof(StringKeyJsonConverter<OrganizationKey>))]
public readonly record struct OrganizationKey(string Value) : IStringKey<OrganizationKey>
{
    /// <summary>Holds the longest allowed key length.</summary>
    public const int MaxLength = 64;

    /// <summary>Holds the pattern for a key: lowercase snake_case.</summary>
    public const string Pattern = KeyConstants.SnakeCasePattern;

    /// <inheritdoc />
    static string IStringKey<OrganizationKey>.Pattern => Pattern;

    /// <inheritdoc />
    static int IStringKey<OrganizationKey>.MaxLength => MaxLength;

    /// <inheritdoc />
    string IStringKey<OrganizationKey>.Value => Value;

    /// <inheritdoc />
    static OrganizationKey IStringKey<OrganizationKey>.Create(string value)
    {
        return new OrganizationKey(value);
    }

    /// <summary>Gets the key as its text.</summary>
    /// <returns>The key's text.</returns>
    public override string ToString()
    {
        return Value;
    }
}
