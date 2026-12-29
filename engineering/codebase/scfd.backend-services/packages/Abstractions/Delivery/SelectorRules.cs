using System.Text.Json;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Holds the limits, the stored form and the tree rules of a <see cref="SubscriptionSelector"/>.</summary>
/// <remarks>Its input rules are <c>SubscriptionSelectorValidator</c> of <c>Scfd.Validation</c>.</remarks>
public static partial class SelectorRules
{
    /// <summary>Holds the most domain includes a selector names.</summary>
    public const int MaxDomains = 50;

    /// <summary>Holds the most exceptions one domain include names.</summary>
    public const int MaxExcept = 20;

    /// <summary>Holds the most topic terms, and the most excluded topic terms, a selector names.</summary>
    public const int MaxTopics = 100;

    /// <summary>Holds the most excluded domain keys a selector names.</summary>
    public const int MaxExcludeDomains = 50;

    /// <summary>Holds the most excluded timeframes a selector names; one per <see cref="PostTimeframeType"/>.</summary>
    public const int MaxExcludeTimeframes = 5;

    /// <summary>Holds the most refs in a selector's include list, and in its exclude list.</summary>
    public const int MaxRefs = 200;

    /// <summary>Holds the most context pairs one include ref carries.</summary>
    public const int MaxRefContext = 32;

    /// <summary>Holds the longest allowed topic term length, taken from the Layer 1 slug limit.</summary>
    public const int MaxTopicLength = 40;

    /// <summary>Holds the longest allowed context key length.</summary>
    public const int MaxContextKeyLength = 64;

    /// <summary>Holds the longest allowed context value length.</summary>
    public const int MaxContextValueLength = 512;

    /// <summary>Holds how many days back a change without a window re-judges live and suspect posts.</summary>
    public const int DefaultWindowDays = 30;

    /// <summary>Holds the furthest back a change window or a preview may reach, in days.</summary>
    public const int MaxWindowDays = 365;

    /// <summary>Holds the most live and suspect posts, new to the log, a change window may judge; more are refused.</summary>
    public const int MaxWindowPosts = 10_000;

    /// <summary>Returns the selector in its stored form: trimmed, lowercased, deduplicated, no nulls.</summary>
    public static SubscriptionSelector Normalize(SubscriptionSelector selector)
    {
        ArgumentNullException.ThrowIfNull(selector);

        return new SubscriptionSelector
        {
            SubjectTypes = [.. Items(selector.SubjectTypes).Distinct()],
            Domains = [.. Items(selector.Domains).Where(domain => domain is not null)
                .Select(domain => new SelectorDomain { Key = CleanOne(domain.Key), Except = Clean(domain.Except) })
                .DistinctBy(domain => domain.Key, StringComparer.Ordinal)],
            Topics = Clean(selector.Topics),
            ExcludeDomains = Clean(selector.ExcludeDomains),
            ExcludeTopics = Clean(selector.ExcludeTopics),
            ExcludeTimeframes = [.. Items(selector.ExcludeTimeframes).Distinct()],
            ContentSources = new SelectorContentSources { Include = Refs(selector.ContentSources?.Include), Exclude = Refs(selector.ContentSources?.Exclude) },
        };
    }

    /// <summary>Tells whether the value can name a selector subscription.</summary>
    public static bool IsName(string? name) => name is not null && NameRegex().IsMatch(name);

    /// <summary>Tells whether <paramref name="node"/> is <paramref name="key"/> or sits under it.</summary>
    public static bool IsAtOrUnder(string node, string key) =>
        node == key || node.StartsWith(key + "/", StringComparison.Ordinal);

    /// <summary>Tells whether the term's hyphen tokens occur as one run of the topic's hyphen tokens.</summary>
    public static bool IsTokenMatch(string topic, string term)
    {
        if (topic.Length == 0 || term.Length == 0)
            return false;

        string[] tokens = topic.Split('-'), wanted = term.Split('-');
        for (int start = 0; start + wanted.Length <= tokens.Length; start++)
        {
            int offset = 0;
            while (offset < wanted.Length && tokens[start + offset] == wanted[offset])
                offset++;

            if (offset == wanted.Length)
                return true;
        }

        return false;
    }

