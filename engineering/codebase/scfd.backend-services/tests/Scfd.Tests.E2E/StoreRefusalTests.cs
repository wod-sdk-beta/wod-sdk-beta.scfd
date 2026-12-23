using AwesomeAssertions;
using Scfd.Tests.Shared;

namespace Scfd.Tests.E2E;

/// <summary>The host refuses to boot on a database SCFD cannot use, and says why.</summary>
public sealed class StoreRefusalTests
{
    [Fact]
    public async Task Boot_ShouldFailNamingTheEncoding_WhenTheDatabaseIsNotUtf8()
    {
        await using var connectionString = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("e2e_ascii", "SQL_ASCII");
        await using var host = ScfdApiFixture.CreateHost(connectionString);

        var boot = () => host.CreateClient();

        boot.Should().Throw<Exception>()
            .Which.ToString().Should().Contain("SCFD refuses to start on this database: the database encoding is SQL_ASCII, not UTF8");
    }
}
