using Npgsql;
using Testcontainers.PostgreSql;
using WoD.Sdk.Beta.Be.Testing.Containers.Postgres;

namespace Be.Data.Tests.Integration;

public sealed class PostgresDatabase : IAsyncLifetime
{
    private readonly PostgreSqlContainer _server = new PostgreSqlBuilder().WithImage(PostgresFixture.DefaultImage).Build();

    public NpgsqlDataSource DataSource { get; private set; } = null!;

    public string ConnectionString => _server.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _server.StartAsync();
        var settings = new NpgsqlConnectionStringBuilder(_server.GetConnectionString())
        {
            IncludeFailedBatchedCommand = true,
        };
        DataSource = NpgsqlDataSource.Create(settings.ConnectionString);
    }

    public async Task DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await _server.DisposeAsync();
    }
}
