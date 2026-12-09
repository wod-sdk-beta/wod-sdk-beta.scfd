using System.Security.Cryptography;
using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;
using static WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourcePostFilterKeys;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Applies the general filter set to a source's Posts and retains one bounded page in the requested order.</summary>
public sealed class PostSourcePostQuerySelection
{
    private readonly PostSourceQuerySelection<PostSourcePostModel> core;
    private readonly PostSourceQuerySections sections;
    private readonly TimeZoneInfo? timeZone;

    private PostSourcePostQuerySelection(PostSourceQuerySelection<PostSourcePostModel> core, PostSourceQuerySections sections, TimeZoneInfo? timeZone) =>
        (this.core, this.sections, this.timeZone) = (core, sections, timeZone);

    /// <summary>Gets the effective time, fixed across a cursor's pages.</summary>
    public DateTimeOffset AsOf => core.AsOf;

    /// <summary>Validates the request and starts a query against a known source.</summary>
    /// <param name="source">The selected source.</param>
    /// <param name="query">The requested filters, search, order and page.</param>
    /// <param name="now">The time of the first page request.</param>
    /// <param name="pipelines">The source's registered Post FollowUp Capture sections.</param>
    /// <param name="provider">The selected adapter's optional section catalog and publisher categories.</param>
    /// <returns>A selection ready to count and page summaries.</returns>
    public static Result<PostSourcePostQuerySelection> Start(PostSourceModel source, PostSourcePostQuery query, DateTimeOffset now,
        IReadOnlyList<PipelineModel> pipelines, IPostSourceConfigurationProvider? provider = null)
    {
        ArgumentNullException.ThrowIfNull(query);

        var sections = new PostSourceQuerySections(source, pipelines, provider);
        return PostSourceQuerySelection<PostSourcePostModel>.Start("posts", source, query, now, sections.Definitions(PostSourceQuerySections.TypeValues))
            .Match(core => Result<PostSourcePostQuerySelection>.Ok(new(core, sections, provider?.PostTimeZone(source))),
                Result<PostSourcePostQuerySelection>.Fail);
    }

    /// <summary>Counts a stored summary across facets and retains it when it belongs to the current page.</summary>
    /// <param name="post">The next source post.</param>
    /// <param name="isSearchHit">Whether the store matched the search over title and text; null matches the title here.</param>
    public void Add(PostSourcePostModel post, bool? isSearchHit = null)
    {
        ArgumentNullException.ThrowIfNull(post);

        core.Add(post, new(post.PostId, post.Title, post.FirstSeenAt, PostSourcePostDates.Boundary(post.PostedAt, timeZone), post.GoneAt,
            post.Type.ToString().ToLowerInvariant(), post.Language ?? sections.Locale(post.PipelineId), sections.Value(post, AsOf),
            post.Status == PostStatus.Gone, isSearchHit));
    }

    /// <summary>Returns the page with counts, each item timed by <see cref="Timing"/>. Storage may hydrate the retained
    /// summaries with their media; a store whose summaries leave the event dates out times the hydrated items again.</summary>
    /// <returns>The page in the selected order.</returns>
    public PostSourcePostPage Complete()
    {
        var result = core.Complete();
        return new([.. result.Items.Select(post => post with { EventTimingType = Timing(post) })],
            result.NextCursor, result.Matched, result.Total, result.Ignored, result.Facets);
    }

    /// <summary>Returns a post's event timing at the query's reference time, in the adapter's time zone.</summary>
    /// <param name="post">A post with its event dates.</param>
    /// <returns>The timing of an event; none for another kind.</returns>
    public EventTimingType? Timing(PostSourcePostModel post)
    {
        ArgumentNullException.ThrowIfNull(post);

        return PostSourcePostDates.Timing(post, AsOf, timeZone);
    }

    /// <summary>Returns the publisher category label for a stored post when the adapter supplied evidence.</summary>
    /// <param name="post">The source's saved post.</param>
    /// <returns>A label from the declared category facet.</returns>
    public string? CategoryLabel(PostSourcePostModel post) => sections.CategoryLabel(post, AsOf);
}

