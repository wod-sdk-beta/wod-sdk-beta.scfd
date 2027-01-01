using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Represents a selector's verdict, the matching clauses and context.</summary>
/// <param name="VerdictType">What the selector said.</param>
/// <param name="Clauses">The clauses behind the verdict, in evaluation order.</param>
/// <param name="Context">The subscription's context merged with the matched include refs' contexts.</param>
public sealed record SelectorEvaluation(
    SelectorVerdictType VerdictType,
    IReadOnlyList<string> Clauses,
    IReadOnlyDictionary<string, string> Context);

/// <summary>Judges a revision against a <see cref="SubscriptionSelector"/> and picks the log event; pure.</summary>
public static class SubscriptionSelectorMatcher
{
    private const string TypePrefix = "type:";
    private const string DomainPrefix = "domain:";
    private const string TopicPrefix = "topic:";
    private const string TimeframePrefix = "timeframe:";

    /// <summary>Judges one revision; the first step that decides ends the judgment.</summary>
    /// <param name="selector">The selector, normalized.</param>
    /// <param name="post">The revision's envelope and links.</param>
    /// <param name="sections">The pipelines the selector's section refs name, by pipeline id.</param>
    /// <param name="schema">The subscription's schema; <c>wod.event.v1</c> admits events only.</param>
    /// <param name="subscriptionContext">The subscription's own context, the lowest layer of the merge.</param>
    public static SelectorEvaluation Evaluate(
        SubscriptionSelector selector,
        SelectorPostFacts post,
        IReadOnlyDictionary<Guid, SelectorSection> sections,
        string? schema,
        IReadOnlyDictionary<string, string> subscriptionContext)
    {
        if (schema == PostEnvelopeConstants.EventSchema && post.Envelope.Type != PostType.Event)
            return Verdict(SelectorVerdictType.NoMatch, "no-schema");

        var include = selector.ContentSources.Include;
        var exclude = selector.ContentSources.Exclude;
        var eligible = post.Links.Where(link => (include.Count == 0 || include.Any(reference => IsMatch(reference, link, sections)))
            && !exclude.Any(reference => IsMatch(reference, link, sections))).ToList();

        if (eligible.Count == 0)
            return Verdict(SelectorVerdictType.NoMatch, "no-content-source");

        var contextLink = eligible.FirstOrDefault(link => link.LinkId == post.PrimaryLinkId) ?? eligible[0];
        var context = MergeContext(subscriptionContext, include.Where(reference => IsMatch(reference, contextLink, sections)).ToList());

        if (!SelectorRules.HasTagClause(selector))
            return new(SelectorVerdictType.Match, ["contentSources"], context);

        var small = post.Envelope.Tags.Where(SelectorRules.IsAnswerTag).Select(tag => tag.Tag).ToList();

        if (small.Count == 0)
            return new(SelectorVerdictType.Pending, ["untagged"], context);

        string? type = Values(small, TypePrefix).FirstOrDefault();
        if (selector.SubjectTypes.Count > 0)
        {
            if (type is null)
                return new(SelectorVerdictType.Pending, ["unsure-type"], context);
            if (!IsHolding(selector.SubjectTypes, type))
                return new(SelectorVerdictType.NoMatch, [$"no-type:{type}"], context);
        }

        var nodes = SelectorRules.MostSpecific(Values(small, DomainPrefix));
        var topics = Values(small, TopicPrefix).ToList();

        if (selector.ExcludeDomains.FirstOrDefault(key => nodes.Any(node => SelectorRules.IsAtOrUnder(node, key))) is { } excludedDomain)
            return new(SelectorVerdictType.NoMatch, [$"exclude-domain:{excludedDomain}"], context);
        if (selector.ExcludeTopics.FirstOrDefault(term => topics.Any(topic => SelectorRules.IsTokenMatch(topic, term))) is { } excludedTopic)
            return new(SelectorVerdictType.NoMatch, [$"exclude-topic:{excludedTopic}"], context);
        if (Values(small, TimeframePrefix).FirstOrDefault() is { } timeframe && IsHolding(selector.ExcludeTimeframes, timeframe))
            return new(SelectorVerdictType.NoMatch, [$"exclude-timeframe:{timeframe}"], context);

        string[] typeClause = selector.SubjectTypes.Count > 0 ? [TypePrefix + type] : [];

        if (selector.Domains.Count == 0 && selector.Topics.Count == 0)
            return new(SelectorVerdictType.Match, typeClause, context);

        var hits = new List<string>();
        var blocked = new List<string>();
        foreach (var domain in selector.Domains)
        {
            var under = nodes.Where(node => SelectorRules.IsAtOrUnder(node, domain.Key)).ToList();
            if (under.Any(node => !domain.Except.Any(except => SelectorRules.IsAtOrUnder(node, except))))
                hits.Add(DomainPrefix + domain.Key);
            else
                blocked.AddRange(domain.Except.Where(except => under.Any(node => SelectorRules.IsAtOrUnder(node, except)))
                    .Select(except => $"except:{except}"));
        }
        hits.AddRange(selector.Topics.Where(term => topics.Any(topic => SelectorRules.IsTokenMatch(topic, term))).Select(term => TopicPrefix + term));

        if (hits.Count > 0)
            return new(SelectorVerdictType.Match, [.. typeClause, .. hits], context);

        return new(SelectorVerdictType.NoMatch, blocked.Count > 0 ? [.. blocked.Distinct(StringComparer.Ordinal)] : ["no-subject"], context);
    }

