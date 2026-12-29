using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Tests.Shared;

/// <summary>Creates isolated databases from the assembly's migrated SCFD schema.</summary>
public static class ScfdTestDatabase
{
    private static readonly Lazy<Task<string>> Template = new(CreateTemplateAsync);

    /// <summary>Clones the current schema before the fixture runs its usual host startup and seeds its data.</summary>
    public static async Task<TestDatabase> CreateMigratedAsync(string prefix)
    {
        var server = await PostgresServer.SharedAsync();
        var template = await Template.Value;
        var database = server.NewDatabase(prefix);
        using var names = new NpgsqlCommandBuilder();
        var name = names.QuoteIdentifier(new NpgsqlConnectionStringBuilder(database).Database!);
        await server.ExecuteAsync($"CREATE DATABASE {name} TEMPLATE {template}");

        return database;
    }

    private static async Task<string> CreateTemplateAsync()
    {
        var server = await PostgresServer.SharedAsync();
        // PostgreSQL refuses to clone a database with even one idle connection. The template lasts as long as the server.
        var template = new NpgsqlConnectionStringBuilder(server.NewDatabase("scfd_template")) { Pooling = false };
        var services = new ServiceCollection().AddLogging();
        services.AddScfd().Configure(options => options.ConnectionString = template.ConnectionString);
        services.AddFakeFiles();
        await using (var provider = services.BuildServiceProvider(validateScopes: true))
        {
            await provider.MigrateScfdOnStartupAsync("test-template");
            // A clone is a new store to its fixture: the fixture's own start sets the image cutoff by the fixture's clock.
            await using (var reset = provider.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey)
                .CreateCommand("UPDATE scfd.source_image_policy SET collect_after=NULL"))
                await reset.ExecuteNonQueryAsync();
            var runner = provider.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);
            var status = (await runner.GetStatusAsync(CancellationToken.None)).ValueOrThrow();
            if (status.Applied.Count == 0 || status.Pending.Count > 0 || status.Drifted.Count > 0 || status.Orphaned.Count > 0)
                throw new InvalidOperationException($"Invalid SCFD template with {status.Applied.Count} applied, " +
                    $"{status.Pending.Count} pending, {status.Drifted.Count} drifted and {status.Orphaned.Count} orphaned migrations.");
        }

        using var names = new NpgsqlCommandBuilder();
        var name = names.QuoteIdentifier(template.Database!);
        await server.ExecuteAsync($"ALTER DATABASE {name} ALLOW_CONNECTIONS false");

        return name;
    }
}
