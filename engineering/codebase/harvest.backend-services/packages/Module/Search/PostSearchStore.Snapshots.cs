using Npgsql;
using NpgsqlTypes;
using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;

internal sealed record SearchSnapshot(Guid Id, PostSearchCriteria Criteria, PostSearchMethod Method, DateTimeOffset ExpiresAt,
    int PageSize, bool CandidateLimitReached, int LastPosition);

internal sealed partial class PostSearchStore
{
    private const string SnapshotSelect = """
        SELECT s.id, s.criteria::text, s.method::text, s.expires_at, s.page_size, s.candidate_limit_reached,
            coalesce((SELECT max(position) FROM harvest_search_matches WHERE search_id = s.id), 0)
        FROM harvest_search_snapshots s
        WHERE s.container_id = @container AND s.tenant_id IS NOT DISTINCT FROM @tenant AND s.expires_at > @now
        """;

    internal async Task SaveSnapshotAsync(SearchSnapshot snapshot, Guid? tenantId, IReadOnlyList<SearchMatch> matches,
        byte[]? requestHash, DateTimeOffset? reusableUntil, DateTimeOffset now, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await PostSql.ExecuteAsync(connection, transaction, """
            DELETE FROM harvest_search_snapshots
            WHERE id IN (
                SELECT id FROM harvest_search_snapshots WHERE expires_at <= @now
                ORDER BY expires_at LIMIT 32 FOR UPDATE SKIP LOCKED
            )
            """, ct, ("now", now));

        await using var insert = new NpgsqlCommand("""
            INSERT INTO harvest_search_snapshots (id, container_id, tenant_id, expires_at, criteria, method,
                candidate_limit_reached, page_size, request_hash, reusable_until)
            VALUES (@id, @container, @tenant, @expires, @criteria, @method, @limited, @pageSize, @hash, @reusableUntil)
            """, connection, transaction);
        AddScope(insert, snapshot.Criteria.ContainerId, tenantId);
        insert.Parameters.AddWithValue("id", snapshot.Id);
        insert.Parameters.AddWithValue("expires", snapshot.ExpiresAt);
        insert.Parameters.AddWithValue("criteria", NpgsqlDbType.Jsonb, StoreJson.Write(snapshot.Criteria));
        insert.Parameters.AddWithValue("method", NpgsqlDbType.Jsonb, StoreJson.Write(snapshot.Method));
        insert.Parameters.AddWithValue("limited", snapshot.CandidateLimitReached);
        insert.Parameters.AddWithValue("pageSize", snapshot.PageSize);
        insert.Parameters.AddWithValue("hash", NpgsqlDbType.Bytea, (object?)requestHash ?? DBNull.Value);
        insert.Parameters.AddWithValue("reusableUntil", NpgsqlDbType.TimestampTz, (object?)reusableUntil ?? DBNull.Value);
        await insert.ExecuteNonQueryAsync(ct);

        if (matches.Count > 0)
        {
            await using var positions = new NpgsqlCommand("""
                INSERT INTO harvest_search_matches (search_id, post_id, link_id, revision, closeness, position)
                SELECT @id, post_id, link_id, revision, closeness, position::integer
                FROM unnest(@posts, @links, @revisions, @scores) WITH ORDINALITY
                    AS item(post_id, link_id, revision, closeness, position)
                """, connection, transaction);
            positions.Parameters.AddWithValue("id", snapshot.Id);
            AddMatches(positions, matches);
            await positions.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
    }

    internal async Task<SearchSnapshot?> ReadSnapshotAsync(Guid id, Guid containerId, Guid? tenantId, DateTimeOffset now,
        CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand($"""
            {SnapshotSelect}
              AND s.id = @id
            """);
        command.Parameters.AddWithValue("id", id);

        return await ReadScopedSnapshotAsync(command, containerId, tenantId, now, ct);
    }

    internal async Task<SearchSnapshot?> FindReusableSnapshotAsync(byte[] requestHash, Guid containerId, Guid? tenantId, DateTimeOffset now,
        CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand($"""
            {SnapshotSelect}
              AND s.request_hash = @hash AND s.reusable_until > @now
            ORDER BY s.reusable_until DESC, s.id DESC
            LIMIT 1
            """);
        command.Parameters.AddWithValue("hash", NpgsqlDbType.Bytea, requestHash);

        return await ReadScopedSnapshotAsync(command, containerId, tenantId, now, ct);
    }

    private static async Task<SearchSnapshot?> ReadScopedSnapshotAsync(NpgsqlCommand command, Guid containerId, Guid? tenantId,
        DateTimeOffset now, CancellationToken ct)
    {
        AddScope(command, containerId, tenantId);
        command.Parameters.AddWithValue("now", now);
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        var criteria = StoreJson.Read(reader.GetString(1), new PostSearchCriteria { ContainerId = containerId });
        var method = StoreJson.Read(reader.GetString(2), new PostSearchMethod(PostSearchMode.Text, "weightedFullText", [], []));

        return new(reader.GetGuid(0), criteria, method, reader.GetFieldValue<DateTimeOffset>(3), reader.GetInt32(4),
            reader.GetBoolean(5), reader.GetInt32(6));
    }

    internal async Task<IReadOnlyList<SearchEvidence>> ReadPageAsync(SearchSnapshot snapshot, bool sharedOnly,
        int after, int through, CancellationToken ct)
    {
        await using var command = CreateEvidenceCommand("""
            SELECT post_id, link_id, revision, closeness, position
            FROM harvest_search_matches WHERE search_id = @search AND position > @after AND position <= @through
            """, snapshot.Criteria, sharedOnly, through - after);
        command.Parameters.AddWithValue("search", snapshot.Id);
        command.Parameters.AddWithValue("after", after);
        command.Parameters.AddWithValue("through", through);

        return await ReadHitsAsync(command, ct);
    }

    internal async Task<IReadOnlyList<SearchEvidence>> ReadCandidatesAsync(PostSearchCriteria query, bool sharedOnly,
        IReadOnlyList<SearchMatch> candidates, CancellationToken ct)
    {
        if (candidates.Count == 0)
            return [];

        await using var command = CreateEvidenceCommand("""
            SELECT post_id, link_id, revision, closeness, position::integer AS position
            FROM unnest(@posts, @links, @revisions, @scores) WITH ORDINALITY
                AS item(post_id, link_id, revision, closeness, position)
            """, query, sharedOnly, candidates.Count);
        AddMatches(command, candidates);

        return await ReadHitsAsync(command, ct);
    }

    private NpgsqlCommand CreateEvidenceCommand(string positions, PostSearchCriteria query, bool sharedOnly, int limit)
    {
        var sort = PostSearchDates.SortBy(query);
        bool realEstate = query.RealEstate is not null;
        return CreateCommand($"""
            WITH refs AS ({positions})
            SELECT {HitFields},
                {(realEstate ? "listing.kind, listing.property_use, listing.transactions" : "NULL::text, NULL::text, NULL::text[]")}
            {WithSavedEvidence}
            {(realEstate ? RealEstateJoin : "")}
            {DateJoin(sort)}
            WHERE {Eligible} {DateFilter(sort)} {(realEstate ? RealEstateMatch : "")}
              {(query.Mode == PostSearchMode.Vector ? "AND c.embeddings_enabled" : "")}
            ORDER BY saved.position
            LIMIT @limit
            """, query, sharedOnly, query.Mode is PostSearchMode.Vector or PostSearchMode.Ai, AllowsManual(query, sharedOnly), limit);
    }

    internal static bool AllowsManual(PostSearchCriteria query, bool sharedOnly) => !sharedOnly && query.IncludeSourceIds.Count > 0;

    private static void AddScope(NpgsqlCommand command, Guid container, Guid? tenant)
    {
        command.Parameters.AddWithValue("container", container);
        command.Parameters.AddWithValue("tenant", NpgsqlDbType.Uuid, (object?)tenant ?? DBNull.Value);
    }

    private static void AddMatches(NpgsqlCommand command, IReadOnlyList<SearchMatch> matches)
    {
        command.Parameters.AddWithValue("posts", matches.Select(match => match.PostId).ToArray());
        command.Parameters.AddWithValue("links", matches.Select(match => match.LinkId).ToArray());
        command.Parameters.AddWithValue("revisions", matches.Select(match => match.Revision).ToArray());
        command.Parameters.AddWithValue("scores", matches.Select(match => match.Closeness).ToArray());
    }
}
