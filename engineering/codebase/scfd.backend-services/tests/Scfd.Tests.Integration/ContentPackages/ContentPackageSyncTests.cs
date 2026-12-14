using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Scfd.Tests.Integration.Repositories;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Repositories;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.DependencyInjection;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.DependencyInjection;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>The OLX and Afisha startup sync against Postgres: insert, no-op, retire, restore, settings.</summary>
public sealed class ContentPackageSyncTests
{
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Sync_ShouldInsertOlxAndAfishaWithSettingsAndOneCategoryPerOlxMember_OnTheFirstRun()
    {
        var connectionString = await ScfdTestDatabase.CreateMigratedAsync("package_sync");
        await using var services = await StartAsync(connectionString, withAfisha: true);

        var summary = await SyncAsync(services);

        summary.ContentPublishersAdded.Should().Be(2);
        summary.ContentSourcesAdded.Should().Be(2);
        summary.Conflicts.Should().BeEmpty();
        var sources = await ReadAsync<IContentSourceRepository, IReadOnlyList<ContentSourceEntity>>(services, repository => repository.GetAllAsync());
        sources.Select(source => source.Key.Value).Should().BeEquivalentTo(["olx_uz_website", "afisha_website"]);
        foreach (var source in sources)
        {
            var settings = await ReadAsync<IContentSourceSettingsRepository, object?>(services, async repository => await repository.GetByContentSourceIdAsync(source.Id));
            settings.Should().NotBeNull($"{source.Key.Value} gets its settings row with the sync");
        }

        var olx = sources.Single(source => source.Key.Value == "olx_uz_website");
        var categories = await ReadAsync<IContentSourceCategoryRepository, int>(services, async repository => (await repository.GetBySourceIdAsync(olx.Id)).Count);
        categories.Should().Be(Enum.GetValues<OlxExternalCategoryType>().Distinct().Count(member => EnumRoutes<OlxExternalCategoryType>.RouteOf(member) is not null));
    }

    [Fact]
    public async Task Sync_ShouldKeepThePublisherInsertedByKeyAndInsertOnlyTheMissingPublisher()
    {
        var connectionString = await ScfdTestDatabase.CreateMigratedAsync("package_sync");
        await using var services = await StartAsync(connectionString, withAfisha: true);
        var existing = RepositoryRows.Publisher(OlxConstants.OrganizationKey);
        await using (var scope = services.CreateAsyncScope())
        {
            var publishers = scope.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
            (await publishers.CreateAsync(existing)).IsSuccess.Should().BeTrue();
        }

        var summary = await SyncAsync(services);

        summary.ContentPublishersAdded.Should().Be(1);
        summary.ContentPublishersUpdated.Should().Be(1);
        await using var verify = services.CreateAsyncScope();
        var stored = verify.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        var sources = verify.ServiceProvider.GetRequiredService<IContentSourceRepository>();
        (await stored.GetByKeyAsync(existing.Key))!.Id.Should().Be(existing.Id);
        (await sources.GetByKeyAsync(new(OlxConstants.SourceKey)))!.ContentPublisherId.Should().Be(existing.Id);
        var afisha = await stored.GetByKeyAsync(new(AfishaContentPackage.OrganizationKey));
        afisha.Should().NotBeNull();
        (await sources.GetByKeyAsync(new(AfishaContentPackage.SourceKey)))!.ContentPublisherId.Should().Be(afisha!.Id);
    }

    [Fact]
    public async Task Sync_ShouldWriteNothing_WhenNothingChangedSinceTheLastRun()
    {
        var connectionString = await ScfdTestDatabase.CreateMigratedAsync("package_sync");
        await using var services = await StartAsync(connectionString, withAfisha: true);
        await SyncAsync(services);
        var before = await ReadAsync<IContentPublisherRepository, DateTimeOffset[]>(services, async repository => [.. (await repository.GetAllAsync()).Select(row => row.UpdatedAt)]);
        clock.Advance(TimeSpan.FromHours(1));

        var summary = await SyncAsync(services);

        summary.Should().BeEquivalentTo(new ContentPackageSyncSummary());
        (await ReadAsync<IContentPublisherRepository, DateTimeOffset[]>(services, async repository => [.. (await repository.GetAllAsync()).Select(row => row.UpdatedAt)]))
            .Should().BeEquivalentTo(before);
    }

    [Fact]
    public async Task Sync_ShouldRetireARemovedSourceAndRestoreItUnderTheSameIdWithItsSettings_WhenItIsDeclaredAgain()
    {
        var connectionString = await ScfdTestDatabase.CreateMigratedAsync("package_sync");
        Guid afishaId;
        await using (var both = await StartAsync(connectionString, withAfisha: true))
        {
            await SyncAsync(both);
            afishaId = (await ReadAsync<IContentSourceRepository, ContentSourceEntity?>(both, repository => repository.GetByKeyAsync(new("afisha_website"))))!.Id;
            await using var scope = both.CreateAsyncScope();
            var settings = scope.ServiceProvider.GetRequiredService<IContentSourceSettingsRepository>();
            var row = (await settings.GetByContentSourceIdAsync(afishaId))!;
            (await settings.UpdateAsync(row with { ModelProcessingModeType = ModelProcessingModeType.Manual })).Should().BeOfType<Result.Success>();
        }

        await using (var olxOnly = await StartAsync(connectionString, withAfisha: false))
        {
            (await SyncAsync(olxOnly)).ContentSourcesRetired.Should().Be(1);
            (await ReadAsync<IContentSourceRepository, ContentSourceEntity?>(olxOnly, repository => repository.GetByIdAsync(afishaId)))!.IsRegistered.Should().BeFalse();
        }

        await using var again = await StartAsync(connectionString, withAfisha: true);
        var summary = await SyncAsync(again);

        summary.ContentSourcesRestored.Should().Be(1);
        summary.ContentSourcesAdded.Should().Be(0);
        (await ReadAsync<IContentSourceRepository, ContentSourceEntity?>(again, repository => repository.GetByKeyAsync(new("afisha_website"))))!.Id.Should().Be(afishaId);
        var kept = await ReadAsync<IContentSourceSettingsRepository, ModelProcessingModeType?>(again,
            async repository => (await repository.GetByContentSourceIdAsync(afishaId))?.ModelProcessingModeType);
        kept.Should().Be(ModelProcessingModeType.Manual);
    }

    private async Task<ServiceProvider> StartAsync(string connectionString, bool withAfisha)
    {
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        services.AddScfd().Configure(options => options.ConnectionString = connectionString);
        services.AddFakeFiles();
        services.AddOlxContentPackage();
        if (withAfisha)
            services.AddAfishaContentPackage();
        var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("test");
        return provider;
    }

    private static async Task<ContentPackageSyncSummary> SyncAsync(ServiceProvider services)
    {
        var result = await services.SyncScfdContentPackagesAsync(CancellationToken.None);
        return result.Should().BeOfType<Result<ContentPackageSyncSummary>.Success>().Subject.Value;
    }

    private static async Task<T> ReadAsync<TRepository, T>(ServiceProvider services, Func<TRepository, Task<T>> read)
        where TRepository : notnull
    {
        await using var scope = services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<TRepository>());
    }
}
