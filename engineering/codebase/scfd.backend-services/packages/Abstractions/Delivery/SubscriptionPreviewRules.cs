using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Reads a preview request and counts what its selector would deliver; pure.</summary>
/// <remarks>Described in <c>engineering/development/subscription-selectors.md</c>.</remarks>
internal static class SubscriptionPreviewRules
{
    /// <summary>The most posts one preview window judges.</summary>
    internal const int MaxPosts = 5_000;

    private const int MaxSamples = 50;
    private const int MaxNearMisses = 10;
    private const string TypeClause = "type";
    private const string ExceptPrefix = "except:";
    private const string ExcludeDomainPrefix = "exclude-domain:";
    private const string ExcludeTopicPrefix = "exclude-topic:";
    private const string ExcludeTimeframePrefix = "exclude-timeframe:";
    private const string DomainPrefix = "domain:";
    private const string TopicPrefix = "topic:";

    private static readonly IReadOnlyDictionary<string, string> NoContext = new Dictionary<string, string>();
    private static readonly PostEnvelope AdmissionEnvelope = new() { Extraction = new ExtractionStamp { NormVersion = "preview", RulesVersion = "preview" } };

    /// <summary>Reads what a request asks for before anything is read from the store.</summary>
    /// <param name="request">The request as it came.</param>
    /// <param name="now">The present instant.</param>
    /// <param name="selector">The selector, normalized; meaningless on a refusal.</param>
    /// <param name="since">The window's start; meaningless on a refusal.</param>
    /// <returns>Why the request is refused, or null.</returns>
    internal static string? Read(SubscriptionPreviewRequest? request, DateTimeOffset now, out SubscriptionSelector selector, out DateTimeOffset since)
    {
        selector = new SubscriptionSelector();
        since = default;

        if (request?.Selector is null) return "A preview needs a selector.";
        if (request.Samples is < 0 or > MaxSamples) return $"Samples must be between 0 and {MaxSamples}.";
        if (request.Schema is { Length: > 200 }) return "The schema identifier is too long.";

        since = request.SinceUtc?.ToUniversalTime() ?? now.AddDays(-SelectorRules.DefaultWindowDays);

        if (since > now) return "The preview window cannot start in the future.";
        if (since < now.AddDays(-SelectorRules.MaxWindowDays))
            return $"The preview window reaches at most {SelectorRules.MaxWindowDays} days back.";

        selector = SelectorRules.Normalize(request.Selector);

        return SelectorRules.Validate(selector);
    }

