using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Tests.Integration;

/// <summary>The module wired as a Form 1 consumer wires it, over a fresh database on the tier's server.</summary>
public sealed class ModuleHost : IAsyncDisposable
{
    private TestDatabase? _owned;

    private ModuleHost(
        ServiceProvider services,
        string connectionString,
        FakeTimeProvider clock)
    {
        Services = services;
        ConnectionString = connectionString;
        Clock = clock;
    }

    /// <summary>Gets the consumer's container.</summary>
    public ServiceProvider Services { get; }

    /// <summary>Gets the database's connection string.</summary>
    public string ConnectionString { get; }

    /// <summary>Gets the clock the module stamps rows with.</summary>
    public FakeTimeProvider Clock { get; }

    /// <summary>Builds the host over <paramref name="connectionString"/> or a fresh database; boots nothing.</summary>
    /// <param name="connectionString">The caller's database, or null for a fresh one the host owns.</param>
    /// <param name="operatorKey">The operator key the module accepts.</param>
    public static async Task<ModuleHost> CreateAsync(string? connectionString = null, string? operatorKey = null)
    {
        var fresh = connectionString is null ? (await PostgresServer.SharedAsync()).NewDatabase("integration") : null;
        connectionString ??= fresh!.ConnectionString;
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 27, 9, 0, 0, TimeSpan.Zero));
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        services.AddScfd().Configure(options =>
        {
            options.ConnectionString = connectionString;
            options.OperatorApiKey = operatorKey;
        });
        services.AddFakeFiles();
        services.AddScfdApiKeys();
        return new ModuleHost(services.BuildServiceProvider(validateScopes: true), connectionString, clock) { _owned = fresh };
    }

    /// <summary>Builds the host over a fresh database and boots its store.</summary>
    /// <param name="operatorKey">The operator key the module accepts.</param>
    public static async Task<ModuleHost> StartAsync(string? operatorKey = null)
    {
        var database = await ScfdTestDatabase.CreateMigratedAsync("integration");
        var host = await CreateAsync(database, operatorKey);
        host._owned = database;
        await host.Services.MigrateScfdOnStartupAsync("test");

        return host;
    }

    /// <summary>Runs a scalar query on the database.</summary>
    /// <typeparam name="T">The scalar's type.</typeparam>
    /// <param name="sql">The query.</param>
    public async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);

        return (T)(await command.ExecuteScalarAsync())!;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await Services.DisposeAsync();
        if (_owned is not null)
            await _owned.DisposeAsync();
    }
}
