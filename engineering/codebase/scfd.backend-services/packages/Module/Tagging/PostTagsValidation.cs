using System.Text;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Represents an answer checked against the active taxonomy; what did not fit is a flag.</summary>
internal sealed record ValidatedPostTags(
    string SubjectType,
    IReadOnlyList<PostTagsDomain> Domains,
    IReadOnlyList<string> Topics,
    string? About,
    string Timeframe,
    int Items,
    string? Language,
    decimal Confidence,
    string? TitleEn,
    IReadOnlyList<PostTagsFlag> Flags);

/// <summary>Checks a model answer against the active taxonomy before anything is stored.</summary>
internal static partial class PostTagsValidation
{
    internal const int MaxDomains = 3;
    internal const int MaxTopics = 8;
    internal const int MaxTopicLength = 40;
    internal const int MaxFlags = 10;
    internal const string UnknownNode = "unknown taxonomy node";
    internal const string NotEnglish = "topic is not an English slug";

    /// <summary>Validates <paramref name="answer"/>: an unknown node becomes a flag, never a stored node.</summary>
    internal static ValidatedPostTags Validate(PostTagsAnswer answer, IReadOnlySet<string> activeNodes)
    {
        var flags = new List<PostTagsFlag>();
        foreach (var flag in answer.Flags ?? [])
            if (!string.IsNullOrWhiteSpace(flag.Field))
                flags.Add(new(Text(flag.Field, 40)!, Text(flag.Reason, 200) ?? "", Text(flag.Proposed, 120)));

        var domains = new List<PostTagsDomain>();
        foreach (var domain in answer.Domains ?? [])
        {
            string node = (domain.Node ?? "").Trim().ToLowerInvariant();

            if (node.Length == 0 || domains.Any(known => known.Node == node))
                continue;
            if (!activeNodes.Contains(node))
            {
                flags.Add(new("domains", UnknownNode, Text(node, 120)));
                continue;
            }

            if (domains.Count < MaxDomains)
                domains.Add(new(node, domain.Primary));
        }
        int primary = domains.FindIndex(domain => domain.Primary);
        domains = [.. domains.Select((domain, index) => domain with { Primary = index == (primary < 0 ? 0 : primary) })];
        domains = [.. domains.OrderByDescending(domain => domain.Primary)];

        var topics = new List<string>();
        foreach (var raw in answer.Topics ?? [])
        {
            // Dropped, not scrubbed: a slug would keep the username or the digits.
            if (ContactScrub.Apply(raw) != raw)
                continue;

            string? topic = Slug(raw);

            if (topic is null)
            {
                if (!string.IsNullOrWhiteSpace(raw))
                    flags.Add(new("topics", NotEnglish, Text(raw, 120)));
                continue;
            }

            if (!topics.Contains(topic) && topics.Count < MaxTopics)
                topics.Add(topic);
        }

        string subjectType = answer.SubjectType.ToString().ToLowerInvariant();
        string timeframe = answer.TimeframeType.ToString().ToLowerInvariant();
        if (answer.SubjectType == PostSubjectType.Unsure && !flags.Any(flag => flag.Field == "subjectType"))
            flags.Add(new("subjectType", "the model chose unsure", null));
        if (answer.TimeframeType == PostTimeframeType.Unsure && !flags.Any(flag => flag.Field == "timeframeType"))
            flags.Add(new("timeframeType", "the model chose unsure", null));

        string? language = answer.Language?.Trim().ToLowerInvariant();
        decimal confidence = double.IsFinite(answer.Confidence) ? Math.Round((decimal)Math.Clamp(answer.Confidence, 0, 1), 3) : 0;
        return new(subjectType, domains, topics, Text(answer.About, 200), timeframe, Math.Clamp(answer.Items, 0, 1000),
            language is not null && Language().IsMatch(language) ? language : null, confidence,
            Text(answer.TitleEn, 300), [.. flags.Take(MaxFlags)]);
    }

    /// <summary>Normalizes an open topic to an English slug, or returns null when nothing Latin is left.</summary>
    internal static string? Slug(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string folded = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormKC).Replace("'", "").Replace("’", "");

        if (folded.Any(character => character > 0x7F && char.IsLetter(character)))
            return null;

        string slug = NonSlug().Replace(folded, "-").Trim('-');

        if (slug.Length == 0 || !slug.Any(char.IsAsciiLetter))
            return null;

        return slug.Length <= MaxTopicLength ? slug : slug[..MaxTopicLength].TrimEnd('-');
    }

    /// <summary>A text the model wrote: trimmed and scrubbed of contacts before it is cut, so no part of one stays.</summary>
    private static string? Text(string? value, int max) => Clip(ContactScrub.Apply(value?.Trim()), max);

    private static string? Clip(string? value, int max) =>
        string.IsNullOrEmpty(value) ? value : value.Length <= max ? value : value[..(char.IsHighSurrogate(value[max - 1]) ? max - 1 : max)];

    [GeneratedRegex("[^a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex NonSlug();

    [GeneratedRegex("^([a-z]{2,3}|und)$", RegexOptions.CultureInvariant)]
    private static partial Regex Language();
}
