using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>The content source category repository over the module's store: reads by source, validated batches.</summary>
public sealed class ContentSourceCategoryRepositoryTests
{
    [Fact]
    public async Task GetBySourceIdAsync_ShouldReadTheCreatedCategoriesAsTheirClosedType()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        ContentSourceCategoryEntity[] categories =
            [new ContentSourceCategoryEntity<RepositoryCategoryType>(source, RepositoryCategoryType.Concerts),
             new ContentSourceCategoryEntity<RepositoryCategoryType>(source, RepositoryCategoryType.Theatre)];

        var created = await host.RunAsync<IContentSourceCategoryRepository, Result>(repository => repository.CreateRangeAsync(categories));
        var read = await host.RunAsync<IContentSourceCategoryRepository, IReadOnlyList<ContentSourceCategoryEntity>>(repository => repository.GetBySourceIdAsync(source.Id));

        created.Should().BeOfType<Result.Success>();
        read.OfType<ContentSourceCategoryEntity<RepositoryCategoryType>>().Select(category => (category.External, category.Route))
            .Should().BeEquivalentTo([(RepositoryCategoryType.Concerts, "/concerts/"), (RepositoryCategoryType.Theatre, "/theatre/")]);
    }

    [Fact]
    public async Task UpdateRangeAsync_ShouldWriteEveryCategory()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await host.RunAsync<IContentSourceCategoryRepository, Result>(repository => repository.CreateRangeAsync(
            [new ContentSourceCategoryEntity<RepositoryCategoryType>(source, RepositoryCategoryType.Concerts),
             new ContentSourceCategoryEntity<RepositoryCategoryType>(source, RepositoryCategoryType.Theatre)]));

        var result = await host.RunAsync<IContentSourceCategoryRepository, Result>(async repository =>
        {
            var stored = await repository.GetBySourceIdAsync(source.Id);
            foreach (var category in stored)
                category.Route = $"/moved{category.Route}";
            return await repository.UpdateRangeAsync(stored);
        });

        result.Should().BeOfType<Result.Success>();
        (await host.RunAsync<IContentSourceCategoryRepository, IReadOnlyList<ContentSourceCategoryEntity>>(repository => repository.GetBySourceIdAsync(source.Id)))
            .Select(category => category.Route).Should().BeEquivalentTo(["/moved/concerts/", "/moved/theatre/"]);
    }

    [Fact]
    public async Task CreateRangeAsync_ShouldWriteNothing_WhenOneCategoryIsInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var invalid = new ContentSourceCategoryEntity<RepositoryCategoryType>(source, RepositoryCategoryType.Theatre) { Route = "theatre" };

        var result = await host.RunAsync<IContentSourceCategoryRepository, Result>(repository => repository.CreateRangeAsync(
            [new ContentSourceCategoryEntity<RepositoryCategoryType>(source, RepositoryCategoryType.Concerts), invalid]));

        result.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentSourceCategoryRepository, IReadOnlyList<ContentSourceCategoryEntity>>(repository => repository.GetBySourceIdAsync(source.Id)))
            .Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateRangeAsync_ShouldWriteNothing_WhenOneCategoryIsInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await host.RunAsync<IContentSourceCategoryRepository, Result>(repository => repository.CreateRangeAsync(
            [new ContentSourceCategoryEntity<RepositoryCategoryType>(source, RepositoryCategoryType.Concerts),
             new ContentSourceCategoryEntity<RepositoryCategoryType>(source, RepositoryCategoryType.Theatre)]));

        var result = await host.RunAsync<IContentSourceCategoryRepository, Result>(async repository =>
        {
            var stored = await repository.GetBySourceIdAsync(source.Id);
            stored[0].Route = "/moved/concerts/";
            stored[1].Route = "";
            return await repository.UpdateRangeAsync(stored);
        });

        result.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentSourceCategoryRepository, IReadOnlyList<ContentSourceCategoryEntity>>(repository => repository.GetBySourceIdAsync(source.Id)))
            .Select(category => category.Route).Should().BeEquivalentTo(["/concerts/", "/theatre/"]);
    }
}
