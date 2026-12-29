using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Integration.Store;

/// <summary>A document read from a column's bytes answers as reading the column's string does.</summary>
public sealed class StoreJsonColumnTests
{
    [Theory]
    [InlineData("jsonb")]
    [InlineData("json")]
    [InlineData("text")]
    public async Task Deserialize_ShouldReadTheDocument_ThatTheStringReadGives(string type)
    {
        await using var connection = new NpgsqlConnection((await PostgresServer.SharedAsync()).ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT CAST(@document AS {type})", connection);
        command.Parameters.AddWithValue("document", """{"title":"Квартира 🏠","rooms":[1,2]}""");
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();

        var element = StoreJson.Deserialize<JsonElement>(reader, 0, JsonSerializerOptions.Default);

        element.GetRawText().Should().Be(reader.GetString(0));
    }

    [Fact]
    public async Task Deserialize_ShouldThrow_ForANullColumnOrABrokenByte_AsTheStringReadDoes()
    {
        // Only a database that takes any byte can hold a broken one; the client then reads it as it is.
        await using var database = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("bytes", "SQL_ASCII");
        await using var connection = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(database) { ClientEncoding = "SQL_ASCII", Pooling = false }.ConnectionString);
        await connection.OpenAsync();
        // The broken byte sits in a member the type skips, which the JSON reader alone would pass.
        await using var command = new NpgsqlCommand(
            """SELECT convert_from('\x7b22736b6970223a22c328227d'::bytea, 'SQL_ASCII'), NULL::jsonb""", connection);
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();

        var broken = () => StoreJson.Deserialize<Stored>(reader, 0, JsonSerializerOptions.Default);
        var missing = () => StoreJson.Deserialize<Stored>(reader, 1, JsonSerializerOptions.Default);

        FluentActions.Invoking(() => reader.GetString(0)).Should().Throw<DecoderFallbackException>();
        broken.Should().Throw<DecoderFallbackException>();
        FluentActions.Invoking(() => reader.GetString(1)).Should().Throw<InvalidCastException>();
        missing.Should().Throw<InvalidCastException>();
    }

    private sealed record Stored(string? Title);
}
