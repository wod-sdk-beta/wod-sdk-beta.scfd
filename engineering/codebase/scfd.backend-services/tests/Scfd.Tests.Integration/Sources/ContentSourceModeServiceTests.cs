using System.Text.Json.Nodes;
using AwesomeAssertions;
using Scfd.Tests.Integration.ContentPackages;
using Scfd.Tests.Integration.Repositories;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Sources;

/// <summary>The operator's mode change over the module's store: one settings row, under the scheduler lock.</summary>
public sealed class ContentSourceModeServiceTests
{
    private const string ModeColumn = "model_processing_mode_type";

    [Fact]
    public async Task UpdateModelProcessingModeAsync_ShouldChangeOnlyTheModeAndTheUpdateTimeOfOneRow()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var other = await host.SeedSourceAsync(new("other_source"));
        await StoreSettingsAsync(host, RepositoryRows.Settings(source) with
        {
            Status = ContentSourceStatus.Paused,
            CatalogKey = "test.mode",
            CapabilityPolicy = """{"monthUsd":30}""",
            RobotsPolicyType = Enum.GetValues<RobotsPolicyType>()[^1],
        });
        await StoreSettingsAsync(host, RepositoryRows.Settings(other));
        (await host.UpsertAsync<IContentSourceCategoryRepository, ContentSourceCategoryEntity>(
            [new ContentSourceCategoryEntity<RepositoryCategoryType>(source, RepositoryCategoryType.Concerts)])).Outcomes().Should().ContainSingle();
        var stored = host.Clock.GetUtcNow();
        host.Clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromTicks(7));
        var before = await ContentStoreProbe.AllRowsAsync(host.ConnectionString);

        var result = await host.RunAsync<IContentSourceModeService, Result>(
            service => service.UpdateModelProcessingModeAsync(source.Id, ModelProcessingModeType.Manual));

        result.Should().BeOfType<Result.Success>();
        var after = await ContentStoreProbe.AllRowsAsync(host.ConnectionString);
        after.Should().HaveSameCount(before);
        var replaced = before.Except(after).Should().ContainSingle().Subject;
        var updated = after.Except(before).Should().ContainSingle().Subject;
        replaced.Should().StartWith("content_source_settings|");
        updated.Should().StartWith("content_source_settings|");
        var (oldRow, newRow) = (Settings(replaced), Settings(updated));
        oldRow.Select(property => property.Key).Where(key => oldRow[key]?.ToJsonString() != newRow[key]?.ToJsonString())
            .Should().BeEquivalentTo([ModeColumn, "updated_at"], "every other settings column keeps its value");
        newRow["updated_at"]!.GetValue<DateTimeOffset>().Should().Be(stored.AddHours(1), "the clock's ticks below a microsecond are cut");
        (await host.RunAsync<IContentSourceSettingsRepository, ContentSourceSettingsEntity?>(
            repository => repository.GetByContentSourceIdAsync(source.Id)))!.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
    }

    [Fact]
    public async Task UpdateModelProcessingModeAsync_ShouldReturnNotFoundAndWriteNothing_WhenTheSourceIsUnknownOrHasNoSettings()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var other = await host.SeedSourceAsync(new("other_source"));
        await StoreSettingsAsync(host, RepositoryRows.Settings(other));
        host.Clock.Advance(TimeSpan.FromHours(1));
        var before = await ContentStoreProbe.AllRowsAsync(host.ConnectionString);

        foreach (var id in new[] { Guid.NewGuid(), source.Id })
        {
            var result = await host.RunAsync<IContentSourceModeService, Result>(
                service => service.UpdateModelProcessingModeAsync(id, ModelProcessingModeType.Manual));

            result.Should().BeOfType<Result.Failure>().Which.Error.Type.Should().Be(AppErrorType.NotFound);
        }

        (await ContentStoreProbe.AllRowsAsync(host.ConnectionString)).Should().Equal(before);
    }

    [Fact]
    public async Task UpdateModelProcessingModeAsync_ShouldWaitForTheSchedulerLockAnotherConnectionHolds()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await StoreSettingsAsync(host, RepositoryRows.Settings(source));

        var result = await UpsertRangeRival.RaceAsync(
            host,
            rival => UpsertRangeRival.ExecuteAsync(rival, AdvisoryLocks.LockScheduler),
            () => host.RunAsync<IContentSourceModeService, Result>(
                service => service.UpdateModelProcessingModeAsync(source.Id, ModelProcessingModeType.Manual)));

        result.Should().BeOfType<Result.Success>();
        (await host.RunAsync<IContentSourceSettingsRepository, ContentSourceSettingsEntity?>(
            repository => repository.GetByContentSourceIdAsync(source.Id)))!.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
    }

    private static async Task StoreSettingsAsync(RepositoryHost host, ContentSourceSettingsEntity settings) =>
        (await host.RunAsync<IContentSourceSettingsRepository, Result<ContentSourceSettingsEntity>>(
            repository => repository.CreateAsync(settings))).IsSuccess.Should().BeTrue();

    private static JsonObject Settings(string line) => (JsonObject)JsonNode.Parse(line[(line.IndexOf('|') + 1)..])!;
}
