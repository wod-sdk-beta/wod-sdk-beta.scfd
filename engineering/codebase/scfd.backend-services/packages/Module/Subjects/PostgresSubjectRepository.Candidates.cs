using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Accesses the stored subjects a post may be about.</summary>
internal static partial class PostgresSubjectRepository
{
    /// <summary>Reads open event subjects similar to a key by <paramref name="floor"/> or more, best first.</summary>
    internal static async Task<List<(SubjectEntity Subject, double Score)>> ReadEventCandidatesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        IReadOnlyList<string> keys,
        double floor,
        CancellationToken ct)
    {
        var candidates = new List<(SubjectEntity, double)>();
        float least = (float)Math.Max(0, floor - 0.2);
        await PostgresSubjectNameRepository.SetFloorAsync(connection, transaction, least, ct);
        // At a floor of zero every open event is a candidate, one that shares no letters included.
        await using var command = connection.Command(transaction, $"""
            SELECT {SubjectColumns},c.score FROM (
                SELECT subject_id,max(score) AS score FROM (
                    {PostgresSubjectNameRepository.KeyMatchesSql}
                    UNION ALL SELECT id,0 FROM scfd.subjects WHERE @floor<=0) found
                GROUP BY subject_id) c
            JOIN scfd.subjects e ON e.id=c.subject_id
            WHERE e.subject_type='event' AND e.merged_into IS NULL
            ORDER BY c.score DESC,e.last_seen_at DESC,e.id LIMIT 20
            """, ("keys", keys.ToArray()), ("floor", least));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            candidates.Add((ReadSubject(reader), reader.GetFloat(16)));

        return candidates;
    }

    /// <summary>Whether an event is still open and as it was when a match was advised.</summary>
    internal static async Task<bool> IsEventUnchangedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid subjectId,
        DateTimeOffset version,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction, """
            SELECT 1 FROM scfd.subjects WHERE id=@id AND subject_type='event'
                AND merged_into IS NULL AND updated_at=@version
            """, ct, ("id", subjectId), ("version", version)) is not null;
    }

    /// <summary>Reads open listings an ad's offer type, city and item numbers do not rule out, latest seen first.</summary>
    internal static async Task<List<SubjectEntity>> ReadListingCandidatesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        ListingFacts ad,
        SubjectOptions options,
        CancellationToken ct)
    {
        var candidates = new List<SubjectEntity>();
        await using var command = connection.Command(transaction, $"""
            SELECT {SubjectColumns} FROM scfd.subjects e
            WHERE e.subject_type='listing' AND e.merged_into IS NULL
              AND (CAST(@offer AS text) IS NULL OR e.facts->>'offerType' IS NULL OR e.facts->>'offerType'=@offer)
              AND (CAST(@city AS text) IS NULL OR e.facts->'location'->>'cityKey' IS NULL OR e.facts->'location'->>'cityKey'=@city)
              AND {ListingIdentity.ItemAgreesSql}
            ORDER BY e.last_seen_at DESC,e.id LIMIT 500
            """, ("offer", ad.OfferType), ("city", ListingFactsMapper.CityKey(ad.City)), ("rooms", ad.Rooms), ("floor", ad.Floor),
            ("floors", ad.Floors), ("yearBuilt", ad.YearBuilt), ("areaM2", ad.AreaM2), ("areaTolerance", (decimal)options.ListingAreaTolerance));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            candidates.Add(ReadSubject(reader));

        return candidates;
    }

    /// <summary>Reads the open listing an ad's source and external key already offer on, or null.</summary>
    internal static async Task<Guid?> ReadListingByLinkAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid? contentSourceId,
        string? externalKey,
        Guid postId,
        CancellationToken ct)
    {
        if (contentSourceId is null || externalKey is null)
            return null;

        return await connection.ScalarAsync(transaction, """
            SELECT r.subject_id FROM scfd.subject_relations r JOIN scfd.subjects e ON e.id=r.subject_id
            WHERE r.offer->>'contentSourceId'=@source AND r.offer->>'externalKey'=@key AND r.post_id<>@post
              AND e.merged_into IS NULL
            ORDER BY r.created_at LIMIT 1
            """, ct, ("source", contentSourceId.Value.ToString("D")), ("key", externalKey), ("post", postId)) as Guid?;
    }

    /// <summary>Reads which of <paramref name="subjectIds"/> hold an offer from <paramref name="authorKey"/>.</summary>
    internal static async Task<HashSet<Guid>> ReadAuthoredAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        IReadOnlyCollection<Guid> subjectIds,
        string? authorKey,
        CancellationToken ct)
    {
        var authored = new HashSet<Guid>();

        if (authorKey is null || subjectIds.Count == 0)
            return authored;

        await using var command = connection.Command(transaction, """
            SELECT DISTINCT subject_id FROM scfd.subject_relations WHERE subject_id=ANY(@ids) AND offer->>'authorKey'=@author
            """, ("ids", subjectIds.ToArray()), ("author", authorKey));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            authored.Add(reader.GetGuid(0));

        return authored;
    }
}
