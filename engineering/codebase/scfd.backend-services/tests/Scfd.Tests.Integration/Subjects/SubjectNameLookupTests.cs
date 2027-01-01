using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Integration.Tagging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using static Scfd.Tests.Integration.Subjects.SubjectsHost;

namespace Scfd.Tests.Integration.Subjects;

/// <summary>Finding a subject by name: the stored names follow each writer, and the index changes no result.</summary>
public sealed class SubjectNameLookupTests
{
    /// <summary>Counts the names a subject has and <c>scfd.subject_names</c> lacks, and the other way round.</summary>
    private const string Drift = """
        SELECT count(*) FROM (
            SELECT id,true AS is_key,k AS name FROM scfd.subjects,unnest(alias_keys || name_key) k WHERE k<>''
            UNION SELECT id,false,lower(n) FROM scfd.subjects,unnest(aliases || name) n) held
        FULL JOIN scfd.subject_names stored ON stored.subject_id=held.id AND stored.is_key=held.is_key AND stored.name=held.name
        WHERE held.id IS NULL OR stored.subject_id IS NULL
        """;

    private static readonly string[] Themes =
    [
        "Fashion Week", "Неделя моды", "Moda haftaligi", "Jazz Festival", "Джазовый фестиваль", "Book Fair", "Книжная ярмарка", "IT", "Кубок",
        "She'riyat kechasi", "Поэзия", "AI",
    ];

    private static readonly string[] Places = ["Tashkent", "в Ташкенте", "Toshkentda", "Samarkand", "в Самарканде", "2026", ""];

    private static readonly string[] Syllables = ["ka", "no", "mi", "ra", "lu", "te", "so", "vi", "ge", "ба", "ро", "ни", "ша", "ту"];

