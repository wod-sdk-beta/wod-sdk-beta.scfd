using System.Security.Cryptography;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using static WoD.Sdk.Beta.Be.Scfd.Sources.ContentSourcePostFilterKeys;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Applies the general filter set to a source's Posts and retains one page in the requested order.</summary>
public sealed class ContentSourcePostQuerySelection
{
    private readonly Dictionary<Guid, ContentSourcePostModel> _added = [];

    private ContentSourcePostQuerySelection(ContentSourceQuerySelection core)
    {
        Core = core;
    }

    /// <summary>Gets the filter engine, which a store feeds with facts and asks for the posts to show.</summary>
    internal ContentSourceQuerySelection Core { get; }

    /// <summary>Starts a query against a known source and judges its cursor.</summary>
    /// <param name="source">The selected source.</param>
    /// <param name="query">The requested filters, search, order and page, within the request's limits.</param>
    /// <param name="now">The time of the first page request.</param>
    /// <param name="pipelines">The source's registered Post FollowUp Capture sections.</param>
    /// <param name="provider">The selected adapter's optional section catalog and publisher categories.</param>
    /// <returns>A selection ready to count and page summaries, or the refusal of the cursor.</returns>
    public static Result<ContentSourcePostQuerySelection> Start(
        ContentSourceModel source,
        ContentSourcePostQuery query,
        DateTimeOffset now,
        IReadOnlyList<PipelineModel> pipelines,
        IContentSourceConfigurationProvider? provider = null)
    {
        ArgumentNullException.ThrowIfNull(query);

        return ContentSourceQuerySelection.Start("posts", source, query, now, ContentSourceQuerySections.TypeValues, pipelines, provider)
            .Match(core => Result<ContentSourcePostQuerySelection>.Ok(new(core)), Result<ContentSourcePostQuerySelection>.Fail);
    }

    /// <summary>Counts a post across facets and retains it when it belongs to the current page.</summary>
    /// <param name="post">The next source post, which a search matches by its title.</param>
    public void Add(ContentSourcePostModel post)
    {
        ArgumentNullException.ThrowIfNull(post);

        _added[post.PostId] = post;
        Core.Add(new(post.PostId, post.FirstSeenAt, post.PostedAt, post.GoneAt, post.Type.ToString().ToLowerInvariant(), post.Language, post.PipelineId,
            post.Status == PostStatus.Gone, Core.IsSearchHit(post.Title), post.Url));
    }

    /// <summary>Returns the page of the posts added.</summary>
    /// <returns>The page in the selected order, with its counts.</returns>
    public ContentSourcePostPage Complete()
    {
        return PageOf(Core.Complete(), _added);
    }

    /// <summary>Builds the page, each post with its counted language, its category label and its event timing.</summary>
    /// <param name="result">The posts to show and the counts.</param>
    /// <param name="posts">The posts by id, at least those to show.</param>
    internal ContentSourcePostPage PageOf(ContentSourceQueryResult result, IReadOnlyDictionary<Guid, ContentSourcePostModel> posts)
    {
        return new(
            [.. result.Shown.Select(shown => Core.Labelled(posts[shown.PostId] with { Language = shown.Language }))],
            result.NextCursor, result.Matched, result.Total, result.Ignored, result.Facets);
    }
}

/// <summary>Applies the general filter set to a source's Processed posts and retains one ordered page.</summary>
public sealed class ContentSourceProcessedQuerySelection
{
    private readonly Dictionary<Guid, ContentSourceProcessedPostModel> _added = [];

    private ContentSourceProcessedQuerySelection(ContentSourceQuerySelection core)
    {
        Core = core;
    }

    /// <summary>Gets the filter engine, which a store feeds with facts and asks for the posts to show.</summary>
    internal ContentSourceQuerySelection Core { get; }

