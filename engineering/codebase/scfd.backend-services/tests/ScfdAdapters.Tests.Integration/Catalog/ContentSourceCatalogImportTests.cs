using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace ScfdAdapters.Tests.Integration.Catalog;

/// <summary>A turned-off marketplace site refuses an import with <c>source-turned-off</c> and writes nothing.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class ContentSourceCatalogImportTests
{
    private const string Search = "domtut-apartments-rent";

    private static readonly MarketplaceListingImport Listing = new("4711", "https://domtut.uz/ad/4711", "Two-room flat in Chilanzar",
        "A bright two-room flat.", "500 USD", "Tashkent", "Chilanzar");

    [Fact]
    public async Task Import_ShouldBeRefusedAndWriteNothing_ForAnOffSite_AndGoThroughWhenItsEntryIsOn()
    {
        await using var host = await StartAsync();
        Value(await host.Scoped<MarketplaceProvisioner>().EnsureAsync(MarketplaceProfiles.Haven));
        await host.Scoped<PostgresContentSourceCatalogRepository>().SetAsync("marketplace.domtut_uz", false, "subject-1");

        var refused = await host.Scoped<MarketplaceListingImporter>().ImportAsync(MarketplaceProfiles.Haven, Search, Listing, default);

        var failure = refused.Should().BeOfType<Result<CaptureSaveResult>.Failure>().Subject;
        failure.Error.Type.Should().Be(AppErrorType.Forbidden);
        failure.Error.Message.Should().StartWith("source-turned-off");
        (await host.ScalarAsync<string>("SELECT (SELECT count(*) FROM scfd.captures) || ',' || (SELECT count(*) FROM scfd.posts) || ',' || (SELECT count(*) FROM scfd.post_links)"))
            .Should().Be("0,0,0", "a refused import stores nothing");

        await host.Scoped<PostgresContentSourceCatalogRepository>().SetAsync("marketplace.domtut_uz", true, "subject-1");

        Value(await host.Scoped<MarketplaceListingImporter>().ImportAsync(MarketplaceProfiles.Haven, Search, Listing, default));

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.posts")).Should().Be(1, "with the entry on, the same import is stored");
    }

    [Fact]
    public async Task Import_ShouldAnswerConflictAndWriteNothing_WhenAnOperatorSuspendedTheSubscription()
    {
        await using var host = await StartAsync();
        var setup = Value(await host.Scoped<MarketplaceProvisioner>().EnsureAsync(MarketplaceProfiles.Haven));
        Value(await host.Scoped<IDeliveryBroker>().SetStateAsync(setup.Searches.Single(search => search.Key == Search).SubscriptionId, SubscriptionStatus.Suspended));

        var refused = await host.Scoped<MarketplaceListingImporter>().ImportAsync(MarketplaceProfiles.Haven, Search, Listing, default);

        refused.Should().BeOfType<Result<CaptureSaveResult>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Conflict);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.posts")).Should().Be(0);
    }

    private static async Task<ImportHost> StartAsync()
    {
        string connectionString = await ContentSourcePostgres.NewDatabaseAsync();
        var services = new ServiceCollection().AddLogging();
        services.AddScfd().Configure(options => options.ConnectionString = connectionString);
        services.AddFakeFiles();
        services.AddScfdFetching();
        services.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
        services.AddScfdEngine();
        services.AddScfdContentSources();
        services.AddScfdListingContentSources().UseEveryMarketplaceSite();
        var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateAndSyncAsync("catalog-import-fixture");

        return new ImportHost(provider, provider.CreateAsyncScope(), connectionString);
    }

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value
        : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    private sealed class ImportHost(ServiceProvider provider, AsyncServiceScope scope, string connectionString) : IAsyncDisposable
    {
        internal T Scoped<T>() where T : notnull => scope.ServiceProvider.GetRequiredService<T>();

        internal async Task<T> ScalarAsync<T>(string sql)
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);

            return (T)(await command.ExecuteScalarAsync())!;
        }

        public async ValueTask DisposeAsync()
        {
            await scope.DisposeAsync();
            await provider.DisposeAsync();
            PostgresServer.ClearPool(connectionString);
        }
    }
}
