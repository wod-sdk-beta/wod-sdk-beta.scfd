using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

namespace Scfd.Tests.Integration.Repositories;

using RangeResult = Result<
    IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
    IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>The module over a fresh migrated database, composed with the test source's categories.</summary>
internal sealed class RepositoryHost : IAsyncDisposable
{
    private readonly string connectionString;

    private RepositoryHost(ServiceProvider services, string connectionString)
    {
        Services = services;
        this.connectionString = connectionString;
    }

    /// <summary>Gets the key of the source whose categories the model maps.</summary>
    public static ContentSourceKey CategorySourceKey { get; } = new("repository_source");

    /// <summary>Gets the consumer's container.</summary>
    public ServiceProvider Services { get; }

    /// <summary>Gets the connection string of the host's database.</summary>
    public string ConnectionString => connectionString;

    /// <summary>Gets the clock that stamps the host's rows.</summary>
    public FakeTimeProvider Clock => (FakeTimeProvider)Services.GetRequiredService<TimeProvider>();

    /// <summary>Builds the host over a fresh migrated database and boots its store.</summary>
    public static Task<RepositoryHost> StartAsync() => StartAsync(static _ => { });

    /// <summary>Builds the host with the test's own registrations, which win over the module's.</summary>
    /// <param name="configure">The test's registrations.</param>
    public static async Task<RepositoryHost> StartAsync(Action<IServiceCollection> configure)
    {
        var connectionString = await ScfdTestDatabase.CreateMigratedAsync("repositories");
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        services.AddScfd().Configure(options => options.ConnectionString = connectionString);
        services.AddFakeFiles();
        services.AddScfdContentSourceCategories<RepositoryCategoryType>(CategorySourceKey);
        configure(services);
        var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("test");
        return new RepositoryHost(provider, connectionString);
    }

    /// <summary>Runs one call on a repository resolved in a scope of its own.</summary>
    /// <typeparam name="TRepository">The repository's contract.</typeparam>
    /// <typeparam name="T">The call's answer.</typeparam>
    /// <param name="call">The call.</param>
    public async Task<T> RunAsync<TRepository, T>(Func<TRepository, Task<T>> call)
        where TRepository : notnull
    {
        await using var scope = Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<TRepository>());
    }

    /// <summary>Upserts a range through a repository resolved in a scope of its own.</summary>
    /// <typeparam name="TRepository">The repository's contract.</typeparam>
    /// <typeparam name="TEntity">The repository's row.</typeparam>
    /// <param name="range">The proposed rows.</param>
    /// <param name="options">The range's policies.</param>
    public Task<RangeResult> UpsertAsync<TRepository, TEntity>(IReadOnlyList<TEntity> range, UpsertRangeOptions options = default)
        where TRepository : class, IUpsertRangeRepository<TEntity, Guid>
        where TEntity : class, IEntityWithId<Guid> =>
        RunAsync<TRepository, RangeResult>(repository => repository.UpsertRangeAsync(range, options));

    /// <summary>Stores a publisher and one of its sources, and returns the rows as proposed.</summary>
    /// <param name="key">The source's key.</param>
    public async Task<ContentSourceEntity> SeedSourceAsync(ContentSourceKey key)
    {
        var publisher = RepositoryRows.Publisher($"{key.Value}_publisher");
        var source = RepositoryRows.Source(publisher, key.Value);
        (await UpsertAsync<IContentPublisherRepository, ContentPublisherEntity>([publisher])).Outcomes().Should().ContainSingle();
        (await UpsertAsync<IContentSourceRepository, ContentSourceEntity>([source])).Outcomes().Should().ContainSingle();
        return source;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await Services.DisposeAsync();
        PostgresServer.ClearPool(connectionString);
    }
}