    /// <summary>Starts a query against a known source and judges its cursor.</summary>
    /// <param name="source">The selected source.</param>
    /// <param name="query">The requested filters, search, order and page, within the request's limits.</param>
    /// <param name="now">The time of the first page request.</param>
    /// <param name="pipelines">The source's registered Post FollowUp Capture sections.</param>
    /// <param name="provider">The selected adapter's optional section catalog and publisher categories.</param>
    /// <returns>A selection ready to count and page processed posts, or the refusal of the cursor.</returns>
    public static Result<ContentSourceProcessedQuerySelection> Start(
        ContentSourceModel source,
        ContentSourceProcessedQuery query,
        DateTimeOffset now,
        IReadOnlyList<PipelineModel> pipelines,
        IContentSourceConfigurationProvider? provider = null)
    {
        ArgumentNullException.ThrowIfNull(query);

        var request = new ContentSourcePostQuery
        {
            Search = query.Search, Filters = query.Filters, SortType = query.SortType, Limit = query.Limit, Cursor = query.Cursor,
        };
        return ContentSourceQuerySelection.Start("processed", source, request, now,
                [.. ContentSourceQuerySections.TypeValues, .. ContentSourceProcessedQueryRules.UnclassifiedTypes], pipelines, provider)
            .Match(core => Result<ContentSourceProcessedQuerySelection>.Ok(new(core)), Result<ContentSourceProcessedQuerySelection>.Fail);
    }

    /// <summary>Counts a processed post across facets and retains it when it belongs to the current page.</summary>
    /// <param name="post">The next processed post, which a search matches by its title.</param>
    public void Add(ContentSourceProcessedPostModel post)
    {
        ArgumentNullException.ThrowIfNull(post);

        _added[post.PostId] = post;
        Core.Add(new(post.PostId, post.FirstSeenAt, post.PostedAt, post.GoneAt, post.Tags.SubjectType?.ToString().ToLowerInvariant(), post.Language,
            post.PipelineId, post.Status == PostStatus.Gone, Core.IsSearchHit(post.Title), post.Url));
    }

    /// <summary>Returns the page of the posts added.</summary>
    /// <returns>The page in the selected order, with its counts.</returns>
    public ContentSourceProcessedPage Complete()
    {
        return PageOf(Core.Complete(), _added);
    }

    /// <summary>Builds the page, each post with the language its filter counted.</summary>
    /// <param name="result">The posts to show and the counts.</param>
    /// <param name="posts">The posts by id, at least those to show.</param>
    internal ContentSourceProcessedPage PageOf(ContentSourceQueryResult result, IReadOnlyDictionary<Guid, ContentSourceProcessedPostModel> posts)
    {
        return new([.. result.Shown.Select(shown => posts[shown.PostId] with { Language = shown.Language })],
            result.NextCursor, result.Matched, result.Total, result.Ignored, result.Facets);
    }
}

/// <summary>Represents what the filter set reads of one post.</summary>
/// <param name="PostId">The post.</param>
/// <param name="FirstSeenAt">When the post was first captured.</param>
/// <param name="PostedAt">When the source says it was published, as written there.</param>
/// <param name="GoneAt">When the post went gone at the source.</param>
/// <param name="Type">The post's value in the type facet.</param>
/// <param name="Language">The post's own language.</param>
/// <param name="PipelineId">The section whose run captured the post first.</param>
/// <param name="IsGone">Whether the post is gone at the source.</param>
/// <param name="IsSearchHit">Whether the search matches the post.</param>
/// <param name="Url">The post's address, which an adapter's own facet reads; needed only where the source has one.</param>
internal readonly record struct ContentSourceQueryFacts(
    Guid PostId,
    DateTimeOffset FirstSeenAt,
    string? PostedAt,
    DateTimeOffset? GoneAt,
    string? Type,
    string? Language,
    Guid? PipelineId,
    bool IsGone,
    bool IsSearchHit,
    string? Url);

/// <summary>Resolves a source's sections, or the adapter's publisher categories where it declares them.</summary>
internal sealed class ContentSourceQuerySections
{
    /// <summary>The post kinds, in the type facet's fixed order.</summary>
    internal static readonly string[] TypeValues = [.. Enum.GetValues<PostType>().Select(kind => kind.ToString().ToLowerInvariant())];

    private readonly IContentSourceConfigurationProvider? _provider;
    private readonly ContentSourceSectionDefinition[] _catalog;
    private readonly IReadOnlyDictionary<Guid, ContentSourceSectionDefinition> _pipelines;
    private readonly ContentSourcePostFilterDefinition? _categories;

    /// <summary>Whether the adapter reads the section from a post's address, instead of the post's pipeline.</summary>
    internal bool IsAddressRead => _categories is not null;

