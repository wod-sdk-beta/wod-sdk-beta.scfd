using System.Globalization;
using System.Text;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Subjects;

/// <summary>Implements the subject reads in memory for consumer tests, by the module's rules, over the registry and post
/// fakes: <see cref="Seed"/> stands in for resolution, and <see cref="Append"/> adds a change event of a test's own.</summary>
/// <remarks>Search scores by shared words of the name and aliases, where the module uses trigram similarity; both keep a
/// hit at 0.35 or more.</remarks>
public sealed class FakeSubjectsBroker(IRegistrationBroker registry, IPostBroker posts) : ISubjectsBroker
{
    private const decimal MinScore = 0.35m;
    private readonly object gate = new();
    private readonly Dictionary<Guid, SubjectSeed> subjects = [];
    private readonly List<(long Sequence, SubjectEvent Event)> log = [];
    private long sequence;

    /// <summary>Stores a subject as resolution would have left it and appends its creation events.</summary>
    /// <param name="seed">The subject, its occurrences and its bound posts.</param>
    public void Seed(SubjectSeed seed)
    {
        ArgumentNullException.ThrowIfNull(seed);

        lock (gate)
        {
            subjects[seed.Id] = seed;
            Append(Event(seed, SubjectEventTypes.SubjectCreated, null));
            foreach (var occurrence in seed.Occurrences.OrderBy(occurrence => occurrence.Starts).ThenBy(occurrence => occurrence.Id))
                Append(Event(seed, occurrence.Predicted ? SubjectEventTypes.OccurrencePredicted : SubjectEventTypes.OccurrenceAdded, occurrence));
        }
    }

    /// <summary>Appends a change event to its container's feed.</summary>
    /// <param name="change">The event.</param>
    public void Append(SubjectEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);

        lock (gate)
            log.Add((++sequence, change));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SubjectSummaryModel>>> SearchAsync(Guid containerId, string? query, string? subjectType = null, string? domain = null,
        int limit = SubjectRouteConstants.DefaultSearchLimit, CancellationToken cancellationToken = default)
    {
        string? text = SubjectQueryRules.Text(query), type = SubjectQueryRules.Normalize(subjectType), key = SubjectQueryRules.Normalize(domain);

        if (SubjectQueryRules.Search(text, type, key, limit) is { } invalid)
            return Result<IReadOnlyList<SubjectSummaryModel>>.Fail(invalid);
        if (!await ContainerExistsAsync(containerId, cancellationToken))
            return Result<IReadOnlyList<SubjectSummaryModel>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        var hits = Snapshot(containerId)
            .Where(subject => (type is null || subject.SubjectType == type) && SubjectQueryRules.AtOrUnder(subject.PrimaryDomain, key))
            .Select(subject => (Subject: subject, Score: Score(text, subject)))
            .Where(hit => hit.Score is null or >= MinScore)
            .OrderByDescending(hit => hit.Score ?? -1).ThenByDescending(hit => hit.Subject.SeenAtUtc).ThenBy(hit => hit.Subject.Id.ToString("N"), StringComparer.Ordinal)
            .Take(limit).ToList();
        var summaries = new List<SubjectSummaryModel>();
        foreach (var (subject, score) in hits)
        {
            var bound = await PostsAsync(subject, cancellationToken);
            summaries.Add(new SubjectSummaryModel
            {
                Id = subject.Id, ContainerId = containerId, SubjectType = subject.SubjectType, Name = subject.Name, Aliases = subject.Aliases,
                PrimaryDomain = subject.PrimaryDomain, Status = subject.Status, Cadence = subject.Cadence, Score = score, Years = Years(subject, bound),
                Predicted = subject.Occurrences.Where(occurrence => occurrence.Predicted).Select(occurrence => (DateOnly?)occurrence.Starts).Min(),
                Occurrences = subject.Occurrences.Count(occurrence => !occurrence.Predicted), Posts = bound.Count,
                Sources = bound.SelectMany(post => post.Sources).Distinct().Count(), LastSeenAtUtc = subject.SeenAtUtc,
            });
        }

        return Result<IReadOnlyList<SubjectSummaryModel>>.Ok(summaries);
    }

