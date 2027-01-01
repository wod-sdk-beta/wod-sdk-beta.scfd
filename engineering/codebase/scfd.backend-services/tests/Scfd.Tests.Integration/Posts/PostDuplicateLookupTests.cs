using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using AwesomeAssertions;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace Scfd.Tests.Integration.Posts;

/// <summary>Checks the similar-text lookup: its candidates, the texts it compares and how often one save runs it.</summary>
[Collection("Post delivery transactions")]
public sealed class PostDuplicateLookupTests
{
    private const float Floor = .89f;

    [Fact]
    public async Task ReadCandidates_ShouldReturnEveryTextAtOrAboveTheFloor()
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
        // A comparison of every text: none of them holds a number, so all share one key.
        var expected = await ReadAsync<Guid>(connection, """
            SELECT l.id FROM scfd.post_texts t JOIN scfd.post_links l ON l.post_id=t.post_id
            WHERE l.id<>@link AND similarity(t.match_text,@text)>=@floor
            """, ("link", probe), ("text", text), ("floor", Floor));
        await using var transaction = await connection.BeginTransactionAsync();

        var candidates = await PostgresPostDuplicateRepository.ReadCandidatesAsync(connection, transaction, probe, [], text, true, Floor, 1000, default);

        candidates.Select(candidate => candidate.LinkId).Should().BeEquivalentTo(expected);
        expected.Should().HaveCountGreaterThan(2).And.HaveCountLessThan(38);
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
    public async Task ReadCandidates_ShouldReadOnlyTheTextsOfItsKey_WhenManyTextsAreAlike()
    {
        await using var host = await PostHost.StartAsync();
        var probe = await SaveAsync(host, "probe", Text());
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        // The same text 3,000 times, each at its own price.
        await ReadAsync<Guid>(connection, """
            WITH posts AS (
                INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at)
                SELECT gen_random_uuid(),'listing',now(),now(),now() FROM generate_series(1,3000) RETURNING id
            ), texts AS (
                INSERT INTO scfd.post_texts(post_id,locale,match_text,updated_at) SELECT id,'en',@text,now() FROM posts
            ), links AS (
                INSERT INTO scfd.post_links(id,post_id,content_source_id,external_key,url,url_key,latest_content_hash,state_since,first_seen_at,last_updated_at)
                SELECT id,id,@source,id::text,id::text,decode(md5(id::text),'hex'),sha256(id::text::bytea),now(),now(),now() FROM posts
            )
            INSERT INTO scfd.link_readings(link_id,capture_id,captured_at,extractor_version,fields,updated_at)
            SELECT id,id,now(),'1',jsonb_build_object('prices',jsonb_build_array(jsonb_build_object('amount',row_number() OVER ()))),now() FROM posts
            RETURNING link_id
            """, ("text", Text()), ("source", host.ContentSourceId));
        await ReadAsync<int>(connection, "ANALYZE scfd.post_texts,scfd.post_links,scfd.link_readings");
        await using var transaction = await connection.BeginTransactionAsync();

        var candidates = await PostgresPostDuplicateRepository.ReadCandidatesAsync(connection, transaction, probe, [], Text(), true, Floor, 16, default);

        candidates.Should().BeEmpty();
        const string rowsRead = "SELECT seq_tup_read+idx_tup_fetch FROM pg_stat_xact_all_tables WHERE relid=CAST(@table AS regclass)";
        (await ReadAsync<long>(connection, rowsRead, ("table", "scfd.link_readings"))).Single().Should().BeLessThan(10);
        (await ReadAsync<long>(connection, rowsRead, ("table", "scfd.post_texts"))).Single().Should().BeLessThan(10, "an ad at another price is never compared");
    }