    [Fact]
    public async Task StoredNames_ShouldFollowTheSubject_WhoeverWritesIt()
    {
        await using var host = await StartAsync();
        var (_, fair) = await host.EventAsync("fair", Event("Navoi Book Fair", "Навоийская книжная ярмарка", [Run("2026-12-20")]));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_names")).Should().Be(4, "a name and an alias have a key each");
        (await host.ScalarAsync<long>(Drift)).Should().Be(0);

        await host.EventAsync("again", Event("Navoi Book Fair", "Navoiy kitob yarmarkasi", [Run("2026-12-20")]));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_names")).Should().Be(6, "the second post brought an alias");
        (await host.ScalarAsync<long>(Drift)).Should().Be(0);

        var (_, other) = await host.EventAsync("other", Event("Samarkand Craft Days", "Дни ремёсел", [Run("2026-05-10")], city: "Samarkand"));
        (await host.Subjects().MergeAsync(other.SubjectId!.Value, fair.SubjectId!.Value)).ValueOrThrow();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_names WHERE subject_id=@into AND name IN ('craft days samarkand','дни ремёсел')",
            ("into", fair.SubjectId.Value))).Should().Be(2, "the merged event's names now lead to the one that stays");
        (await host.ScalarAsync<long>(Drift)).Should().Be(0);

        await host.ExecuteAsync("UPDATE scfd.subjects SET name='Navoi Fair',name_key='fair navoi',aliases='{}',alias_keys='{}' WHERE id=@id",
            ("id", fair.SubjectId.Value));
        (await host.ScalarAsync<long>(Drift)).Should().Be(0, "a writer that knows nothing of the stored names cannot leave them behind");

        await host.ExecuteAsync("DELETE FROM scfd.subject_relations; DELETE FROM scfd.subjects");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_names")).Should().Be(0);
    }

    [Fact]
    public async Task Lookups_ShouldReturnWhatScoringEverySubjectReturns()
    {
        await using var host = await StartAsync();
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        var random = new Random(10);
        await SeedAsync(connection, random, count: 500);
        int found = 0, nearFloor = 0;
        for (int query = 0; query < 60; query++)
        {
            string text = Name(random);
            string[] keys = [.. new[] { text, Name(random) }.Select(SubjectNames.Key).Where(key => key.Length > 0).Distinct()];

            var candidates = await CandidatesAsync(connection, keys, floor: 0.5);

            candidates.Should().Equal(await ScoredAsync(connection, "e.subject_type='event'", 20, keys, null, 0.3f), "of the keys {0}", string.Join(" / ", keys));
            found += candidates.Count;
            nearFloor += candidates.Count(row => row.Score < 0.4);

            var hits = await PostgresSubjectRepository.SearchAsync(connection, keys, text, null, null, null, 100, null, default, CancellationToken.None);

            hits.Select(hit => (hit.Id, hit.Score)).Should().Equal((await ScoredAsync(connection, "true", 100, keys, text, 0.35))
                .Select(row => (row.Id, (decimal?)Math.Round((decimal)row.Score, 3))), "of the text {0}", text);
            found += hits.Count;
        }

        found.Should().BeGreaterThan(1000, "the store holds near names for most queries");
        nearFloor.Should().BeGreaterThan(20, "some queries find fewer names than the limit, down to the floor");
        (await CandidatesAsync(connection, ["ы"], floor: 0.2)).Should().HaveCount(20).And.OnlyContain(row => row.Score == 0, "a floor of zero keeps every event");
    }

    [Fact]
    public async Task Search_ShouldReturnTheBestPage_WhetherOrNotCloseNamesFillIt()
    {
        await using var host = await StartAsync();
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        var random = new Random(11);
        await SeedAsync(connection, random, count: 500);
        int filled = 0, lower = 0;
        for (int query = 0; query < 60; query++)
        {
            string text = Name(random);
            string[] keys = [.. new[] { SubjectNames.Key(text) }.Where(key => key.Length > 0)];

            var hits = await PostgresSubjectRepository.SearchAsync(connection, keys, text, null, null, null, 5, null, default, CancellationToken.None);

            hits.Select(hit => (hit.Id, hit.Score)).Should().Equal((await ScoredAsync(connection, "true", 5, keys, text, 0.35))
                .Select(row => (row.Id, (decimal?)Math.Round((decimal)row.Score, 3))), "of the text {0}", text);
            filled += hits.Count == 5 && hits[^1].Score >= 0.6m ? 1 : 0;
            lower += hits.Count == 5 && hits[^1].Score < 0.6m ? 1 : 0;
        }

        (filled, lower).Should().Match<(int Filled, int Lower)>(pages => pages.Filled > 10 && pages.Lower > 10, "both ways must be taken");
    }

    [Theory]
    [InlineData("Poetry Evening", null, null, null, true)]
    [InlineData("Unrelated Title", "2026-11-14", "Teplo Store", null, true)]
    [InlineData("Unrelated Title", "2026-11-14", "Another Hall", null, false)]
    [InlineData("Unrelated Title", "2026-11-17", "Teplo Store", null, false)]
    [InlineData("Unrelated Title", null, null, "https://teplo.example/poetry", true)]
    [InlineData("Unrelated Title", null, null, "https://teplo.example/other", false)]
    public async Task Find_ShouldReturnTheEvent_ByItsNameItsRunOrItsRegistration(
        string name,
        string? starts,
        string? venue,
        string? registration,
        bool isFound)
    {
        await using var host = await StartAsync();
        var answer = Event("Poetry Evening", null, [Run("2026-11-13", "2026-11-15")], venue: "Teplo Store")
            .Replace("\"link\":null", "\"link\":\"https://teplo.example/poetry\"", StringComparison.Ordinal);
        var (_, poetry) = await host.EventAsync("poetry", answer);
        var post = await host.PostAsync("recap", "Recap of the evening.");
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();

        var matches = await PostgresEventMatchRepository.ReadMatchesAsync(connection, post,
            new EventMatchEvidence(name, null, null, venue, null, null, null, registration, "report", starts, null, ""), null,
            DateOnly.FromDateTime(host.Clock.GetUtcNow().UtcDateTime), CancellationToken.None);

        matches.Select(match => (match.Candidate.SubjectId, match.Candidate.Format)).Should().Equal(isFound ? [(poetry.SubjectId!.Value, "runway")] : []);
    }

    [Fact]
    public async Task Statements_ShouldReadTheNamesThroughTheirIndexes()
    {
        await using var host = await StartAsync();
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await SeedAsync(connection, new Random(10), count: 500);
        (string, object?)[] values = [("keys", new[] { "book fair navoi" }), ("text", "Navoi Book Fair")];

        string candidates = await QueryPlan.ReadAsync(host.ConnectionString, PostgresSubjectNameRepository.KeyMatchesSql, values[0]);
        string search = await QueryPlan.ReadAsync(host.ConnectionString, PostgresSubjectNameRepository.SearchMatchesSql, values);

        candidates.Should().Contain("ix_subject_names_key").And.NotContain("Seq Scan");
        search.Should().Contain("ix_subject_names_key").And.Contain("ix_subject_names_name").And.NotContain("Seq Scan");
    }

    /// <summary>Reads the resolver's candidates for the keys, best first.</summary>
    private static async Task<List<(Guid Id, double Score)>> CandidatesAsync(
        NpgsqlConnection connection,
        string[] keys,
        double floor)
    {
        await using var transaction = await connection.BeginTransactionAsync();
        var rows = await PostgresSubjectRepository.ReadEventCandidatesAsync(connection, transaction, keys, floor, CancellationToken.None);

        return [.. rows.Select(row => (row.Subject.Id, row.Score))];
    }

    /// <summary>Scores every open subject from its own row, with no index; a text also scores as a search does.</summary>
    private static async Task<List<(Guid Id, double Score)>> ScoredAsync(
        NpgsqlConnection connection,
        string condition,
        int limit,
        string[] keys,
        string? text,
        object floor)
    {
        var rows = new List<(Guid, double)>();
        await using var command = connection.Command(null, $"""
            SELECT e.id,s.score FROM scfd.subjects e, LATERAL (
                SELECT max(score) AS score FROM (
                    SELECT GREATEST(similarity(n,k),CASE WHEN CAST(@text AS text) IS NOT NULL THEN word_similarity(k,n) END) AS score
                    FROM unnest(e.alias_keys || e.name_key) n,unnest(CAST(@keys AS text[])) k
                    UNION ALL
                    SELECT similarity(lower(n),lower(CAST(@text AS text))) FROM unnest(e.aliases || e.name) n) scores) s
            WHERE e.merged_into IS NULL AND {condition} AND s.score>=@floor
            ORDER BY s.score DESC,e.last_seen_at DESC,e.id LIMIT {limit}
            """, ("keys", keys), ("text", text), ("floor", floor));
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            rows.Add((reader.GetGuid(0), reader.GetFloat(1)));

        return rows;
    }

    /// <summary>Writes subjects in three languages; a few share one name and one time, and a few are merged.</summary>
    private static async Task SeedAsync(
        NpgsqlConnection connection,
        Random random,
        int count)
    {
        await using var transaction = await connection.BeginTransactionAsync();
        var now = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        Guid? last = null;
        for (int index = 0; index < count; index++)
        {
            string name = Name(random);
            var subject = new SubjectEntity
            {
                Id = Guid.NewGuid(), SubjectType = index % 6 == 0 ? "listing" : "event", Name = name, NameKey = SubjectNames.Key(name),
                FirstSeenAt = now, LastSeenAt = now.AddHours(random.Next(8)), MergedInto = index % 25 == 24 ? last : null,
            };
            for (int alias = random.Next(4); alias > 0; alias--)
                SubjectEntityRules.AddAlias(subject, Name(random));
            await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, subject, now, CancellationToken.None);
            last = subject.MergedInto is null ? subject.Id : last;
        }
        await transaction.CommitAsync();
        // Until then new rows wait outside the index, and the planner may prefer another way in.
        await connection.ExecuteAsync(null, "VACUUM ANALYZE scfd.subject_names", CancellationToken.None);
    }

    /// <summary>Makes a name of a theme and a place, which many share, or of random syllables, which few come near.</summary>
    private static string Name(Random random)
    {
        return random.Next(2) == 0 ? $"{Word(random)} {Word(random)}" : string.Join(' ', new[]
        {
            random.Next(3) == 0 ? new string((char)random.Next('a', 'z' + 1), random.Next(1, 4)) : "", Themes[random.Next(Themes.Length)],
            Places[random.Next(Places.Length)],
        }.Where(word => word.Length > 0));
    }

    private static string Word(Random random)
    {
        return string.Concat(Enumerable.Range(0, random.Next(2, 4)).Select(_ => Syllables[random.Next(Syllables.Length)]));
    }
}
