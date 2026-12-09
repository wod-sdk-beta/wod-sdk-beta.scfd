using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Posts;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Delivery;

/// <summary>Counts what a selector would deliver over a <see cref="FakePostBroker"/>'s live posts for consumer tests, by the
/// module's rules: each post is judged once with <see cref="SubscriptionSelectorMatcher"/>, a clause's adds read off the
/// matched posts' clauses, and its removes judge the refused posts again against the selector without that exclusion.</summary>
public sealed class FakeSubscriptionPreviewBroker : ISubscriptionPreviewBroker
{
    private const int MaxSamples = 50;
    private const int MaxNearMisses = 10;
    private const int MaxPosts = 5_000;
    private const string TypeClause = "type";
    private const string ExceptPrefix = "except:";
    private const string ExcludeDomainPrefix = "exclude-domain:";
    private const string ExcludeTopicPrefix = "exclude-topic:";
    private const string ExcludeTimeframePrefix = "exclude-timeframe:";
    private const string DomainPrefix = "domain:";
    private const string TopicPrefix = "topic:";
    private const string PostTagsExtras = "postTags";

    private static readonly IReadOnlyDictionary<string, string> NoContext = new Dictionary<string, string>();

    private readonly FakePostBroker posts;
    private readonly IRegistrationBroker registry;
    private readonly TimeProvider time;

    /// <summary>Creates a fake over the same registry and post store used by the consumer's other tests.</summary>
    public FakeSubscriptionPreviewBroker(FakePostBroker posts, IRegistrationBroker registry, TimeProvider? clock = null)
    {
        this.posts = posts; this.registry = registry; time = clock ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async Task<Result<SubscriptionPreviewModel>> PreviewAsync(SubscriptionPreviewRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request?.Selector is null) return Invalid("A preview needs a selector.");
        if (request.Samples is < 0 or > MaxSamples) return Invalid($"Samples must be between 0 and {MaxSamples}.");
        if (request.Schema is { Length: > 200 }) return Invalid("The schema identifier is too long.");

        var now = time.GetUtcNow();
        var since = request.SinceUtc?.ToUniversalTime() ?? now.AddDays(-SelectorRules.DefaultWindowDays);

        if (since > now) return Invalid("The preview window cannot start in the future.");
        if (since < now.AddDays(-SelectorRules.MaxWindowDays))
            return Invalid($"The preview window reaches at most {SelectorRules.MaxWindowDays} days back.");

        var selector = SelectorRules.Normalize(request.Selector);

        if (SelectorRules.Validate(selector) is { } problem) return Invalid(problem);

        if (await registry.GetTenantAsync(request.TenantId, cancellationToken) is not Result<TenantModel>.Success { Value.Status: TenantStatus.Active })
            return Missing("Active tenant not found.");
        if (await FakeDeliveryBroker.RefsProblemAsync(registry, selector, cancellationToken) is { } refusal) return Invalid(refusal);

        var sources = await registry.ListPostSourcesAsync(cancellationToken) is Result<IReadOnlyList<PostSourceModel>>.Success { Value: var listed }
            ? listed.ToDictionary(source => source.Id) : [];
        var scope = FakeDeliveryBroker.ReadScope(registry, [selector]);
        List<PostModel> window;

        lock (posts.Gate)
            window = [.. posts.Snapshot().Where(post => post.MergedInto is null && post.Status == PostStatus.Live && post.LastUpdatedAtUtc >= since)
                .OrderByDescending(post => post.LastUpdatedAtUtc).ThenByDescending(post => post.Id).Take(MaxPosts + 1)];

        bool truncated = window.Count > MaxPosts;
        if (truncated) window.RemoveAt(window.Count - 1);

        return Result<SubscriptionPreviewModel>.Ok(Judge(selector, request, since, window, truncated, scope.PostPublishers, scope.Sections, sources));
    }

