using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

namespace Scfd.Tests.Integration.Subjects;

/// <summary>What the subject reads cost among 20,000 subjects: no post's document, one score per name, one page.</summary>
public sealed class SubjectSearchCostTests
{
    /// <summary>How many names the subjects share, as flats of one kind do.</summary>
    private const int Names = 500;

    [Fact]
    public async Task Search_ShouldOpenNoDocumentForAYear_AndScoreASharedNameOnce_AmongTwentyThousandSubjects()
    {
        await using var store = await ScfdTestDatabase.CreateMigratedAsync("subjects");
        await using var connection = new NpgsqlConnection(store.ConnectionString);
        await connection.OpenAsync();
        await BulkPosts.InsertAsync(connection);
        await connection.ExecuteAsync(null, """
            INSERT INTO scfd.subjects(id,subject_type,name,name_key,first_seen_at,last_seen_at,created_at,updated_at)
            SELECT p.id,'listing',named.name,named.name,p.first_seen_at,p.first_seen_at,p.first_seen_at,p.first_seen_at
            FROM scfd.posts p, LATERAL (SELECT 'apartment chilonzor ' || left(md5((CAST(right(p.id::text,12) AS integer)%@names)::text),16) AS name) named;
            INSERT INTO scfd.subject_relations(post_id,subject_id,content_hash,use_case,role_type,confidence,created_at,updated_at)
            SELECT id,id,sha256(id::text::bytea),'extract-listing','announcement',1,first_seen_at,first_seen_at FROM scfd.posts;
            """, CancellationToken.None, ("names", Names));
        await connection.ExecuteAsync(null, "VACUUM ANALYZE", CancellationToken.None);

        var documents = await QueryPlan.PagesAsync(connection, BulkPosts.OpenOnceSql);
        var rare = await QueryPlan.PagesAsync(connection, PostgresSubjectRepository.YearSubjectsSql, ("year", 2019));
        var common = await QueryPlan.PagesAsync(connection, PostgresSubjectRepository.YearSubjectsSql, ("year", 2026));

        documents.Should().BeGreaterThan(2 * BulkPosts.Count, "each document stands outside its row, so opening it reads pages of its own");
        rare.Should().BeLessThan(documents / 20, "a year of few posts costs little more than those posts");
        common.Should().BeLessThan(documents, "a year of nearly every post opens none of them");
        (await SearchAsync(connection, null, 2019)).Should().HaveCount(BulkPosts.Of2019);

        await connection.ExecuteAsync(null, "SET track_functions='all'", CancellationToken.None);
        (await SearchAsync(connection, "apartment", 2026)).Should().HaveCount(100).And.OnlyContain(hit => hit.Score == 1);
        (await ScoredAsync(connection)).Should().Be(Names, "the subjects of one name share its score");

        var name = (string)(await connection.ScalarAsync(null, "SELECT min(name) FROM scfd.subjects", CancellationToken.None))!;
        (await SearchAsync(connection, name, null, limit: 20)).Should().HaveCount(20).And.OnlyContain(hit => hit.Name == name);
        (await ScoredAsync(connection)).Should().Be(Names + 1, "names further off are not scored once the closest fill the page");
    }

    [Fact]
    public async Task List_ShouldReadOnlyItsPage_HoweverDeepItStarts_AmongTwentyThousandSubjects()
    {
        const int limit = 100, group = 7, before = 10_000;
        await using var store = await ScfdTestDatabase.CreateMigratedAsync("subject-pages");
        await using var connection = new NpgsqlConnection(store.ConnectionString);
        await connection.OpenAsync();
        await connection.ExecuteAsync(null, """
            INSERT INTO scfd.subjects(id,subject_type,name,name_key,first_seen_at,last_seen_at,created_at,updated_at)
            SELECT gen_random_uuid(),CASE WHEN n%2=0 THEN 'listing' ELSE 'event' END,'Subject ' || n,'subject ' || n,seen.at,seen.at,seen.at,seen.at
            FROM generate_series(0,19999) n, LATERAL (SELECT timestamptz '2026-11-01 00:00+00' - n/@group*interval '1 minute' AS at) seen
            """, CancellationToken.None, ("group", group));
        await connection.ExecuteAsync(null, "VACUUM ANALYZE scfd.subjects", CancellationToken.None);
        var ordered = new List<(DateTimeOffset LastSeenAt, Guid Id)>();
        await using (var command = connection.Command(null, "SELECT last_seen_at,id FROM scfd.subjects ORDER BY last_seen_at DESC,id"))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync())
                ordered.Add((reader.GetFieldValue<DateTimeOffset>(0), reader.GetGuid(1)));
        var after = ordered[before - 1];
        long read = await ReadAsync(connection);

        var page = await PostgresSubjectRepository.SearchAsync(connection, [], null, null, null, null, limit, after.LastSeenAt, after.Id, CancellationToken.None);

        page.Select(hit => hit.Id).Should().Equal(ordered.Skip(before).Take(limit).Select(subject => subject.Id));
        (await ReadAsync(connection) - read).Should().BeLessThanOrEqualTo(limit + group, "a page reads its own subjects and those of its first time");
    }

    /// <summary>Counts the subject rows the server read so far, through an index or not.</summary>
    private static async Task<long> ReadAsync(NpgsqlConnection connection)
    {
        await connection.ExecuteAsync(null, "SELECT pg_stat_force_next_flush()", CancellationToken.None);

        return (long)(await connection.ScalarAsync(null, "SELECT seq_tup_read+idx_tup_fetch FROM pg_stat_user_tables WHERE relid=CAST('scfd.subjects' AS regclass)",
            CancellationToken.None))!;
    }

    /// <summary>Counts the scores the server worked out so far on this connection.</summary>
    private static async Task<long> ScoredAsync(NpgsqlConnection connection)
    {
        await connection.ExecuteAsync(null, "SELECT pg_stat_force_next_flush()", CancellationToken.None);

        return (long)(await connection.ScalarAsync(null, "SELECT calls FROM pg_stat_user_functions WHERE funcname='word_similarity'", CancellationToken.None))!;
    }

    private static Task<List<SubjectHit>> SearchAsync(
        NpgsqlConnection connection,
        string? text,
        int? year,
        int limit = 100)
    {
        return PostgresSubjectRepository.SearchAsync(connection, text is null ? [] : [SubjectNames.Key(text)], text, year, null, null, limit, null, default, CancellationToken.None);
    }
}
