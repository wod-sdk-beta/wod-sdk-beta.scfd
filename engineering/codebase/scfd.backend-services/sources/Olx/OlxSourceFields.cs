using System.Globalization;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Localization;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Describes the visible OLX fields and selected provider JSON retained by the reader.</summary>
public static class OlxSourceFields
{
    /// <summary>Holds the native schema identifier for OLX ads.</summary>
    public const string Schema = "olx.ad.v1";

    private static readonly LocalizedText CategoryPath = new("A published real-estate category path.", new Dictionary<string, string>
    {
        ["ru"] = "Путь опубликованной категории недвижимости.",
        ["uz"] = "E'lon qilingan ko'chmas mulk turkumining yo'li.",
    });

    private static readonly LocalizedText Salary = new("Provider-native salary data when included for the category.", new Dictionary<string, string>
    {
        ["ru"] = "Данные о зарплате в формате сайта, если они есть в категории.",
        ["uz"] = "Maosh ma'lumotlari saytning o'z shaklida, agar turkumda bo'lsa.",
    });

    /// <summary>Gets the JSON Schema (draft 2020-12) of the <c>olx.ad.v1</c> value.</summary>
    public static JsonElement JsonSchema { get; } = Build(null);

    /// <summary>Gets <see cref="JsonSchema"/> with its descriptions in the reader's language.</summary>
    public static LocalizedJson LocalizedSchema { get; } = new(culture => culture is null ? JsonSchema : Build(culture));

    private static JsonElement Build(CultureInfo? culture) => JsonSerializer.Deserialize<JsonElement>($$"""
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "type": "object",
          "required": ["schema", "parserVersion", "fields"],
          "additionalProperties": false,
          "$defs": {
            "nullableText": { "type": ["string", "null"] },
            "nativeObject": { "type": ["object", "null"] },
            "nativeArray": { "type": ["array", "null"] }
          },
          "properties": {
            "schema": { "const": "{{Schema}}" },
            "parserVersion": { "type": "string" },
            "fields": {
              "type": "object",
              "required": ["externalId", "title", "attributes"],
              "additionalProperties": false,
              "properties": {
                "externalId": { "type": "string" },
                "title": { "type": "string" },
                "descriptionHtml": { "$ref": "#/$defs/nullableText" },
                "priceText": { "$ref": "#/$defs/nullableText" },
                "postedAtText": { "$ref": "#/$defs/nullableText" },
                "sellerName": { "$ref": "#/$defs/nullableText" },
                "attributes": { "type": "object", "additionalProperties": { "type": "string" } },
                "originalProduct": { "$ref": "#/$defs/nativeObject" },
                "categoryPath": { "$ref": "#/$defs/nullableText", "description": {{JsonSerializer.Serialize(CategoryPath.In(culture))}} },
                "id": { "type": ["integer", "string", "null"] },
                "category": { "$ref": "#/$defs/nativeObject" },
                "map": { "$ref": "#/$defs/nativeObject" },
                "isBusiness": { "type": ["boolean", "null"] },
                "url": { "$ref": "#/$defs/nullableText" },
                "createdTime": { "$ref": "#/$defs/nullableText" },
                "lastRefreshTime": { "$ref": "#/$defs/nullableText" },
                "validToTime": { "$ref": "#/$defs/nullableText" },
                "isActive": { "type": ["boolean", "null"] },
                "status": { "$ref": "#/$defs/nullableText" },
                "params": { "$ref": "#/$defs/nativeArray" },
                "itemCondition": { "$ref": "#/$defs/nullableText" },
                "price": { "$ref": "#/$defs/nativeObject" },
                "salary": { "description": {{JsonSerializer.Serialize(Salary.In(culture))}} },
                "isJob": { "type": ["boolean", "null"] },
                "photos": { "$ref": "#/$defs/nativeArray" },
                "location": { "$ref": "#/$defs/nativeObject" }
              }
            }
          }
        }
        """);
}
