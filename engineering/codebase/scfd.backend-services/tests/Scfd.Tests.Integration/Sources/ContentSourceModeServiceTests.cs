using System.Data.Common;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Integration.ContentPackages;
using Scfd.Tests.Integration.Repositories;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Sources;

/// <summary>The operator's mode change over the module's store: one statement over one settings row.</summary>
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
            Status = ContentSourceStatus.Unavailable,
            CatalogKey = "test.mode",
            CapabilityPolicy = """{"monthUsd":30}""",
            RobotsPolicyType = Enum.GetValues<RobotsPolicyType>()[^1],
        });
        await StoreSettingsAsync(host, RepositoryRows.Settings(other));
        (await host.UpsertAsync<IContentSourceCategoryRepository, ContentSourceCategoryEntity>(
            [new ContentSourceCategoryEntity<RepositoryCategoryType>(Guid.CreateVersion7(), source, RepositoryCategoryType.Concerts)])).Outcomes().Should().ContainSingle();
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
    public async Task UpdateModelProcessingModeAsync_ShouldNotWaitForTheSchedulerLockAnotherConnectionHolds()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await StoreSettingsAsync(host, RepositoryRows.Settings(source));
        await using var scheduler = host.Services.CreateAsyncScope();
        await using var held = await scheduler.ServiceProvider.GetRequiredService<ScfdDbContext>().Database.BeginTransactionAsync();
        await UpsertRangeRival.ExecuteAsync(scheduler.ServiceProvider, AdvisoryLocks.LockScheduler);

        // A change that waited for the scheduler lock would still be waiting when this gives up.
        var result = await host.RunAsync<IContentSourceModeService, Result>(
            service => service.UpdateModelProcessingModeAsync(source.Id, ModelProcessingModeType.Manual)).WaitAsync(TimeSpan.FromSeconds(10));

        result.Should().BeOfType<Result.Success>();
        (await host.RunAsync<IContentSourceSettingsRepository, ContentSourceSettingsEntity?>(
            repository => repository.GetByContentSourceIdAsync(source.Id)))!.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
    }

    [Fact]
    public async Task UpdateModelProcessingModeAsync_ShouldKeepTheCatalogKey_WhenAStampCommitsWhileTheModeChanges()
    {
        var rival = new AfterFirstSettingsStatement();
        await using var host = await RepositoryHost.StartAsync(services =>
            services.ConfigureDbContext<ScfdDbContext>(options => options.AddInterceptors(rival)));
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await StoreSettingsAsync(host, RepositoryRows.Settings(source));
        // The stamp commits on the catalog's own connection and takes no scheduler lock.
        var catalog = new PostgresContentSourceCatalogRepository(
            host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey), new UtcClock(host.Clock));
        rival.Then = () => catalog.StampRangeAsync("test.mode", [source.Id]);
        rival.Statements.Clear();

        var result = await host.RunAsync<IContentSourceModeService, Result>(
            service => service.UpdateModelProcessingModeAsync(source.Id, ModelProcessingModeType.Manual));
        var statements = rival.Statements.ToArray();

        result.Should().BeOfType<Result.Success>();
        rival.Then.Should().BeNull("the stamp has to commit inside the mode change");
        var stored = (await host.RunAsync<IContentSourceSettingsRepository, ContentSourceSettingsEntity?>(
            repository => repository.GetByContentSourceIdAsync(source.Id)))!;
        stored.CatalogKey.Should().Be("test.mode", "the mode change writes only what the operator owns");
        stored.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
        statements.Should().ContainSingle("the change reads nothing it could write back").Which.Should().StartWith("UPDATE");
    }

    private static async Task StoreSettingsAsync(RepositoryHost host, ContentSourceSettingsEntity settings) =>
        (await host.RunAsync<IContentSourceSettingsRepository, Result>(
            repository => repository.CreateRangeAsync([settings]))).IsSuccess.Should().BeTrue();

    private static JsonObject Settings(string line) => (JsonObject)JsonNode.Parse(line[(line.IndexOf('|') + 1)..])!;

    /// <summary>Runs another writer once, right after a context's first statement on the settings table.</summary>
    private sealed class AfterFirstSettingsStatement : DbCommandInterceptor
    {
        /// <summary>Gets or sets the writer still to run.</summary>
        internal Func<Task>? Then { get; set; }

        /// <summary>Gets the context's statements on the settings table.</summary>
        internal List<string> Statements { get; } = [];

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            await RunAsync(command);

            return result;
        }

        public override async ValueTask<int> NonQueryExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            int result,
            CancellationToken cancellationToken = default)
        {
            await RunAsync(command);

            return result;
        }

        private async Task RunAsync(DbCommand command)
        {
            if (!command.CommandText.Contains("content_source_settings", StringComparison.Ordinal))
                return;

            Statements.Add(command.CommandText);
            if (Then is not { } write)
                return;

            Then = null;
            await write();
        }
    }
}