    internal ContentSourceQuerySections(
        ContentSourceModel source,
        IReadOnlyList<PipelineModel> pipelines,
        IContentSourceConfigurationProvider? provider)
    {
        _provider = provider;
        _catalog = [.. (provider as IContentSourceSectionCatalog)?.Sections(source) ?? []];
        _pipelines = pipelines.Where(pipeline => pipeline.ContentSourceId == source.Id).ToDictionary(pipeline => pipeline.Id, pipeline =>
            _catalog.FirstOrDefault(section => IsSameSection(section.Url, pipeline.Scope.Url))
            ?? new(pipeline.Scope.Url is null ? ContentSourceFilterTexts.WholeSource : pipeline.Name ?? ContentSourceFilterTexts.Section, pipeline.Scope.Url ?? "", "") { Key = pipeline.Id.ToString() });
        _categories = provider?.DescribeConfiguration(source).PostFilters.FirstOrDefault(definition => definition.Key == PublisherCategory);
    }

    internal ContentSourcePostFilterDefinition[] Definitions(IEnumerable<string> types)
    {
        return
        [
            new(ContentSourcePostFilterKeys.Type, ContentSourceFilterTexts.Type, [.. types.Select(type => new ContentSourcePostFilterOption(type, ContentSourceFilterTexts.Of(ContentSourcePostFilterKeys.Type, type)))]),
            new(Section, _categories?.Label ?? ContentSourceFilterTexts.Section, _categories?.Options
                ?? [.. _catalog.Concat(_pipelines.Values).Select(section => new ContentSourcePostFilterOption(SectionValue(section), section.Label)).DistinctBy(option => option.Value)]),
            new(Language, ContentSourceFilterTexts.Language, [.. _catalog.Select(section => section.Locale).Where(locale => !string.IsNullOrWhiteSpace(locale)).Distinct()
                .Select(locale => new ContentSourcePostFilterOption(locale, ContentSourceFilterTexts.Of(Language, locale)))]),
            new(Availability, ContentSourceFilterTexts.Availability, [.. new[] { "live", "gone" }.Select(value => new ContentSourcePostFilterOption(value, ContentSourceFilterTexts.Of(Availability, value)))]),
        ];
    }

    /// <summary>A post's own language, else the locale its section declares.</summary>
    internal string? LanguageOf(string? language, Guid? pipelineId)
    {
        return language
            ?? (_pipelines.TryGetValue(pipelineId ?? Guid.Empty, out var section) && !string.IsNullOrWhiteSpace(section.Locale) ? section.Locale : null);
    }

    internal string? Value(in ContentSourceQueryFacts post)
    {
        return _categories is not null ? _provider!.ReadPostFilter(PublisherCategory, post.Url)
            : _pipelines.TryGetValue(post.PipelineId ?? Guid.Empty, out var section) ? SectionValue(section) : null;
    }

    internal ContentSourcePostFilterOption? Category(ContentSourcePostModel post)
    {
        var value = _categories is null ? null : _provider?.ReadPostFilter(PublisherCategory, post.Url);
        return value is null ? null : _categories!.Options.FirstOrDefault(option => option.Value == value) ?? new(value, value);
    }

    private static string SectionValue(ContentSourceSectionDefinition section)
    {
        return section.Key ?? section.Label;
    }

    /// <summary>Whether two addresses name one section; <c>www.</c> and a trailing slash do not count.</summary>
    /// <param name="expected">The section's address.</param>
    /// <param name="actual">The address to compare, or null.</param>
    internal static bool IsSameSection(string expected, string? actual)
    {
        return Uri.TryCreate(expected, UriKind.Absolute, out var left)
            && Uri.TryCreate(actual, UriKind.Absolute, out var right)
            && Host(left) == Host(right)
            && left.PathAndQuery.TrimEnd('/') == right.PathAndQuery.TrimEnd('/');
    }

    private static string Host(Uri uri)
    {
        return uri.IdnHost.StartsWith("www.", StringComparison.Ordinal) ? uri.IdnHost[4..] : uri.IdnHost;
    }
}

/// <summary>Represents the posts of a page, each with the language its filter counted, and the counts.</summary>
internal sealed record ContentSourceQueryResult(
    IReadOnlyList<(Guid PostId, string? Language)> Shown,
    string? NextCursor,
    int Matched,
    int Total,
    IReadOnlyList<string> Ignored,
    IReadOnlyList<ContentSourcePostFacet> Facets);

