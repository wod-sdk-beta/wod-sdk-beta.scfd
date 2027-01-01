using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>The content publisher range upsert over PostgreSQL: the shared contract and the name rules.</summary>
public sealed class ContentPublisherUpsertRangeTests
{
    private static readonly UpsertRangeConformance<IContentPublisherRepository, ContentPublisherEntity> Shared = new()
    {
        Table = "content_publishers",
        NewRowsAsync = static _ => Task.FromResult<ContentPublisherEntity[]>(
        [
            RepositoryRows.Publisher("range_first"),
            RepositoryRows.Publisher("range_second"),
            RepositoryRows.Publisher("range_third"),
        ]),
        WithNewId = static row => row with { Id = Guid.CreateVersion7() },
        WithChange = static row => row with { Description = "Changed description", LogoFileId = Guid.CreateVersion7() },
        WithInvalidField = static row => row with { Description = "" },
        OwnValues = static row => [row.Id, row.Key.Value, row.LogoFileId],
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
    public async Task UpsertRangeAsync_ShouldRejectBothRenames_WhenTwoPublishersSwapNames(bool isReversed)
    {
        await using var host = await RepositoryHost.StartAsync();
        var north = RepositoryRows.Publisher("north") with { Name = "Afisha" };
        var south = RepositoryRows.Publisher("south") with { Name = "Бозор" };
        (await Shared.UpsertAsync(host, [north, south])).Outcomes().Should().HaveCount(2);

        ContentPublisherEntity[] swap = [north with { Name = "БОЗОР" }, south with { Name = "Afisha" }];
        var result = await Shared.UpsertAsync(host, isReversed ? [.. swap.Reverse()] : swap);

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, 0), (RangeWriteFailureType.Write, 1));
        (await NamesAsync(host)).Should().BeEquivalentTo("Afisha", "Бозор");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpsertRangeAsync_ShouldRejectTheTaker_WhenAnotherPublisherReleasesTheNameInTheSameCall(bool isTakerFirst)
    {
        await using var host = await RepositoryHost.StartAsync();
        var holder = RepositoryRows.Publisher("holder") with { Name = "Afisha" };
        (await Shared.UpsertAsync(host, [holder])).Outcomes().Should().ContainSingle();

        var taker = RepositoryRows.Publisher("taker") with { Name = "AFISHA" };
        var release = holder with { Name = "Released" };
        var result = await Shared.UpsertAsync(host, isTakerFirst ? [taker, release] : [release, taker]);

        var cause = result.Causes().Should().ContainSingle().Subject;
        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, isTakerFirst ? 0 : 1));
        cause.Error.Type.Should().Be(AppErrorType.Conflict);
        cause.Error.Message.Should().Contain("'holder'").And.Contain("'taker'");
        (await NamesAsync(host)).Should().Equal("Afisha");
    }

    [Theory]
    [InlineData("Афиша", "АФИША")]
    [InlineData("АФИША", "Афиша")]
    public async Task UpsertRangeAsync_ShouldRejectEveryOccurrence_WhenTheRangeRepeatsANameInAnotherCase(
        string first,
        string second)
    {
        await using var host = await RepositoryHost.StartAsync();
        ContentPublisherEntity[] range =
        [
            RepositoryRows.Publisher("first") with { Name = first },
            RepositoryRows.Publisher("between"),
            RepositoryRows.Publisher("second") with { Name = second },
        ];

        var result = await Shared.UpsertAsync(host, range);

        result.Causes().Positions().Should().Equal((RangeWriteFailureType.Write, 0), (RangeWriteFailureType.Write, 2));
        (await NamesAsync(host)).Should().BeEmpty();
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldRename_WhenTheNameIsUnusedOrChangesOnlyItsCase()
    {
        await using var host = await RepositoryHost.StartAsync();
        var cased = RepositoryRows.Publisher("cased") with { Name = "afisha" };
        var renamed = RepositoryRows.Publisher("renamed") with { Name = "Old name" };
        (await Shared.UpsertAsync(host, [cased, renamed])).Outcomes().Should().HaveCount(2);

        var result = await Shared.UpsertAsync(
            host, [cased with { Name = "Afisha" }, renamed with { Name = "New name" }]);

        result.Outcomes().Should().Equal((UpsertActionType.Updated, cased.Id), (UpsertActionType.Updated, renamed.Id));
        (await NamesAsync(host)).Should().BeEquivalentTo("Afisha", "New name");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldFailTheRangeWithoutAPosition_WhenARivalTakesTheNameDuringTheWrite()
    {
        await using var host = await RepositoryHost.StartAsync();
        var winner = RepositoryRows.Publisher("rival") with { Name = "Afisha" };
        var late = RepositoryRows.Publisher("late") with { Name = "AFISHA" };

        var result = await UpsertRangeRival.RaceAsync(
            host,
            async rival => (await rival.GetRequiredService<IContentPublisherRepository>().UpsertRangeAsync([winner]))
                .Outcomes().Should().ContainSingle(),
            () => Shared.UpsertPerItemAsync(host, [null!, RepositoryRows.Publisher("valid"), late]));

        result.Causes().Positions().Should().Equal(
            (RangeWriteFailureType.Validation, 0), (RangeWriteFailureType.Write, null));
        result.Causes()[1].Error.Type.Should().Be(AppErrorType.Conflict);
        (await NamesAsync(host)).Should().Equal("Afisha");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldPropagateTheException_WhenTheConstraintIsNotARecognizedOne()
    {
        await using var host = await RepositoryHost.StartAsync();
        var stored = RepositoryRows.Publisher("stored");
        (await Shared.UpsertAsync(host, [stored])).Outcomes().Should().ContainSingle();

        var other = RepositoryRows.Publisher("other") with { Id = stored.Id };
        var reusedId = () => Shared.UpsertAsync(host, [RepositoryRows.Publisher("valid"), other]);

        (await reusedId.Should().ThrowAsync<PostgresException>())
            .Which.ConstraintName.Should().Be("pk_content_publishers");
        (await NamesAsync(host)).Should().Equal("stored");
    }

    private static async Task<IReadOnlyList<string>> NamesAsync(RepositoryHost host)
    {
        return [.. (await host.RunAsync<IContentPublisherRepository, IReadOnlyList<ContentPublisherEntity>>(
            publishers => publishers.GetAllAsync())).Select(row => row.Name)];
    }
}
