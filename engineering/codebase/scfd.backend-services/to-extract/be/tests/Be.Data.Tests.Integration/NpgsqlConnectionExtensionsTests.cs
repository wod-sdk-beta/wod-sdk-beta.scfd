using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Postgres.Commands;

namespace Be.Data.Tests.Integration;

/// <summary>Checks the parameterized commands on a real server.</summary>
public sealed class NpgsqlConnectionExtensionsTests(PostgresDatabase database) : IClassFixture<PostgresDatabase>
{
    [Fact]
    public async Task ExecuteScalarAndList_ShouldSendValuesAsParameters_InTheCallersTransaction()
    {
        await using var connection = await database.DataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await connection.ExecuteAsync(transaction, "CREATE TEMP TABLE notes (id int, body text)", CancellationToken.None);

        var written = await connection.ExecuteAsync(transaction, "INSERT INTO notes VALUES (1, @first), (2, @second)",
            CancellationToken.None, ("first", "a'b"), ("second", null));
        var empties = await connection.ScalarAsync(transaction, "SELECT count(*) FROM notes WHERE body IS NULL", CancellationToken.None);
        var rows = await connection.ReadAllAsync(transaction, "SELECT id, body FROM notes WHERE id >= @from ORDER BY id",
            reader => (reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetString(1)), CancellationToken.None, ("from", 1));

        written.Should().Be(2);
        empties.Should().Be(1L);
        rows.Should().Equal((1, "a'b"), (2, null));
    }
}