/// <summary>Applies the general filter set to a source's Processed posts and retains one bounded page in the requested order.</summary>
public sealed class PostSourceProcessedQuerySelection
{
    private readonly PostSourceQuerySelection<PostSourceProcessedPostModel> core;
    private readonly PostSourceQuerySections sections;
    private readonly TimeZoneInfo? timeZone;

    private PostSourceProcessedQuerySelection(PostSourceQuerySelection<PostSourceProcessedPostModel> core, PostSourceQuerySections sections, TimeZoneInfo? timeZone) =>
        (this.core, this.sections, this.timeZone) = (core, sections, timeZone);

    /// <summary>Validates the request and starts a query against a known source.</summary>
    /// <param name="source">The selected source.</param>
    /// <param name="query">The requested filters, search, order and page.</param>
    /// <param name="now">The time of the first page request.</param>
    /// <param name="pipelines">The source's registered Post FollowUp Capture sections.</param>
    /// <param name="provider">The selected adapter's optional section catalog and publisher categories.</param>
    /// <returns>A selection ready to count and page processed posts.</returns>
    public static Result<PostSourceProcessedQuerySelection> Start(PostSourceModel source, PostSourceProcessedQuery query, DateTimeOffset now,
        IReadOnlyList<PipelineModel> pipelines, IPostSourceConfigurationProvider? provider = null)
    {
        ArgumentNullException.ThrowIfNull(query);

        var sections = new PostSourceQuerySections(source, pipelines, provider);
        var request = new PostSourcePostQuery
        {
            Search = query.Search, Filters = query.Filters, SortType = query.SortType, Limit = query.Limit, Cursor = query.Cursor,
        };
        return PostSourceQuerySelection<PostSourceProcessedPostModel>.Start("processed", source, request, now,
                sections.Definitions([.. PostSourceQuerySections.TypeValues, .. PostSourceProcessedQueryRules.UnclassifiedTypes]))
            .Match(core => Result<PostSourceProcessedQuerySelection>.Ok(new(core, sections, provider?.PostTimeZone(source))),
                Result<PostSourceProcessedQuerySelection>.Fail);
    }

    /// <summary>Counts a processed post across facets and retains it when it belongs to the current page.</summary>
    /// <param name="post">The next processed post.</param>
    /// <param name="isSearchHit">Whether the store matched the search over title and text; null matches the title here.</param>
    public void Add(PostSourceProcessedPostModel post, bool? isSearchHit = null)
    {
        ArgumentNullException.ThrowIfNull(post);

        var summary = new PostSourcePostModel
        {
            PostId = post.PostId, Title = post.Title, Type = post.Type, Status = post.Status, Revision = post.Revision,
            FirstSeenAt = post.FirstSeenAt, LastUpdatedAt = post.FirstSeenAt, PipelineId = post.PipelineId, Url = post.Url,
        };
        core.Add(post, new(post.PostId, post.Title, post.FirstSeenAt, PostSourcePostDates.Boundary(post.PostedAt, timeZone), post.GoneAt,
            post.Tags.SubjectType?.ToString().ToLowerInvariant(), post.Language ?? sections.Locale(post.PipelineId), sections.Value(summary, core.AsOf),
            post.Status == PostStatus.Gone, isSearchHit));
    }

    /// <summary>Returns the page with counts; storage prices the retained answers afterwards.</summary>
    /// <returns>The page in the selected order.</returns>
    public PostSourceProcessedPage Complete()
    {
        var result = core.Complete();
        return new(result.Items, result.NextCursor, result.Matched, result.Total, result.Ignored, result.Facets);
    }
}

/// <summary>Represents the facts used to filter a source post.</summary>
internal sealed record PostSourceQueryFacts(Guid PostId, string Title, DateTimeOffset FirstSeenAt, DateTimeOffset? PostedAt,
    DateTimeOffset? GoneAt, string? Type, string? Language, string? Section, bool IsGone, bool? IsSearchHit);

/// <summary>Resolves a source's sections: the Post FollowUp Capture sections, or the adapter's publisher categories where it declares them.</summary>
internal sealed class PostSourceQuerySections
{
    /// <summary>The post kinds, in the type facet's fixed order.</summary>
    internal static readonly string[] TypeValues = [.. Enum.GetValues<PostType>().Select(kind => kind.ToString().ToLowerInvariant())];

