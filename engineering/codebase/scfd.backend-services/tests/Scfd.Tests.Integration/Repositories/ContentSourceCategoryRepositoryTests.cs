using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using Category = WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities.ContentSourceCategoryEntity<Scfd.Tests.Integration.Repositories.RepositoryCategoryType>;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>The content source category repository over the module's store: reads by source, validated batches.</summary>
public sealed class ContentSourceCategoryRepositoryTests
{
    [Fact]
    public Task CreateRangeAsync_ShouldRejectTheWholeBatchAndAllowRetryInTheSameScope() =>
        WithRowsAsync(ContentRepositoryConformance.RejectInvalidRangeAsync);

    [Fact]
    public Task Reads_ShouldReturnDetachedRowsWithoutExposingDeletion() =>
        WithRowsAsync(ContentRepositoryConformance.CheckDetachedReadsAsync);

    private static async Task WithRowsAsync(
        Func<IContentSourceCategoryRepository, ContentSourceCategoryEntity, ContentSourceCategoryEntity, Task> check)
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var valid = new Category(source, RepositoryCategoryType.Concerts);
        var invalid = new Category(source, RepositoryCategoryType.Theatre) { Route = "theatre" };
        await using var scope = host.Services.CreateAsyncScope();
        await check(scope.ServiceProvider.GetRequiredService<IContentSourceCategoryRepository>(), valid, invalid);
    }

    [Fact]
    public async Task UpdateRangeAsync_ShouldRejectMemberReassignmentDuplicatesAndMissingRowsBeforeAnyChange()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceCategoryRepository>();
        repository.Should().NotBeAssignableTo<IUpdateRepository<ContentSourceCategoryEntity>>();
        var first = new Category(source, RepositoryCategoryType.Concerts);
        var second = new Category(source, RepositoryCategoryType.Theatre);
        (await repository.CreateAsync(first)).IsSuccess.Should().BeTrue();
        (await repository.UpdateRangeAsync([second with { Id = first.Id }])).Should().BeOfType<Result.Failure>();
        (await repository.CreateAsync(second)).IsSuccess.Should().BeTrue();

        var move = first with { Route = "/moved/" };
        foreach (var invalid in new[]
        {
            first with { Route = "/duplicate/" },
            second with { Id = Guid.NewGuid() },
            second with { ContentSourceId = Guid.NewGuid() },
            second with { ContentSourceKey = new("another") },
            second with { Route = "bad" },
        })
            (await repository.UpdateRangeAsync([move, invalid])).Should().BeOfType<Result.Failure>()
                .Which.Error.Should().BeOfType<ValidationError>();

        (await repository.UpdateRangeAsync([second with { Route = "/changed/" }])).IsSuccess.Should().BeTrue();
        var stored = (await repository.GetByIdAsync(first.Id)).Should().BeOfType<Category>().Subject;
        stored.External.Should().Be(RepositoryCategoryType.Concerts);
        stored.Route.Should().Be("/concerts/");
    }

    [Fact]
    public async Task UpdateRangeAsync_ShouldSwapRoutesWithoutChangingMembersOrCreationOrder()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceCategoryRepository>();
        var first = new Category(source, RepositoryCategoryType.Concerts) { Id = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff") };
        var second = new Category(source, RepositoryCategoryType.Theatre);
        (await repository.CreateAsync(first)).IsSuccess.Should().BeTrue();
        ((FakeTimeProvider)scope.ServiceProvider.GetRequiredService<TimeProvider>()).Advance(TimeSpan.FromHours(1));
        (await repository.CreateAsync(second)).IsSuccess.Should().BeTrue();

        var swap = await repository.UpdateRangeAsync([first with { Route = second.Route }, second with { Route = first.Route }]);

        swap.IsSuccess.Should().BeTrue();
        (await repository.GetBySourceIdAsync(source.Id)).Cast<Category>().Select(row => (row.Id, row.External, row.Route))
            .Should().Equal((first.Id, first.External, "/theatre/"), (second.Id, second.External, "/concerts/"));
    }

    [Fact]
    public async Task Transaction_ShouldAllowANewMemberToTakeARouteReleasedLaterInTheSameSync()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceCategoryRepository>();
        var first = new Category(source, RepositoryCategoryType.Concerts) { Route = "/theatre/" };
        var second = new Category(source, RepositoryCategoryType.Theatre);
        (await repository.CreateAsync(first)).IsSuccess.Should().BeTrue();

        var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        (await repository.CreateRangeAsync([second])).IsSuccess.Should().BeTrue();
        (await repository.UpdateRangeAsync([first with { Route = "/concerts/" }])).IsSuccess.Should().BeTrue();
        await transaction.CommitAsync();

        (await repository.GetByIdAsync(first.Id))!.Route.Should().Be("/concerts/");
        (await repository.GetByIdAsync(second.Id))!.Route.Should().Be("/theatre/");
    }

    [Fact]
    public async Task Transaction_ShouldRejectDuplicateFinalRoutesAndKeepOriginalRows()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceCategoryRepository>();
        var first = new Category(source, RepositoryCategoryType.Concerts);
        var second = new Category(source, RepositoryCategoryType.Theatre);
        (await repository.CreateRangeAsync([first, second])).IsSuccess.Should().BeTrue();
        var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        (await repository.UpdateRangeAsync([first with { Route = second.Route }])).IsSuccess.Should().BeTrue();

        var commit = async () => await transaction.CommitAsync();
        (await commit.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be("ux_content_source_categories_source_route");
        (await host.RunAsync<IContentSourceCategoryRepository, ContentSourceCategoryEntity?>(r => r.GetByIdAsync(first.Id)))!
            .Route.Should().Be("/concerts/");
    }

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
