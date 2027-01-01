using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Extraction;

/// <summary>Normalizes known native housing fields while preserving their source evidence.</summary>
public static class ListingSchemaMapper
{
    /// <summary>Maps a housing post using the current deterministic rules.</summary>
    /// <param name="envelope">The extracted post and native source fields.</param>
    /// <param name="maps">The host's listing field maps.</param>
    /// <param name="sourceUrl">The source link, when available.</param>
    /// <returns>The listing projection, or null when the post has no recognized housing evidence.</returns>
    public static JsonElement? Map(
        PostEnvelope envelope,
        ListingFieldMaps maps,
        string? sourceUrl = null)
    {
        return Project(envelope, maps, sourceUrl)?.ToJson();
    }

    internal static ListingProjection? ReadOrProject(
        PostEnvelope envelope,
        ListingFieldMaps maps,
        string? sourceUrl)
    {
        return envelope.Extras.TryGetValue("listing", out var stored) && ListingProjection.Read(stored) is { } known
            ? known : Project(envelope, maps, sourceUrl);
    }

    internal static PostEnvelope WithProjection(
        PostEnvelope envelope,
        ListingFieldMaps maps,
        string? sourceUrl)
    {
        if (envelope.Extras.ContainsKey("listing") || Map(envelope, maps, sourceUrl) is not { } mapped) return envelope;

        var extras = new Dictionary<string, JsonElement>(envelope.Extras) { ["listing"] = mapped };
        var sources = new Dictionary<string, FieldSource>(envelope.FieldSources)
        {
            ["listing"] = new() { TierLevel = ExtractionTierLevel.Deterministic, Rule = RuleVersion },
        };
        return envelope with { Extras = extras, FieldSources = sources };
    }

    private const string RuleVersion = "housing-listing@1";

    private static ListingProjection? Project(
        PostEnvelope envelope,
        ListingFieldMaps maps,
        string? sourceUrl)
    {
        if (envelope.Type != PostType.Listing || maps.Find(envelope) is not { } found)
            return null;

        var (map, native, fields) = found;
        var input = new ListingFieldInput(fields, envelope, sourceUrl,
            new(map.FieldSchema, ReaderSupport.String(native, "parserVersion"), RuleVersion));
        return map.Project(input) is { } projection ? projection with
        {
            Mapping = input.Mapping,
            Evidence = input.Evidence, UnknownValues = input.UnknownValues, QualityFlags = input.QualityFlags,
        } : null;
    }
}