    private readonly IPostSourceConfigurationProvider? provider;
    private readonly PostSourceSectionDefinition[] catalog;
    private readonly IReadOnlyDictionary<Guid, PostSourceSectionDefinition> pipelines;
    private readonly PostSourcePostFilterDefinition? categories;

    internal PostSourceQuerySections(PostSourceModel source, IReadOnlyList<PipelineModel> pipelines, IPostSourceConfigurationProvider? provider)
    {
        this.provider = provider;
        catalog = [.. (provider as IPostSourceSectionCatalog)?.Sections(source) ?? []];
        this.pipelines = pipelines.Where(pipeline => pipeline.PostSourceId == source.Id).ToDictionary(pipeline => pipeline.Id, pipeline =>
            catalog.FirstOrDefault(section => IsSameSection(section.Url, pipeline.Scope.Url))
            ?? new(pipeline.Scope.Url is null ? "Whole source" : pipeline.Name ?? "Section", pipeline.Scope.Url ?? "", "") { Key = pipeline.Id.ToString() });
        categories = provider?.DescribeConfiguration(source).PostFilters.FirstOrDefault(definition => definition.Key == PublisherCategory);
    }

    internal PostSourcePostFilterDefinition[] Definitions(IEnumerable<string> types) =>
    [
        new(PostSourcePostFilterKeys.Type, "Type", [.. types.Select(type => new PostSourcePostFilterOption(type, PostSourceQueryLabels.Of(PostSourcePostFilterKeys.Type, type)))]),
        new(Section, categories?.Label ?? "Section", categories?.Options
            ?? [.. catalog.Concat(pipelines.Values).Select(section => new PostSourcePostFilterOption(SectionValue(section), section.Label)).DistinctBy(option => option.Value)]),
        new(Language, "Language", [.. catalog.Select(section => section.Locale).Where(locale => !string.IsNullOrWhiteSpace(locale)).Distinct()
            .Select(locale => new PostSourcePostFilterOption(locale, PostSourceQueryLabels.Of(Language, locale)))]),
        new(Availability, "Availability", [new("live", "Live"), new("gone", "Gone")]),
    ];

    internal string? Locale(Guid? pipelineId) =>
        pipelines.TryGetValue(pipelineId ?? Guid.Empty, out var section) && !string.IsNullOrWhiteSpace(section.Locale) ? section.Locale : null;

    internal string? Value(PostSourcePostModel post, DateTimeOffset asOf) =>
        categories is not null ? provider!.ReadPostFilter(PublisherCategory, post, asOf)
        : pipelines.TryGetValue(post.PipelineId ?? Guid.Empty, out var section) ? SectionValue(section) : null;

    internal string? CategoryLabel(PostSourcePostModel post, DateTimeOffset asOf)
    {
        var value = categories is null ? null : provider?.ReadPostFilter(PublisherCategory, post, asOf);
        return value is null ? null : categories!.Options.FirstOrDefault(option => option.Value == value)?.Label ?? value;
    }

    private static string SectionValue(PostSourceSectionDefinition section) => section.Key ?? section.Label;

    private static bool IsSameSection(string expected, string? actual) =>
        Uri.TryCreate(expected, UriKind.Absolute, out var left)
        && Uri.TryCreate(actual, UriKind.Absolute, out var right)
        && Host(left) == Host(right)
        && left.PathAndQuery.TrimEnd('/') == right.PathAndQuery.TrimEnd('/');

    private static string Host(Uri uri) => uri.IdnHost.StartsWith("www.", StringComparison.Ordinal) ? uri.IdnHost[4..] : uri.IdnHost;
}

/// <summary>Names facet values the operator sees.</summary>
internal static class PostSourceQueryLabels
{
    internal static string Of(string key, string value) => (key, value) switch
    {
        (Language, "ru") => "Russian",
        (Language, "uz") => "Uzbek",
        (Language, "en") => "English",
        (Language, _) => value.ToUpperInvariant(),
        _ => value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..],
    };
}

