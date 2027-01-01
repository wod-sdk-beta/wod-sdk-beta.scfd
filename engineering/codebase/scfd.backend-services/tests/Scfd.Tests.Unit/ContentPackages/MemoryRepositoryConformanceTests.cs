using Scfd.Tests.Integration.Repositories;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

namespace Scfd.Tests.Unit.ContentPackages;

/// <summary>The in-memory repositories the sync tests run over keep the contract of the PostgreSQL ones.</summary>
public sealed class MemoryRepositoryConformanceTests
{
    [Fact]
    public Task UpsertRangeAsync_ShouldRejectTheWholeBatchAndAllowRetry_OverPublishersInMemory()
    {
        return WithPublishersAsync(ContentRepositoryConformance.RejectInvalidRangeAsync);
    }

    [Fact]
    public Task Reads_ShouldReturnDetachedRowsWithoutExposingDeletion_OverPublishersInMemory()
    {
        return WithPublishersAsync(ContentRepositoryConformance.CheckDetachedReadsAsync);
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldRejectTheWholeBatchAndAllowRetry_OverSourcesInMemory()
    {
        return WithSourcesAsync(ContentRepositoryConformance.RejectInvalidRangeAsync);
    }

    [Fact]
    public Task Reads_ShouldReturnDetachedRowsWithoutExposingDeletion_OverSourcesInMemory()
    {
        return WithSourcesAsync(ContentRepositoryConformance.CheckDetachedReadsAsync);
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldRejectTheWholeBatchAndAllowRetry_OverCategoriesInMemory()
    {
        return WithCategoriesAsync(ContentRepositoryConformance.RejectInvalidRangeAsync);
    }

    [Fact]
    public Task Reads_ShouldReturnDetachedRowsWithoutExposingDeletion_OverCategoriesInMemory()
    {
        return WithCategoriesAsync(ContentRepositoryConformance.CheckDetachedReadsAsync);
    }

    private static Task WithPublishersAsync(Func<IContentPublisherRepository, ContentPublisherEntity, ContentPublisherEntity, Task> check)
    {
        var invalid = Publisher("other") with { LogoFileId = Guid.Empty };

        return check(new MemoryContentPublisherRepository(), Publisher("market"), invalid);
    }

    private static Task WithSourcesAsync(Func<IContentSourceRepository, ContentSourceEntity, ContentSourceEntity, Task> check)
    {
        return check(
            new MemoryContentSourceRepository(),
            Source("market_website"),
            Source("fair_website") with { Name = "" });
    }

    private static Task WithCategoriesAsync(
        Func<IContentSourceCategoryRepository, ContentSourceCategoryEntity, ContentSourceCategoryEntity, Task> check)
    {
        var source = Source("market_website");
        var valid = new ContentSourceCategoryEntity<SyncCategoryType>(Guid.CreateVersion7(), source, SyncCategoryType.Stalls);
        var invalid = new ContentSourceCategoryEntity<SyncCategoryType>(Guid.CreateVersion7(), source, SyncCategoryType.Fruit)
        {
            Route = "fruit",
        };

        return check(new MemoryContentSourceCategoryRepository(), valid, invalid);
    }

    private static ContentPublisherEntity Publisher(string key)
    {
        return new()
        {
            Id = Guid.CreateVersion7(), Key = new OrganizationKey(key), Name = key, Description = "A market.",
            LogoFileId = Guid.CreateVersion7(),
        };
    }

    private static ContentSourceEntity Source(string key)
    {
        var spec = SyncSamples.Source(key, "market", $"https://{key.Replace('_', '-')}.example/");

        return new ContentSourceEntity
        {
            Id = Guid.CreateVersion7(), Key = spec.Key, ContentPublisherId = Guid.CreateVersion7(),
            ContentPublisherKey = spec.ContentPublisherKey, Name = spec.Name, PlatformInstanceType = spec.PlatformInstanceType,
            Url = spec.Url, ReadMethod = spec.ReadMethod,
        };
    }
}
