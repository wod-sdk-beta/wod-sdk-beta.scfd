using System.Text.Json;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Builds the shared URL-and-query scope schema without source-specific execution code.</summary>
public static class ContentSourceScopeSchemas
{
    /// <summary>The <c>schema</c> id every source scope schema carries.</summary>
    public const string SchemaId = "scfd.scope.v1";

    /// <summary>Describes the published content sections and their entry links.</summary>
    public static JsonElement Catalog(IReadOnlyList<ContentSourceSectionDefinition> sections)
    {
        return JsonSerializer.SerializeToElement(new
        {
            schema = SchemaId,
            type = "object",
            sections = sections.Select(section => new
            {
                label = section.Label, url = section.Url, locale = section.Locale, key = section.Key,
                isRestrictedToPath = section.IsRestrictedToPath,
            }),
        });
    }

    /// <summary>Describes a saved URL and string query overrides; no URL discovers the whole source.</summary>
    /// <param name="description">The adapter's public URL guidance.</param>
    /// <param name="required">Whether this adapter requires an explicit URL.</param>
    public static JsonElement WebUrl(string description, bool required = true)
    {
        return JsonSerializer.SerializeToElement(new
        {
            schema = SchemaId,
            type = "object",
            properties = new
            {
                url = new { type = "string", format = "uri", title = "Starting URL / saved filter", description },
                parameters = new { type = "object", title = "Query parameter overrides", additionalProperties = new { type = "string" } },
            },
            required = required ? new[] { "url" } : [],
            additionalProperties = false,
        });
    }
}
