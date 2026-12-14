using System.Data;
using Npgsql;

namespace Be.Data.Tests.Integration;

public sealed class UpsertRangeConcurrencyTests(PostgresDatabase database) : IClassFixture<PostgresDatabase>
{
    private const string Upsert = """
        INSERT INTO publishers AS p (key, name)
        SELECT * FROM unnest($1::text[], $2::text[])
        ON CONFLICT (key) DO UPDATE SET name = EXCLUDED.name
        WHERE p.name IS DISTINCT FROM EXCLUDED.name
        RETURNING new.key, old.id IS NULL
        """;

    private const string ReadIds = """
        SELECT input.position, p.id
        FROM unnest($1::text[]) WITH ORDINALITY AS input(key, position)
        JOIN publishers p USING (key)
        ORDER BY input.position
        """;

    private const string ReadEntities = """
        SELECT input.position, p.id, p.key, p.name
        FROM unnest($1::text[]) WITH ORDINALITY AS input(key, position)
        JOIN publishers p USING (key)
        ORDER BY input.position
        """;

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task ReadCommittedReturnsCurrentSkippedRowAfterLockWait(bool concurrentInsert, bool entities)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = deadline.Token;
        await using var winner = await database.DataSource.OpenConnectionAsync(token);
        await using var contender = await database.DataSource.OpenConnectionAsync(token);
        await using var setup = new NpgsqlCommand("""
            CREATE TABLE IF NOT EXISTS publishers(id uuid PRIMARY KEY DEFAULT uuidv7(), key text UNIQUE, name text);
            TRUNCATE publishers;
            INSERT INTO publishers(key, name) VALUES ('change', 'Old'), ('keep', 'Stable');
            """, winner);
        await setup.ExecuteNonQueryAsync(token);
        if (!concurrentInsert)
        {
            await using var seed = new NpgsqlCommand("INSERT INTO publishers(key, name) VALUES ('race', 'Stale')", winner);
            await seed.ExecuteNonQueryAsync(token);
        }

        await using var first = await winner.BeginTransactionAsync(token);
        await using var winningWrite = new NpgsqlCommand(concurrentInsert
            ? "INSERT INTO publishers(key, name) VALUES ('race', 'Latest') RETURNING id"
            : "UPDATE publishers SET name = 'Latest' WHERE key = 'race' RETURNING id", winner, first);
        var expectedId = Assert.IsType<Guid>(await winningWrite.ExecuteScalarAsync(token));

        await using var second = await contender.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        await using var batch = new NpgsqlBatch(contender, second);
        string[] keys = ["race", "new", "change", "keep"];
        string[] names = ["Latest", "Created", "Updated", "Stable"];
        var write = new NpgsqlBatchCommand(Upsert);
        write.Parameters.Add(new NpgsqlParameter { Value = keys });
        write.Parameters.Add(new NpgsqlParameter { Value = names });
        var read = new NpgsqlBatchCommand(entities ? ReadEntities : ReadIds);
        read.Parameters.Add(new NpgsqlParameter { Value = keys });
        batch.BatchCommands.Add(write);
        batch.BatchCommands.Add(read);

        var pending = batch.ExecuteReaderAsync(token);
        await using var blocked = new NpgsqlCommand(
            "SELECT pg_backend_pid() = ANY(pg_blocking_pids($1))", winner, first);
        blocked.Parameters.Add(new NpgsqlParameter { Value = contender.ProcessID });
        while (await blocked.ExecuteScalarAsync(token) is not true)
        {
            Assert.False(pending.IsCompleted, "The upsert must have taken its snapshot and be waiting on the winner.");
            await Task.Delay(10, token);
        }

        await first.CommitAsync(token);
        await using (var reader = await pending)
        {
            var changes = new Dictionary<string, bool>();
            while (await reader.ReadAsync(token))
                changes.Add(reader.GetString(0), reader.GetBoolean(1));

            Assert.Equal(2, changes.Count);
            Assert.True(changes["new"]);
            Assert.False(changes["change"]);
            Assert.True(await reader.NextResultAsync(token));
            var seen = new HashSet<Guid>();
            for (var i = 0; i < keys.Length; i++)
            {
                Assert.True(await reader.ReadAsync(token));
                Assert.Equal(i + 1L, reader.GetInt64(0));
                var id = reader.GetGuid(1);
                Assert.True(seen.Add(id));
                if (i == 0)
                    Assert.Equal(expectedId, id);
                if (entities)
                {
                    Assert.Equal(keys[i], reader.GetString(2));
                    Assert.Equal(names[i], reader.GetString(3));
                }
            }
            Assert.False(await reader.ReadAsync(token));
        }
        await second.CommitAsync(token);
    }
}
