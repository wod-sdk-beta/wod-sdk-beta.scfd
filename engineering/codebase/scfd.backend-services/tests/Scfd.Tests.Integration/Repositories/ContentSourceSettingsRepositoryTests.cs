using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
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
}