    /// <inheritdoc />
    public async Task<Result<SubjectTimelineModel>> GetAsync(Guid containerId, Guid subjectId, CancellationToken cancellationToken = default)
    {
        var found = await FindAsync(containerId, subjectId, cancellationToken);

        if (found is not Result<SubjectSeed>.Success { Value: var subject })
            return Result<SubjectTimelineModel>.Fail(((Result<SubjectSeed>.Failure)found).Error);

        var bound = await PostsAsync(subject, cancellationToken);

        return Result<SubjectTimelineModel>.Ok(new SubjectTimelineModel
        {
            Id = subject.Id, ContainerId = containerId, SubjectType = subject.SubjectType, Name = subject.Name, Aliases = subject.Aliases,
            PrimaryDomain = subject.PrimaryDomain, Status = subject.Status, Cadence = subject.Cadence, FirstSeenAtUtc = subject.SeenAtUtc,
            LastSeenAtUtc = subject.SeenAtUtc, Posts = bound.Count, Sources = bound.SelectMany(post => post.Sources).Distinct().Count(),
            Years = [.. Years(subject, bound).Select(year => new SubjectTimelineYearModel
            {
                Year = year.Year, Posts = year.Posts,
                Occurrences = [.. subject.Occurrences.Where(occurrence => occurrence.Starts.Year == year.Year).OrderBy(occurrence => occurrence.Starts)
                    .ThenBy(occurrence => occurrence.Id)],
            })],
        });
    }

