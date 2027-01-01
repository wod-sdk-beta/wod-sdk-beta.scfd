using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using Category = WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities.ContentSourceCategoryEntity<Scfd.Tests.Integration.Repositories.RepositoryCategoryType>;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>The content source category range upsert over PostgreSQL: the shared contract and its routes.</summary>
public sealed class ContentSourceCategoryUpsertRangeTests
{
    private static readonly UpsertRangeConformance<
        IContentSourceCategoryRepository, ContentSourceCategoryEntity> Shared = new()
    {
        Table = "content_source_categories",
        NewRowsAsync = static async host =>
        {
            var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
            return
            [
                new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Concerts),
                new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Theatre),
                new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Exhibitions),
            ];
        },
        WithNewId = static row => row with { Id = Guid.CreateVersion7() },
        WithChange = static row => row with { Route = $"/moved{row.Route}" },
        WithInvalidField = static row => row with { ContentSourceId = Guid.Empty },
        OwnValues = static row => [row.Id, row.ExternalKey, row.Route!],
    };

    [Fact]
    public Task UpsertRangeAsync_ShouldReportEachActionInInputOrder_WhenTheRangeMixesNewChangedAndRepeatedRows()
    {
        return Shared.ReportEachActionAsync();
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldStopBeforeSql_WhenAtomicValidationRejectsAnInput()
    {
        return Shared.StopAtomicValidationBeforeSqlAsync();
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldKeepOriginalPositions_WhenPerItemValidationFiltersInputs()
    {
        return Shared.KeepOriginalPositionsAsync();
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldRejectEveryOccurrence_WhenTheRangeRepeatsAKey()
    {
        return Shared.RejectEveryRepeatAsync();
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldSkipSql_WhenNoInputIsEligible()
    {
        return Shared.SkipSqlWithoutEligibleRowsAsync();
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldRefuseUnsupportedOptions_BeforeItReadsTheList()
    {
        return Shared.RefuseUnsupportedOptionsBeforeTheListAsync();
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldLeaveTheCommitToTheCaller_WhenATransactionIsOpen()
    {
        return Shared.LeaveTheCallersTransactionOpenAsync();
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldRefuseTrackedRowsAndPendingChanges()
    {
        return Shared.RefuseTrackedRowsAsync();
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldBindOnlyEligibleRows_WhenPerItemValidationRejectsOne()
    {
        return Shared.KeepRejectedRowsOutOfSqlAsync();
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldReturnTheWinnersIds_WhenARivalInsertsTheSameKeysFirst()
    {
        return Shared.ReturnTheWinnersIdsAsync();
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldReportUnchanged_WhenARivalWritesTheSameValuesFirst()
    {
        return Shared.ReportTheRivalsUpdateAsUnchangedAsync();
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldUndoTheRange_WhenTheReadbackMissesARow()
    {
        return Shared.UndoTheRangeWhenTheReadbackMissesARowAsync();
    }

    [Fact]
    public Task UpsertRangeAsync_ShouldLogOneSummary_WhenTheRangeCompletes()
    {
        return Shared.LogOneSummaryPerCompletedRangeAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpsertRangeAsync_ShouldCommit_WhenTwoMembersSwapRoutes(bool isReversed)
    {
        await using var host = await RepositoryHost.StartAsync();
        var (_, concerts, theatre) = await StoreTwoAsync(host);

        ContentSourceCategoryEntity[] swap =
            [concerts with { Route = theatre.Route }, theatre with { Route = concerts.Route }];
        var result = await Shared.UpsertAsync(host, isReversed ? [.. swap.Reverse()] : swap);

        result.Outcomes().Should().OnlyContain(item => item.Action == UpsertActionType.Updated);
        (await RoutesAsync(host)).Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["concerts"] = "/theatre/", ["theatre"] = "/concerts/",
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpsertRangeAsync_ShouldCommit_WhenANewMemberTakesARouteReleasedInTheSameCall(bool isTakerFirst)
    {
        await using var host = await RepositoryHost.StartAsync();
        var (source, concerts, _) = await StoreTwoAsync(host);

        ContentSourceCategoryEntity taker =
            new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Exhibitions) { Route = "/concerts/" };
        ContentSourceCategoryEntity release = concerts with { Route = "/live/" };
        var result = await Shared.UpsertAsync(host, isTakerFirst ? [taker, release] : [release, taker]);

        result.Outcomes().Should().BeEquivalentTo(
            [(UpsertActionType.Inserted, taker.Id), (UpsertActionType.Updated, concerts.Id)]);
        (await RoutesAsync(host)).Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["concerts"] = "/live/", ["theatre"] = "/theatre/", ["exhibitions"] = "/concerts/",
        });
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldFailAtItsOwnCommit_WhenTwoMembersEndOnOneRoute()
    {
        await using var host = await RepositoryHost.StartAsync();
        var (source, concerts, theatre) = await StoreTwoAsync(host);

        var result = await Shared.UpsertAsync(
            host,
            [new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Exhibitions), concerts with { Route = theatre.Route }]);

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, null));
        result.Causes().Single().Error.Type.Should().Be(AppErrorType.Conflict);
        (await RoutesAsync(host)).Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["concerts"] = "/concerts/", ["theatre"] = "/theatre/",
        });
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldLeaveTheRouteFailureToTheCallersCommit_WhenATransactionIsOpen()
    {
        await using var host = await RepositoryHost.StartAsync();
        var (_, concerts, theatre) = await StoreTwoAsync(host);
        await using var scope = host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ScfdDbContext>().Database;
        await using var transaction = await database.BeginTransactionAsync();

        var result = await scope.ServiceProvider.GetRequiredService<IContentSourceCategoryRepository>()
            .UpsertRangeAsync([concerts with { Route = theatre.Route }]);
        var commit = () => transaction.CommitAsync();

        result.Outcomes().Should().Equal((UpsertActionType.Updated, concerts.Id));
        (await commit.Should().ThrowAsync<PostgresException>()).Which.ConstraintName
            .Should().Be("ux_content_source_categories_source_route");
        (await RoutesAsync(host))["concerts"].Should().Be("/concerts/");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldFailTheDependentMove_WhenValidationFiltersTheRelease()
    {
        await using var host = await RepositoryHost.StartAsync();
        var (_, concerts, theatre) = await StoreTwoAsync(host);

        var result = await Shared.UpsertPerItemAsync(
            host, [concerts with { Route = "not a route" }, theatre with { Route = concerts.Route }]);

        result.Causes().Positions().Should().Equal(
            (RangeWriteFailureType.Validation, 0), (RangeWriteFailureType.Write, null));
        (await RoutesAsync(host))["theatre"].Should().Be("/theatre/");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldRejectTheInputBeforeSql_WhenTheHostDoesNotMapItsSource()
    {
        await using var host = await RepositoryHost.StartAsync();
        var (source, concerts, theatre) = await StoreTwoAsync(host);
        ContentSourceCategoryEntity unmapped =
            new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Exhibitions) { ContentSourceKey = new("another_source") };

        var result = await Shared.UpsertPerItemAsync(host, [concerts, unmapped, theatre]);

        result.Items().Select(item => item.IsSuccess).Should().Equal(true, false, true);
        (await Shared.UpsertAsync(host, [concerts, unmapped, theatre])).Causes().Positions()
            .Should().Equal((RangeWriteFailureType.Validation, 1));
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldNameTheInput_WhenItsSourceIdDoesNotBelongToItsKey()
    {
        await using var host = await RepositoryHost.StartAsync();
        var (_, concerts, theatre) = await StoreTwoAsync(host);
        var other = await host.SeedSourceAsync(new("other_source"));

        var result = await Shared.UpsertAsync(
            host,
            [concerts with { Route = "/live/" }, theatre with { ContentSourceId = other.Id, Route = "/stage/" }]);

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, 1));
        (await RoutesAsync(host))["concerts"].Should().Be("/concerts/");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldAcceptTheStoredIdOfAnUnchangedSource_WhenItsCandidateIdDiffers()
    {
        await using var host = await RepositoryHost.StartAsync();
        var stored = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();

        var replayed = (await scope.ServiceProvider.GetRequiredService<IContentSourceRepository>()
            .UpsertRangeAsync([stored with { Id = Guid.CreateVersion7() }])).Outcomes().Single();
        ContentSourceCategoryEntity category =
            new Category(Guid.CreateVersion7(), stored with { Id = replayed.StoredId }, RepositoryCategoryType.Concerts);

        replayed.Should().Be((UpsertActionType.Unchanged, stored.Id));
        (await Shared.UpsertAsync(host, [category])).Outcomes()
            .Should().Equal((UpsertActionType.Inserted, category.Id));
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldFailTheRangeWithoutAPosition_WhenARivalDeletesTheSourceDuringTheWrite()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);

        var result = await UpsertRangeRival.RaceAsync(
            host,
            rival => UpsertRangeRival.ExecuteAsync(rival, $"DELETE FROM scfd.content_sources WHERE id = '{source.Id}'"),
            () => Shared.UpsertAsync(
                host,
                [
                    new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Concerts),
                    new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Theatre),
                ]));

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, null));
        (await RoutesAsync(host)).Should().BeEmpty();
    }

    private static async Task<(
        ContentSourceEntity Source,
        ContentSourceCategoryEntity Concerts,
        ContentSourceCategoryEntity Theatre
    )> StoreTwoAsync(RepositoryHost host)
    {
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        ContentSourceCategoryEntity concerts = new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Concerts);
        ContentSourceCategoryEntity theatre = new Category(Guid.CreateVersion7(), source, RepositoryCategoryType.Theatre);
        (await Shared.UpsertAsync(host, [concerts, theatre])).Outcomes().Should().HaveCount(2);
        return (source, concerts, theatre);
    }

    private static async Task<Dictionary<string, string>> RoutesAsync(RepositoryHost host)
    {
        return (await host.RunAsync<IContentSourceCategoryRepository, IReadOnlyList<ContentSourceCategoryEntity>>(
            categories => categories.GetAllAsync())).ToDictionary(row => row.ExternalKey, row => row.Route!);
    }
}
