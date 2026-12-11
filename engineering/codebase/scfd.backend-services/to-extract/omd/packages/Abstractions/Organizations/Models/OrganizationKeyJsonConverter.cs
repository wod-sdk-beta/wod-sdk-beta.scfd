using System.Text.Json;
using System.Text.Json.Serialization;

namespace WoD.Sdk.Beta.Be.Omd.Organizations.Models;

/// <summary>Reads and writes an <see cref="OrganizationKey"/> as a plain JSON string.</summary>
public sealed class OrganizationKeyJsonConverter : JsonConverter<OrganizationKey>
{
    /// <inheritdoc />
    public override OrganizationKey Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException("Supply an organization key as a JSON string.");

        return new OrganizationKey(reader.GetString()!);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, OrganizationKey value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.Value);
    }
}
