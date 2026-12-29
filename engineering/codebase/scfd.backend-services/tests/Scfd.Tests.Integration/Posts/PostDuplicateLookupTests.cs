using System.Collections.Concurrent;
using System.Diagnostics;
using AwesomeAssertions;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;

namespace Scfd.Tests.Integration.Posts;

/// <summary>Checks the similar-text lookup: its candidates, its threshold and how often one save runs it.</summary>
[Collection("Post delivery transactions")]
public sealed class PostDuplicateLookupTests
{
    private const float Floor = .89f;
    private const string ThresholdSql = "SELECT current_setting('pg_trgm.similarity_threshold')::float8";

    [Fact]
    public async Task ReadCandidates_ShouldReturnEveryTextAtOrAboveTheFloor_AndSetTheThresholdForItsTransactionOnly()
    {
        await using var host = await PostHost.StartAsync();
        string text = Text();
        var probe = await SaveAsync(host, "probe", text);
        // Texts from nearly equal to unrelated, so that both sides of the floor are held.
        for (int index = 1; index <= 40; index++)
            await SaveAsync(host, "ad" + index, Text(Enumerable.Range(0, index)));
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        // A link already in a group is no candidate; the lookup is compared on ungrouped links.
        await ReadAsync<Guid>(connection, "DELETE FROM scfd.post_duplicates RETURNING link_id");
        // An exact comparison of every row, without the operator the index answers.
        var expected = await ReadAsync<Guid>(connection, """
            SELECT l.id FROM scfd.post_texts t JOIN scfd.post_links l ON l.post_id=t.post_id
            WHERE l.id<>@link AND similarity(t.match_text,@text)>=@floor
            """, ("link", probe), ("text", text), ("floor", Floor));
        double initial = (await ReadAsync<double>(connection, ThresholdSql)).Single();

        await using (var transaction = await connection.BeginTransactionAsync())
        {
            var candidates = await PostgresPostDuplicateRepository.ReadCandidatesAsync(connection, transaction, probe, [], text, true, Floor, 1000, default);

            candidates.Select(candidate => candidate.LinkId).Should().BeEquivalentTo(expected);
            (await ReadAsync<double>(connection, ThresholdSql)).Single().Should().BeApproximately(Floor, 1e-6);
            await transaction.CommitAsync();
        }

        expected.Should().HaveCountGreaterThan(2).And.HaveCountLessThan(38);
        (await ReadAsync<double>(connection, ThresholdSql)).Single().Should().Be(initial).And.BeLessThan(Floor);
    }

    [Fact]
    public async Task ReadCandidates_ShouldReturnATextExactlyAtTheFloor()
    {
        await using var host = await PostHost.StartAsync();
        var probe = await SaveAsync(host, "probe", Text());
        var other = await SaveAsync(host, "other", "Another text, long enough to be stored as an ordinary advertisement of its own.");
        // A one-letter word gives two trigrams and a two-letter word three: 89 of the longer text's 100 are shared.
        string shared = string.Join(' ', "abcdefghijklmnopqrstuvwxyабвгдежзиклмнопрст".Select(letter => letter.ToString())) + " zz";
        string longer = shared + " у ф х ц юю";
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await ReadAsync<Guid>(connection, "UPDATE scfd.post_texts SET match_text=@text WHERE link_id=@link RETURNING link_id", ("text", longer), ("link", other));
        (await ReadAsync<float>(connection, "SELECT similarity(@first,@second)", ("first", shared), ("second", longer))).Single().Should().Be(Floor);
        await using var transaction = await connection.BeginTransactionAsync();

        var candidates = await PostgresPostDuplicateRepository.ReadCandidatesAsync(connection, transaction, probe, [], shared, true, Floor, 16, default);

        candidates.Select(candidate => candidate.LinkId).Should().Equal(other);
    }

    [Fact]
    public async Task ReadCandidates_ShouldSearchTheTextIndex_WhenManyTextsAreAlike()
    {
        await using var host = await PostHost.StartAsync();
        var probe = await SaveAsync(host, "probe", Text());
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await ReadAsync<Guid>(connection, """
            WITH posts AS (
                INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at)
                SELECT gen_random_uuid(),'listing',now(),now(),now() FROM generate_series(1,3000) RETURNING id)
            INSERT INTO scfd.post_texts(post_id,locale,match_text,updated_at)
            SELECT id,'en',left(@text,600) || ' ' || md5(id::text),now() FROM posts RETURNING post_id
            """, ("text", Text()));
        await ReadAsync<int>(connection, "ANALYZE scfd.post_texts");
        await using var transaction = await connection.BeginTransactionAsync();

        await PostgresPostDuplicateRepository.ReadCandidatesAsync(connection, transaction, probe, [], Text(), true, Floor, 16, default);

        const string scans = "SELECT pg_stat_get_xact_numscans(CAST(@name AS regclass))";
        (await ReadAsync<long>(connection, scans, ("name", "scfd.ix_post_texts_match"))).Single().Should().Be(1);
        (await ReadAsync<long>(connection, scans, ("name", "scfd.post_texts"))).Single().Should().Be(0);
        (await ReadAsync<string>(connection, "SELECT current_setting('enable_seqscan') || ' ' || current_setting('enable_indexscan')")).Single()
            .Should().Be("on on", "only the lookup runs without scans");
    }