    [Fact]
    public async Task MatchKey_ShouldBeOne_ForEveryPairOfReadingsTheRuleTakesForCopies()
    {
        await using var host = await PostHost.StartAsync();
        string text = Text() + " й 3 rooms, 54 m2";
        var flat = PostStoreTests.Envelope("Flat 12", text) with
        {
            Prices = [new PostPrice { Amount = 100, Currency = "USD" }],
            Dates = [new PostDate { RoleType = DateRoleType.Start, Value = "2026-11-01", PrecisionLevel = DatePrecisionLevel.Day }],
            Contacts = [new PostContact { Type = ContactType.Phone, Value = "+998900000001" }],
            Media = [Image("a"), Image("b")],
        };
        PostEnvelope[] readings =
        [
            flat,
            // Copies by the rule: the words are written another way, or one of them differs.
            flat with { Title = "FLAT  12" },
            flat with { Title = null, Text = "Flat 12\n" + text },
            flat with { Text = text.Replace(" 3 ", "\u00A0\t3\n", StringComparison.Ordinal) },
            flat with { Text = text.Normalize(NormalizationForm.FormD) },
            flat with { Text = text.Replace("pivot", "other", StringComparison.Ordinal) },
            flat with { Media = [Image("a") with { Width = 640 }, Image("b") with { FileRef = "file" }] },
            flat with { Prices = [.. flat.Prices], Flags = ["low_confidence"], Location = new PostLocation() },
            flat with { Text = text + "." },
            flat with { Title = "12 flat" },
            flat with { Title = null, Text = "12 flat\n" + text },
            // Another ad by one fact each.
            flat with { Text = text.Replace(" 3 ", " 4 ", StringComparison.Ordinal) },
            flat with { Text = text.Replace("54", "5 4", StringComparison.Ordinal) },
            flat with { Text = text.Replace("54", "٥٤", StringComparison.Ordinal) },
            flat with { Prices = [new PostPrice { Amount = 200, Currency = "USD" }] },
            flat with { Prices = [new PostPrice { Amount = 100, Currency = "UZS" }] },
            flat with { Prices = [] },
            flat with { Dates = [flat.Dates[0] with { Value = "2026-11-02" }] },
            flat with { Dates = [] },
            flat with { Contacts = [new PostContact { Type = ContactType.Phone, Value = "+998900000002" }] },
            flat with { Contacts = [] },
            flat with { Media = [Image("a")] },
            flat with { Media = [Image("a"), Image("c")] },
            flat with { Media = [] },
            flat with { Prices = [], Dates = [], Contacts = [], Media = [] },
        ];
        for (int index = 0; index < readings.Length; index++)
            await SaveAsync(host, "reading" + index, readings[index]);
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        var keys = await ReadAsync<string>(connection, "SELECT encode(r.match_key,'hex') FROM scfd.link_readings r ORDER BY r.captured_at");
        var stored = (await ReadAsync<string>(connection, "SELECT r.fields::text FROM scfd.link_readings r ORDER BY r.captured_at"))
            .Select(fields => StoreJson.Read(fields, flat)).ToArray();
        var rule = (ModulePostBroker)host.Posts;

        var copies = (from first in Enumerable.Range(0, readings.Length)
            from second in Enumerable.Range(0, readings.Length)
            where first != second && rule.ContentSimilarity(stored[first], PostDuplicateRules.NormalizeText(stored[first]), stored[second], false) >= Floor
            select (first, second)).ToList();

        copies.Should().Contain(Enumerable.Range(1, 10).Select(copy => (0, copy))).And.OnlyContain(pair => pair.first < 11 && pair.second < 11);
        copies.Should().OnlyContain(pair => keys[pair.first] == keys[pair.second], "a copy with another key is never offered to the rule");
        keys.Distinct().Should().HaveCountGreaterThan(9, "the key parts what the rule parts by a stated fact");
    }

    [Fact]
    public async Task SaveCapture_ShouldFindEachLinkOfAPost_ByTheNumbersOfItsOwnReading()
    {
        await using var host = await PostHost.StartAsync();
        var first = await SaveAsync(host, "first", Priced(Text(), 100), "urn:ad:1");
        var second = await SaveAsync(host, "second", Priced(Text([10]), 200), "urn:ad:1");
        (await host.ScalarAsync<long>("SELECT count(DISTINCT post_id) FROM scfd.post_links")).Should().Be(1, "one origin makes one post of two links");

        var ofFirst = await SaveAsync(host, "copy of first", Priced(Text([50]), 100));
        var ofSecond = await SaveAsync(host, "copy of second", Priced(Text([10, 70]), 200));

        const string Reference = "SELECT reference_link_id FROM scfd.post_duplicates WHERE link_id=@link";
        (await host.ScalarAsync<Guid>(Reference, ("link", ofFirst))).Should().Be(first);
        (await host.ScalarAsync<Guid>(Reference, ("link", ofSecond))).Should().Be(second);
    }