    /// <summary>Counts what the selector would deliver over the window's posts.</summary>
    /// <param name="selector">The selector, normalized.</param>
    /// <param name="request">The request, for its schema and sample count.</param>
    /// <param name="since">The window's start.</param>
    /// <param name="posts">The window's posts, newest first.</param>
    /// <param name="isTruncated">Whether the window held more posts than were read.</param>
    /// <param name="sections">The pipelines the selector's section refs name, by pipeline id.</param>
    /// <param name="sources">The registry's sources, by id.</param>
    internal static SubscriptionPreviewModel Judge(SubscriptionSelector selector, SubscriptionPreviewRequest request, DateTimeOffset since,
        IReadOnlyList<PreviewCandidate> posts, bool isTruncated, IReadOnlyDictionary<Guid, SelectorSection> sections,
        IReadOnlyDictionary<Guid, PreviewContentSource> sources)
    {
        var relaxations = Relaxations(selector);
        bool anyContentSourceClause = selector.ContentSources.Include.Count > 0 || selector.ContentSources.Exclude.Count > 0;
        var contentSourceOnly = new SubscriptionSelector { ContentSources = selector.ContentSources };
        var adds = new Dictionary<string, int>(StringComparer.Ordinal);
        var removes = new Dictionary<string, int>(StringComparer.Ordinal);
        var perContentSource = new Dictionary<Guid, int[]>();
        var samples = new List<PreviewPost>();
        var nearMisses = new List<PreviewPost>();
        int tagged = 0, matched = 0, noMatch = 0, pending = 0;

        foreach (var post in posts)
        {
            var facts = post.Facts;
            var evaluation = SubscriptionSelectorMatcher.Evaluate(selector, facts, sections, request.Schema, NoContext);
            if (facts.Envelope.Tags.Any(SelectorRules.IsAnswerTag)) tagged++;
            switch (evaluation.VerdictType)
            {
                case SelectorVerdictType.Match: matched++; break;
                case SelectorVerdictType.NoMatch: noMatch++; break;
                default: pending++; break;
            }

            if (ContextContentSource(facts, anyContentSourceClause, contentSourceOnly, sections) is { } contentSourceId)
            {
                if (!perContentSource.TryGetValue(contentSourceId, out var counts)) perContentSource[contentSourceId] = counts = new int[3];
                counts[0]++;
                if (evaluation.VerdictType == SelectorVerdictType.Match) counts[1]++;
                if (evaluation.VerdictType == SelectorVerdictType.Pending) counts[2]++;
            }

            if (evaluation.VerdictType == SelectorVerdictType.Match)
            {
                var subjects = evaluation.Clauses.Where(clause => clause.StartsWith(DomainPrefix, StringComparison.Ordinal)
                    || clause.StartsWith(TopicPrefix, StringComparison.Ordinal)).ToList();
                if (subjects.Count == 1)
                    adds[subjects[0]] = adds.GetValueOrDefault(subjects[0]) + 1;
                if (samples.Count < request.Samples)
                    samples.Add(Named(post, SelectorVerdictType.Match, evaluation.Clauses));
                continue;
            }

            var admitting = new List<string>();
            foreach (string name in evaluation.Clauses.Select(RelaxationName).OfType<string>().Distinct(StringComparer.Ordinal))
                if (relaxations.TryGetValue(name, out var relaxed)
                    && SubscriptionSelectorMatcher.Evaluate(relaxed, facts, sections, request.Schema, NoContext).VerdictType == SelectorVerdictType.Match)
                {
                    removes[name] = removes.GetValueOrDefault(name) + 1;
                    admitting.Add(name);
                }
            if (evaluation.VerdictType == SelectorVerdictType.NoMatch && admitting.Count > 0 && nearMisses.Count < MaxNearMisses)
                nearMisses.Add(Named(post, SelectorVerdictType.NoMatch, admitting));
        }

        return new SubscriptionPreviewModel
        {
            SinceUtc = since, Considered = posts.Count, Tagged = tagged, Matched = matched, NoMatch = noMatch, Pending = pending,
            IsTruncated = isTruncated,
            ContentSources = [.. perContentSource.OrderByDescending(pair => pair.Value[0]).ThenBy(pair => pair.Key)
                .Select(pair => new PreviewContentSourceCount
                {
                    ContentSourceId = pair.Key, Name = sources.GetValueOrDefault(pair.Key)?.Name, ContentPublisherId = sources.GetValueOrDefault(pair.Key)?.ContentPublisherId,
                    Considered = pair.Value[0], Matched = pair.Value[1], Pending = pair.Value[2],
                })],
            Clauses = [.. ClauseNames(selector).Select(clause => new PreviewClauseCount
            {
                Clause = clause, Adds = adds.GetValueOrDefault(clause), Removes = removes.GetValueOrDefault(clause),
            })],
            Samples = samples, NearMisses = nearMisses,
        };
    }

    /// <summary>Names the source of the post's context link, or null when the selector's sources admit none.</summary>
    /// <remarks>Admission is the matcher's own, one link at a time, over the selector's sources alone.</remarks>
    private static Guid? ContextContentSource(SelectorPostFacts facts, bool anyContentSourceClause, SubscriptionSelector contentSourceOnly,
        IReadOnlyDictionary<Guid, SelectorSection> sections)
    {
        if (facts.Links.Count == 0) return null;

        var admitted = anyContentSourceClause
            ? facts.Links.Where(link => SubscriptionSelectorMatcher.Evaluate(contentSourceOnly,
                new SelectorPostFacts { Envelope = AdmissionEnvelope, Links = [link] }, sections, null, NoContext).VerdictType == SelectorVerdictType.Match).ToList()
            : [.. facts.Links];
        return (admitted.FirstOrDefault(link => link.LinkId == facts.PrimaryLinkId) ?? admitted.FirstOrDefault())?.ContentSourceId;
    }

