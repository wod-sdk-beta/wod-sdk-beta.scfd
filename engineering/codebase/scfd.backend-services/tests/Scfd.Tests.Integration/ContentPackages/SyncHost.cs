using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Scfd.Tests.Integration.Repositories;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.DependencyInjection;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.DependencyInjection;

namespace Scfd.Tests.Integration.ContentPackages;

using RangeResult = Result<
    IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
    IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>One boot of the module over a test database with chosen packages, as a host restart sees it.</summary>
internal sealed class SyncHost : IAsyncDisposable
{
    private SyncHost(
        ServiceProvider services,
        string connectionString,
        SyncHostParts parts)
    {
        Services = services;
        ConnectionString = connectionString;
        Parts = parts;
    }

    /// <summary>Gets the host's container.</summary>
    internal ServiceProvider Services { get; }

    /// <summary>Gets the connection string of the test database.</summary>
    internal string ConnectionString { get; }

    /// <summary>Gets the doubles and recorders the host was built with.</summary>
    internal SyncHostParts Parts { get; }

    /// <summary>Gets the sources this host may collect from, as its last committed sync left them.</summary>
    internal EligibleContentSources Eligible => Services.GetRequiredService<EligibleContentSources>();

    /// <summary>Creates a migrated test database; the test disposes it, after every host it boots over it.</summary>
    internal static Task<TestDatabase> CreateDatabaseAsync()
    {
        return ScfdTestDatabase.CreateMigratedAsync("package_sync");
    }

    /// <summary>Boots the module over a database with the packages this boot loads.</summary>
    /// <param name="connectionString">The test database.</param>
    /// <param name="olx">Whether the host loads the OLX package.</param>
    /// <param name="afisha">Whether the host loads the Afisha package.</param>
    /// <param name="clock">The clock the host's rows are stamped with.</param>
    /// <param name="files">The Files store the host reads and writes; a restart passes the earlier boot's store.</param>
    /// <param name="configure">The test's own registrations, which win over the module's.</param>
    internal static async Task<SyncHost> StartAsync(
        string connectionString,
        bool olx,
        bool afisha,
        FakeTimeProvider clock,
        InMemoryFiles? files = null,
        Action<IServiceCollection>? configure = null)
    {
        var store = files ?? new InMemoryFiles(new FakeFilesOptions(), clock);
        var parts = new SyncHostParts(
            clock, store, new ScriptedFileStore(store.Store), new ScriptedFileUploads(store.Uploads),
            new SyncEventRecorder(), new SqlRecorder(), new ProbeSyncHook.Reading(), new LostCommitInterceptor());

        var services = new ServiceCollection()
            .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Debug).AddProvider(parts.Events))
            .AddSingleton<TimeProvider>(clock);
        services.AddScfd().Configure(options => options.ConnectionString = connectionString);
        services.AddFakeFiles();
        services.Replace(ServiceDescriptor.Singleton<IFileStoreBroker>(parts.FileStore));
        services.Replace(ServiceDescriptor.Singleton<IFileUploadsBroker>(parts.FileUploads));
        parts.Sql.Register(services);
        services.ConfigureDbContext<ScfdDbContext>(options => options.AddInterceptors(parts.LostCommit));
        services.AddSingleton(parts.Reading);
        services.AddScoped<IContentPackageSyncHook, ProbeSyncHook>();
        if (olx)
            services.AddOlxContentPackage();
        if (afisha)
            services.AddAfishaContentPackage();
        configure?.Invoke(services);

        var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("test");
        parts.Sql.Reset();

        return new SyncHost(provider, connectionString, parts);
    }

    /// <summary>Runs the startup sync the way a host does.</summary>
    /// <param name="cancellationToken">The token that cancels the sync.</param>
    internal Task<Result<ContentPackageSyncSummary>> SyncAsync(CancellationToken cancellationToken = default)
    {
        return Services.SyncScfdContentPackagesAsync(cancellationToken);
    }

    /// <summary>Runs the startup sync and returns the summary of a sync that must commit.</summary>
    internal async Task<ContentPackageSyncSummary> SyncedAsync()
    {
        var result = await SyncAsync();

        return result is Result<ContentPackageSyncSummary>.Success { Value: var summary }
            ? summary
            : throw new InvalidOperationException($"The sync failed: {((Result<ContentPackageSyncSummary>.Failure)result).Error.Type}.");
    }

    /// <summary>Runs one call on a service resolved in a scope of its own.</summary>
    /// <typeparam name="TService">The service's contract.</typeparam>
    /// <typeparam name="T">The call's answer.</typeparam>
    /// <param name="call">The call.</param>
    internal async Task<T> RunAsync<TService, T>(Func<TService, Task<T>> call)
        where TService : notnull
    {
        await using var scope = Services.CreateAsyncScope();

        return await call(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>Stores a publisher through its range upsert, as a row the next sync finds.</summary>
    /// <param name="publisher">The publisher.</param>
    internal async Task StorePublisherAsync(ContentPublisherEntity publisher)
    {
        (await RunAsync<IContentPublisherRepository, RangeResult>(publishers => publishers.UpsertRangeAsync([publisher])))
            .Outcomes().Should().ContainSingle();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await Services.DisposeAsync();
        Parts.Sql.Dispose();
    }
}
