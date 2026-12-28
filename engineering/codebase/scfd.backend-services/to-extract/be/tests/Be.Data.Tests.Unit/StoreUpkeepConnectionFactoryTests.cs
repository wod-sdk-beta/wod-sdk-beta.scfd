using AwesomeAssertions;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Postgres.Connections;

namespace Be.Data.Tests.Unit;

/// <summary>Checks the connections that migrate a store.</summary>
public sealed class StoreUpkeepConnectionFactoryTests
{
    [Fact]
    public void Create_ShouldTurnOffPoolingAndTheCommandTimeout_AndKeepTheRest()
    {
        var factory = new StoreUpkeepConnectionFactory("Host=db;Database=orders;Command Timeout=30;Pooling=true");

        using var connection = factory.Create();

        var settings = new NpgsqlConnectionStringBuilder(connection.ConnectionString);
        (settings.Host, settings.Database, settings.CommandTimeout, settings.Pooling).Should().Be(("db", "orders", 0, false));
    }
}
