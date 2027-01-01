using System.Globalization;
using System.Text;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Validators;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Subjects;

/// <summary>Implements the subject reads in memory, over the registry and post fakes, by the module's rules.</summary>
/// <remarks>Search scores by shared words, not by the module's trigram similarity; both cut at 0.35.</remarks>
public sealed class FakeSubjectsBroker(IRegistrationBroker registry, FakePostBroker posts) : ISubjectsBroker
{
    private const decimal MinScore = 0.35m;
    private static readonly IValidator<SubjectSearchPage> SearchRules = Adapt(new SubjectSearchPageValidator());
    private static readonly IValidator<SubjectPostsPage> PostsRules = Adapt(new SubjectPostsPageValidator());
    private static readonly IValidator<SubjectCalendarWindow> CalendarRules = Adapt(new SubjectCalendarWindowValidator());
    private static readonly IValidator<SubjectFeedPage> FeedRules = Adapt(new SubjectFeedPageValidator());
    private readonly object _gate = new();
    private readonly Dictionary<Guid, SubjectSeed> _subjects = [];
    private readonly List<(long Sequence, SubjectEvent Event)> _log = [];
    private long _sequence;

    /// <summary>Stores a subject as resolution would have left it and appends its creation events.</summary>
    /// <param name="seed">The subject, its occurrences and its bound posts.</param>
    public void Seed(SubjectSeed seed)
    {
        ArgumentNullException.ThrowIfNull(seed);

        lock (_gate)
        {
            _subjects[seed.Id] = seed;
            Append(Event(seed, SubjectEventType.SubjectCreated, null));
            foreach (var occurrence in seed.Occurrences.OrderBy(occurrence => occurrence.Starts).ThenBy(occurrence => occurrence.Id))
                Append(Event(seed, occurrence.IsPredicted ? SubjectEventType.OccurrencePredicted : SubjectEventType.OccurrenceAdded, occurrence));
        }
    }

    /// <summary>Appends a change event to the feed.</summary>
    /// <param name="change">The event.</param>
    public void Append(SubjectEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);