    /// <summary>Returns the nodes that are no proper ancestor of another node in the set, in order.</summary>
    public static IReadOnlyList<string> MostSpecific(IEnumerable<string> nodes)
    {
        var set = nodes.Distinct(StringComparer.Ordinal).ToList();
        return [.. set.Where(node => !set.Any(other => other.StartsWith(node + "/", StringComparison.Ordinal)))];
    }

    /// <summary>Returns the (subject type, domain key) pairs the selector wants extracted.</summary>
    public static IReadOnlyList<(string SubjectType, string Domain)> Pairs(SubscriptionSelector selector)
    {
        IReadOnlyList<SubjectType> types = selector.SubjectTypes.Count == 0 ? Enum.GetValues<SubjectType>() : [.. selector.SubjectTypes.Distinct()];
        var keys = selector.Domains.Select(domain => domain.Key).Distinct(StringComparer.Ordinal).ToList();
        return [.. types.SelectMany(type => keys.Select(key => (Wire(type), key)))];
    }

    /// <summary>Tells whether the selector has any tag clause; one without follows its sources alone.</summary>
    public static bool HasTagClause(SubscriptionSelector selector) =>
        selector.SubjectTypes.Count > 0 || selector.Domains.Count > 0 || selector.Topics.Count > 0
        || selector.ExcludeDomains.Count > 0 || selector.ExcludeTopics.Count > 0 || selector.ExcludeTimeframes.Count > 0;

    /// <summary>Tells whether a tag is a Layer 1 answer: tier <c>SmallModel</c> or <c>Rules</c>.</summary>
    /// <param name="tag">The envelope's tag.</param>
    public static bool IsAnswerTag(PostTag tag) => tag.TierLevel is ExtractionTierLevel.SmallModel or ExtractionTierLevel.Rules;

    private static IReadOnlyList<T> Items<T>(IReadOnlyList<T>? list) => list ?? [];

    private static string Wire<TEnum>(TEnum value) where TEnum : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    /// <summary>Returns a term or key in its stored form: trimmed and lowercased, empty for null.</summary>
    internal static string CleanOne(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>Returns a list of terms or keys in its stored form, each once.</summary>
    internal static IReadOnlyList<string> Clean(IEnumerable<string>? values) =>
        [.. (values ?? []).Select(CleanOne).Distinct(StringComparer.Ordinal)];

    /// <summary>Returns a list of source refs in its stored form, a repeated ref once.</summary>
    internal static IReadOnlyList<SelectorContentSourceRef> Refs(IReadOnlyList<SelectorContentSourceRef>? refs) =>
    [
        .. Items(refs).Where(reference => reference is not null)
            .Select(reference => reference with { Context = new Dictionary<string, string>(reference.Context ?? new Dictionary<string, string>(), StringComparer.Ordinal) })
            .DistinctBy(reference => string.Join('|', reference.ContentPublisherId, reference.ContentSourceId, reference.PipelineId,
                string.Join('\u0001', reference.Context.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + '\u0002' + pair.Value)))),
    ];

    /// <summary>Tells whether a value has the form of a taxonomy key.</summary>
    internal static bool IsKey(string? key) => key is not null && KeyRegex().IsMatch(key);

    /// <summary>Tells whether a value has the form of a topic term.</summary>
    internal static bool IsTopic(string? topic) => topic is not null && topic.Length <= MaxTopicLength && TopicRegex().IsMatch(topic);

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*(/[a-z0-9]+(-[a-z0-9]+)*)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex KeyRegex();

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex TopicRegex();

    [GeneratedRegex(@"^[a-z0-9][a-z0-9-]{0,63}\z", RegexOptions.CultureInvariant)]
    private static partial Regex NameRegex();
}
