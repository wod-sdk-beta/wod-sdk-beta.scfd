using System.Text.Json;
using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Olx;

/// <summary>Parses OLX's category data file, <c>olx-uz.categories.json</c>, into a source category tree.</summary>
/// <remarks>The file holds the base URL once and one entry per category: key, native id, uz and ru labels, our English
/// slug path, route and picker flag. Parsing rejects the whole file on the first error and never returns part of a
/// tree.</remarks>
internal sealed class OlxCategoryParser
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
    };

    /// <summary>Parses the data file into the category tree.</summary>
    /// <param name="stream">The UTF-8 JSON data file; read to its end and left open.</param>
    /// <returns>The tree, in the file's order.</returns>
    /// <exception cref="JsonException">The file is empty or malformed, or an entry misses, nulls or adds a
    /// member.</exception>
    /// <exception cref="UriFormatException">The base URL is malformed.</exception>
    /// <exception cref="ArgumentException">The entries fail <see cref="SourceCategoryTree.Load"/>'s checks.</exception>
    internal SourceCategoryTree Parse(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var file = JsonSerializer.Deserialize<CategoryFile>(stream, Options)
            ?? throw new JsonException("The OLX category data file is empty.");
        var nodes = file.Categories.Select(entry => new SourceCategoryNode
        {
            Key = entry.Key,
            NativeId = entry.NativeId,
            Labels = entry.Labels,
            Route = entry.Route,
            InPicker = entry.InPicker,
        });

        return SourceCategoryTree.Load(new Uri(file.BaseUrl), nodes);
    }

    private sealed record CategoryFile
    {
        public required string Source { get; init; }

        public required string BaseUrl { get; init; }

        public required IReadOnlyList<CategoryEntry> Categories { get; init; }
    }

    private sealed record CategoryEntry
    {
        public required string Key { get; init; }

        public required string NativeId { get; init; }

        public required IReadOnlyDictionary<string, string> Labels { get; init; }

        public required string Slug { get; init; }

        public required string Route { get; init; }

        public required bool InPicker { get; init; }
    }
}
