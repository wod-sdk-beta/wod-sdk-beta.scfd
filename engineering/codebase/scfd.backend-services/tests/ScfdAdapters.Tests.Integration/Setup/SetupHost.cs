using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

namespace ScfdAdapters.Tests.Integration.Setup;

/// <summary>One boot of the source host over a test database, as a verb's process sees it after its startup sync.</summary>
internal sealed class SetupHost : IAsyncDisposable
{
    /// <summary>Holds the key of the publisher of the two sources no setup provisions.</summary>
    internal const string UnrelatedPublisher = "unrelated";

    private SetupHost(ServiceProvider provider, string connectionString, FakeTimeProvider clock)
    {
        Provider = provider;
        ConnectionString = connectionString;
        Clock = clock;
    }

    /// <summary>Gets the host's container.</summary>
    internal ServiceProvider Provider { get; }

    /// <summary>Gets the connection string of the test database.</summary>
    internal string ConnectionString { get; }

    /// <summary>Gets the clock the host's rows are stamped with.</summary>
    internal FakeTimeProvider Clock { get; }

    /// <summary>Gets the sources this host may collect from, as its sync left them.</summary>
    internal IReadOnlySet<Guid> EligibleSourceIds => Provider.GetRequiredService<EligibleContentSources>().Ids;

    /// <summary>Creates a migrated test database for a host.</summary>
    internal static Task<string> NewDatabaseAsync() => ContentSourcePostgres.NewDatabaseAsync();

    /// <summary>Starts a clock a test moves on between two setups.</summary>
    internal static FakeTimeProvider NewClock() => new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));

    /// <summary>Boots the host: the engine, the catalog, its own composition, then migrates and syncs.</summary>
    /// <param name="connectionString">The test database; a second boot over the same one is a restart.</param>
    /// <param name="clock">The clock the host's rows are stamped with.</param>
    /// <param name="compose">The sources and packages this boot loads.</param>
    internal static async Task<SetupHost> StartAsync(string connectionString, FakeTimeProvider clock, Action<IServiceCollection> compose)
    {
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        services.AddScfd().Configure(options => options.ConnectionString = connectionString);
        services.AddFakeFiles();
        services.AddScfdFetching();
        services.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
        services.AddScfdEngine();
        services.AddScfdContentSources();
        compose(services);
        var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateAndSyncAsync("setup-rules-fixture");

        return new SetupHost(provider, connectionString, clock);
    }

    /// <summary>Composes a boot over a Files store that outlives it, so a restart finds the logos it uploaded.</summary>
    /// <param name="files">The store every boot of the database shares.</param>
    /// <param name="compose">The sources and packages this boot loads.</param>
    internal static Action<IServiceCollection> Sharing(InMemoryFiles files, Action<IServiceCollection> compose) => services =>
    {
        services.Replace(ServiceDescriptor.Singleton<IFileStoreBroker>(files.Store));
        services.Replace(ServiceDescriptor.Singleton<IFileUploadsBroker>(files.Uploads));
        compose(services);
    };

    /// <summary>Adds a package of two sources that no setup provisions, to show setup leaves them alone.</summary>
    /// <param name="services">The host's services.</param>
    internal static IServiceCollection AddUnrelatedPackage(IServiceCollection services) => services.AddTestContentPackage(
        UnrelatedPublisher, "Unrelated publisher",
        [
            UnrelatedSpec("unrelated_a", "https://a.unrelated.example/"),
            UnrelatedSpec("unrelated_b", "https://b.unrelated.example/"),
        ]);

    /// <summary>Runs one call on a service resolved in a scope of its own, as one invocation of a verb does.</summary>
    /// <typeparam name="TService">The service's type.</typeparam>
    /// <typeparam name="T">The call's answer.</typeparam>
    /// <param name="call">The call.</param>
    internal async Task<T> RunAsync<TService, T>(Func<TService, Task<T>> call)
        where TService : notnull
    {
        await using var scope = Provider.CreateAsyncScope();

        return await call(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>Runs a statement that writes, as an operator or an earlier setup left the store.</summary>
    /// <param name="sql">The statement.</param>
    internal async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Reads one value.</summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="sql">The query.</param>
    internal async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);

        return (T)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>Reads the ids of the stored sources no setup provisions.</summary>
    internal Task<Guid[]> UnrelatedSourceIdsAsync() => ScalarAsync<Guid[]>(
        $"SELECT array_agg(id ORDER BY key) FROM scfd.content_sources WHERE content_publisher_key = '{UnrelatedPublisher}'");

    /// <summary>Reads the unrelated publisher and source rows with their <c>xmin</c>, every column included.</summary>
    internal Task<string> UnrelatedRowsAsync() => ScalarAsync<string>($"""
        SELECT string_agg(line, E'\n' ORDER BY line) FROM (
            SELECT t.xmin::text || t::text AS line FROM scfd.content_publishers t WHERE t.key = '{UnrelatedPublisher}'
            UNION ALL
            SELECT t.xmin::text || t::text FROM scfd.content_sources t WHERE t.content_publisher_key = '{UnrelatedPublisher}') AS stored
        """);

    /// <summary>Reads the settings row of a stored source, column by column.</summary>
    /// <param name="sourceKey">The source's key.</param>
    internal Task<JsonObject> SettingsOfAsync(string sourceKey) => SchemaSnapshot.RowAsync(ConnectionString, $"""
        SELECT to_jsonb(t)::text FROM scfd.content_source_settings t
        JOIN scfd.content_sources s ON s.id = t.content_source_id WHERE s.key = '{sourceKey}'
        """);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await Provider.DisposeAsync();
        PostgresServer.ClearPool(ConnectionString);
    }

    private static ContentSourceSpec UnrelatedSpec(string key, string url) => new()
    {
        Key = new ContentSourceKey(key),
        ContentPublisherKey = new OrganizationKey(UnrelatedPublisher),
        Name = key,
        PlatformInstanceType = PlatformInstanceType.Other,
        Url = new Uri(url),
        ReadMethod = ContentSourceReadMethod.Page,
    };
}
