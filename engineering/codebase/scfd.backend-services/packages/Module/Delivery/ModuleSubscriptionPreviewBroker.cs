using System.Data;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Counts what a selector would deliver over the pool's live posts, before it is saved.</summary>
/// <remarks>Described in <c>engineering/development/subscription-selectors.md</c>.</remarks>
internal sealed class ModuleSubscriptionPreviewBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    TimeProvider time) : ISubscriptionPreviewBroker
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

    private static readonly IReadOnlyDictionary<string, string> NoContext = new Dictionary<string, string>();

    /// <inheritdoc />
    public async Task<Result<SubscriptionPreviewModel>> PreviewAsync(SubscriptionPreviewRequest request, CancellationToken cancellationToken = default)
    {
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

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        if (!await PostgresSubscriptionRepository.IsTenantActiveAsync(connection, transaction, request.TenantId, cancellationToken))
            return Missing("Active tenant not found.");
        if (await PostgresSubscriptionPreviewReadRepository.ValidateStoreAsync(connection, transaction, selector, cancellationToken) is { } refusal)
            return Invalid(refusal);

        var sections = await PostgresSubscriptionPreviewReadRepository.ReadSectionsAsync(connection, transaction, selector, cancellationToken);
        var sources = await PostgresSubscriptionPreviewReadRepository.ReadContentSourcesAsync(connection, transaction, cancellationToken);
        var (read, isTruncated) = await PostgresSubscriptionPreviewReadRepository.ReadPostsAsync(connection, transaction, since, MaxPosts, cancellationToken);
        var links = await PostgresSubscriptionPreviewReadRepository.ReadLinksAsync(connection, transaction, read, sources, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<SubscriptionPreviewModel>.Ok(Judge(selector, request, since, [.. read], isTruncated, links, sections, sources));
    }

    private static SubscriptionPreviewModel Judge(SubscriptionSelector selector, SubscriptionPreviewRequest request, DateTimeOffset since,
        IReadOnlyList<PreviewPostModel> posts, bool isTruncated, IReadOnlyDictionary<Guid, List<SelectorLink>> links,
        IReadOnlyDictionary<Guid, SelectorSection> sections, IReadOnlyDictionary<Guid, PreviewContentSourceModel> sources)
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
            var postLinks = links.TryGetValue(post.Id, out var found) ? found : [];
            var facts = new SelectorPostFacts { Envelope = post.Envelope, Links = postLinks, PrimaryLinkId = post.PrimaryLinkId };
            var evaluation = SubscriptionSelectorMatcher.Evaluate(selector, facts, sections, request.Schema, NoContext);
            if (post.Envelope.Tags.Any(SelectorRules.IsAnswerTag)) tagged++;
            switch (evaluation.VerdictType)
            {
                case SelectorVerdictType.Match: matched++; break;
                case SelectorVerdictType.NoMatch: noMatch++; break;
                default: pending++; break;
            }

            if (ContextContentSource(postLinks, post.PrimaryLinkId, anyContentSourceClause, contentSourceOnly, sections) is { } contentSourceId)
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
    private static Guid? ContextContentSource(IReadOnlyList<SelectorLink> links, Guid? primaryLinkId, bool anyContentSourceClause,
        SubscriptionSelector contentSourceOnly, IReadOnlyDictionary<Guid, SelectorSection> sections)
    {
        if (links.Count == 0) return null;

        var admitted = anyContentSourceClause
            ? links.Where(link => SubscriptionSelectorMatcher.Evaluate(contentSourceOnly,
                new SelectorPostFacts { Envelope = AdmissionEnvelope, Links = [link] }, sections, null, NoContext).VerdictType == SelectorVerdictType.Match).ToList()
            : [.. links];
        return (admitted.FirstOrDefault(link => link.LinkId == primaryLinkId) ?? admitted.FirstOrDefault())?.ContentSourceId;
    }

    private static readonly PostEnvelope AdmissionEnvelope = new() { Extraction = new ExtractionStamp { NormVersion = "preview", RulesVersion = "preview" } };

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

    private static PreviewPost Named(PreviewPostModel post, SelectorVerdictType verdict, IReadOnlyList<string> clauses) => new()
    {
        PostId = post.Id, Revision = post.Revision, Title = post.Title, TitleEn = post.TitleEn, VerdictType = verdict,
        Clauses = [.. clauses], LastUpdatedAtUtc = post.LastUpdatedAtUtc,
    };

    private static Result<SubscriptionPreviewModel> Invalid(string message) => Result<SubscriptionPreviewModel>.Fail(AppErrorFactory.Validation(message));
    private static Result<SubscriptionPreviewModel> Missing(string message) => Result<SubscriptionPreviewModel>.Fail(AppErrorFactory.NotFound(message));
}
