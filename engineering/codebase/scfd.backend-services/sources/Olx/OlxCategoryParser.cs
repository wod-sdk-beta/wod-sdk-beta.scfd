using System.Text.Json;
using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Parses OLX's category data file, <c>olx_uz_website.categories.json</c>, into a source category tree specification.</summary>
/// <remarks>The file holds one entry per category: our English key path, native id, uz and ru labels, OLX's own route
/// and picker flag. Parsing rejects the whole file on the first malformed entry and never returns part of a tree. It
/// checks no category data: the spec's validator does, in the registry test.</remarks>
internal sealed class OlxCategoryParser
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
    };

    /// <summary>Parses the data file into the category tree specification.</summary>
    /// <param name="stream">The UTF-8 JSON data file; read to its end and left open.</param>
    /// <returns>The tree specification of the OLX post source, in the file's order.</returns>
    /// <exception cref="JsonException">The file is empty or malformed, or an entry misses, nulls or adds a
    /// member.</exception>
    internal ExternalCategoryTreeSpec Parse(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var file = JsonSerializer.Deserialize<CategoryFile>(stream, Options)
            ?? throw new JsonException("The OLX category data file is empty.");

        return new ExternalCategoryTreeSpec
        {
            PostSourceKey = OlxConstants.SourceKey,
            Categories =
            [
                .. file.Categories.Select(entry => new ExternalCategorySpec
                {
                    Key = entry.Key,
                    NativeId = entry.NativeId,
                    Labels = entry.Labels,
                    Route = entry.Route,
                    IsInPicker = entry.IsInPicker,
                }),
            ],
        };
    }

    private sealed record CategoryFile
    {
        public required string Source { get; init; }

        public required IReadOnlyList<CategoryEntry> Categories { get; init; }
    }

    private sealed record CategoryEntry
    {
        public required string Key { get; init; }

        public required string NativeId { get; init; }

        public required IReadOnlyDictionary<string, string> Labels { get; init; }

        public required string Route { get; init; }

        public required bool IsInPicker { get; init; }
    }
}