/// <summary>Represents a selected page of source posts and its counts and facets.</summary>
internal sealed record PostSourceQueryResult<TItem>(IReadOnlyList<TItem> Items, string? NextCursor, int Matched, int Total,
    IReadOnlyList<string> Ignored, IReadOnlyList<PostSourcePostFacet> Facets);

/// <summary>The general filter engine both tabs share: search, any-of filters per key, facet counts that exclude their own
/// selection, the three orders and a cursor bound to the normalized request.</summary>
internal sealed class PostSourceQuerySelection<TItem>
{
    private const int MaxValues = 50;

    private readonly string search;
    private readonly PostSourcePostSortType sort;
    private readonly int limit;
    private readonly Guid? postId;
    private readonly string signature;
    private readonly Cursor? after;
    private readonly Facet[] facets;
    private readonly string[] ignored;
    private readonly string?[] values;
    private readonly SortedList<SortKey, TItem> page = [];
    private int matched;
    private int total;

    private PostSourceQuerySelection(string scope, PostSourceModel source, PostSourcePostQuery query, DateTimeOffset now,
        IReadOnlyList<PostSourcePostFilterDefinition> definitions)
    {
        search = query.Search?.Trim() ?? "";
        sort = query.SortType ?? PostSourcePostSortType.Posted;
        limit = query.Limit;
        postId = query.PostId;
        var selected = query.Filters
            .Select(pair => (pair.Key, Values: (pair.Value ?? []).Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray()))
            .OrderBy(pair => pair.Key, StringComparer.Ordinal).ToArray();
        ignored = [.. selected.Select(pair => pair.Key).Where(key => !PostSourcePostFilterKeys.All.Contains(key, StringComparer.Ordinal))];
        signature = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Scope = scope, source.Id, Search = search, PostId = postId, Sort = JsonNamingPolicy.CamelCase.ConvertName(sort.ToString()),
            Filters = selected.Where(pair => pair.Values.Length > 0).Select(pair => new[] { pair.Key }.Concat(pair.Values).ToArray()),
        })));
        if (query.Cursor is { } text)
            after = JsonSerializer.Deserialize<Cursor>(Convert.FromBase64String(text));
        AsOf = (after?.AsOf ?? now).ToUniversalTime();
        facets = [.. definitions.Select(definition => new Facet(definition,
            selected.FirstOrDefault(pair => pair.Key == definition.Key).Values ?? []))];
        values = new string?[facets.Length];
    }

    internal DateTimeOffset AsOf { get; }

    internal static Result<PostSourceQuerySelection<TItem>> Start(string scope, PostSourceModel source, PostSourcePostQuery query, DateTimeOffset now,
        IReadOnlyList<PostSourcePostFilterDefinition> definitions)
    {
        if (query.Limit is < 1 or > PostSourcePostQuery.MaxLimit || query.Search?.Length > 200
            || query.Cursor?.Length > 1024 || (query.SortType is { } order && !Enum.IsDefined(order))
            || query.Filters is null || query.Filters.Count > 16
            || query.Filters.Any(pair => pair.Key.Length > 40 || pair.Value?.Count > MaxValues || pair.Value?.Any(value => value?.Length > 200) == true))
            return Result<PostSourceQuerySelection<TItem>>.Fail(RegistrationErrors.Invalid("The query exceeds its request limits."));

        PostSourceQuerySelection<TItem> selection;

        try
        {
            selection = new(scope, source, query, now, definitions);
        }
        catch (Exception error) when (error is JsonException or FormatException)
        {
            return Result<PostSourceQuerySelection<TItem>>.Fail(RegistrationErrors.Invalid("The cursor is invalid."));
        }

        if (query.Cursor is not null && (selection.after is not { } after || after.Signature != selection.signature
                || after.PostId == Guid.Empty || after.At > after.AsOf || after.AsOf > now))
            return Result<PostSourceQuerySelection<TItem>>.Fail(RegistrationErrors.Invalid("The cursor belongs to a different query."));

        return Result<PostSourceQuerySelection<TItem>>.Ok(selection);
    }

    internal void Add(TItem item, PostSourceQueryFacts facts)
    {
        if ((postId is { } id && id != facts.PostId) || facts.FirstSeenAt > AsOf)
            return;

        total++;

        if (!(facts.IsSearchHit ?? facts.Title.Contains(search, StringComparison.OrdinalIgnoreCase)))
            return;

        values[0] = facts.Type;
        values[1] = facts.Section;
        values[2] = facts.Language;
        values[3] = facts.IsGone ? "gone" : "live";
        var failed = -1;
        for (var index = 0; index < facets.Length; index++)
        {
            if (facets[index].IsPassing(values[index])) continue;

            failed = failed == -1 ? index : -2;

            if (failed == -2) return;
        }

        for (var index = 0; index < facets.Length; index++)
            if ((failed == -1 || failed == index) && !string.IsNullOrWhiteSpace(values[index]))
                facets[index].Count(values[index]!);

        if (failed != -1) return;

        matched++;
        var key = Key(facts);

        if (after is not null && key.CompareTo(new SortKey(after.Group, after.Date, after.At, after.PostId)) <= 0)
            return;
        if (page.Count > limit && key.CompareTo(page.Keys[^1]) >= 0) return;

        page.Add(key, item);
        if (page.Count > limit + 1) page.RemoveAt(page.Count - 1);
    }

    internal PostSourceQueryResult<TItem> Complete()
    {
        string? next = page.Count > limit ? EncodeNext(page.Keys[limit - 1]) : null;
        return new([.. page.Values.Take(limit)], next, matched, total, ignored, [.. facets.Select(facet => facet.Build())]);
    }

    private SortKey Key(PostSourceQueryFacts facts)
    {
        var posted = -(facts.PostedAt ?? facts.FirstSeenAt).UtcTicks;
        var (group, date) = sort switch
        {
            PostSourcePostSortType.Collected => (0, -facts.FirstSeenAt.UtcTicks),
            PostSourcePostSortType.Deleted when facts.IsGone && facts.GoneAt is { } gone => (0, -gone.UtcTicks),
            PostSourcePostSortType.Deleted when facts.IsGone => (1, posted),
            PostSourcePostSortType.Deleted => (2, posted),
            _ => (0, posted),
        };
        return new(group, date, facts.FirstSeenAt, facts.PostId);
    }

    private string EncodeNext(SortKey key) =>
        Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(new Cursor(signature, AsOf, key.At, key.PostId, key.Group, key.Date)));

    private sealed record Cursor(string Signature, DateTimeOffset AsOf, DateTimeOffset At, Guid PostId, int Group = 0, long Date = 0);

    private readonly record struct SortKey(int Group, long Date, DateTimeOffset At, Guid PostId) : IComparable<SortKey>
    {
        /// <inheritdoc />
        public int CompareTo(SortKey other)
        {
            var order = Group.CompareTo(other.Group);

            if (order != 0) return order;

            order = Date.CompareTo(other.Date);

            if (order != 0) return order;

            order = other.At.CompareTo(At);
            return order != 0 ? order : other.PostId.CompareTo(PostId);
        }
    }

    private sealed class Facet(PostSourcePostFilterDefinition definition, string[] selected)
    {
        private readonly Dictionary<string, int> counts = new(StringComparer.Ordinal);

        internal string Key => definition.Key;

        internal bool IsPassing(string? value) => selected.Length == 0 || (value is not null && selected.Contains(value, StringComparer.Ordinal));

        internal void Count(string value) => counts[value] = counts.GetValueOrDefault(value) + 1;

        internal PostSourcePostFacet Build()
        {
            var known = definition.Options.Select(option => option.Value).ToHashSet(StringComparer.Ordinal);
            var extra = counts.Keys.Concat(selected).Where(value => !known.Contains(value)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
            return new(Key, definition.Label,
            [
                .. definition.Options.Select(option => new PostSourcePostFacetOption(option.Value, option.Label, counts.GetValueOrDefault(option.Value))),
                .. extra.Select(value => new PostSourcePostFacetOption(value, PostSourceQueryLabels.Of(Key, value), counts.GetValueOrDefault(value))),
            ]);
        }
    }
}
