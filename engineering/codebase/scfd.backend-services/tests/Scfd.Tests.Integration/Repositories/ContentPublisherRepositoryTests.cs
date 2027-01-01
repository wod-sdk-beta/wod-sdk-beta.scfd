using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Integration.Repositories;

using RangeResult = Result<
    IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
    IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>The content publisher repository over the module's store: reads by key, validated range upserts.</summary>
public sealed class ContentPublisherRepositoryTests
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
        (await repository.UpsertRangeAsync([publisher])).Outcomes().Should().Equal((UpsertActionType.Inserted, publisher.Id));

        (await repository.UpsertRangeAsync([publisher with { LogoFileId = Guid.Empty }])).Causes().Positions()
            .Should().Equal((RangeWriteFailureType.Validation, 0));
        (await repository.UpsertRangeAsync([RepositoryRows.Publisher("second")])).Outcomes().Should().ContainSingle();

        var stored = (await host.RunAsync<IContentPublisherRepository, ContentPublisherEntity?>(r => r.GetByIdAsync(publisher.Id)))!;
        stored.LogoFileId.Should().Be(logo);
        (await repository.UpsertRangeAsync([stored with { Description = "Rewritten", Name = "Renamed" }]))
            .Outcomes().Should().Equal((UpsertActionType.Updated, stored.Id));
        var renamed = (await repository.GetByKeyAsync(stored.Key))!;
        renamed.Id.Should().Be(stored.Id);
        renamed.Name.Should().Be("Renamed");
        renamed.Description.Should().Be("Rewritten");
        (await repository.UpsertRangeAsync([renamed with { Name = publisher.Name }]))
            .Outcomes().Should().Equal((UpsertActionType.Updated, stored.Id));
        (await repository.GetByIdAsync(stored.Id))!.Name.Should().Be(publisher.Name);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldAllowRetryOfTheSamePublishersAfterRollback()
    {
        await using var host = await RepositoryHost.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        var first = RepositoryRows.Publisher("first");
        var second = RepositoryRows.Publisher("second");
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            (await repository.UpsertRangeAsync([first, second])).Outcomes().Should().Equal(
                (UpsertActionType.Inserted, first.Id), (UpsertActionType.Inserted, second.Id));
            (await repository.GetByKeyAsync(first.Key))!.Id.Should().Be(first.Id);
            (await repository.GetByKeyAsync(second.Key))!.Id.Should().Be(second.Id);
            await transaction.RollbackAsync();
        }

        (await repository.GetByKeyAsync(first.Key)).Should().BeNull();
        (await repository.GetByKeyAsync(second.Key)).Should().BeNull();
        (await repository.UpsertRangeAsync([first, second])).Outcomes().Should().Equal(
            (UpsertActionType.Inserted, first.Id), (UpsertActionType.Inserted, second.Id));
        await using var verify = host.Services.CreateAsyncScope();
        var stored = verify.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        (await stored.GetByKeyAsync(first.Key))!.Id.Should().Be(first.Id);
        (await stored.GetByKeyAsync(second.Key))!.Id.Should().Be(second.Id);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldReapplyTheSameChangeInTheSameScopeAfterRollback()
    {
        await using var host = await RepositoryHost.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        var publisher = RepositoryRows.Publisher("original");
        (await repository.UpsertRangeAsync([publisher])).Outcomes().Should().ContainSingle();
        var renamed = publisher with { Name = "renamed" };
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            (await repository.UpsertRangeAsync([renamed])).Outcomes().Should().Equal((UpsertActionType.Updated, publisher.Id));
            await transaction.RollbackAsync();
        }

        (await repository.GetByIdAsync(publisher.Id))!.Name.Should().Be(publisher.Name);
        (await repository.UpsertRangeAsync([renamed])).Outcomes().Should().Equal((UpsertActionType.Updated, publisher.Id));
        (await repository.GetByIdAsync(publisher.Id))!.Name.Should().Be(renamed.Name);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldStoreTheLongestValues_AndRejectOneCharacterMore()
    {
        await using var host = await RepositoryHost.StartAsync();
        // Two bytes a letter, so a column that counted bytes would refuse the longest name and description.
        var longest = RepositoryRows.Publisher(new string('k', OrganizationKey.MaxLength)) with
        {
            Name = new string('ы', ContentPublisherConstants.MaxNameLength),
            Description = new string('ы', ContentPublisherConstants.MaxDescriptionLength),
        };
        ContentPublisherEntity[] longer =
        [
            longest with { Key = new(longest.Key.Value + "k") },
            longest with { Name = longest.Name + "ы" },
            longest with { Description = longest.Description + "ы" },
        ];

        foreach (var row in longer)
            (await host.UpsertAsync<IContentPublisherRepository, ContentPublisherEntity>([row])).Causes().Positions()
                .Should().Equal((RangeWriteFailureType.Validation, 0));
        (await host.UpsertAsync<IContentPublisherRepository, ContentPublisherEntity>([longest])).Outcomes()
            .Should().Equal((UpsertActionType.Inserted, longest.Id));

        var stored = await host.RunAsync<IContentPublisherRepository, ContentPublisherEntity?>(r => r.GetByKeyAsync(longest.Key));
        stored.Should().NotBeNull();
        stored!.Name.Should().Be(longest.Name);
        stored.Description.Should().Be(longest.Description);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldRefusePendingChanges_WhenAutoDetectChangesIsOff()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = RepositoryRows.Publisher("original");
        (await host.UpsertAsync<IContentPublisherRepository, ContentPublisherEntity>([publisher])).Outcomes().Should().ContainSingle();
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        var tracked = await context.Set<ContentPublisherEntity>().SingleAsync();
        tracked.Name = "Unsaved";

        var upsert = () => repository.UpsertRangeAsync([RepositoryRows.Publisher("second")]);

        await upsert.Should().ThrowAsync<InvalidOperationException>();
        (await host.RunAsync<IContentPublisherRepository, int>(publishers => publishers.CountAsync())).Should().Be(1);
    }

    [Fact]
    public async Task Reads_ShouldReturnTheStoredRowAndTrackNothing_WhenAutoDetectChangesIsOff()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = RepositoryRows.Publisher("original");
        (await host.UpsertAsync<IContentPublisherRepository, ContentPublisherEntity>([publisher])).Outcomes().Should().ContainSingle();
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IContentPublisherRepository>();
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        var tracked = await context.Set<ContentPublisherEntity>().SingleAsync();
        tracked.Name = "Unsaved";

        ContentPublisherEntity[] reads =
        [
            (await repository.GetByIdAsync(publisher.Id))!,
            (await repository.GetByKeyAsync(publisher.Key))!,
            (await repository.GetAllAsync()).Single(),
        ];

        reads.Should().OnlyContain(read => read.Name == publisher.Name, "a read answers what is stored");
        reads.Append(tracked).Distinct<ContentPublisherEntity>(ReferenceEqualityComparer.Instance).Should().HaveCount(4);
        context.ChangeTracker.Entries().Should().ContainSingle("a read tracks nothing");
        context.ChangeTracker.AutoDetectChangesEnabled.Should().BeFalse("a read leaves the caller's setting");
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldReturnValidationBeforeSqlForBlankDescriptions()
    {
        await using var host = await RepositoryHost.StartAsync();
        var blank = RepositoryRows.Publisher("blank") with { Description = "   " };

        var result = await host.UpsertAsync<IContentPublisherRepository, ContentPublisherEntity>([blank]);

        var rejection = result.Causes().Should().ContainSingle().Which.Should().BeOfType<IndexedRangeWriteFailureModel>().Subject;
        rejection.InputIndex.Should().Be(0);
        rejection.Error.Should().BeOfType<ValidationError>().Which.Failures.Should().ContainSingle()
            .Which.Property.Should().Be(nameof(blank.Description));
        (await host.RunAsync<IContentPublisherRepository, int>(publishers => publishers.CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task GetByKeyAsync_ShouldReadTheUpsertedPublisher()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = RepositoryRows.Publisher("repository_publisher");

        var written = await host.UpsertAsync<IContentPublisherRepository, ContentPublisherEntity>([publisher]);
        var read = await host.RunAsync<IContentPublisherRepository, ContentPublisherEntity?>(publishers => publishers.GetByKeyAsync(publisher.Key));

        written.Outcomes().Should().Equal((UpsertActionType.Inserted, publisher.Id));
        read.Should().NotBeNull();
        read!.Id.Should().Be(publisher.Id);
        read.Name.Should().Be(publisher.Name);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldReturnTheValidationErrorAndWriteNothing_WhenThePublisherIsInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = RepositoryRows.Publisher("repository_publisher") with { Name = "" };

        var result = await host.UpsertAsync<IContentPublisherRepository, ContentPublisherEntity>([publisher]);

        result.Causes().Should().ContainSingle().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentPublisherRepository, ContentPublisherEntity?>(publishers => publishers.GetByKeyAsync(publisher.Key))).Should().BeNull();
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldReturnTheValidationErrorAndKeepTheStoredRow_WhenAStoredPublisherBecomesInvalid()
    {
        await using var host = await RepositoryHost.StartAsync();
        var publisher = RepositoryRows.Publisher("repository_publisher");
        (await host.UpsertAsync<IContentPublisherRepository, ContentPublisherEntity>([publisher])).Outcomes().Should().ContainSingle();

        var result = await host.RunAsync<IContentPublisherRepository, RangeResult>(async publishers =>
        {
            var stored = await publishers.GetByIdAsync(publisher.Id);
            return await publishers.UpsertRangeAsync([stored! with { Name = "" }]);
        });

        result.Causes().Should().ContainSingle().Which.Error.Should().BeOfType<ValidationError>();
        (await host.RunAsync<IContentPublisherRepository, ContentPublisherEntity?>(publishers => publishers.GetByIdAsync(publisher.Id)))!
            .Name.Should().Be(publisher.Name);
    }
}