    /// <summary>Decides which event a selector subscription's log appends for one write, or null for none.</summary>
    /// <param name="type">The type of the write.</param>
    /// <param name="verdict">The selector's verdict on the post's revision.</param>
    /// <param name="wasSeen">Whether the subscription already holds an event of the post.</param>
    /// <param name="isUnmatched">Whether the post's newest content event in the log is <c>post.unmatched</c>.</param>
    /// <param name="isStateUpdated">Whether the post's state differs from the one its last event carried.</param>
    /// <param name="status">The post's status after the write, or null when it is merged into another post.</param>
    /// <param name="isReturning">Whether the write brings a suspect or gone post back.</param>
    public static DeliveryEventType? Choose(
        DeliveryEventType type,
        SelectorVerdictType verdict,
        bool wasSeen,
        bool isUnmatched,
        bool isStateUpdated,
        PostStatus? status,
        bool isReturning)
    {
        bool content = type is DeliveryEventType.PostNew or DeliveryEventType.PostChanged or DeliveryEventType.PostExtracted;

        if (!wasSeen)
            return verdict == SelectorVerdictType.Match && (content ? status is PostStatus.Live or PostStatus.Suspect : isReturning && status == PostStatus.Live)
                ? DeliveryEventType.PostNew : null;
        if (!content || verdict == SelectorVerdictType.Match)
            return type;
        if (isUnmatched)
            return null;

        return verdict == SelectorVerdictType.NoMatch ? DeliveryEventType.PostUnmatched : isStateUpdated ? type : null;
    }

    /// <summary>Returns a verdict as a channel's filter gives it: null when the selector cannot judge yet.</summary>
    internal static bool? IsPassing(SelectorVerdictType verdict)
    {
        return verdict == SelectorVerdictType.Pending ? null : verdict == SelectorVerdictType.Match;
    }

    /// <summary>Tells whether the tag value names one of the selector's values.</summary>
    private static bool IsHolding<TEnum>(IReadOnlyList<TEnum> values, string tag) where TEnum : struct, Enum
    {
        return values.Any(value => JsonNamingPolicy.CamelCase.ConvertName(value.ToString()) == tag);
    }

    private static SelectorEvaluation Verdict(SelectorVerdictType verdict, string clause)
    {
        return new(verdict, [clause], new Dictionary<string, string>());
    }

    private static IEnumerable<string> Values(IEnumerable<string> tags, string prefix)
    {
        return tags.Where(tag => tag.StartsWith(prefix, StringComparison.Ordinal)).Select(tag => tag[prefix.Length..]);
    }

    private static bool IsMatch(
        SelectorContentSourceRef reference,
        SelectorLink link,
        IReadOnlyDictionary<Guid, SelectorSection> sections)
    {
        return reference.ContentPublisherId is { } publisher ? link.ContentPublisherId == publisher
            : reference.ContentSourceId is { } source ? link.ContentSourceId == source
            : reference.PipelineId is { } pipeline && sections.TryGetValue(pipeline, out var section) && section.LinkIds.Contains(link.LinkId);
    }

    private static IReadOnlyDictionary<string, string> MergeContext(
        IReadOnlyDictionary<string, string> subscriptionContext,
        IReadOnlyList<SelectorContentSourceRef> matched)
    {
        var merged = new Dictionary<string, string>(subscriptionContext, StringComparer.Ordinal);
        foreach (var reference in matched.Where(reference => reference.ContentPublisherId.HasValue)
                     .Concat(matched.Where(reference => reference.ContentSourceId.HasValue))
                     .Concat(matched.Where(reference => reference.PipelineId.HasValue)))
            foreach (var (key, value) in reference.Context)
                merged[key] = value;

        return merged;
    }
}
