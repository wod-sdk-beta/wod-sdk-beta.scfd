using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using Category = WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities.ContentSourceCategoryEntity<Scfd.Tests.Integration.Repositories.RepositoryCategoryType>;

namespace Scfd.Tests.Integration.Repositories;

using RangeResult = Result<
    IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
    IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>The content source category repository over the module's store: reads and range upserts.</summary>
public sealed class ContentSourceCategoryRepositoryTests
{
    [Fact]
    public Task UpsertRangeAsync_ShouldRejectTheWholeBatchAndAllowRetryInTheSameScope()
    {
        return WithRowsAsync(ContentRepositoryConformance.RejectInvalidRangeAsync);
    }

    [Fact]
    public Task Reads_ShouldReturnDetachedRowsWithoutExposingDeletion()
    {
        return WithRowsAsync(ContentRepositoryConformance.CheckDetachedReadsAsync);
    }

    private static async Task WithRowsAsync(
        Func<IContentSourceCategoryRepository, ContentSourceCategoryEntity, ContentSourceCategoryEntity, Task> check)
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var valid = new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Concerts);
        var invalid = new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Theatre) { Route = "theatre" };
        await using var scope = host.Services.CreateAsyncScope();
        await check(scope.ServiceProvider.GetRequiredService<IContentSourceCategoryRepository>(), valid, invalid);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldRejectReassignmentsDuplicatesAndUnknownSourcesBeforeAnyChange()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        ContentSourceCategoryEntity first = new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Concerts);
        ContentSourceCategoryEntity second = new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Theatre);
        (await Upsert(host, [first])).Outcomes().Should().Equal((UpsertActionType.Inserted, first.Id));

        var reuse = () => Upsert(host, [second with { Id = first.Id }]);
        (await reuse.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be("pk_content_source_categories");
        (await Upsert(host, [second])).Outcomes().Should().Equal((UpsertActionType.Inserted, second.Id));

        var move = first with { Route = "/moved/" };
        (ContentSourceCategoryEntity Invalid, (RangeWriteFailureType, int?)[] Positions)[] refusals =
        [
            (first with { Route = "/duplicate/" }, [(RangeWriteFailureType.Validation, 0), (RangeWriteFailureType.Validation, 1)]),
            (second with { ContentSourceId = Guid.NewGuid() }, [(RangeWriteFailureType.Write, 1)]),
            (second with { ContentSourceKey = new("another") }, [(RangeWriteFailureType.Validation, 1)]),
            (second with { Route = "bad" }, [(RangeWriteFailureType.Validation, 1)]),
        ];
        foreach (var (invalid, positions) in refusals)
            (await Upsert(host, [move, invalid])).Causes().Positions().Should().Equal(positions);

        (await Upsert(host, [second with { Id = Guid.NewGuid() }])).Outcomes().Should().Equal((UpsertActionType.Unchanged, second.Id));
        (await Upsert(host, [second with { Route = "/changed/" }])).Outcomes().Should().Equal((UpsertActionType.Updated, second.Id));
        var stored = (await host.RunAsync<IContentSourceCategoryRepository, ContentSourceCategoryEntity?>(r => r.GetByIdAsync(first.Id)))
            .Should().BeOfType<Category>().Subject;
        stored.External.Should().Be(RepositoryCategoryType.Concerts);
        stored.Route.Should().Be("/concerts/");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldSwapRoutesWithoutChangingMembersOrCreationOrder()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceCategoryRepository>();
        var first = new Category(Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"), source, RepositoryCategoryType.Concerts);
        var second = new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Theatre);
        (await repository.UpsertRangeAsync([first])).Outcomes().Should().ContainSingle();
        ((FakeTimeProvider)scope.ServiceProvider.GetRequiredService<TimeProvider>()).Advance(TimeSpan.FromHours(1));
        (await repository.UpsertRangeAsync([second])).Outcomes().Should().ContainSingle();

        var swap = await repository.UpsertRangeAsync([first with { Route = second.Route }, second with { Route = first.Route }]);

        swap.Outcomes().Should().Equal((UpsertActionType.Updated, first.Id), (UpsertActionType.Updated, second.Id));
        var stored = await scope.ServiceProvider.GetRequiredService<ScfdDbContext>().Set<ContentSourceCategoryEntity>()
            .AsNoTracking().OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToListAsync();
        stored.Cast<Category>().Select(row => (row.Id, row.External, row.Route))
            .Should().Equal((first.Id, first.External, "/theatre/"), (second.Id, second.External, "/concerts/"));
    }

    [Fact]
    public async Task Transaction_ShouldAllowANewMemberToTakeARouteReleasedLaterInTheSameSync()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceCategoryRepository>();
        var first = new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Concerts) { Route = "/theatre/" };
        var second = new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Theatre);
        (await repository.UpsertRangeAsync([first])).Outcomes().Should().ContainSingle();

        var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        (await repository.UpsertRangeAsync([second])).Outcomes().Should().Equal((UpsertActionType.Inserted, second.Id));
        (await repository.UpsertRangeAsync([first with { Route = "/concerts/" }])).Outcomes()
            .Should().Equal((UpsertActionType.Updated, first.Id));
        await transaction.CommitAsync();

        (await repository.GetByIdAsync(first.Id))!.Route.Should().Be("/concerts/");
        (await repository.GetByIdAsync(second.Id))!.Route.Should().Be("/theatre/");
    }

    [Fact]
    public async Task GetAllAsync_ShouldReadTheUpsertedCategoriesAsTheirClosedType()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        ContentSourceCategoryEntity[] categories =
            [new ContentSourceCategoryEntity<RepositoryCategoryType>(Guid.CreateVersion7(), source, RepositoryCategoryType.Concerts),
             new ContentSourceCategoryEntity<RepositoryCategoryType>(Guid.CreateVersion7(), source, RepositoryCategoryType.Theatre)];

        var written = await Upsert(host, categories);
        var read = await host.RunAsync<IContentSourceCategoryRepository, IReadOnlyList<ContentSourceCategoryEntity>>(repository => repository.GetAllAsync());

        written.Outcomes().Should().OnlyContain(item => item.Action == UpsertActionType.Inserted);
        read.OfType<ContentSourceCategoryEntity<RepositoryCategoryType>>().Select(category => (category.External, category.Route))
            .Should().BeEquivalentTo([(RepositoryCategoryType.Concerts, "/concerts/"), (RepositoryCategoryType.Theatre, "/theatre/")]);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldWriteEveryCategory()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        (await Upsert(host,
            [new ContentSourceCategoryEntity<RepositoryCategoryType>(Guid.CreateVersion7(), source, RepositoryCategoryType.Concerts),
             new ContentSourceCategoryEntity<RepositoryCategoryType>(Guid.CreateVersion7(), source, RepositoryCategoryType.Theatre)])).Outcomes().Should().HaveCount(2);

        var result = await host.RunAsync<IContentSourceCategoryRepository, RangeResult>(async repository =>
        {
            var stored = await repository.GetAllAsync();
            return await repository.UpsertRangeAsync([.. stored.Select(category => category with { Route = $"/moved{category.Route}" })]);
        });

        result.Outcomes().Should().OnlyContain(item => item.Action == UpsertActionType.Updated);
        (await host.RunAsync<IContentSourceCategoryRepository, IReadOnlyList<ContentSourceCategoryEntity>>(repository => repository.GetAllAsync()))
            .Select(category => category.Route).Should().BeEquivalentTo(["/moved/concerts/", "/moved/theatre/"]);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldWriteNothing_WhenOneCategoryIsInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        (await Upsert(host,
            [new ContentSourceCategoryEntity<RepositoryCategoryType>(Guid.CreateVersion7(), source, RepositoryCategoryType.Concerts),
             new ContentSourceCategoryEntity<RepositoryCategoryType>(Guid.CreateVersion7(), source, RepositoryCategoryType.Theatre)])).Outcomes().Should().HaveCount(2);

        var result = await host.RunAsync<IContentSourceCategoryRepository, RangeResult>(async repository =>
        {
            var stored = await repository.GetAllAsync();
            return await repository.UpsertRangeAsync([stored[0] with { Route = "/moved/concerts/" }, stored[1] with { Route = "" }]);
        });

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Validation, 1));
        (await host.RunAsync<IContentSourceCategoryRepository, IReadOnlyList<ContentSourceCategoryEntity>>(repository => repository.GetAllAsync()))
            .Select(category => category.Route).Should().BeEquivalentTo(["/concerts/", "/theatre/"]);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldStoreTheLongestSetKeyAndALongRoute_AndRejectALongerSetKey()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        // A route declares no limit of its own, so one far past any real address is kept whole.
        var longest = new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Concerts)
        {
            Route = string.Concat(Enumerable.Repeat("/segment", 128)) + "/",
            CategorySetKey = new string('s', ContentSourceKey.MaxLength),
        };

        (await Upsert(host, [longest with { CategorySetKey = longest.CategorySetKey + "s" }])).Causes().Positions()
            .Should().Equal((RangeWriteFailureType.Validation, 0));
        (await Upsert(host, [longest])).Outcomes().Should().Equal((UpsertActionType.Inserted, longest.Id));

        var stored = await host.RunAsync<IContentSourceCategoryRepository, ContentSourceCategoryEntity?>(r => r.GetByIdAsync(longest.Id));
        stored.Should().NotBeNull();
        stored!.Route.Should().Be(longest.Route).And.HaveLength(1025);
        stored.CategorySetKey.Should().Be(longest.CategorySetKey);
    }

    private static Task<RangeResult> Upsert(RepositoryHost host, IReadOnlyList<ContentSourceCategoryEntity> range)
    {
        return host.UpsertAsync<IContentSourceCategoryRepository, ContentSourceCategoryEntity>(range);
    }
}
