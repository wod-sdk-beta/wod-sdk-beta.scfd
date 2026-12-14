using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>The content publisher repository over the module's store: reads by key, validated writes.</summary>
public sealed class ContentPublisherRepositoryTests
{
    [Fact]
    public Task CreateRangeAsync_ShouldRejectTheWholeBatchAndAllowRetryInTheSameScope() =>
        WithRowsAsync(ContentRepositoryConformance.RejectInvalidRangeAsync);

    [Fact]
    public Task Reads_ShouldReturnDetachedRowsWithoutExposingDeletion() =>
        WithRowsAsync(ContentRepositoryConformance.CheckDetachedReadsAsync);

    private static async Task WithRowsAsync(
        Func<IContentPublisherRepository, ContentPublisherEntity, ContentPublisherEntity, Task> check)
    {
        await using var host = await RepositoryHost.StartAsync();
        var valid = RepositoryRows.Publisher("repository_publisher");
        var invalid = RepositoryRows.Publisher("repository_other") with { LogoFileId = Guid.Empty };
        await using var scope = host.Services.CreateAsyncScope();
        await check(scope.ServiceProvider.GetRequiredService<IContentPublisherRepository>(), valid, invalid);
    }

    [Fact]
    public async Task RejectedEdit_ShouldStayRejectedWhenTheSameScopeSavesAnotherRow()
    {
        await using var host = await RepositoryHost.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        var publisher = RepositoryRows.Publisher("original");
        var logo = publisher.LogoFileId;
        (await repository.CreateAsync(publisher)).IsSuccess.Should().BeTrue();

        publisher.LogoFileId = Guid.Empty;
        (await repository.UpdateAsync(publisher)).Should().BeOfType<Result.Failure>();
        (await repository.CreateAsync(RepositoryRows.Publisher("second"))).IsSuccess.Should().BeTrue();

        var stored = (await host.RunAsync<IContentPublisherRepository, ContentPublisherEntity?>(r => r.GetByIdAsync(publisher.Id)))!;
        stored.LogoFileId.Should().Be(logo);
        var renamed = stored with { Key = RepositoryRows.Publisher("different").Key };
        (await repository.UpdateAsync(renamed)).Should().BeOfType<Result.Failure>();
        (await repository.UpdateAsync(stored with { IsRegistered = false, Name = "Renamed" })).IsSuccess.Should().BeTrue();
        var retired = (await repository.GetByKeyAsync(stored.Key))!;
        retired.Id.Should().Be(stored.Id);
        retired.Name.Should().Be("Renamed");
        retired.IsRegistered.Should().BeFalse();
        (await repository.UpdateAsync(retired with { IsRegistered = true })).IsSuccess.Should().BeTrue();
        (await repository.GetByIdAsync(stored.Id))!.IsRegistered.Should().BeTrue();
    }

    [Fact]
    public async Task CreateRangeAsync_ShouldAllowRetryOfTheSamePublishersAfterRollback()
    {
        await using var host = await RepositoryHost.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        var first = RepositoryRows.Publisher("first");
        var second = RepositoryRows.Publisher("second");
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            (await repository.CreateRangeAsync([first, second])).Should().BeOfType<Result.Success>();
            (await repository.GetByKeyAsync(first.Key))!.Id.Should().Be(first.Id);
            (await repository.GetByKeyAsync(second.Key))!.Id.Should().Be(second.Id);
            await transaction.RollbackAsync();
        }

        (await repository.GetByKeyAsync(first.Key)).Should().BeNull();
        (await repository.GetByKeyAsync(second.Key)).Should().BeNull();
        (await repository.CreateRangeAsync([first, second])).Should().BeOfType<Result.Success>();
        await using var verify = host.Services.CreateAsyncScope();
        var stored = verify.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        (await stored.GetByKeyAsync(first.Key))!.Id.Should().Be(first.Id);
        (await stored.GetByKeyAsync(second.Key))!.Id.Should().Be(second.Id);
    }

    [Fact]
    public async Task UpdateAsync_ShouldReapplyTheSameChangeInTheSameScopeAfterRollback()
    {
        await using var host = await RepositoryHost.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        var publisher = RepositoryRows.Publisher("original");
        (await repository.CreateAsync(publisher)).IsSuccess.Should().BeTrue();
        var retired = publisher with { IsRegistered = false };
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            (await repository.UpdateAsync(retired)).IsSuccess.Should().BeTrue();
            await transaction.RollbackAsync();
        }

        (await repository.GetByIdAsync(publisher.Id))!.IsRegistered.Should().BeTrue();
        (await repository.UpdateAsync(retired)).IsSuccess.Should().BeTrue();
        (await repository.GetByIdAsync(publisher.Id))!.IsRegistered.Should().BeFalse();
    }

    [Fact]
    public async Task CreateAsync_ShouldReturnValidationBeforeSqlForBlankDescriptions()
    {
        await using var host = await RepositoryHost.StartAsync();
        var blank = RepositoryRows.Publisher("blank") with { Description = "   " };
        var result = await host.RunAsync<IContentPublisherRepository, Result<ContentPublisherEntity>>(r => r.CreateAsync(blank));
        result.Should().BeOfType<Result<ContentPublisherEntity>.Failure>().Which.Error.Should().BeOfType<ValidationError>()
            .Which.Failures.Should().ContainSingle().Which.Property.Should().Be(nameof(blank.Description));
    }

    [Fact]
    public async Task GetByKeyAsync_ShouldReadTheCreatedPublisher()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = RepositoryRows.Publisher("repository_publisher");

        var created = await host.RunAsync<IContentPublisherRepository, Result<ContentPublisherEntity>>(publishers => publishers.CreateAsync(publisher));
        var read = await host.RunAsync<IContentPublisherRepository, ContentPublisherEntity?>(publishers => publishers.GetByKeyAsync(publisher.Key));

        created.Should().BeOfType<Result<ContentPublisherEntity>.Success>();
        read.Should().NotBeNull();
        read!.Id.Should().Be(publisher.Id);
        read.Name.Should().Be(publisher.Name);
    }

    [Fact]
    public async Task CreateAsync_ShouldReturnTheValidationErrorAndWriteNothing_WhenThePublisherIsInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = RepositoryRows.Publisher("repository_publisher") with { Name = "" };

        var result = await host.RunAsync<IContentPublisherRepository, Result<ContentPublisherEntity>>(publishers => publishers.CreateAsync(publisher));

        result.Should().BeOfType<Result<ContentPublisherEntity>.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentPublisherRepository, ContentPublisherEntity?>(publishers => publishers.GetByKeyAsync(publisher.Key))).Should().BeNull();
    }

    [Fact]
    public async Task UpdateAsync_ShouldReturnTheValidationErrorAndWriteNothing_WhenThePublisherIsInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = RepositoryRows.Publisher("repository_publisher");
        await host.RunAsync<IContentPublisherRepository, Result<ContentPublisherEntity>>(publishers => publishers.CreateAsync(publisher));

        var result = await host.RunAsync<IContentPublisherRepository, Result>(async publishers =>
        {
            var stored = await publishers.GetByIdAsync(publisher.Id);
            stored!.Name = "";
            return await publishers.UpdateAsync(stored);
        });

        result.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentPublisherRepository, ContentPublisherEntity?>(publishers => publishers.GetByIdAsync(publisher.Id)))!
            .Name.Should().Be(publisher.Name);
    }
}