    private static SubscriptionPreviewModel Judge(SubscriptionSelector selector, SubscriptionPreviewRequest request, DateTimeOffset since,
        IReadOnlyList<PostModel> window, bool truncated, IReadOnlyDictionary<Guid, Guid> publishers,
        IReadOnlyDictionary<Guid, SelectorSection> sections, IReadOnlyDictionary<Guid, PostSourceModel> sources)
    {
        var relaxations = Relaxations(selector);
        bool anyPostSourceClause = selector.PostSources.Include.Count > 0 || selector.PostSources.Exclude.Count > 0;
        var postSourceOnly = new SubscriptionSelector { PostSources = selector.PostSources };
        var adds = new Dictionary<string, int>(StringComparer.Ordinal);
        var removes = new Dictionary<string, int>(StringComparer.Ordinal);
        var perPostSource = new Dictionary<Guid, int[]>();
        var samples = new List<PreviewPost>();
        var nearMisses = new List<PreviewPost>();
        int tagged = 0, matched = 0, noMatch = 0, pending = 0;

        foreach (var post in window)
        {
            var facts = FakeDeliveryBroker.Facts(post, publishers);
            var evaluation = SubscriptionSelectorMatcher.Evaluate(selector, facts, sections, request.Schema, NoContext);
            if (post.Base.Tags.Any(SelectorRules.IsAnswerTag)) tagged++;
            switch (evaluation.VerdictType)
            {
                case SelectorVerdictType.Match: matched++; break;
                case SelectorVerdictType.NoMatch: noMatch++; break;
                default: pending++; break;
            }

            if (ContextPostSource(facts, anyPostSourceClause, postSourceOnly, sections) is { } postSourceId)
            {
                if (!perPostSource.TryGetValue(postSourceId, out var counts)) perPostSource[postSourceId] = counts = new int[3];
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
            SinceUtc = since, Considered = window.Count, Tagged = tagged, Matched = matched, NoMatch = noMatch, Pending = pending,
            IsTruncated = truncated,
            PostSources = [.. perPostSource.OrderByDescending(pair => pair.Value[0]).ThenBy(pair => pair.Key)
                .Select(pair => new PreviewPostSourceCount
                {
                    PostSourceId = pair.Key, Name = sources.GetValueOrDefault(pair.Key)?.Name, PostPublisherId = sources.GetValueOrDefault(pair.Key)?.PostPublisherId,
                    Considered = pair.Value[0], Matched = pair.Value[1], Pending = pair.Value[2],
                })],
            Clauses = [.. ClauseNames(selector).Select(clause => new PreviewClauseCount
            {
                Clause = clause, Adds = adds.GetValueOrDefault(clause), Removes = removes.GetValueOrDefault(clause),
            })],
            Samples = samples, NearMisses = nearMisses,
        };
    }

    /// <summary>Names the source of the post's context link: the title's link when the selector's sources admit it, else the
    /// first admitted link; null when none is admitted, so a post outside the selector's sources joins no row.</summary>
    private static Guid? ContextPostSource(SelectorPostFacts facts, bool anyPostSourceClause, SubscriptionSelector postSourceOnly,
        IReadOnlyDictionary<Guid, SelectorSection> sections)
    {
        if (facts.Links.Count == 0) return null;

        var admitted = anyPostSourceClause
            ? facts.Links.Where(link => SubscriptionSelectorMatcher.Evaluate(postSourceOnly,
                new SelectorPostFacts { Envelope = AdmissionEnvelope, Links = [link] }, sections, null, NoContext).VerdictType == SelectorVerdictType.Match).ToList()
            : [.. facts.Links];
        return (admitted.FirstOrDefault(link => link.LinkId == facts.PrimaryLinkId) ?? admitted.FirstOrDefault())?.PostSourceId;
    }

    private static readonly PostEnvelope AdmissionEnvelope = new() { Extraction = new ExtractionStamp { NormVersion = "preview", RulesVersion = "preview" } };

    /// <summary>Lists every term the selector names as a clause row: the type, domains, topics, then each exclusion.</summary>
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

    private static PreviewPost Named(PostModel post, SelectorVerdictType verdict, IReadOnlyList<string> clauses) => new()
    {
        PostId = post.Id, Revision = post.Revision, Title = post.Base.Title, TitleEn = TitleEn(post.Base), VerdictType = verdict,
        Clauses = [.. clauses], LastUpdatedAtUtc = post.LastUpdatedAtUtc,
    };

    private static string? TitleEn(PostEnvelope envelope) =>
        envelope.Extras.TryGetValue(PostTagsExtras, out var tags) && tags.ValueKind == JsonValueKind.Object
            && tags.TryGetProperty("titleEn", out var title) && title.ValueKind == JsonValueKind.String ? title.GetString() : null;

    private static Result<SubscriptionPreviewModel> Invalid(string message) => Result<SubscriptionPreviewModel>.Fail(AppErrorFactory.Validation(message));
    private static Result<SubscriptionPreviewModel> Missing(string message) => Result<SubscriptionPreviewModel>.Fail(AppErrorFactory.NotFound(message));
}
