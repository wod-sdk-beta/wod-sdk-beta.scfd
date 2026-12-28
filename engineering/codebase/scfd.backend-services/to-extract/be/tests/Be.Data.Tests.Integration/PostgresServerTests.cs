using AwesomeAssertions;
using Npgsql;
using WoD.Sdk.Beta.Be.Testing.Containers.Postgres;

namespace Be.Data.Tests.Integration;

/// <summary>Checks the assembly's throwaway server: a database per fixture, dropped when disposed.</summary>
public sealed class PostgresServerTests
{
    [Fact]
    public async Task CreateDatabaseAsync_ShouldCreateWithTheEncoding_AndDropWithItsSessionsOnDispose()
    {
        var server = await PostgresServer.SharedAsync();
        await using var probe = new NpgsqlConnection(server.ConnectionString);
        await probe.OpenAsync();
        string name;

        await using (var database = await server.CreateDatabaseAsync("kit", "SQL_ASCII"))
        {
            await using var open = new NpgsqlConnection(database);
            await open.OpenAsync();
            name = open.Database;
            name.Should().StartWith("kit_");
            (await EncodingAsync(probe, name)).Should().Be("SQL_ASCII");
        }

        (await EncodingAsync(probe, name)).Should().BeNull();
    }

    [Fact]
    public async Task NewDatabase_ShouldNameADatabaseThatDoesNotExistYet()
    {
        var server = await PostgresServer.SharedAsync();
        await using var database = server.NewDatabase("kit");
        await using var probe = new NpgsqlConnection(server.ConnectionString);
        await probe.OpenAsync();

        (await EncodingAsync(probe, new NpgsqlConnectionStringBuilder(database).Database!)).Should().BeNull();
    }

    [Fact]
    public async Task NewDatabase_ShouldRefuseAPrefix_ThatWouldCutTheGeneratedPart()
    {
        var server = await PostgresServer.SharedAsync();
        string longest = new('p', 30);

        await using var one = await server.CreateDatabaseAsync(longest, "UTF8");
        await using var two = await server.CreateDatabaseAsync(longest, "UTF8");

        FluentActions.Invoking(() => server.NewDatabase(longest + "p")).Should().Throw<ArgumentOutOfRangeException>().WithParameterName("prefix");
    }

    private static async Task<string?> EncodingAsync(NpgsqlConnection connection, string database)
    {
        await using var command = new NpgsqlCommand("SELECT pg_encoding_to_char(encoding) FROM pg_database WHERE datname = @name", connection);
        command.Parameters.AddWithValue("name", database);

        return await command.ExecuteScalarAsync() as string;
    }
}