    /// <summary>Lists every term the selector names as a clause row: type, domains, topics, then exclusions.</summary>
    private static IReadOnlyList<string> ClauseNames(SubscriptionSelector selector)
    {
        var names = new List<string>();
        if (selector.SubjectTypes.Count > 0) names.Add(TypeClause);
        names.AddRange(selector.Domains.Select(domain => DomainPrefix + domain.Key));
        names.AddRange(selector.Topics.Select(topic => TopicPrefix + topic));
        names.AddRange(selector.Domains.SelectMany(domain => domain.Except).Select(except => ExceptPrefix + except));
        names.AddRange(selector.ExcludeDomains.Select(key => ExcludeDomainPrefix + key));
        names.AddRange(selector.ExcludeTopics.Select(term => ExcludeTopicPrefix + term));
        names.AddRange(selector.ExcludeTimeframes.Select(value => ExcludeTimeframePrefix + JsonNamingPolicy.CamelCase.ConvertName(value.ToString())));
        return [.. names.Distinct(StringComparer.Ordinal)];
    }

    /// <summary>Builds, per exclusion, the selector with that exclusion alone removed.</summary>
    private static Dictionary<string, SubscriptionSelector> Relaxations(SubscriptionSelector selector)
    {
        var relaxations = new Dictionary<string, SubscriptionSelector>(StringComparer.Ordinal);
        if (selector.SubjectTypes.Count > 0)
            relaxations[TypeClause] = selector with { SubjectTypes = [] };
        foreach (string except in selector.Domains.SelectMany(domain => domain.Except).Distinct(StringComparer.Ordinal))
            relaxations[ExceptPrefix + except] = selector with
            {
                Domains = [.. selector.Domains.Select(domain => domain with { Except = [.. domain.Except.Where(key => key != except)] })],
            };
        foreach (string key in selector.ExcludeDomains)
            relaxations[ExcludeDomainPrefix + key] = selector with { ExcludeDomains = [.. selector.ExcludeDomains.Where(other => other != key)] };
        foreach (string term in selector.ExcludeTopics)
            relaxations[ExcludeTopicPrefix + term] = selector with { ExcludeTopics = [.. selector.ExcludeTopics.Where(other => other != term)] };
        foreach (var value in selector.ExcludeTimeframes)
            relaxations[ExcludeTimeframePrefix + JsonNamingPolicy.CamelCase.ConvertName(value.ToString())] =
                selector with { ExcludeTimeframes = [.. selector.ExcludeTimeframes.Where(other => other != value)] };

        return relaxations;
    }

    /// <summary>Maps a clause the matcher gave a refused post to the clause row whose removal could admit it.</summary>
    private static string? RelaxationName(string clause) =>
        clause is "unsure-type" || clause.StartsWith("no-type:", StringComparison.Ordinal) ? TypeClause
        : clause.StartsWith(ExceptPrefix, StringComparison.Ordinal) || clause.StartsWith(ExcludeDomainPrefix, StringComparison.Ordinal)
            || clause.StartsWith(ExcludeTopicPrefix, StringComparison.Ordinal) || clause.StartsWith(ExcludeTimeframePrefix, StringComparison.Ordinal) ? clause
        : null;

    private static PreviewPost Named(PreviewCandidate post, SelectorVerdictType verdict, IReadOnlyList<string> clauses) => new()
    {
        PostId = post.PostId, Revision = post.Revision, Title = post.Title, TitleEn = post.TitleEn, VerdictType = verdict,
        Clauses = [.. clauses], LastUpdatedAtUtc = post.LastUpdatedAtUtc,
    };
}

/// <summary>Represents one post of a preview window: what the selector judges and what names the post.</summary>
/// <param name="PostId">The post.</param>
/// <param name="Revision">The post's revision.</param>
/// <param name="Title">The title as the source gave it, or null.</param>
/// <param name="TitleEn">The English title from the post's tags, or null.</param>
/// <param name="LastUpdatedAtUtc">When the post last changed.</param>
/// <param name="Facts">The revision's envelope and live links.</param>
internal sealed record PreviewCandidate(Guid PostId, int Revision, string? Title, string? TitleEn, DateTimeOffset LastUpdatedAtUtc, SelectorPostFacts Facts);

/// <summary>Represents a source as a preview names it.</summary>
/// <param name="Name">The source's display name, or null.</param>
/// <param name="ContentPublisherId">The source's content publisher.</param>
internal sealed record PreviewContentSource(string? Name, Guid ContentPublisherId);