    /// <inheritdoc />
    public async Task<Result<CursorPage<SubjectPostModel>>> ListPostsAsync(Guid containerId, Guid subjectId, int? year = null, string? role = null,
        int limit = SubjectRouteConstants.DefaultPostsLimit, string? cursor = null, CancellationToken cancellationToken = default)
    {
        string? kept = SubjectQueryRules.Normalize(role);

        if (SubjectQueryRules.Posts(year, kept, limit) is { } invalid)
            return Result<CursorPage<SubjectPostModel>>.Fail(invalid);

        var found = await FindAsync(containerId, subjectId, cancellationToken);

        if (found is not Result<SubjectSeed>.Success { Value: var subject })
            return Result<CursorPage<SubjectPostModel>>.Fail(((Result<SubjectSeed>.Failure)found).Error);
        if (!TryPostsCursor(subject.Id, cursor, out var afterKey, out var afterPost))
            return Result<CursorPage<SubjectPostModel>>.Fail(SubjectErrors.InvalidCursor());

        var ordered = (await PostsAsync(subject, cancellationToken))
            .Where(post => (year is null || post.Model.Year == year) && (kept is null || post.Model.Role == kept))
            .OrderByDescending(post => post.SortKey, StringComparer.Ordinal).ThenByDescending(post => post.Model.PostId.ToString("N"), StringComparer.Ordinal)
            .Where(post => afterKey is null || Before(post, afterKey, afterPost))
            .ToList();
        var page = ordered.Take(limit).ToList();
        string next = page.Count == 0 ? cursor ?? "" : PostsCursor(subject.Id, page[^1].Model.PostId, page[^1].SortKey);
        return Result<CursorPage<SubjectPostModel>>.Ok(new CursorPage<SubjectPostModel>
        {
            Data = [.. page.Select(post => post.Model)], Next = next, HasMore = ordered.Count > limit,
        });
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SubjectCalendarEntryModel>>> CalendarAsync(Guid containerId, DateOnly from, DateOnly to, string? domain = null,
        string? subjectType = null, CancellationToken cancellationToken = default)
    {
        string? type = SubjectQueryRules.Normalize(subjectType), key = SubjectQueryRules.Normalize(domain);

        if (SubjectQueryRules.Calendar(from, to, type, key) is { } invalid)
            return Result<IReadOnlyList<SubjectCalendarEntryModel>>.Fail(invalid);
        if (!await ContainerExistsAsync(containerId, cancellationToken))
            return Result<IReadOnlyList<SubjectCalendarEntryModel>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        var entries = new List<SubjectCalendarEntryModel>();
        foreach (var subject in Snapshot(containerId).Where(subject => (type is null || subject.SubjectType == type) && SubjectQueryRules.AtOrUnder(subject.PrimaryDomain, key)))
        {
            var bound = await PostsAsync(subject, cancellationToken);
            foreach (var occurrence in subject.Occurrences.Where(occurrence => occurrence.Starts <= to && Last(occurrence) >= from))
                entries.Add(new SubjectCalendarEntryModel
                {
                    SubjectId = subject.Id, SubjectType = subject.SubjectType, Name = subject.Name, PrimaryDomain = subject.PrimaryDomain, Cadence = subject.Cadence,
                    Occurrence = occurrence, Posts = bound.Count(post => post.Model.OccurrenceId == occurrence.Id),
                });
        }

        return Result<IReadOnlyList<SubjectCalendarEntryModel>>.Ok([.. entries.OrderBy(entry => entry.Occurrence.Starts)
            .ThenBy(entry => entry.Name, StringComparer.Ordinal).ThenBy(entry => entry.Occurrence.Id.ToString("N"), StringComparer.Ordinal)]);
    }

    /// <inheritdoc />
    public async Task<Result<CursorPage<SubjectEvent>>> PullEventsAsync(Guid containerId, string? cursor = null, int limit = SubjectRouteConstants.DefaultEventsLimit,
        string? subjectType = null, string? domain = null, CancellationToken cancellationToken = default)
    {
        string? type = SubjectQueryRules.Normalize(subjectType), key = SubjectQueryRules.Normalize(domain);

        if (SubjectQueryRules.Events(limit, type, key) is { } invalid)
            return Result<CursorPage<SubjectEvent>>.Fail(invalid);
        if (!TryFeedCursor(containerId, cursor, out var after))
            return Result<CursorPage<SubjectEvent>>.Fail(SubjectErrors.InvalidCursor());
        if (!await ContainerExistsAsync(containerId, cancellationToken))
            return Result<CursorPage<SubjectEvent>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        List<(long Sequence, SubjectEvent Event)> rows;

        lock (gate)
            rows = [.. log.Where(row => row.Sequence > after && row.Event.ContainerId == containerId && (type is null || row.Event.SubjectType == type)
                && SubjectQueryRules.AtOrUnder(row.Event.PrimaryDomain, key))];

        var page = rows.Take(limit).ToList();
        string next = page.Count == 0 ? cursor ?? FeedCursor(containerId, after) : FeedCursor(containerId, page[^1].Sequence);
        return Result<CursorPage<SubjectEvent>>.Ok(new CursorPage<SubjectEvent> { Data = [.. page.Select(row => row.Event)], Next = next, HasMore = rows.Count > limit });
    }

    private async Task<bool> ContainerExistsAsync(Guid containerId, CancellationToken ct) =>
        await registry.GetContainerAsync(containerId, ct) is Result<ContainerModel>.Success;

    private async Task<Result<SubjectSeed>> FindAsync(Guid containerId, Guid subjectId, CancellationToken ct)
    {
        if (!await ContainerExistsAsync(containerId, ct))
            return Result<SubjectSeed>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        lock (gate)
            return subjects.TryGetValue(subjectId, out var subject) && subject.ContainerId == containerId
                ? Result<SubjectSeed>.Ok(subject) : Result<SubjectSeed>.Fail(SubjectErrors.SubjectNotFound(subjectId));
    }

    private List<SubjectSeed> Snapshot(Guid containerId)
    {
        lock (gate)
            return [.. subjects.Values.Where(subject => subject.ContainerId == containerId)];
    }

    /// <summary>Reads the subject's surviving bound posts as the module shows them, with each one's sort key and sources.</summary>
    private async Task<List<BoundPost>> PostsAsync(SubjectSeed subject, CancellationToken ct)
    {
        var bound = new List<BoundPost>();
        foreach (var relation in subject.Relations)
        {
            if (await posts.GetPostAsync(subject.ContainerId, relation.PostId, ct) is not Result<PostModel>.Success { Value: var post } || post.MergedInto is not null)
                continue;

            var link = post.FieldSources.TryGetValue("title", out var titleLink) ? post.Links.FirstOrDefault(candidate => candidate.Id == titleLink) : null;
            link ??= post.Links.FirstOrDefault();
            string? source = link is not null && await registry.GetSourceAsync(link.SourceId, ct) is Result<SourceModel>.Success { Value: var found }
                ? found.Name ?? found.Handle : null;
            string? posted = post.Base.PostedAt?.Value is { Length: > 0 } stated ? stated : null;
            var occurrence = subject.Occurrences.FirstOrDefault(candidate => candidate.Id == relation.OccurrenceId);
            int year = occurrence?.Starts.Year
                ?? (posted is { Length: >= 4 } && posted[..4].All(char.IsAsciiDigit) ? int.Parse(posted[..4], CultureInfo.InvariantCulture)
                    : post.FirstSeenAtUtc.UtcDateTime.Year);
            bound.Add(new BoundPost(new SubjectPostModel
            {
                PostId = post.Id, Role = relation.Role, Changes = relation.Changes, OccurrenceId = relation.OccurrenceId, Year = year, Title = post.Base.Title,
                Link = link?.Url, SourceId = link?.SourceId, Source = source, PostedAt = posted, FirstSeenAtUtc = post.FirstSeenAtUtc,
                BoundAtUtc = relation.BoundAtUtc,
            }, posted ?? post.FirstSeenAtUtc.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
                [.. post.Links.Select(candidate => candidate.SourceId).Distinct()]));
        }

        return bound;
    }

    private static List<SubjectYearSummaryModel> Years(SubjectSeed subject, List<BoundPost> bound) =>
    [
        .. subject.Occurrences.Select(occurrence => occurrence.Starts.Year).Concat(bound.Select(post => post.Model.Year)).Distinct().Order()
            .Select(year => new SubjectYearSummaryModel
            {
                Year = year, Occurrences = subject.Occurrences.Count(occurrence => occurrence.Starts.Year == year && !occurrence.Predicted),
                Predicted = subject.Occurrences.Any(occurrence => occurrence.Starts.Year == year && occurrence.Predicted),
                Posts = bound.Count(post => post.Model.Year == year),
            }),
    ];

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

    private static DateOnly Last(OccurrenceModel occurrence) => occurrence.Ends ?? occurrence.Precision switch
    {
        "year" => new DateOnly(occurrence.Starts.Year, 12, 31),
        "month" => new DateOnly(occurrence.Starts.Year, occurrence.Starts.Month, DateTime.DaysInMonth(occurrence.Starts.Year, occurrence.Starts.Month)),
        _ => occurrence.Starts,
    };

    private static bool Before(BoundPost post, string key, Guid postId)
    {
        int order = string.CompareOrdinal(post.SortKey, key);
        return order < 0 || order == 0 && string.CompareOrdinal(post.Model.PostId.ToString("N"), postId.ToString("N")) < 0;
    }

    private static SubjectEvent Event(SubjectSeed subject, string type, OccurrenceModel? occurrence) => new()
    {
        EventId = Guid.CreateVersion7(subject.SeenAtUtc), Type = type, OccurredAtUtc = subject.SeenAtUtc, ContainerId = subject.ContainerId,
        SubjectId = subject.Id, SubjectType = subject.SubjectType, Name = subject.Name, PrimaryDomain = subject.PrimaryDomain, Status = subject.Status,
        Cadence = subject.Cadence, OccurrenceId = occurrence?.Id, Occurrence = occurrence,
    };

    private static string FeedCursor(Guid containerId, long after) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes($"{containerId:N}:{after.ToString(CultureInfo.InvariantCulture)}"));

