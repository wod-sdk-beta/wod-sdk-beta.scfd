using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Constants;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>The content source settings repository over the module's store: reads by source, validated writes.</summary>
public sealed class ContentSourceSettingsRepositoryTests
{
    [Fact]
    public void Repository_ShouldOfferNoWriteOfAWholeStoredRow()
    {
        typeof(IContentSourceSettingsRepository).Should().NotBeAssignableTo<IWriteRepository<ContentSourceSettingsEntity, Guid>>()
            .And.NotBeAssignableTo<IUpdateRepository<ContentSourceSettingsEntity>>();
        // A write declared on the interface itself inherits neither, so its own methods are named too.
        typeof(IContentSourceSettingsRepository).GetMethods().Select(method => method.Name).Should().BeEquivalentTo(
            nameof(IContentSourceSettingsRepository.GetByContentSourceIdAsync),
            nameof(IContentSourceSettingsRepository.ListContentSourceIdsWithoutSettingsAsync),
            nameof(IContentSourceSettingsRepository.CreateRangeAsync),
            nameof(IContentSourceSettingsRepository.UpdateModelProcessingModeAsync));
    }

    [Fact]
    public async Task GetByContentSourceIdAsync_ShouldReadTheCreatedSettingsWithTheirSource()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var settings = RepositoryRows.Settings(source);

        await StoreAsync(host, settings);
        var read = await ReadAsync(host, source.Id);

        read!.Id.Should().Be(settings.Id);
        read.ContentSource!.Key.Should().Be(source.Key);
    }

    [Fact]
    public async Task CreateRangeAsync_ShouldRejectTheWholeBatch_WhenARowIsInvalidOrRepeated()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var other = await host.SeedSourceAsync(new("other_source"));
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceSettingsRepository>();
        var valid = RepositoryRows.Settings(source);
        var invalid = RepositoryRows.Settings(other) with { RetentionClass = "" };

        (await repository.CreateRangeAsync([valid, invalid])).Should().BeOfType<Result.Failure>()
            .Which.Error.Should().BeOfType<ValidationError>();
        (await repository.CreateRangeAsync([valid, valid])).Should().BeOfType<Result.Failure>()
            .Which.Error.Should().BeOfType<ValidationError>().Which.Failures.Should().ContainSingle()
            .Which.Property.Should().Be(nameof(ContentSourceSettingsEntity.Id));
        (await repository.CountAsync()).Should().Be(0);

        (await repository.CreateRangeAsync([valid])).Should().BeOfType<Result.Success>();
        (await repository.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task CreateRangeAsync_ShouldRefuseWhatTheTableRefuses_WithoutThrowing()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceSettingsRepository>();
        var row = RepositoryRows.Settings(source);

        foreach (var refused in new[]
            { row with { RetentionClass = "forever" }, row with { CapabilityPolicy = "{" }, row with { CatalogKey = new string('a', 201) } })
            (await repository.CreateRangeAsync([refused])).Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>();

        (await repository.CountAsync()).Should().Be(0);
        var seeded = await context.Database.SqlQueryRaw<string>("SELECT key AS \"Value\" FROM scfd.retention_policies").ToListAsync();
        seeded.Should().BeEquivalentTo(ContentSourceSettingsConstants.RetentionClasses, "the validator names the classes the store seeds");
    }

    [Fact]
    public async Task CreateRangeAsync_ShouldRefuseATrackedRow_AndLeaveItTracked()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceSettingsRepository>();
        var tracked = RepositoryRows.Settings(source);
        context.ContentSourceSettings.Attach(tracked);

        var created = await repository.CreateRangeAsync([tracked]);

        created.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>()
            .Which.Failures.Should().ContainSingle().Which.Property.Should().Be(nameof(ContentSourceSettingsEntity.Id));
        context.Entry(tracked).State.Should().Be(EntityState.Unchanged, "the caller's tracked row stays as it was");
        (await ReadAsync(host, source.Id)).Should().BeNull();
    }

    [Fact]
    public async Task CreateRangeAsync_ShouldRollBackWithTheCallersTransaction_AndAllowTheSameRowAfterwards()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceSettingsRepository>();
        var settings = RepositoryRows.Settings(source);
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            (await repository.CreateRangeAsync([settings])).IsSuccess.Should().BeTrue();
            (await repository.GetByContentSourceIdAsync(source.Id)).Should().NotBeNull();
            (await ReadAsync(host, source.Id)).Should().BeNull("the caller has not committed");
            await transaction.RollbackAsync();
        }

        (await repository.GetByContentSourceIdAsync(source.Id)).Should().BeNull();
        (await repository.CreateRangeAsync([settings])).IsSuccess.Should().BeTrue();
        (await ReadAsync(host, source.Id))!.Id.Should().Be(settings.Id);
    }

    [Fact]
    public async Task CreateRangeAsync_ShouldCommitWithTheCallersTransaction()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceSettingsRepository>();
        var settings = RepositoryRows.Settings(source);
        await using var transaction = await context.Database.BeginTransactionAsync();

        (await repository.CreateRangeAsync([settings])).IsSuccess.Should().BeTrue();
        (await ReadAsync(host, source.Id)).Should().BeNull("the caller has not committed");
        await transaction.CommitAsync();

        (await ReadAsync(host, source.Id))!.Id.Should().Be(settings.Id);
    }

    [Fact]
    public async Task UpdateModelProcessingModeAsync_ShouldReapplyTheSameChangeAfterRollback_AndKeepItAfterCommit()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await StoreAsync(host, RepositoryRows.Settings(source));
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceSettingsRepository>();
        var update = () => repository.UpdateModelProcessingModeAsync(source.Id, ModelProcessingModeType.Manual, host.Clock.GetUtcNow());
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            (await update()).IsSuccess.Should().BeTrue();
            (await repository.GetByContentSourceIdAsync(source.Id))!.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
            await transaction.RollbackAsync();
        }

        (await repository.GetByContentSourceIdAsync(source.Id))!.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            (await update()).IsSuccess.Should().BeTrue();
            await transaction.CommitAsync();
        }

        (await ReadAsync(host, source.Id))!.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
    }

    [Fact]
    public async Task UpdateModelProcessingModeAsync_ShouldReturnTheValidationErrorAndWriteNothing_WhenTheModeIsUndefined()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await StoreAsync(host, RepositoryRows.Settings(source));

        var refused = await host.RunAsync<IContentSourceSettingsRepository, Result>(repository =>
            repository.UpdateModelProcessingModeAsync(source.Id, (ModelProcessingModeType)99, host.Clock.GetUtcNow()));

        refused.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>()
            .Which.Failures.Should().ContainSingle().Which.Property.Should().Be(nameof(ContentSourceSettingsEntity.ModelProcessingModeType));
        (await ReadAsync(host, source.Id))!.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
    }

    private static async Task StoreAsync(RepositoryHost host, ContentSourceSettingsEntity settings) =>
        (await host.RunAsync<IContentSourceSettingsRepository, Result>(
            repository => repository.CreateRangeAsync([settings]))).IsSuccess.Should().BeTrue();

    private static Task<ContentSourceSettingsEntity?> ReadAsync(RepositoryHost host, Guid contentSourceId) =>
        host.RunAsync<IContentSourceSettingsRepository, ContentSourceSettingsEntity?>(
            repository => repository.GetByContentSourceIdAsync(contentSourceId));
}
