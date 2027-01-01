using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

namespace Scfd.Tests.Integration.Subjects;

/// <summary>The listings an ad is compared with: the query leaves out what the score rules out, no more.</summary>
public sealed class ListingCandidateTests
{
    private const string InsertSql = """
        INSERT INTO scfd.subjects(id,subject_type,name,name_key,facts,first_seen_at,last_seen_at,created_at,updated_at)
        SELECT gen_random_uuid(),'listing','Flat','flat',facts,now(),now(),now(),now() FROM unnest(CAST(@facts AS jsonb[])) facts
        """;

    private static readonly decimal?[] Areas = [null, 38m, 40m, 41.9m, 42m, 42.1m, 42.105m, 42.106m, 60m, 60.8m, 63.99m, 64m, 67.2m, 67.36m, 67.37m, 95m, 100m, 105m];

    [Theory]
    [InlineData(0.05)]
    [InlineData(0.1)]
    [InlineData(0)]
    public async Task Candidates_ShouldBeTheListingsTheScoreAccepts_ForGeneratedPairs(double tolerance)
    {
        await using var store = await ScfdTestDatabase.CreateMigratedAsync("listings");
        await using var connection = new NpgsqlConnection(store.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var options = new SubjectOptions { ListingAreaTolerance = tolerance };
        var random = new Random(20261229);
        await InsertAsync(connection, transaction, Enumerable.Range(0, 480).Select(_ => Item(random)));
        var stored = await PostgresSubjectRepository.ReadListingCandidatesAsync(connection, transaction, new(), options, CancellationToken.None);
        stored.Should().HaveCount(480, "an ad that knows nothing rules out nothing");

        int left = 0, taken = 0;
        foreach (var ad in Enumerable.Range(0, 200).Select(_ => ListingFactsMapper.FactsOf(Item(random))))
        {
            var read = await PostgresSubjectRepository.ReadListingCandidatesAsync(connection, transaction, ad, options, CancellationToken.None);
            // The same author scores every pair above 0 that no fact rules out.
            var accepted = stored.Where(listing => ListingIdentity.Score(ad, ListingFactsMapper.FactsOf(listing.Facts), sameAuthor: true, options) > 0);

            read.Select(listing => listing.Id).Should().BeEquivalentTo(accepted.Select(listing => listing.Id));
            taken += read.Count;
            left += stored.Count - read.Count;
        }
        taken.Should().BeGreaterThan(200, "the pairs must meet both answers");
        left.Should().BeGreaterThan(200, "the pairs must meet both answers");
    }

    [Fact]
    public async Task Candidates_ShouldBeFoundThroughTheirIndex()
    {
        await using var store = await ScfdTestDatabase.CreateMigratedAsync("listings");
        await using var connection = new NpgsqlConnection(store.ConnectionString);
        await connection.OpenAsync();
        var random = new Random(7);
        await InsertAsync(connection, null, Enumerable.Range(0, 5_000).Select(_ => Item(random)));
        await connection.ExecuteAsync(null, "ANALYZE scfd.subjects", CancellationToken.None);

        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await PostgresSubjectRepository.ReadListingCandidatesAsync(connection, transaction, new() { Rooms = 2, Floor = 3, Floors = 9 }, new(),
                CancellationToken.None);
            await transaction.CommitAsync();
        }
        await connection.ExecuteAsync(null, "SELECT pg_stat_force_next_flush()", CancellationToken.None);

        (await connection.ScalarAsync(null, "SELECT idx_scan>0 FROM pg_stat_user_indexes WHERE indexrelname='ix_subjects_listing_item'", CancellationToken.None))
            .Should().Be(true);
    }

    /// <summary>Makes a listing's facts of few values, so pairs often agree, and leaves some out.</summary>
    private static JsonObject Item(Random random)
    {
        int? Known(int from, int to)
        {
            return random.Next(3) == 0 ? null : random.Next(from, to);
        }

        // Parsed as a stored row is: a number set in code reads back only as the type it was set with.
        return JsonNode.Parse(JsonSerializer.Serialize(new
        {
            item = new
            {
                rooms = Known(1, 4), floor = Known(-1, 4), floors = Known(4, 7), yearBuilt = Known(2019, 2022), areaM2 = Areas[random.Next(Areas.Length)],
            },
        }))!.AsObject();
    }

    private static Task InsertAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        IEnumerable<JsonObject> facts)
    {
        return connection.ExecuteAsync(transaction, InsertSql, CancellationToken.None, ("facts", facts.Select(item => item.ToJsonString()).ToArray()));
    }
}