    [Fact]
    public async Task SaveCapture_ShouldFindTheCopy_WhenNearerTextsStateOtherPrices()
    {
        await using var host = await PostHost.StartAsync();
        var reference = await SaveAsync(host, "reference", Priced(Text([10]), 100));
        for (int other = 1; other <= 20; other++)
            await SaveAsync(host, "other" + other, Priced(Text(), 100 + other));

        var copy = await SaveAsync(host, "copy", Priced(Text(), 100));

        (await host.ScalarAsync<Guid?>("SELECT (SELECT reference_link_id FROM scfd.post_duplicates WHERE link_id=@link)", ("link", copy)))
            .Should().Be(reference, "an ad at another price takes no candidate's place");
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
        using var lookups = new CandidateLookups(host.ConnectionString);

        await SaveAsync(host, "reference", "A different advertisement about something else entirely, long enough to be compared with other texts.");

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_duplicates")).Should().Be(5);
        (await host.ScalarAsync<long>("SELECT count(DISTINCT reference_link_id) FROM scfd.post_duplicates")).Should().Be(1);
        lookups.Count.Should().Be(6 + 2, "the changed text and the first copy are searched, the other copies meet the reference it found");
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
        using var lookups = new CandidateLookups(host.ConnectionString);

        await SaveAsync(host, "reference", "A different advertisement about something else entirely, long enough to be compared with other texts.");

        lookups.Count.Should().Be(21 + 16, "each of the 21 links is looked up by its hash and 16 of them by their text");
    }

    [Fact]
    public async Task SaveCapture_ShouldJoinAPost_ByTheTextAnotherLanguageLinkStillShows()
    {
        await using var host = await PostHost.StartAsync();
        const string russian = "Двухкомнатная квартира у парка сдаётся надолго, с мебелью, звонить после шести вечера, без посредников.";
        const string uzbek = "Парк ёнида икки хонали квартира ижарага берилади, мебели билан, фақат узоқ муддатга, воситачиларсиз.";
        async Task<Guid> SaveAsync(
            string key,
            string? origin,
            string language,
            string text)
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

    private static Task<Guid> SaveAsync(
        PostHost host,
        string key,
        string text)
    {
        return SaveAsync(host, key, PostStoreTests.Envelope("Ad", text));
    }

    private static async Task<Guid> SaveAsync(
        PostHost host,
        string key,
        PostEnvelope envelope,
        string? origin = null)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        return (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            PostStoreTests.Capture(host, key, key + envelope.Text) with { OriginKey = origin ?? "https://example.com/" + key }, envelope)).ValueOrThrow().LinkId;
    }

    private static PostEnvelope Priced(string text, decimal amount)
    {
        return PostStoreTests.Envelope("Ad", text) with
        {
            Prices = [new PostPrice { Amount = amount, Currency = "USD" }]
        };
    }

    private static PostMedia Image(string name)
    {
        return new() { Type = MediaType.Image, Url = $"https://mstar.uz/{name}.jpg" };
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

    private static string Letters(int value)
    {
        return string.Concat((char)('a' + value / 26), (char)('a' + value % 26));
    }

    private static async Task<List<T>> ReadAsync<T>(
        NpgsqlConnection connection,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        var values = new List<T>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) values.Add(reader.GetFieldValue<T>(0));

        return values;
    }

    /// <summary>Counts the candidate lookups one database ran, from Npgsql's own trace of its commands.</summary>
    private sealed class CandidateLookups : IDisposable
    {
        private readonly ConcurrentQueue<string> _commands = [];
        private readonly ActivityListener _listener;

        internal CandidateLookups(string connectionString)
        {
            string database = new NpgsqlConnectionStringBuilder(connectionString).Database!;
            _listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == "Npgsql",
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
                ActivityStopped = activity =>
                {
                    var tags = activity.TagObjects.Select(tag => tag.Value?.ToString() ?? string.Empty).ToList();
                    if (tags.Contains(database) && tags.FirstOrDefault(tag => tag.Contains("WITH incoming AS", StringComparison.Ordinal)) is { } sql)
                        _commands.Enqueue(sql);
                },
            };
            ActivitySource.AddActivityListener(_listener);
        }

        internal int Count => _commands.Count;

        public void Dispose()
        {
            _listener.Dispose();
        }
    }
}
