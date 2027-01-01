using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Represents the done <c>scfd.post_tags</c> answer a resolve writes back, from a model or a rule.</summary>
/// <remarks><see cref="Rule"/> names the rule that wrote tags a source section implies.</remarks>
internal sealed record StoredPostTags(
    string SubjectType,
    IReadOnlyList<PostTagsDomain> Domains,
    IReadOnlyList<string> Topics,
    string? TitleEn,
    decimal? Confidence,
    int? PromptVersion,
    string? Model = null,
    string? Timeframe = null,
    string? Rule = null);

/// <summary>Writes a stored answer onto a resolved envelope, beside the tags the readers mapped.</summary>
/// <remarks>Applied on every resolve, since a post's <c>base</c> is derived from its readings each time.</remarks>
internal static class PostTagsOverlay
{
    /// <summary>Returns <paramref name="resolved"/> with the answer's tags added after the mapped ones.</summary>
    internal static PostEnvelope Apply(PostEnvelope resolved, StoredPostTags? stored)
    {
        if (stored is null)
            return resolved;

        bool rule = stored.Rule is not null;
        string? version = rule ? stored.Rule : stored.PromptVersion is { } prompt ? $"{PostTagsConstants.UseCase}@{prompt}" : null;
        double? score = stored.Confidence is { } confidence ? (double)confidence : null;
        var keys = new List<string>();
        if (stored.SubjectType != "unsure")
            keys.Add(PostTagsConstants.TypeTagPrefix + stored.SubjectType);
        foreach (var domain in stored.Domains.OrderByDescending(domain => domain.Primary))
            foreach (var node in Lineage(domain.Node))
                keys.Add(PostTagsConstants.DomainTagPrefix + node);
        keys.AddRange(stored.Topics.Select(topic => PostTagsConstants.TopicTagPrefix + topic));
        if (!rule && !string.IsNullOrWhiteSpace(stored.Timeframe))
            keys.Add(PostTagsConstants.TimeframeTagPrefix + stored.Timeframe);

        var tier = rule ? ExtractionTierLevel.Rules : ExtractionTierLevel.SmallModel;
        var tags = resolved.Tags.Where(tag => tag.TierLevel != ExtractionTierLevel.SmallModel).ToList();
        foreach (var key in keys.Distinct(StringComparer.Ordinal))
            tags.Add(new PostTag { Tag = key, Score = score, TierLevel = tier, Version = version });

        var extras = new Dictionary<string, JsonElement>(resolved.Extras);
        if (!string.IsNullOrWhiteSpace(stored.TitleEn))
            extras[PostTagsConstants.ExtrasNamespace] = JsonSerializer.SerializeToElement(new { titleEn = stored.TitleEn });
        else
            extras.Remove(PostTagsConstants.ExtrasNamespace);

        return resolved with { Tags = tags, Extras = extras };
    }

    /// <summary>Reads the English title the pass wrote into an envelope's extras, or null.</summary>
    internal static string? TitleEn(IReadOnlyDictionary<string, JsonElement> extras)
    {
        return extras.TryGetValue(PostTagsConstants.ExtrasNamespace, out var tags)
            && tags.ValueKind == JsonValueKind.Object
            && tags.TryGetProperty("titleEn", out var title) && title.ValueKind == JsonValueKind.String ? title.GetString() : null;
    }

    /// <summary>Lists a node, then each ancestor up to its domain: <c>a/b/c</c>, <c>a/b</c>, <c>a</c>.</summary>
    internal static IEnumerable<string> Lineage(string node)
    {
        for (string current = node; current.Length > 0; current = current.LastIndexOf('/') is var cut and > 0 ? current[..cut] : "")
            yield return current;
    }
}