    private static bool TryFeedCursor(Guid containerId, string? cursor, out long after)
    {
        after = 0;

        if (string.IsNullOrEmpty(cursor))
            return true;

        var parts = Decode(cursor)?.Split(':');
        return parts is { Length: 2 } && Guid.TryParseExact(parts[0], "N", out var owner) && owner == containerId
            && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out after);
    }

    private static string PostsCursor(Guid subjectId, Guid postId, string key) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes($"{subjectId:N}:{postId:N}:{key}"));

    private static bool TryPostsCursor(Guid subjectId, string? cursor, out string? key, out Guid postId)
    {
        key = null;
        postId = Guid.Empty;

        if (string.IsNullOrEmpty(cursor))
            return true;

        var parts = Decode(cursor)?.Split(':', 3);

        if (parts is not { Length: 3 } || !Guid.TryParseExact(parts[0], "N", out var owner) || owner != subjectId
            || !Guid.TryParseExact(parts[1], "N", out postId) || parts[2].Length == 0)
            return false;

        key = parts[2];
        return true;
    }

    private static string? Decode(string cursor)
    {
        if (cursor.Length > 512)
            return null;

        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(cursor));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private sealed record BoundPost(SubjectPostModel Model, string SortKey, IReadOnlyList<Guid> Sources);
}