        lock (_gate)
            _log.Add((++_sequence, change));
    }

    /// <inheritdoc />
    public async Task<Result<CursorPage<SubjectSummaryModel>>> SearchAsync(
        string? query,
        int? year,
        SubjectType? subjectType = null,
        string? domain = null,
        int limit = SubjectRouteConstants.DefaultSearchLimit,
        string? cursor = null,
        CancellationToken cancellationToken = default)
    {
        string? text = SubjectQueryRules.Text(query), type = subjectType?.ToString().ToLowerInvariant(), key = SubjectQueryRules.Normalize(domain);

        if (SearchRules.Check(new(query, year, subjectType?.ToString(), domain, limit, cursor)) is { } invalid)
            return Result<CursorPage<SubjectSummaryModel>>.Fail(invalid);

        // The validator has read the cursor, so it names a position or the start.
        SubjectListCursor.TryDecode(cursor, out var afterSeen, out var afterSubject);
        var hits = Snapshot()
            .Where(subject => IsMatch(type, subject.SubjectType) && SubjectQueryRules.IsAtOrUnder(subject.PrimaryDomain, key))
            .Where(subject => afterSeen is not { } seen || IsAfter(subject, seen, afterSubject))
            .Select(subject => (Subject: subject, Score: Score(text, subject)))
            .Where(hit => hit.Score is null or >= MinScore)
            .OrderByDescending(hit => hit.Score ?? -1).ThenByDescending(hit => hit.Subject.SeenAtUtc).ThenBy(hit => hit.Subject.Id.ToString("N"), StringComparer.Ordinal)
            .ToList();
        var summaries = new List<SubjectSummaryModel>();
        bool hasMore = false;
        foreach (var (subject, score) in hits)
        {
            // A search by name is one page of the best matches.
            if (summaries.Count == limit && text is not null)
                break;

            var bound = await PostsAsync(subject, cancellationToken);
            var years = Years(subject, bound);

            if (year is { } wanted && years.All(summary => summary.Year != wanted))
                continue;

            hasMore = summaries.Count == limit;
            if (hasMore)
                break;

            summaries.Add(new SubjectSummaryModel
            {
                Id = subject.Id, SubjectType = subject.SubjectType, Name = subject.Name, Aliases = subject.Aliases,
                PrimaryDomain = subject.PrimaryDomain, PrimaryDomainLabel = subject.PrimaryDomain, Status = subject.Status, CadenceType = subject.CadenceType, Score = score, Years = years,
                Predicted = subject.Occurrences.Where(occurrence => occurrence.IsPredicted).Select(occurrence => (DateOnly?)occurrence.Starts).Min(),
                Occurrences = subject.Occurrences.Count(occurrence => !occurrence.IsPredicted), Posts = bound.Count,
                ContentSources = bound.SelectMany(post => post.ContentSources).Distinct().Count(), LastSeenAtUtc = subject.SeenAtUtc,
                GoneAtUtc = GoneAt(bound),
            });
        }

        string next = text is not null ? "" : summaries.Count == 0 ? cursor ?? "" : SubjectListCursor.Encode(summaries[^1].LastSeenAtUtc, summaries[^1].Id);
        return Result<CursorPage<SubjectSummaryModel>>.Ok(new CursorPage<SubjectSummaryModel> { Data = summaries, Next = next, HasMore = hasMore });
    }

    /// <inheritdoc />
    public async Task<Result<SubjectTimelineModel>> GetAsync(Guid subjectId, CancellationToken cancellationToken = default)
    {
        var found = await FindAsync(subjectId, cancellationToken);

        if (found is not Result<SubjectSeed>.Success { Value: var subject })
            return Result<SubjectTimelineModel>.Fail(((Result<SubjectSeed>.Failure)found).Error);

        var bound = await PostsAsync(subject, cancellationToken);

        return Result<SubjectTimelineModel>.Ok(new SubjectTimelineModel
        {
            Id = subject.Id, SubjectType = subject.SubjectType, Name = subject.Name, Aliases = subject.Aliases,
            PrimaryDomain = subject.PrimaryDomain, PrimaryDomainLabel = subject.PrimaryDomain, Status = subject.Status, CadenceType = subject.CadenceType,
            FirstSeenAtUtc = subject.SeenAtUtc,
            LastSeenAtUtc = subject.SeenAtUtc, Posts = bound.Count, ContentSources = bound.SelectMany(post => post.ContentSources).Distinct().Count(),
            GoneAtUtc = GoneAt(bound),
            Years = [.. Years(subject, bound).Select(year => new SubjectTimelineYearModel
            {
                Year = year.Year, Posts = year.Posts,
                Occurrences = [.. subject.Occurrences.Where(occurrence => SubjectQueryRules.IsInYear(occurrence, year.Year)).OrderBy(occurrence => occurrence.Starts)
                    .ThenBy(occurrence => occurrence.Id)],
            })],
        });
    }

    /// <inheritdoc />
    public async Task<Result<CursorPage<SubjectPostModel>>> GetAllPostsAsync(
        Guid subjectId,
        int? year = null,
        SubjectRoleType? role = null,
        int limit = SubjectRouteConstants.DefaultPostsLimit,
        string? cursor = null,
        CancellationToken cancellationToken = default)
    {
        string? kept = role?.ToString().ToLowerInvariant();

        if (PostsRules.Check(new(year, role?.ToString(), limit)) is { } invalid)
            return Result<CursorPage<SubjectPostModel>>.Fail(invalid);

        var found = await FindAsync(subjectId, cancellationToken);

        if (found is not Result<SubjectSeed>.Success { Value: var subject })
            return Result<CursorPage<SubjectPostModel>>.Fail(((Result<SubjectSeed>.Failure)found).Error);
        if (!TryPostsCursor(subject.Id, cursor, out var afterKey, out var afterPost))
            return Result<CursorPage<SubjectPostModel>>.Fail(SubjectErrors.InvalidCursor().AtField(SubjectRouteConstants.CursorParameter));

        var ordered = (await PostsAsync(subject, cancellationToken))
            .Where(post => (year is not { } wanted || post.Years.Contains(wanted)) && IsMatch(kept, post.Model.RoleType))
            .OrderByDescending(post => post.SortKey, StringComparer.Ordinal).ThenByDescending(post => post.Model.PostId.ToString("N"), StringComparer.Ordinal)
            .Where(post => afterKey is null || IsBefore(post, afterKey, afterPost))
            .ToList();
        var page = ordered.Take(limit).ToList();
        string next = page.Count == 0 ? cursor ?? "" : PostsCursor(subject.Id, page[^1].Model.PostId, page[^1].SortKey);
        return Result<CursorPage<SubjectPostModel>>.Ok(new CursorPage<SubjectPostModel>
        {
            Data = [.. page.Select(post => post.Model)], Next = next, HasMore = ordered.Count > limit,
        });
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SubjectCalendarEntryModel>>> CalendarAsync(
        DateOnly from,
        DateOnly to,
        string? domain = null,
        SubjectType? subjectType = null,
        CancellationToken cancellationToken = default)
    {
        string? type = subjectType?.ToString().ToLowerInvariant(), key = SubjectQueryRules.Normalize(domain);

        if (CalendarRules.Check(new(from, to, subjectType?.ToString(), domain)) is { } invalid)
            return Result<IReadOnlyList<SubjectCalendarEntryModel>>.Fail(invalid);

        var entries = new List<SubjectCalendarEntryModel>();
        foreach (var subject in Snapshot().Where(subject => IsMatch(type, subject.SubjectType) && SubjectQueryRules.IsAtOrUnder(subject.PrimaryDomain, key)))
        {
            var bound = await PostsAsync(subject, cancellationToken);
            foreach (var occurrence in subject.Occurrences.Where(occurrence => occurrence.Starts <= to && Last(occurrence) >= from))
                entries.Add(new SubjectCalendarEntryModel
                {
                    SubjectId = subject.Id, SubjectType = subject.SubjectType, Name = subject.Name, PrimaryDomain = subject.PrimaryDomain, CadenceType = subject.CadenceType,
                    Occurrence = occurrence, Posts = bound.Count(post => post.Model.OccurrenceId == occurrence.Id),
                });
        }

        return Result<IReadOnlyList<SubjectCalendarEntryModel>>.Ok([.. entries.OrderBy(entry => entry.Occurrence.Starts)
            .ThenBy(entry => entry.Name, StringComparer.Ordinal).ThenBy(entry => entry.Occurrence.Id.ToString("N"), StringComparer.Ordinal)]);
    }

    /// <inheritdoc />
    public async Task<Result<CursorPage<SubjectEvent>>> PullEventsAsync(
        string? cursor = null,
        int limit = SubjectRouteConstants.DefaultEventsLimit,
        SubjectType? subjectType = null,
        string? domain = null,
        CancellationToken cancellationToken = default)
    {
        string? type = subjectType?.ToString().ToLowerInvariant(), key = SubjectQueryRules.Normalize(domain);

        if (FeedRules.Check(new(subjectType?.ToString(), domain, limit)) is { } invalid)
            return Result<CursorPage<SubjectEvent>>.Fail(invalid);
        if (!TryFeedCursor(cursor, out var after))
            return Result<CursorPage<SubjectEvent>>.Fail(SubjectErrors.InvalidCursor().AtField(SubjectRouteConstants.CursorParameter));

        List<(long Sequence, SubjectEvent Event)> rows;

        lock (_gate)
            rows = [.. _log.Where(row => row.Sequence > after && IsMatch(type, row.Event.SubjectType)
                && SubjectQueryRules.IsAtOrUnder(row.Event.PrimaryDomain, key))];

        var page = rows.Take(limit).ToList();
        string next = page.Count == 0 ? cursor ?? FeedCursor(after) : FeedCursor(page[^1].Sequence);
        return Result<CursorPage<SubjectEvent>>.Ok(new CursorPage<SubjectEvent> { Data = [.. page.Select(row => row.Event)], Next = next, HasMore = rows.Count > limit });
    }

    private static IValidator<T> Adapt<T>(FluentValidation.IValidator<T> validator)
    {
        return new FluentValidationAdapter<T>([validator]);
    }

    private async Task<Result<SubjectSeed>> FindAsync(Guid subjectId, CancellationToken ct)
    {
        lock (_gate)
            return _subjects.TryGetValue(subjectId, out var subject)
                ? Result<SubjectSeed>.Ok(subject) : Result<SubjectSeed>.Fail(SubjectErrors.SubjectNotFound(subjectId));
    }

    private List<SubjectSeed> Snapshot()
    {
        lock (_gate)
            return [.. _subjects.Values];
    }

    /// <summary>Reads the subject's surviving posts as the module shows them, with sort keys and sources.</summary>
    private async Task<List<BoundPost>> PostsAsync(SubjectSeed subject, CancellationToken ct)
    {
        var bound = new List<BoundPost>();
        foreach (var relation in subject.Relations)
        {
            if (await posts.GetPostAsync(relation.PostId, ct) is not Result<PostModel>.Success { Value: var post } || post.MergedInto is not null)
                continue;

            var link = post.FieldSources.TryGetValue("title", out var titleLink) ? post.Links.FirstOrDefault(candidate => candidate.Id == titleLink) : null;
            link ??= post.Links.FirstOrDefault();
            string? source = link is not null && await registry.GetContentSourceAsync(link.ContentSourceId, ct) is Result<ContentSourceModel>.Success { Value: var found }
                ? found.Name ?? found.Url.IdnHost : null;
            string? posted = post.Base.PostedAt?.Value is { Length: > 0 } stated ? stated : null;
            var occurrence = subject.Occurrences.FirstOrDefault(candidate => candidate.Id == relation.OccurrenceId);
            int year = occurrence?.Starts.Year
                ?? (posted is { Length: >= 4 } && posted[..4].All(char.IsAsciiDigit) ? int.Parse(posted[..4], CultureInfo.InvariantCulture)
                    : post.FirstSeenAtUtc.UtcDateTime.Year);
            bound.Add(new BoundPost(new SubjectPostModel
            {
                PostId = post.Id, RoleType = relation.RoleType, Updates = relation.Updates, OccurrenceId = relation.OccurrenceId, Year = year, Title = post.Base.Title,
                Link = link?.Url, ContentSourceId = link?.ContentSourceId, ContentSource = source, PostedAt = posted, FirstSeenAtUtc = post.FirstSeenAtUtc,
                BoundAtUtc = relation.BoundAtUtc,
            }, posted ?? post.FirstSeenAtUtc.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
                [.. post.Links.Select(candidate => candidate.ContentSourceId).Distinct()], occurrence is null ? [year] : YearsOf(occurrence),
                posts.GoneSince(post.Id)));
        }

        return bound;
    }

    /// <summary>The time the last of the posts was found gone; null while one is not gone, or with none.</summary>
    private static DateTimeOffset? GoneAt(List<BoundPost> bound)
    {
        return bound.All(post => post.GoneAt is not null) ? bound.Max(post => post.GoneAt) : null;
    }

    private static List<SubjectYearSummaryModel> Years(SubjectSeed subject, List<BoundPost> bound)
    {
        return
        [
            .. subject.Occurrences.SelectMany(YearsOf).Concat(bound.SelectMany(post => post.Years)).Distinct().Order()
                .Select(year => new SubjectYearSummaryModel
                {
                    Year = year, Occurrences = subject.Occurrences.Count(occurrence => SubjectQueryRules.IsInYear(occurrence, year) && !occurrence.IsPredicted),
                    IsPredicted = subject.Occurrences.Any(occurrence => SubjectQueryRules.IsInYear(occurrence, year) && occurrence.IsPredicted),
                    Posts = bound.Count(post => post.Years.Contains(year)),
                }),
        ];
    }

    private static int[] YearsOf(OccurrenceModel occurrence)
    {
        return [.. Enumerable.Range(occurrence.Starts.Year, (occurrence.Ends ?? occurrence.Starts).Year - occurrence.Starts.Year + 1)];
    }

    private static decimal? Score(string? text, SubjectSeed subject)
    {
        if (text is null)
            return null;

        var wanted = Words(text);

        if (wanted.Count == 0)
            return 0;

        decimal best = 0;
        foreach (var name in subject.Aliases.Prepend(subject.Name))
        {
            var have = Words(name);
            best = Math.Max(best, wanted.Count(have.Contains) / (decimal)wanted.Count);
        }

        return Math.Round(best, 3);
    }

    private static HashSet<string> Words(string text)
    {
        var words = new HashSet<string>(StringComparer.Ordinal);
        var word = new StringBuilder();
        foreach (char character in text.ToLowerInvariant().Append(' '))
        {
            if (char.IsLetterOrDigit(character))
            {
                word.Append(character);
                continue;
            }

            if (word.Length > 0)
                words.Add(word.ToString());
            word.Clear();
        }

        return words;
    }

    private static DateOnly Last(OccurrenceModel occurrence)
    {
        return occurrence.Ends ?? occurrence.PrecisionLevel switch
        {
            DatePrecisionLevel.Year => new DateOnly(occurrence.Starts.Year, 12, 31),
            DatePrecisionLevel.Month => new DateOnly(occurrence.Starts.Year, occurrence.Starts.Month, DateTime.DaysInMonth(occurrence.Starts.Year, occurrence.Starts.Month)),
            _ => occurrence.Starts,
        };
    }

    private static bool IsMatch<TEnum>(string? wanted, TEnum value) where TEnum : struct, Enum
    {
        return wanted is null || string.Equals(wanted, value.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAfter(
        SubjectSeed subject,
        DateTimeOffset seen,
        Guid subjectId)
    {
        return subject.SeenAtUtc < seen || subject.SeenAtUtc == seen && string.CompareOrdinal(subject.Id.ToString("N"), subjectId.ToString("N")) > 0;
    }

    private static bool IsBefore(
        BoundPost post,
        string key,
        Guid postId)
    {
        int order = string.CompareOrdinal(post.SortKey, key);
        return order < 0 || order == 0 && string.CompareOrdinal(post.Model.PostId.ToString("N"), postId.ToString("N")) < 0;
    }

    private static SubjectEvent Event(
        SubjectSeed subject,
        SubjectEventType type,
        OccurrenceModel? occurrence)
    {
        return new()
        {
            EventId = Guid.CreateVersion7(subject.SeenAtUtc), Type = type, OccurredAtUtc = subject.SeenAtUtc, 
            SubjectId = subject.Id, SubjectType = subject.SubjectType, Name = subject.Name, PrimaryDomain = subject.PrimaryDomain, Status = subject.Status,
            CadenceType = subject.CadenceType, OccurrenceId = occurrence?.Id, Occurrence = occurrence,
        };
    }

    private static string FeedCursor(long after)
    {
        return PageTokenMapper.Encode([after]);
    }

    private static bool TryFeedCursor(string? cursor, out long after)
    {
        after = 0;

        if (string.IsNullOrEmpty(cursor))
            return true;
        if (!PageTokenMapper.TryDecode(cursor, [typeof(long)], out var keys) || keys[0] is not long position || position < 0)
            return false;

        after = position;
        return true;
    }

    private static string PostsCursor(
        Guid subjectId,
        Guid postId,
        string key)
    {
        return PageTokenMapper.Encode([subjectId, postId, key]);
    }

    private static bool TryPostsCursor(
        Guid subjectId,
        string? cursor,
        out string? key,
        out Guid postId)
    {
        key = null;
        postId = Guid.Empty;

        if (string.IsNullOrEmpty(cursor))
            return true;
        if (!PageTokenMapper.TryDecode(cursor, [typeof(Guid), typeof(Guid), typeof(string)], out var keys)
            || keys[0] is not Guid owner || owner != subjectId || keys[1] is not Guid post || keys[2] is not string { Length: > 0 } sortKey)
            return false;

        (key, postId) = (sortKey, post);
        return true;
    }

    private sealed record BoundPost(
        SubjectPostModel Model,
        string SortKey,
        IReadOnlyList<Guid> ContentSources,
        int[] Years,
        DateTimeOffset? GoneAt);
}