    [Fact]
    public async Task SaveCapture_ShouldGroupTheCopiesUnderOneReference_WhenTheirReferenceChanges()
    {
        await using var host = await PostHost.StartAsync();
        var reference = await SaveAsync(host, "reference", Text());
        // Every copy differs from the reference and from each other in the same word.
        for (int copy = 1; copy <= 6; copy++)
            await SaveAsync(host, "copy" + copy, Text().Replace("pivot ", $"other{(char)('a' + copy)} ", StringComparison.Ordinal));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_duplicates WHERE reference_link_id=@link", ("link", reference))).Should().Be(6);
        using var searches = new TextSearches(host.ConnectionString);

        await SaveAsync(host, "reference", "A different advertisement about something else entirely, long enough to be compared with other texts.");

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_duplicates")).Should().Be(5);
        (await host.ScalarAsync<long>("SELECT count(DISTINCT reference_link_id) FROM scfd.post_duplicates")).Should().Be(1);
        searches.Count.Should().Be(2, "the changed text and the first copy are searched, the other copies meet the reference it found");
    }

    [Fact]
    public async Task SaveCapture_ShouldBoundItsTextSearches_WhenManyUnlikeCopiesLoseTheirReference()
    {
        await using var host = await PostHost.StartAsync();
        var reference = await SaveAsync(host, "reference", Text());
        // Each copy is near the reference and, with its own word replaced, too far from every other copy.
        for (int copy = 0; copy < 20; copy++)
            await SaveAsync(host, "copy" + copy, Text([10 + copy * 5]));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_duplicates WHERE reference_link_id=@link", ("link", reference))).Should().Be(20);
        using var searches = new TextSearches(host.ConnectionString);

        await SaveAsync(host, "reference", "A different advertisement about something else entirely, long enough to be compared with other texts.");

        searches.Count.Should().Be(16);
    }

    [Fact]
    public async Task SaveCapture_ShouldJoinAPost_ByTheTextAnotherLanguageLinkStillShows()
    {
        await using var host = await PostHost.StartAsync();
        const string russian = "Двухкомнатная квартира у парка сдаётся надолго, с мебелью, звонить после шести вечера, без посредников.";
        const string uzbek = "Парк ёнида икки хонали квартира ижарага берилади, мебели билан, фақат узоқ муддатга, воситачиларсиз.";
        async Task<Guid> SaveAsync(string key, string? origin, string language, string text)
        {
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            return (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, PostStoreTests.Capture(host, key, key + text) with { OriginKey = origin },
                PostStoreTests.Envelope("Ad", text) with { Language = new() { Code = language } })).ValueOrThrow().Post.Id;
        }
        var post = await SaveAsync("ru", "urn:ad:1", "ru", russian);
        (await SaveAsync("uz", "urn:ad:1", "uz", uzbek)).Should().Be(post);

        (await SaveAsync("copy", null, "ru", russian)).Should().Be(post);

        (await host.ScalarAsync<string>("SELECT string_agg(locale,',' ORDER BY locale) FROM scfd.post_texts")).Should().Be("ru,uz");
    }

    private static async Task<Guid> SaveAsync(PostHost host, string key, string text)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        return (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            PostStoreTests.Capture(host, key, text) with { OriginKey = "https://example.com/" + key }, PostStoreTests.Envelope("Ad", text))).ValueOrThrow().LinkId;
    }

    /// <summary>Writes a text of 120 different words, the ones at the given places replaced.</summary>
    private static string Text(params IEnumerable<int> replaced)
    {
        var words = Enumerable.Range(0, 120).Select(index => "word" + Letters(index)).ToArray();
        words[50] = "pivot";
        foreach (int index in replaced)
            words[index] = Letters(index) + "q" + Letters(119 - index) + "x";

        return string.Join(' ', words) + " end";
    }

    private static string Letters(int value) => string.Concat((char)('a' + value / 26), (char)('a' + value % 26));

    private static async Task<List<T>> ReadAsync<T>(NpgsqlConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        var values = new List<T>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) values.Add(reader.GetFieldValue<T>(0));

        return values;
    }

    /// <summary>Counts the text searches one database ran, from Npgsql's own trace of its commands.</summary>
    private sealed class TextSearches : IDisposable
    {
        private readonly ConcurrentQueue<string> commands = [];
        private readonly ActivityListener listener;

        internal TextSearches(string connectionString)
        {
            string database = new NpgsqlConnectionStringBuilder(connectionString).Database!;
            listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == "Npgsql",
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
                ActivityStopped = activity =>
                {
                    var tags = activity.TagObjects.Select(tag => tag.Value?.ToString() ?? string.Empty).ToList();
                    if (tags.Contains(database) && tags.FirstOrDefault(tag => tag.Contains("pg_trgm.similarity_threshold", StringComparison.Ordinal)) is { } sql)
                        commands.Enqueue(sql);
                },
            };
            ActivitySource.AddActivityListener(listener);
        }

        internal int Count => commands.Count;

        public void Dispose() => listener.Dispose();
    }
}