/// <summary>The general filter engine both tabs share: search, filters, facet counts, orders and a cursor.</summary>
internal sealed class ContentSourceQuerySelection
{
    private readonly string _search;
    private readonly ContentSourcePostSortType _sort;
    private readonly int _limit;
    private readonly Guid? _postId;
    private readonly string _signature;
    private readonly Cursor? _after;
    private readonly Facet[] _facets;
    private readonly string[] _ignored;
    private readonly string?[] _values;
    private readonly ContentSourceQuerySections _sections;
    private readonly TimeZoneInfo? _timeZone;
    // The posts of the page so far, each with its language.
    private readonly SortedList<SortKey, string?> _page = [];
    private int _matched;
    private int _total;

    private ContentSourceQuerySelection(
        string scope,
        ContentSourceModel source,
        ContentSourcePostQuery query,
        DateTimeOffset now,
        IReadOnlyList<ContentSourcePostFilterDefinition> definitions,
        ContentSourceQuerySections sections,
        TimeZoneInfo? timeZone)
    {
        (_sections, _timeZone) = (sections, timeZone);
        _search = query.Search?.Trim() ?? "";
        _sort = query.SortType ?? ContentSourcePostSortType.Posted;
        _limit = query.Limit;
        _postId = query.PostId;
        var selected = query.Filters
            .Select(pair => (pair.Key, Values: (pair.Value ?? []).Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray()))
            .OrderBy(pair => pair.Key, StringComparer.Ordinal).ToArray();
        _ignored = [.. selected.Select(pair => pair.Key).Where(key => !ContentSourcePostFilterKeys.All.Contains(key, StringComparer.Ordinal))];
        _signature = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Scope = scope, source.Id, Search = _search, PostId = _postId, Sort = JsonNamingPolicy.CamelCase.ConvertName(_sort.ToString()),
            Filters = selected.Where(pair => pair.Values.Length > 0).Select(pair => new[] { pair.Key }.Concat(pair.Values).ToArray()),
        })));
        if (query.Cursor is { } text)
            _after = JsonSerializer.Deserialize<Cursor>(Convert.FromBase64String(text));
        AsOf = (_after?.AsOf ?? now).ToUniversalTime();
        _facets = [.. definitions.Select(definition => new Facet(definition,
            selected.FirstOrDefault(pair => pair.Key == definition.Key).Values ?? []))];
        _values = new string?[_facets.Length];
    }

    /// <summary>Gets the effective time, fixed across a cursor's pages.</summary>
    internal DateTimeOffset AsOf { get; }

    /// <inheritdoc cref="ContentSourceQuerySections.IsAddressRead" />
    internal bool IsAddressRead => _sections.IsAddressRead;

    internal static Result<ContentSourceQuerySelection> Start(
        string scope,
        ContentSourceModel source,
        ContentSourcePostQuery query,
        DateTimeOffset now,
        IEnumerable<string> types,
        IReadOnlyList<PipelineModel> pipelines,
        IContentSourceConfigurationProvider? provider)
    {
        var sections = new ContentSourceQuerySections(source, pipelines, provider);
        var definitions = sections.Definitions(types);
        var timeZone = provider?.PostTimeZone(source);
        ContentSourceQuerySelection selection;

        try
        {
            selection = new(scope, source, query, now, definitions, sections, timeZone);
        }
        catch (Exception error) when (error is JsonException or FormatException)
        {
            return Result<ContentSourceQuerySelection>.Fail(ContentSourceQueryErrorTexts.CursorInvalid.ToError(AppErrorType.Validation));
        }

        if (query.Cursor is not null && (selection._after is not { } after || after.Signature != selection._signature
                || after.PostId == Guid.Empty || after.At > after.AsOf || after.AsOf > now))
            return Result<ContentSourceQuerySelection>.Fail(ContentSourceQueryErrorTexts.CursorMismatch.ToError(AppErrorType.Validation));

        return Result<ContentSourceQuerySelection>.Ok(selection);
    }

    /// <summary>Whether the search matches a title; a store judges the text too.</summary>
    internal bool IsSearchHit(string title)
    {
        return title.Contains(_search, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Counts a post across facets and retains it when it belongs to the current page.</summary>
    internal void Add(in ContentSourceQueryFacts facts)
    {
        if ((_postId is { } id && id != facts.PostId) || facts.FirstSeenAt > AsOf)
            return;

        _total++;

        if (!facts.IsSearchHit)
            return;

        _values[0] = facts.Type;
        _values[1] = _sections.Value(facts);
        _values[2] = _sections.LanguageOf(facts.Language, facts.PipelineId);
        _values[3] = facts.IsGone ? "gone" : "live";
        var failed = -1;
        for (var index = 0; index < _facets.Length; index++)
        {
            if (_facets[index].IsPassing(_values[index])) continue;

            failed = failed == -1 ? index : -2;

            if (failed == -2) return;
        }

        for (var index = 0; index < _facets.Length; index++)
            if ((failed == -1 || failed == index) && !string.IsNullOrWhiteSpace(_values[index]))
                _facets[index].Count(_values[index]!);

        if (failed != -1) return;

        _matched++;
        var key = Key(facts);

        if (_after is not null && key.CompareTo(new SortKey(_after.Group, _after.Date, _after.At, _after.PostId)) <= 0)
            return;
        if (_page.Count > _limit && key.CompareTo(_page.Keys[^1]) >= 0) return;

        _page.Add(key, _values[2]);
        if (_page.Count > _limit + 1) _page.RemoveAt(_page.Count - 1);
    }

    /// <summary>Returns the posts of the page in the selected order, with the counts.</summary>
    internal ContentSourceQueryResult Complete()
    {
        string? next = _page.Count > _limit ? EncodeNext(_page.Keys[_limit - 1]) : null;
        return new([.. _page.Take(_limit).Select(post => (post.Key.PostId, post.Value))], next, _matched, _total, _ignored, [.. _facets.Select(facet => facet.Build())]);
    }

    /// <summary>Returns the post with its publisher category and its event timing at the effective time.</summary>
    internal ContentSourcePostModel Labelled(ContentSourcePostModel post)
    {
        var category = _sections.Category(post);

        return post with
        {
            PublisherCategoryKey = category?.Value,
            PublisherCategory = category?.Label,
            EventTimingType = ContentSourcePostDates.Timing(post, AsOf, _timeZone),
        };
    }

    private SortKey Key(in ContentSourceQueryFacts facts)
    {
        var posted = -(ContentSourcePostDates.Boundary(facts.PostedAt, _timeZone) ?? facts.FirstSeenAt).UtcTicks;
        var (group, date) = _sort switch
        {
            ContentSourcePostSortType.Collected => (0, -facts.FirstSeenAt.UtcTicks),
            ContentSourcePostSortType.Deleted when facts.IsGone && facts.GoneAt is { } gone => (0, -gone.UtcTicks),
            ContentSourcePostSortType.Deleted when facts.IsGone => (1, posted),
            ContentSourcePostSortType.Deleted => (2, posted),
            _ => (0, posted),
        };
        return new(group, date, facts.FirstSeenAt, facts.PostId);
    }

    private string EncodeNext(SortKey key)
    {
        return Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(new Cursor(_signature, AsOf, key.At, key.PostId, key.Group, key.Date)));
    }

    private sealed record Cursor(
        string Signature,
        DateTimeOffset AsOf,
        DateTimeOffset At,
        Guid PostId,
        int Group = 0,
        long Date = 0);

    private readonly record struct SortKey(
        int Group,
        long Date,
        DateTimeOffset At,
        Guid PostId) : IComparable<SortKey>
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

    private sealed class Facet(ContentSourcePostFilterDefinition definition, string[] selected)
    {
        private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);

        internal string Key => definition.Key;

        internal bool IsPassing(string? value)
        {
            return selected.Length == 0 || (value is not null && selected.Contains(value, StringComparer.Ordinal));
        }

        internal void Count(string value)
        {
            _counts[value] = _counts.GetValueOrDefault(value) + 1;
        }

        internal ContentSourcePostFacet Build()
        {
            var known = definition.Options.Select(option => option.Value).ToHashSet(StringComparer.Ordinal);
            var extra = _counts.Keys.Concat(selected).Where(value => !known.Contains(value)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
            return new(Key, definition.Label,
            [
                .. definition.Options.Select(option => new ContentSourcePostFacetOption(option.Value, option.Label, _counts.GetValueOrDefault(option.Value))),
                .. extra.Select(value => new ContentSourcePostFacetOption(value, ContentSourceFilterTexts.Of(Key, value), _counts.GetValueOrDefault(value))),
            ]);
        }
    }
}
