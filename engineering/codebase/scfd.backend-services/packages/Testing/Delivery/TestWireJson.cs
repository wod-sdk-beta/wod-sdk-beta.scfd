using System.Text.Json;
using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Serialization.Converters;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;

/// <summary>Serializes the fake's snapshots by the public wire conventions, independent of the core.</summary>
internal static class TestWireJson
{
    internal static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
        options.Converters.Add(new StrictEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }
}
