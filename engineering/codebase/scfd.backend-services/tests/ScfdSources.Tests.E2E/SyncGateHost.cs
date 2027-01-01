using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Api.Configurations;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace ScfdSources.Tests.E2E;

/// <summary>Builds the deployed host without its startup, over a database, with a scripted content package sync.</summary>
internal static class SyncGateHost
{
    /// <summary>Builds a host whose sync answers as <paramref name="sync"/>; a verb runs on its services.</summary>
    /// <remarks>The database gets every migration set, as <c>migrate apply</c> leaves it: a verb checks them all.</remarks>
    /// <param name="sync">The scripted sync.</param>
    /// <param name="database">The caller's database to run over, or null for a fresh one the host owns.</param>
    /// <param name="audience">The <c>Scfd:Sources:Audience</c> value.</param>
    /// <param name="settings">Further configuration, or none.</param>
    /// <param name="configure">Further services, or none.</param>
    internal static async Task<WebApplication> BuildAsync(
        FakeContentPackageSync sync,
        string? database,
        string audience,
        IReadOnlyDictionary<string, string?>? settings,
        Action<IServiceCollection>? configure)
    {
        var owned = database is null ? await ContentSourcePostgres.NewDatabaseAsync() : null;
        database ??= owned!.ConnectionString;
        var builder = TestHostBuilder.Compose(new() { ["DatabaseSettings:ConnectionString"] = database, ["Scfd:Sources:Audience"] = audience }, settings);
        sync.ReplaceSyncIn(builder.Services);
        configure?.Invoke(builder.Services);

        var host = builder.BuildOwning(owned);
        (await host.Services.ApplyMigrationSetsAsync("test", null, CancellationToken.None)).ValueOrThrow();

        return host;
    }

    /// <summary>Reads one value from a database the host runs over.</summary>
    /// <param name="host">The host.</param>
    /// <param name="sql">The query.</param>
    /// <param name="parameters">The query's parameters.</param>
    internal static Task<T> ScalarAsync<T>(
        WebApplication host,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        return ScalarAsync<T>(host.Configuration["DatabaseSettings:ConnectionString"]!, sql, parameters);
    }

    /// <summary>Reads one value from a database.</summary>
    /// <param name="connectionString">The database.</param>
    /// <param name="sql">The query.</param>
    /// <param name="parameters">The query's parameters.</param>
    internal static async Task<T> ScalarAsync<T>(
        string connectionString,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);

        return (T)(await command.ExecuteScalarAsync())!;
    }
}
