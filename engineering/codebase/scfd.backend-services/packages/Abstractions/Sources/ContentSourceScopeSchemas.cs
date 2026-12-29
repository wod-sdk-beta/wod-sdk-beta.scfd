using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Builds the shared URL-and-query scope schema without source-specific execution code.</summary>
public static class ContentSourceScopeSchemas
{
    /// <summary>The <c>schema</c> id every source scope schema carries.</summary>
    public const string SchemaId = "scfd.scope.v1";

    private static readonly LocalizedText UrlTitle = ScfdLocalizedText.Of("Starting URL / saved filter",
        ru: "Начальный адрес или сохранённый фильтр", uz: "Boshlang'ich manzil yoki saqlangan filtr");

    private static readonly LocalizedText ParametersTitle = ScfdLocalizedText.Of("Query parameter overrides",
        ru: "Замена параметров запроса", uz: "So'rov parametrlarini almashtirish");

    /// <summary>Describes the published content sections and their entry links.</summary>
    public static LocalizedJson Catalog(IReadOnlyList<ContentSourceSectionDefinition> sections) => new(culture => JsonSerializer.SerializeToElement(new
    {
        schema = SchemaId,
        type = "object",
        sections = sections.Select(section => new
        {
            label = section.Label.In(culture), url = section.Url, locale = section.Locale, key = section.Key,
            isRestrictedToPath = section.IsRestrictedToPath,
        }),
    }));

    /// <summary>Describes a saved URL and string query overrides; no URL discovers the whole source.</summary>
    /// <param name="description">The adapter's public URL guidance.</param>
    /// <param name="required">Whether this adapter requires an explicit URL.</param>
    public static LocalizedJson WebUrl(LocalizedText description, bool required = true) => new(culture => JsonSerializer.SerializeToElement(new
    {
        schema = SchemaId,
        type = "object",
        properties = new
        {
            url = new { type = "string", format = "uri", title = UrlTitle.In(culture), description = description.In(culture) },
            parameters = new { type = "object", title = ParametersTitle.In(culture), additionalProperties = new { type = "string" } },
        },
        required = required ? new[] { "url" } : [],
        additionalProperties = false,
    }));
}
