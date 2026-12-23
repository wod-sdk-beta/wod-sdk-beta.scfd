using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>The content source settings repository over the module's store: reads by source, validated writes.</summary>
public sealed class ContentSourceSettingsRepositoryTests
{
    [Fact]
    public async Task UpdateAsync_ShouldChangeOnlySettingsAndKeepTheSourceLink()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var other = await host.SeedSourceAsync(new("other_source"));
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceSettingsRepository>();
        repository.Should().NotBeAssignableTo<IWriteRepository<ContentSourceSettingsEntity, Guid>>();
        (await repository.CreateAsync(RepositoryRows.Settings(source))).IsSuccess.Should().BeTrue();
        var settings = (await repository.GetByContentSourceIdAsync(source.Id))!;
        (await repository.UpdateAsync(settings with { ContentSourceId = other.Id })).Should().BeOfType<Result.Failure>();
        settings.ContentSource!.Name = "Unintended source edit";
        settings.ModelProcessingModeType = ModelProcessingModeType.Manual;

        (await repository.UpdateAsync(settings)).IsSuccess.Should().BeTrue();

        var saved = (await repository.GetByIdAsync(settings.Id))!;
        saved.ContentSourceId.Should().Be(source.Id);
        saved.ContentSource!.Name.Should().Be(source.Name);
        saved.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
    }

    [Fact]
    public async Task UpdateAsync_ShouldRefuseAChangedContentSourceId_AndKeepTheStoredRow()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var other = await host.SeedSourceAsync(new("other_source"));
        await StoreAsync(host, RepositoryRows.Settings(source));

        var refused = await host.RunAsync<IContentSourceSettingsRepository, Result>(async repository =>
        {
            var stored = (await repository.GetByContentSourceIdAsync(source.Id))!;
            return await repository.UpdateAsync(stored with { ContentSourceId = other.Id, ModelProcessingModeType = ModelProcessingModeType.Manual });
        });

        refused.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>()
            .Which.Failures.Should().ContainSingle().Which.Property.Should().Be(nameof(ContentSourceSettingsEntity.ContentSourceId));
        var kept = (await ReadAsync(host, source.Id))!;
        kept.ContentSourceId.Should().Be(source.Id);
        kept.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
        (await ReadAsync(host, other.Id)).Should().BeNull();
    }

    [Fact]
    public async Task UpdateAsync_ShouldRefuseAnUnknownId_AndWriteNothing()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);

        var refused = await host.RunAsync<IContentSourceSettingsRepository, Result>(
            repository => repository.UpdateAsync(RepositoryRows.Settings(source)));

        refused.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>()
            .Which.Failures.Should().ContainSingle().Which.Property.Should().Be(nameof(ContentSourceSettingsEntity.Id));
        (await ReadAsync(host, source.Id)).Should().BeNull();
    }

    [Fact]
    public async Task GetByContentSourceIdAsync_ShouldReadTheCreatedSettingsWithTheirSource()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var settings = RepositoryRows.Settings(source);

        var created = await host.RunAsync<IContentSourceSettingsRepository, Result<ContentSourceSettingsEntity>>(repository => repository.CreateAsync(settings));
        var read = await host.RunAsync<IContentSourceSettingsRepository, ContentSourceSettingsEntity?>(repository => repository.GetByContentSourceIdAsync(source.Id));

        created.Should().BeOfType<Result<ContentSourceSettingsEntity>.Success>();
        read!.Id.Should().Be(settings.Id);
        read.ContentSource!.Key.Should().Be(source.Key);
    }

    [Fact]
    public async Task CreateAsync_ShouldReturnTheValidationErrorAndWriteNothing_WhenTheSettingsAreInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var settings = RepositoryRows.Settings(source) with { RetentionClass = "" };

        var result = await host.RunAsync<IContentSourceSettingsRepository, Result<ContentSourceSettingsEntity>>(repository => repository.CreateAsync(settings));

        result.Should().BeOfType<Result<ContentSourceSettingsEntity>.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentSourceSettingsRepository, ContentSourceSettingsEntity?>(repository => repository.GetByContentSourceIdAsync(source.Id)))
            .Should().BeNull();
    }

    [Fact]
    public async Task UpdateAsync_ShouldReturnTheValidationErrorAndWriteNothing_WhenTheSettingsAreInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        var settings = RepositoryRows.Settings(source);
        await host.RunAsync<IContentSourceSettingsRepository, Result<ContentSourceSettingsEntity>>(repository => repository.CreateAsync(settings));

        var result = await host.RunAsync<IContentSourceSettingsRepository, Result>(async repository =>
        {
            var stored = await repository.GetByContentSourceIdAsync(source.Id);
            stored!.CapabilityPolicy = "";
            return await repository.UpdateAsync(stored);
        });

        result.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentSourceSettingsRepository, ContentSourceSettingsEntity?>(repository => repository.GetByContentSourceIdAsync(source.Id)))!
            .CapabilityPolicy.Should().Be(settings.CapabilityPolicy);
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
    public async Task CreateAsync_ShouldRefuseATrackedRow_AndLeaveItTracked()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceSettingsRepository>();
        var tracked = RepositoryRows.Settings(source);
        context.ContentSourceSettings.Attach(tracked);

        var created = await repository.CreateAsync(tracked);
        var range = await repository.CreateRangeAsync([tracked]);

        created.Should().BeOfType<Result<ContentSourceSettingsEntity>.Failure>().Which.Error.Should().BeOfType<ValidationError>()
            .Which.Failures.Should().ContainSingle().Which.Property.Should().Be(nameof(ContentSourceSettingsEntity.Id));
        range.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        context.Entry(tracked).State.Should().Be(EntityState.Unchanged, "the caller's tracked row stays as it was");
        (await ReadAsync(host, source.Id)).Should().BeNull();
    }

    [Fact]
    public async Task UpdateAsync_ShouldRefuseATrackedRow_AndWriteNothing()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await StoreAsync(host, RepositoryRows.Settings(source));
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceSettingsRepository>();
        var tracked = (await repository.GetByContentSourceIdAsync(source.Id))!;
        context.ContentSourceSettings.Attach(tracked);
        tracked.ModelProcessingModeType = ModelProcessingModeType.Manual;

        var refused = await repository.UpdateAsync(tracked);

        refused.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>()
            .Which.Failures.Should().ContainSingle().Which.Property.Should().Be(nameof(ContentSourceSettingsEntity.Id));
        (await ReadAsync(host, source.Id))!.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
    }

    [Fact]
    public async Task CreateAsync_ShouldRollBackWithTheCallersTransaction_AndAllowTheSameRowAfterwards()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceSettingsRepository>();
        var settings = RepositoryRows.Settings(source);
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            (await repository.CreateAsync(settings)).IsSuccess.Should().BeTrue();
            (await repository.GetByContentSourceIdAsync(source.Id)).Should().NotBeNull();
            (await ReadAsync(host, source.Id)).Should().BeNull("the caller has not committed");
            await transaction.RollbackAsync();
        }

        (await repository.GetByContentSourceIdAsync(source.Id)).Should().BeNull();
        (await repository.CreateAsync(settings)).IsSuccess.Should().BeTrue();
        (await ReadAsync(host, source.Id))!.Id.Should().Be(settings.Id);
    }

    [Fact]
    public async Task CreateAsync_ShouldCommitWithTheCallersTransaction()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceSettingsRepository>();
        var settings = RepositoryRows.Settings(source);
        await using var transaction = await context.Database.BeginTransactionAsync();

        (await repository.CreateAsync(settings)).IsSuccess.Should().BeTrue();
        (await ReadAsync(host, source.Id)).Should().BeNull("the caller has not committed");
        await transaction.CommitAsync();

        (await ReadAsync(host, source.Id))!.Id.Should().Be(settings.Id);
    }

    [Fact]
    public async Task UpdateAsync_ShouldReapplyTheSameChangeAfterRollback_AndKeepItAfterCommit()
    {
        await using var host = await RepositoryHost.StartAsync();
        var source = await host.SeedSourceAsync(RepositoryHost.CategorySourceKey);
        await StoreAsync(host, RepositoryRows.Settings(source));
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentSourceSettingsRepository>();
        var changed = (await repository.GetByContentSourceIdAsync(source.Id))! with { ModelProcessingModeType = ModelProcessingModeType.Manual };
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            (await repository.UpdateAsync(changed)).IsSuccess.Should().BeTrue();
            (await repository.GetByContentSourceIdAsync(source.Id))!.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
            await transaction.RollbackAsync();
        }

        (await repository.GetByContentSourceIdAsync(source.Id))!.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            (await repository.UpdateAsync(changed)).IsSuccess.Should().BeTrue();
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
        (await host.RunAsync<IContentSourceSettingsRepository, Result<ContentSourceSettingsEntity>>(
            repository => repository.CreateAsync(settings))).IsSuccess.Should().BeTrue();

    private static Task<ContentSourceSettingsEntity?> ReadAsync(RepositoryHost host, Guid contentSourceId) =>
        host.RunAsync<IContentSourceSettingsRepository, ContentSourceSettingsEntity?>(
            repository => repository.GetByContentSourceIdAsync(contentSourceId));
}
