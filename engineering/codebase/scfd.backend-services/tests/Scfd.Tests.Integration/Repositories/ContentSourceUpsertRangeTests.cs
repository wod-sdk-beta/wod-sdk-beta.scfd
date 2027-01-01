using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Integration.ContentPackages;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>The content source range upsert over PostgreSQL: the shared contract, identity and address rules.</summary>
public sealed class ContentSourceUpsertRangeTests
{
    private static readonly UpsertRangeConformance<IContentSourceRepository, ContentSourceEntity> Shared = new()
    {
        Table = "content_sources",
        NewRowsAsync = static async host =>
        {
            var publisher = await StorePublisherAsync(host, "range_publisher");
            return
            [
                RepositoryRows.Source(publisher, "range_first"),
                RepositoryRows.Source(publisher, "range_second"),
                RepositoryRows.Source(publisher, "range_third"),
            ];
        },
        WithNewId = static row => row with { Id = Guid.CreateVersion7() },
        WithChange = static row => row with { Name = $"{row.Name} changed", ReadMethod = ContentSourceReadMethod.Feed },
        WithInvalidField = static row => row with { Name = "" },
        OwnValues = static row => [row.Id, row.Key.Value, row.Url.AbsoluteUri],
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

    [Fact]
    public async Task UpsertRangeAsync_ShouldAcceptTheStoredIdOfAnUnchangedPublisher_WhenItsCandidateIdDiffers()
    {
        await using var host = await RepositoryHost.StartAsync();
        var stored = await StorePublisherAsync(host, "parent");
        await using var scope = host.Services.CreateAsyncScope();
        var publishers = scope.ServiceProvider.GetRequiredService<IContentPublisherRepository>();

        var replayed = (await publishers.UpsertRangeAsync([stored with { Id = Guid.CreateVersion7() }]))
            .Outcomes().Single();
        var source = RepositoryRows.Source(stored with { Id = replayed.StoredId }, "child");
        var result = await Shared.UpsertAsync(host, [source]);

        replayed.Should().Be((UpsertActionType.Unchanged, stored.Id));
        result.Outcomes().Should().Equal((UpsertActionType.Inserted, source.Id));
        (await ReadAsync(host, source))!.ContentPublisherId.Should().Be(stored.Id);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldNotRewriteTheStoredRow_WhenTheSameSourceReturnsLaterUnderANewId()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = await StorePublisherAsync(host, "parent");
        var source = RepositoryRows.Source(publisher, "returning");
        (await Shared.UpsertAsync(host, [source])).Outcomes().Should().ContainSingle();
        var before = await ContentStoreProbe.AllRowVersionsAsync(host.ConnectionString);
        host.Clock.Advance(TimeSpan.FromHours(1));

        var result = await Shared.UpsertAsync(host, [source with { Id = Guid.CreateVersion7() }]);

        result.Outcomes().Should().Equal((UpsertActionType.Unchanged, source.Id));
        (await ContentStoreProbe.AllRowVersionsAsync(host.ConnectionString)).Should().Equal(before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpsertRangeAsync_ShouldRejectTheAddress_WhenAStoredSourceOutsideTheRangeHoldsIt(bool isTakerFirst)
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = await StorePublisherAsync(host, "parent");
        var holder = RepositoryRows.Source(publisher, "holder");
        (await Shared.UpsertAsync(host, [holder])).Outcomes().Should().ContainSingle();

        var taker = RepositoryRows.Source(publisher, "taker") with { Url = holder.Url };
        var valid = RepositoryRows.Source(publisher, "valid");
        var result = await Shared.UpsertAsync(host, isTakerFirst ? [taker, valid] : [valid, taker]);

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, isTakerFirst ? 0 : 1));
        (await KeysAsync(host)).Should().Equal("holder");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldRejectEveryOccurrence_WhenTheRangeRepeatsAnAddress()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = await StorePublisherAsync(host, "parent");
        var first = RepositoryRows.Source(publisher, "first") with { Url = new Uri("https://EXAMPLE.test/same") };
        var second = RepositoryRows.Source(publisher, "second") with { Url = new Uri("https://example.test/same") };

        var result = await Shared.UpsertAsync(host, [first, RepositoryRows.Source(publisher, "between"), second]);

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, 0), (RangeWriteFailureType.Write, 2));
        (await KeysAsync(host)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(nameof(ContentSourceEntity.ContentPublisherKey))]
    [InlineData(nameof(ContentSourceEntity.PlatformInstanceType))]
    [InlineData(nameof(ContentSourceEntity.Url))]
    public async Task UpsertRangeAsync_ShouldUndoTheEarlierChange_WhenALaterInputChangesAnIdentity(string field)
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = await StorePublisherAsync(host, "parent");
        var other = await StorePublisherAsync(host, "other");
        var changed = RepositoryRows.Source(publisher, "changed");
        var moved = RepositoryRows.Source(publisher, "moved");
        (await Shared.UpsertAsync(host, [changed, moved])).Outcomes().Should().HaveCount(2);

        var conflicting = field switch
        {
            nameof(ContentSourceEntity.ContentPublisherKey) =>
                moved with { ContentPublisherId = other.Id, ContentPublisherKey = other.Key },
            nameof(ContentSourceEntity.PlatformInstanceType) =>
                moved with { PlatformInstanceType = PlatformInstanceType.Telegram },
            _ => moved with { Url = new Uri("https://example.test/elsewhere") },
        };
        var result = await Shared.UpsertAsync(host, [changed with { Name = "Changed" }, conflicting]);

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, 1));
        result.Causes().Single().Error.Message.Should().Contain("moved").And.Contain(field);
        (await ReadAsync(host, changed))!.Name.Should().Be("changed");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldUndoTheEarlierChange_WhenARivalMovesTheIdentityDuringTheWrite()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = await StorePublisherAsync(host, "parent");
        var other = await StorePublisherAsync(host, "other");
        var changed = RepositoryRows.Source(publisher, "changed");
        var moved = RepositoryRows.Source(publisher, "moved");
        (await Shared.UpsertAsync(host, [changed, moved])).Outcomes().Should().HaveCount(2);

        var result = await UpsertRangeRival.RaceAsync(
            host,
            rival => UpsertRangeRival.ExecuteAsync(rival, $"""
                UPDATE scfd.content_sources
                SET content_publisher_id = '{other.Id}', content_publisher_key = 'other'
                WHERE key = 'moved'
                """),
            () => Shared.UpsertAsync(host, [changed with { Name = "Changed" }, moved with { Name = "Moved" }]));

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, 1));
        result.Causes().Single().Error.Type.Should().Be(AppErrorType.Conflict);
        (await ReadAsync(host, changed))!.Name.Should().Be("changed");
        (await ReadAsync(host, moved))!.Name.Should().Be("moved");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldNameTheInput_WhenItsPublisherIsNotStored()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = await StorePublisherAsync(host, "parent");
        var candidate = publisher with { Id = Guid.CreateVersion7() };

        var result = await Shared.UpsertAsync(
            host, [RepositoryRows.Source(publisher, "valid"), RepositoryRows.Source(candidate, "orphan")]);

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, 1));
        (await KeysAsync(host)).Should().BeEmpty();
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldFailTheRangeWithoutAPosition_WhenARivalTakesTheAddressDuringTheWrite()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = await StorePublisherAsync(host, "parent");
        var winner = RepositoryRows.Source(publisher, "rival");
        var late = RepositoryRows.Source(publisher, "late") with { Url = winner.Url };

        var result = await UpsertRangeRival.RaceAsync(
            host,
            async rival => (await rival.GetRequiredService<IContentSourceRepository>().UpsertRangeAsync([winner]))
                .Outcomes().Should().ContainSingle(),
            () => Shared.UpsertAsync(host, [RepositoryRows.Source(publisher, "valid"), late]));

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, null));
        (await KeysAsync(host)).Should().Equal("rival");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldFailTheRangeWithoutAPosition_WhenARivalDeletesThePublisherDuringTheWrite()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = await StorePublisherAsync(host, "parent");

        var result = await UpsertRangeRival.RaceAsync(
            host,
            rival => UpsertRangeRival.ExecuteAsync(rival, "DELETE FROM scfd.content_publishers WHERE key = 'parent'"),
            () => Shared.UpsertAsync(
                host, [RepositoryRows.Source(publisher, "first"), RepositoryRows.Source(publisher, "second")]));

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, null));
        (await KeysAsync(host)).Should().BeEmpty();
    }

    private static async Task<ContentPublisherEntity> StorePublisherAsync(RepositoryHost host, string key)
    {
        var publisher = RepositoryRows.Publisher(key);
        await using var scope = host.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<IContentPublisherRepository>().UpsertRangeAsync([publisher]))
            .Outcomes().Should().ContainSingle();
        return publisher;
    }

    private static Task<ContentSourceEntity?> ReadAsync(RepositoryHost host, ContentSourceEntity source)
    {
        return host.RunAsync<IContentSourceRepository, ContentSourceEntity?>(
            sources => sources.GetByIdAsync(source.Id));
    }

    private static async Task<IReadOnlyList<string>> KeysAsync(RepositoryHost host)
    {
        return [.. (await host.RunAsync<IContentSourceRepository, IReadOnlyList<ContentSourceEntity>>(
            r => r.GetAllAsync()))
            .Select(row => row.Key.Value)];
    }
}
