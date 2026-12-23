using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

namespace Scfd.Tests.Integration.Subjects;

/// <summary>What a subject search costs among 20,000 subjects: no post's document, and one score per name.</summary>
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
        var rare = await QueryPlan.PagesAsync(connection, PostgresSubjectReadRepository.YearSubjectsSql, ("year", 2019));
        var common = await QueryPlan.PagesAsync(connection, PostgresSubjectReadRepository.YearSubjectsSql, ("year", 2026));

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

    /// <summary>Counts the scores the server worked out so far on this connection.</summary>
    private static async Task<long> ScoredAsync(NpgsqlConnection connection)
    {
        await connection.ExecuteAsync(null, "SELECT pg_stat_force_next_flush()", CancellationToken.None);

        return (long)(await connection.ScalarAsync(null, "SELECT calls FROM pg_stat_user_functions WHERE funcname='word_similarity'", CancellationToken.None))!;
    }

    private static Task<List<SubjectHit>> SearchAsync(NpgsqlConnection connection, string? text, int? year, int limit = 100) =>
        PostgresSubjectReadRepository.SearchAsync(connection, text is null ? [] : [SubjectNames.Key(text)], text, year, null, null, limit, CancellationToken.None);
}
